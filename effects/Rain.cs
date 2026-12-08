using System.Collections.Generic;
using Godot;

namespace RentDay;

// Rain on a floor's outdoor ground (asphalt, sidewalk, road markings), never under the building's roof.
// Put one in a level, right after its Floor layer. Drops fall as short slanted streaks above everything, then
// splash on the ground, or ripple where they land in a puddle; the wet ground is a shade darker.
// Only drops inside the camera's view exist. The pictures are drawn by tools/anim/rain.py.
public partial class Rain : Node2D
{
	[Export] public float DropsPerSecond = 260f; // landing on one screen (400x225) of outdoor ground
	[Export] public int Puddles = 12;
	[Export] public float Wetness = 0.22f;       // how much darker the wet ground is

	private const float Wind = 0.35f;            // sideways pixels per pixel of fall: must match tools/anim/rain.py
	private const float NearShare = 0.35f;        // the rest are far drops: shorter, dimmer, slower
	private static readonly Vector2I[] OutdoorTiles = { new(0, 0), new(1, 0), new(0, 1) }; // floors4: asphalt, sidewalk, road line
	private static readonly Vector2 Fall = new Vector2(Wind, 1f).Normalized();

	private static readonly Texture2D StreakNear = GD.Load<Texture2D>("res://art/rain/streak_near.png");
	private static readonly Texture2D StreakFar = GD.Load<Texture2D>("res://art/rain/streak_far.png");
	private static readonly Texture2D Splash = GD.Load<Texture2D>("res://art/rain/splash.png");
	private static readonly Texture2D Ripple = GD.Load<Texture2D>("res://art/rain/ripple.png");
	private static readonly Texture2D[] PuddleLooks =
	{
		GD.Load<Texture2D>("res://art/rain/puddle_1.png"), GD.Load<Texture2D>("res://art/rain/puddle_2.png"),
		GD.Load<Texture2D>("res://art/rain/puddle_3.png"), GD.Load<Texture2D>("res://art/rain/puddle_4.png"),
	};
	private const int SplashKinds = 4;               // rows in splash.png, each throwing its droplets its own way
	private static readonly float[] SplashTimes = { 0.04f, 0.05f, 0.06f, 0.07f, 0.08f };
	private static readonly float[] RippleTimes = { 0.06f, 0.08f, 0.1f, 0.12f, 0.14f };

	private struct Drop { public Vector2 Land; public float Left, Time, Length; public bool Near; }
	private struct Hit { public Vector2 At; public float Age; public bool InPuddle; public int Kind; }

	private TileMapLayer _floor, _walls;
	private readonly HashSet<Vector2I> _outdoor = new();
	private readonly List<Rect2> _puddles = new();
	private readonly List<Drop> _drops = new();
	private readonly List<Hit> _hits = new();
	private Node2D _ground, _air;
	private float _owed; // drops due but not yet started (fractions carry over between frames)

	public IReadOnlyList<Rect2> PuddleSpots => _puddles; // for the tests
	public int Falling => _drops.Count;

	public override void _Ready()
	{
		_floor = GetParent().GetNode<TileMapLayer>("Floor");
		_walls = GetParent().GetNodeOrNull<TileMapLayer>("Walls");
		foreach (Vector2I cell in _floor.GetUsedCells())
			if (System.Array.IndexOf(OutdoorTiles, _floor.GetCellAtlasCoords(cell)) >= 0)
				_outdoor.Add(cell);
		PlacePuddles();

		// Wet ground and puddles never change: drawn once. Splashes and ripples on the ground, under the walls'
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

	private void PlacePuddles()
	{
		var rnd = new RandomNumberGenerator { Seed = (ulong)GetParent().Name.ToString().Hash() }; // the same puddles every try
		var cells = new List<Vector2I>(_outdoor);
		cells.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
		for (int tries = 0; tries < 400 && _puddles.Count < Puddles && cells.Count > 0; tries++)
		{
			Texture2D look = PuddleLooks[rnd.RandiRange(0, PuddleLooks.Length - 1)];
			Vector2 corner = _floor.ToGlobal(_floor.MapToLocal(cells[rnd.RandiRange(0, cells.Count - 1)]))
				+ new Vector2(rnd.RandiRange(-8, 0), rnd.RandiRange(-8, 0));
			var spot = new Rect2(corner.Round(), look.GetSize());
			if (!Outdoor(spot.Position) || !Outdoor(spot.End) || !Outdoor(new Vector2(spot.End.X, spot.Position.Y))
				|| !Outdoor(new Vector2(spot.Position.X, spot.End.Y)) || _puddles.Exists(p => p.Grow(12f).Intersects(spot)))
				continue;
			_puddles.Add(spot);
		}
	}

	private int PuddleAt(Vector2 at) => _puddles.FindIndex(p => p.Grow(-2f).HasPoint(at));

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
			_drops.Add(new Drop { Land = land, Left = time, Time = time, Length = near ? 40f : 24f, Near = near });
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
			_hits.Add(new Hit { At = d.Land, InPuddle = PuddleAt(d.Land) >= 0, Kind = GD.RandRange(0, SplashKinds - 1) });
		}

		for (int i = _hits.Count - 1; i >= 0; i--)
		{
			Hit h = _hits[i];
			h.Age += dt;
			if (h.Age >= Total(h.InPuddle ? RippleTimes : SplashTimes))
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
		for (int i = 0; i < _puddles.Count; i++)
			canvas.DrawTexture(PuddleLooks[LookOf(_puddles[i])], _puddles[i].Position - GlobalPosition);
	}

	private static int LookOf(Rect2 spot)
	{
		for (int i = 0; i < PuddleLooks.Length; i++)
			if (PuddleLooks[i].GetSize() == spot.Size)
				return i;
		return 0;
	}

	private void DrawGround()
	{
		foreach (Hit h in _hits)
		{
			Texture2D sheet = h.InPuddle ? Ripple : Splash;
			int size = h.InPuddle ? sheet.GetHeight() : sheet.GetHeight() / SplashKinds;
			int frame = FrameAt(h.InPuddle ? RippleTimes : SplashTimes, h.Age);
			int row = h.InPuddle ? 0 : h.Kind;
			Vector2 corner = (h.At - GlobalPosition).Round() - new Vector2(size / 2, size / 2);
			_ground.DrawTextureRectRegion(sheet, new Rect2(corner, size, size), new Rect2(frame * size, row * size, size, size));
		}
	}

	private void DrawAir()
	{
		foreach (Drop d in _drops)
		{
			// The streak's head runs down the slant onto the landing spot; over a roof it isn't drawn.
			Vector2 head = d.Land - Fall * d.Length * (d.Left / d.Time);
			if (!Outdoor(head))
				continue;
			Texture2D look = d.Near ? StreakNear : StreakFar;
			Vector2 size = look.GetSize();
			_air.DrawTexture(look, (head - GlobalPosition).Round() - new Vector2(size.X - 1, size.Y - 1));
		}
	}
}
