using System.Collections.Generic;
using Godot;

namespace RentDay;

// Rain on a floor's outdoor ground (asphalt, sidewalk, road markings), never under the building's roof.
// Put one in a level, right after its Floor layer. Drops fall as short slanted streaks above everything, then
// splash on the ground; the wet ground is a shade darker. A drop landing near the building may cross the edge of
// its roof on the way down: it's in the air above it, so it's drawn whole rather than popping out of the wall.
// On top of that: gusts (the rain swells and leans harder in slow waves), lightning now and then (a flash, off
// with flashes off), the neon of each outside window smeared on the wet street below it, and water dripping
// off the roof's edge all along the outer walls.
// Only drops inside the camera's view exist. The pictures are drawn by tools/anim/rain.py.
public partial class Rain : Node2D
{
	[Export] public float DropsPerSecond = 260f; // landing on one screen (400x225) of outdoor ground, between gusts
	[Export] public float Wetness = 0.22f;       // how much darker the wet ground is
	[Export] public float DripEvery = 1.4f;      // seconds between drips off each 8 px of roof edge, on average
	[Export] public Vector2 LightningEvery = new(9f, 22f); // seconds between flashes, at random in this range

	private static readonly float[] Slants = { 0.2f, 0.35f, 0.5f }; // sideways px per px of fall, calm to gusty: as in tools/anim/rain.py
	private const float NearShare = 0.35f;       // the rest are far drops: shorter, dimmer, slower
	private const float Reach = 5f;              // from a window's middle to the outer face of its wall
	private static readonly Vector2I[] OutdoorTiles = { new(0, 0), new(1, 0), new(0, 1) }; // floors4: asphalt, sidewalk, road line
	private const string WindowScene = "res://props/window.tscn";

	private static readonly Texture2D StreakNear = GD.Load<Texture2D>("res://art/rain/streak_near.png");
	private static readonly Texture2D StreakFar = GD.Load<Texture2D>("res://art/rain/streak_far.png");
	private static readonly Texture2D Splash = GD.Load<Texture2D>("res://art/rain/splash.png");
	private static readonly Texture2D Reflection = GD.Load<Texture2D>("res://art/rain/reflection.png");
	private const int SplashKinds = 4;          // rows in splash.png, each throwing its droplets its own way
	private const int ShimmerFrames = 4;        // frames in reflection.png
	private static readonly float[] SplashTimes = { 0.04f, 0.05f, 0.06f, 0.07f, 0.08f };
	// Lightning: (seconds, brightness) steps: a flash, dark, a weaker second flash, then fading out.
	private static readonly (float Time, float From, float To)[] Bolt = { (0.05f, 0.5f, 0.5f), (0.06f, 0f, 0f), (0.05f, 0.35f, 0.35f), (0.22f, 0.2f, 0f) };

	private struct Drop { public Vector2 Land; public float Left, Time, Length; public bool Near; public int Slant; }
	private struct Hit { public Vector2 At; public float Age; public int Kind; }
	private struct Glow { public Vector2 At; public float Angle; public int Phase; }

	private TileMapLayer _floor, _walls;
	private readonly HashSet<Vector2I> _outdoor = new();
	private readonly List<Drop> _drops = new();
	private readonly List<Hit> _hits = new();
	private readonly List<Glow> _glows = new();     // window reflections on the street
	private readonly List<Vector2> _eaves = new();  // spots just outside the outer walls where the roof drips
	private Node2D _ground, _air;
	private float _owed;   // drops due but not yet started (fractions carry over between frames)
	private float _clock;  // game seconds since the floor started: drives the gusts and the shimmer
	private float _nextBolt, _boltAge = -1f;
	private Rect2 _view;

	public int Falling => _drops.Count;
	public int Reflections => _glows.Count;
	public int Eaves => _eaves.Count;

