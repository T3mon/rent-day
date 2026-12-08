using System.Collections.Generic;
using Godot;

namespace RentDay;

// Rain on a floor's outdoor ground (asphalt, sidewalk, road markings), never under the building's roof.
// Put one in a level, right after its Floor layer. Drops fall as short slanted streaks above everything, then
// splash on the ground; the wet ground is a shade darker. A drop landing near the building may cross the edge of
// its roof on the way down: it's in the air above it, so it's drawn whole rather than popping out of the wall.
// Only drops inside the camera's view exist. The pictures are drawn by tools/anim/rain.py.
public partial class Rain : Node2D
{
	[Export] public float DropsPerSecond = 260f; // landing on one screen (400x225) of outdoor ground
	[Export] public float Wetness = 0.22f;       // how much darker the wet ground is

	private const float Wind = 0.35f;            // sideways pixels per pixel of fall: must match tools/anim/rain.py
	private const float NearShare = 0.35f;       // the rest are far drops: shorter, dimmer, slower
	private static readonly Vector2I[] OutdoorTiles = { new(0, 0), new(1, 0), new(0, 1) }; // floors4: asphalt, sidewalk, road line
	private static readonly Vector2 Fall = new Vector2(Wind, 1f).Normalized();

	private static readonly Texture2D StreakNear = GD.Load<Texture2D>("res://art/rain/streak_near.png");
	private static readonly Texture2D StreakFar = GD.Load<Texture2D>("res://art/rain/streak_far.png");
	private static readonly Texture2D Splash = GD.Load<Texture2D>("res://art/rain/splash.png");
	private const int SplashKinds = 4;               // rows in splash.png, each throwing its droplets its own way
	private static readonly float[] SplashTimes = { 0.04f, 0.05f, 0.06f, 0.07f, 0.08f };

	private struct Drop { public Vector2 Land; public float Left, Time, Length; public bool Near; }
	private struct Hit { public Vector2 At; public float Age; public int Kind; }

	private TileMapLayer _floor, _walls;
	private readonly HashSet<Vector2I> _outdoor = new();
	private readonly List<Drop> _drops = new();
	private readonly List<Hit> _hits = new();
	private Node2D _ground, _air;
	private float _owed; // drops due but not yet started (fractions carry over between frames)

	public int Falling => _drops.Count;

	public override void _Ready()
	{
		_floor = GetParent().GetNode<TileMapLayer>("Floor");
		_walls = GetParent().GetNodeOrNull<TileMapLayer>("Walls");
		foreach (Vector2I cell in _floor.GetUsedCells())
			if (System.Array.IndexOf(OutdoorTiles, _floor.GetCellAtlasCoords(cell)) >= 0)
				_outdoor.Add(cell);

		// The wet ground never changes: drawn once. Splashes on the ground, under the walls'
		// shadows and everyone; the falling streaks over everything.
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

	public override void _Process(double delta)
	{
		float dt = (float)delta; // game time: slow motion slows the rain too
		Rect2 view = GetViewportRect();
		view = GetCanvasTransform().AffineInverse() * view;
		view = view.Grow(16f);

		// New drops land on random spots in view; spots under the roof are skipped, so only the sky rains.
		_owed += DropsPerSecond * dt * view.Area / (400f * 225f);
		for (; _owed >= 1f; _owed--)
		{
			var land = new Vector2((float)GD.RandRange(view.Position.X, view.End.X), (float)GD.RandRange(view.Position.Y, view.End.Y));
			if (!Outdoor(land))
				continue;
			bool near = GD.Randf() < NearShare;
			float time = near ? (float)GD.RandRange(0.08, 0.12) : (float)GD.RandRange(0.12, 0.2);
			_drops.Add(new Drop { Land = land, Left = time, Time = time, Length = near ? 28f : 18f, Near = near });
		}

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

		_ground.QueueRedraw();
		_air.QueueRedraw();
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
		foreach (Hit h in _hits)
		{
			int size = Splash.GetHeight() / SplashKinds;
			int frame = FrameAt(SplashTimes, h.Age);
			Vector2 corner = (h.At - GlobalPosition).Round() - new Vector2(size / 2, size / 2);
			_ground.DrawTextureRectRegion(Splash, new Rect2(corner, size, size), new Rect2(frame * size, h.Kind * size, size, size));
		}
	}

	private void DrawAir()
	{
		foreach (Drop d in _drops)
		{
			// The streak's head runs down the slant onto the landing spot.
			Vector2 head = d.Land - Fall * d.Length * (d.Left / d.Time);
			Texture2D look = d.Near ? StreakNear : StreakFar;
			Vector2 size = look.GetSize();
			_air.DrawTexture(look, (head - GlobalPosition).Round() - new Vector2(size.X - 1, size.Y - 1));
		}
	}
}