	public override void _Ready()
	{
		_floor = GetParent().GetNode<TileMapLayer>("Floor");
		_walls = GetParent().GetNodeOrNull<TileMapLayer>("Walls");
		foreach (Vector2I cell in _floor.GetUsedCells())
			if (System.Array.IndexOf(OutdoorTiles, _floor.GetCellAtlasCoords(cell)) >= 0)
				_outdoor.Add(cell);
		FindEaves();
		FindWindows();
		_nextBolt = (float)GD.RandRange(2.5, 4.0); // the first one comes soon, so the weather is clear from the start

		// The wet ground never changes: drawn once. Reflections and splashes on the ground, under the walls'
		// shadows and everyone; the falling streaks and the lightning over everything.
		var wet = new Node2D { Name = "Wet" };
		wet.Draw += () => DrawWet(wet);
		AddChild(wet);
		_ground = new Node2D { Name = "Splashes" };
		_ground.Draw += DrawGround;
		AddChild(_ground);
		_air = new Node2D { Name = "Drops", ZIndex = 6 };
		_air.Draw += DrawAir;
		AddChild(_air);
	}

	// Open sky over this spot: outdoor ground with no wall on it.
	public bool Outdoor(Vector2 at)
	{
		if (!_outdoor.Contains(_floor.LocalToMap(_floor.ToLocal(at))))
			return false;
		return _walls == null || _walls.GetCellSourceId(_walls.LocalToMap(_walls.ToLocal(at))) == -1;
	}

	// Every wall piece with open sky beside it drips off its edge on that side.
	private void FindEaves()
	{
		if (_walls == null)
			return;
		float piece = _walls.TileSet.TileSize.X;
		foreach (Vector2I cell in _walls.GetUsedCells())
		{
			Vector2 middle = _walls.ToGlobal(_walls.MapToLocal(cell));
			foreach (Vector2 side in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
				if (Outdoor(middle + side * piece))
					_eaves.Add(middle + side * (piece / 2f + 2f));
		}
	}

	// Windows in the outer walls: their glow lies on the street on whichever side is outdoors.
	private void FindWindows()
	{
		foreach (Node node in GetParent().FindChildren("*", "Sprite2D", true, false))
		{
			if (node is not Sprite2D window || window.SceneFilePath != WindowScene)
				continue;
			Vector2 across = Vector2.Down.Rotated(window.GlobalRotation);
			Vector2 outward = Outdoor(window.GlobalPosition + across * (Reach + 6f)) ? across
				: Outdoor(window.GlobalPosition - across * (Reach + 6f)) ? -across : Vector2.Zero;
			if (outward != Vector2.Zero)
				_glows.Add(new Glow { At = window.GlobalPosition + outward * Reach, Angle = outward.Angle() - Mathf.Pi / 2f, Phase = _glows.Count });
		}
	}

	// -1 calm .. 1 a gust: two slow waves, so it never repeats in an obvious beat.
	private float Gust => (Mathf.Sin(_clock * 0.45f) + 0.6f * Mathf.Sin(_clock * 1.3f + 1.7f)) / 1.6f;

	public override void _Process(double delta)
	{
		float dt = (float)delta; // game time: slow motion slows the rain too
		_clock += dt;
		_view = GetCanvasTransform().AffineInverse() * GetViewportRect();
		Rect2 view = _view.Grow(16f);
		float gust = Gust;
		int slant = gust < -0.33f ? 0 : gust > 0.33f ? 2 : 1;

		// New drops land on random spots in view; spots under the roof are skipped, so only the sky rains.
		_owed += DropsPerSecond * (1f + 0.45f * gust) * dt * view.Area / (400f * 225f);
		for (; _owed >= 1f; _owed--)
		{
			var land = new Vector2((float)GD.RandRange(view.Position.X, view.End.X), (float)GD.RandRange(view.Position.Y, view.End.Y));
			if (!Outdoor(land))
				continue;
			bool near = GD.Randf() < NearShare;
			float time = near ? (float)GD.RandRange(0.08, 0.12) : (float)GD.RandRange(0.12, 0.2);
			_drops.Add(new Drop { Land = land, Left = time, Time = time, Length = near ? 28f : 18f, Near = near, Slant = slant });
		}

		// Drips off the roof: short, straight off the edge, bright.
		float dripChance = dt / DripEvery;
		foreach (Vector2 eave in _eaves)
			if (view.HasPoint(eave) && GD.Randf() < dripChance)
				_drops.Add(new Drop { Land = eave, Left = 0.06f, Time = 0.06f, Length = 5f, Near = true, Slant = slant });

		for (int i = _drops.Count - 1; i >= 0; i--)
		{
			Drop d = _drops[i];
			d.Left -= dt;
			if (d.Left > 0f)
			{
				_drops[i] = d;
				continue;
			}
			_drops.RemoveAt(i);
			_hits.Add(new Hit { At = d.Land, Kind = GD.RandRange(0, SplashKinds - 1) });
		}

		for (int i = _hits.Count - 1; i >= 0; i--)
		{
			Hit h = _hits[i];
			h.Age += dt;
			if (h.Age >= Total(SplashTimes))
				_hits.RemoveAt(i);
			else
				_hits[i] = h;
		}

		_nextBolt -= dt;
		if (_nextBolt <= 0f)
		{
			_boltAge = 0f;
			_nextBolt = (float)GD.RandRange(LightningEvery.X, LightningEvery.Y);
		}
		else if (_boltAge >= 0f)
		{
			_boltAge += dt;
		}

		_ground.QueueRedraw();
		_air.QueueRedraw();
	}

	// How bright the lightning is now, 0 when there is none (or flashes are off in the settings).
	private float Lightning()
	{
		if (_boltAge < 0f || !Settings.Flashes)
			return 0f;
		float age = _boltAge;
		foreach (var (time, from, to) in Bolt)
		{
			if (age < time)
				return Mathf.Lerp(from, to, age / time);
			age -= time;
		}
		_boltAge = -1f;
		return 0f;
	}

	private static float Total(float[] times)
	{
		float sum = 0f;
		foreach (float t in times)
			sum += t;
		return sum;
	}

	private static int FrameAt(float[] times, float age)
	{
		for (int i = 0; i < times.Length; i++)
		{
			if (age < times[i])
				return i;
			age -= times[i];
		}
		return times.Length - 1;
	}

	private void DrawWet(Node2D canvas)
	{
		var shade = new Color(0.02f, 0.03f, 0.08f, Wetness);
		Vector2 size = _floor.TileSet.TileSize;
		foreach (Vector2I cell in _outdoor)
			canvas.DrawRect(new Rect2(_floor.ToGlobal(_floor.MapToLocal(cell)) - size / 2f - GlobalPosition, size), shade);
	}

	private void DrawGround()
	{
		// Window light on the wet street, turned to lie away from its wall, shimmering out of step with the others.
		int width = Reflection.GetWidth() / ShimmerFrames, height = Reflection.GetHeight();
		foreach (Glow g in _glows)
		{
			int frame = ((int)(_clock / 0.22f) + g.Phase) % ShimmerFrames;
			_ground.DrawSetTransform((g.At - GlobalPosition).Round(), g.Angle);
			_ground.DrawTextureRectRegion(Reflection, new Rect2(-width / 2, 0, width, height), new Rect2(frame * width, 0, width, height));
		}
		_ground.DrawSetTransform(Vector2.Zero);

		int size = Splash.GetHeight() / SplashKinds;
		foreach (Hit h in _hits)
		{
			int frame = FrameAt(SplashTimes, h.Age);
			Vector2 corner = (h.At - GlobalPosition).Round() - new Vector2(size / 2, size / 2);
			_ground.DrawTextureRectRegion(Splash, new Rect2(corner, size, size), new Rect2(frame * size, h.Kind * size, size, size));
		}
	}

	private void DrawAir()
	{
		foreach (Drop d in _drops)
		{
			// The streak's head runs down its slant onto the landing spot; its picture's head is the bottom-right pixel.
			Vector2 head = d.Land - new Vector2(Slants[d.Slant], 1f).Normalized() * d.Length * (d.Left / d.Time);
			Texture2D look = d.Near ? StreakNear : StreakFar;
			int w = look.GetWidth() / Slants.Length, h = look.GetHeight();
			Vector2 corner = (head - GlobalPosition).Round() - new Vector2(w - 1, h - 1);
			_air.DrawTextureRectRegion(look, new Rect2(corner, w, h), new Rect2(d.Slant * w, 0, w, h));
		}

		float flash = Lightning();
		if (flash > 0f)
			_air.DrawRect(new Rect2(_view.Position - GlobalPosition, _view.Size), new Color(0.82f, 0.88f, 1f, flash));
	}
}
