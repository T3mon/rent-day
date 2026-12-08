using System.Collections.Generic;
using Godot;

namespace RentDay;

// All the goo on a level's floor, painted into one SubViewport canvas that never clears.
// Wall/glass clipping runs in goo_stamp.gdshader against one level-wide 8 px wall texture, with pooled stamp sprites.
public partial class GooCanvas : Node2D
{
	private const int Cell = 8;
	private const float DropDamping = 380f;
	private const float PoolTime = 2.5f;
	private const uint WallStops = Layers.World | Layers.Doors | Layers.Glass;

	private static readonly Texture2D Mask = GD.Load<Texture2D>("res://art/goo_mask.png");
	private static readonly Shader StampShader = GD.Load<Shader>("res://art/goo_stamp.gdshader");
	private static readonly Texture2D Dot = MakeDot();
	private static GooCanvas _active;

	private struct Drop { public Vector2 Pos, Vel; public float Seed; }
	private struct Pool { public Vector2 At; public float Size, Angle, Seed, Age, NextStamp; }
	private record struct SplatOrder(Vector2 From, Vector2 Offset, float Size, float Angle, float Stretch, float Strength);

	private static readonly Vector2I[] Dirs = [Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down];
	private Rect2 _area;
	private SubViewport _canvas;
	private ShaderMaterial _stampMat;
	private bool[,] _wall;
	private float[,] _wet;
	private readonly PhysicsRayQueryParameters2D _ray = new();
	private readonly List<Sprite2D> _stamps = new();
	private int _usedStamps;
	private readonly List<Drop> _drops = new();
	private readonly List<Pool> _pools = new();
	private readonly List<SplatOrder> _orders = new();

	public static void Build(Node2D level, Rect2 floorArea) =>
		level.AddChild(new GooCanvas { Name = "Goo", _area = floorArea, ZIndex = 6 });

	public static void Splat(Vector2 from, Vector2 offset, float size, float angle, float stretch = 1f, float strength = 1f) =>
		_active?._orders.Add(new SplatOrder(from, offset, size, angle, stretch, strength));

	public static void Spray(Vector2 at, Vector2 direction, int count, float spread = 0.6f, float speedMin = 70f, float speedMax = 350f)
	{
		for (int i = 0; i < count && _active != null; i++)
		{
			Vector2 dir = direction.Rotated((float)GD.RandRange(-spread, spread));
			_active._drops.Add(new Drop { Pos = at, Vel = dir * (float)GD.RandRange(speedMin, speedMax), Seed = GD.Randf() });
		}
	}

	public static void PoolUnder(Vector2 at, float size) =>
		_active?._pools.Add(new Pool { At = at, Size = size, Angle = GD.Randf() * Mathf.Tau, Seed = GD.Randf() });

	public static void Bleed(Vector2 at, Vector2 direction, bool pool = true)
	{
		Splat(at, direction * 12f, (float)GD.RandRange(70.0, 100.0), direction.Angle() + (float)GD.RandRange(-0.4, 0.4));
		Splat(at, direction * 14f, 30f, direction.Angle(), stretch: 2.5f, strength: 0.8f);
		Spray(at, direction, 16);
		if (pool)
			PoolUnder(at, 60f);
	}

	public static void Footprint(Vector2 at, float angle, float strength) =>
		_active?.Paint(at, 7f, angle, 1.4f, strength * 0.9f, GD.Randf(), wet: false);

	public static bool IsWet(Vector2 at) => _active is { } goo && goo.CellAt(at) is Vector2I c && goo._wet[c.X, c.Y] > 0.3f;

	public override void _EnterTree() => _active = this;

	public override void _ExitTree()
	{
		RenderingServer.FramePostDraw -= ForgetPainted;
		if (_active == this)
			_active = null;
	}

	public override void _Ready()
	{
		_canvas = new SubViewport
		{
			Size = (Vector2I)_area.Size,
			TransparentBg = true,
			Disable3D = true,
			RenderTargetClearMode = SubViewport.ClearMode.Once,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
		};
		AddChild(_canvas);
		_canvas.CanvasTransform = Transform2D.Identity.Translated(-_area.Position);
		var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/goo_canvas.gdshader") };
		look.SetShaderParameter("all_red", DevSettings.Current.RedGoo);
		AddChild(new Sprite2D
		{
			Texture = _canvas.GetTexture(),
			Centered = false,
			Position = _area.Position,
			TextureFilter = TextureFilterEnum.Nearest,
			ZAsRelative = false,
			ZIndex = 1,
			Material = look,
		});
		_stampMat = new ShaderMaterial { Shader = StampShader };
		FindWalls();
		RenderingServer.FramePostDraw += ForgetPainted;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		PhysicsDirectSpaceState2D space = null;

		foreach (SplatOrder order in _orders)
		{
			Vector2 to = order.From + order.Offset, at = to;
			if (order.Offset != Vector2.Zero && GridBlocked(order.From, to))
			{
				var wall = Raycast(ref space, order.From, to, Layers.World | Layers.Glass);
				if (wall.Count > 0)
					at = (Vector2)wall["position"] - order.Offset.Normalized() * 2f;
			}
			Paint(at, order.Size, order.Angle, order.Stretch, order.Strength, GD.Randf());
		}
		_orders.Clear();

		for (int i = _drops.Count - 1; i >= 0; i--)
		{
			Drop drop = _drops[i];
			Vector2 next = drop.Pos + drop.Vel * dt;
			if (GridBlocked(drop.Pos, next) || NearDoor(next))
			{
				var hit = Raycast(ref space, drop.Pos, next, WallStops);
				if (hit.Count > 0)
				{
					Vector2 normal = (Vector2)hit["normal"];
					Paint((Vector2)hit["position"] + normal * 2f, (float)GD.RandRange(6.0, 12.0), normal.Angle() + Mathf.Pi / 2f, 1.8f, 1f, drop.Seed);
					RemoveAtSwap(_drops, i);
					continue;
				}
			}
			drop.Pos = next;
			drop.Vel = drop.Vel.MoveToward(Vector2.Zero, DropDamping * dt);
			if (drop.Vel.LengthSquared() < 400f)
			{
				Paint(drop.Pos, (float)GD.RandRange(5.0, 12.0), GD.Randf() * Mathf.Tau, 1.3f, 1f, drop.Seed);
				RemoveAtSwap(_drops, i);
			}
			else
				_drops[i] = drop;
		}

		for (int i = _pools.Count - 1; i >= 0; i--)
		{
			Pool pool = _pools[i];
			pool.Age += dt;
			pool.NextStamp -= dt;
			if (pool.NextStamp <= 0f)
			{
				pool.NextStamp = 0.12f;
				float grown = Mathf.Lerp(0.35f, 1f, Mathf.Ease(Mathf.Min(pool.Age / PoolTime, 1f), 0.4f));
				Paint(pool.At, pool.Size * grown, pool.Angle, 1f, 0.3f, pool.Seed);
			}
			if (pool.Age >= PoolTime)
				RemoveAtSwap(_pools, i);
			else
				_pools[i] = pool;
		}

		if (_drops.Count > 0)
			QueueRedraw();
	}

	private static void RemoveAtSwap<T>(List<T> list, int i)
	{
		list[i] = list[^1];
		list.RemoveAt(list.Count - 1);
	}

	private Godot.Collections.Dictionary Raycast(ref PhysicsDirectSpaceState2D space, Vector2 from, Vector2 to, uint mask)
	{
		space ??= GetWorld2D().DirectSpaceState;
		_ray.From = from;
		_ray.To = to;
		_ray.CollisionMask = mask;
		return space.IntersectRay(_ray);
	}

	private bool GridBlocked(Vector2 a, Vector2 b)
	{
		int steps = Mathf.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / (Cell * 0.5f)));
		for (int s = 0; s <= steps; s++)
			if (CellAt(a.Lerp(b, (float)s / steps)) is not Vector2I c || _wall[c.X, c.Y])
				return true;
		return false;
	}

	private bool NearDoor(Vector2 at)
	{
		for (int i = 0; i < Door.All.Count; i++)
		{
			Door d = Door.All[i];
			if (at.DistanceSquaredTo(d.GlobalPosition) <= (d.Length + 6f) * (d.Length + 6f))
				return true;
		}
		return false;
	}

	public override void _Draw()
	{
		Color red = new(0.7f, 0.03f, 0.05f);
		bool allRed = DevSettings.Current.RedGoo;
		for (int i = 0; i < _drops.Count; i++)
			DrawRect(new Rect2(_drops[i].Pos - Vector2.One, Vector2.One * 2f), allRed ? red : Color.FromHsv(_drops[i].Seed, 0.85f, 0.95f));
	}

	private void Paint(Vector2 at, float size, float angle, float stretch, float strength, float seed, bool wet = true)
	{
		at = SnapToFloor(at);
		Texture2D texture = size < 16f ? Dot : Mask;
		Sprite2D stamp;
		if (_usedStamps < _stamps.Count)
		{
			stamp = _stamps[_usedStamps];
			stamp.Visible = true;
		}
		else
		{
			stamp = new Sprite2D { Material = _stampMat };
			_canvas.AddChild(stamp);
			_stamps.Add(stamp);
		}
		_usedStamps++;
		stamp.Texture = texture;
		stamp.Position = at;
		stamp.Rotation = angle;
		stamp.Scale = new Vector2(size * stretch, size) / texture.GetWidth();
		stamp.Modulate = new Color(1f, seed, Mathf.PosMod(seed * 7.31f + 0.37f, 1f), strength);
		_canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		if (wet)
			MarkWet(at, size * 0.35f, strength);
	}

	private Vector2 SnapToFloor(Vector2 at)
	{
		if (CellAt(at) is not Vector2I c || !_wall[c.X, c.Y])
			return at;
		foreach (Vector2I d in Dirs)
			if (!IsWall(c + d))
				return _area.Position + ((Vector2)(c + d) + new Vector2(0.5f, 0.5f) - (Vector2)d * 0.4f) * Cell;
		return at;
	}

	private static Texture2D MakeDot()
	{
		var dot = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
		for (int x = 0; x < 8; x++)
			for (int y = 0; y < 8; y++)
			{
				float edge = 1f - new Vector2(x - 3.5f, y - 3.5f).Length() / 4f;
				dot.SetPixel(x, y, new Color(0.5f + edge * 0.5f, 0f, 0f, Mathf.Clamp(edge * 3f, 0f, 1f)));
			}
		return ImageTexture.CreateFromImage(dot);
	}

	private void ForgetPainted()
	{
		for (int i = 0; i < _usedStamps; i++)
			_stamps[i].Visible = false;
		_usedStamps = 0;
	}

	private bool IsWall(Vector2I c) => c.X < 0 || c.Y < 0 || c.X >= _wall.GetLength(0) || c.Y >= _wall.GetLength(1) || _wall[c.X, c.Y];

	private Vector2I? CellAt(Vector2 world)
	{
		Vector2 local = (world - _area.Position) / Cell;
		var c = new Vector2I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y));
		return c.X >= 0 && c.Y >= 0 && c.X < _wall.GetLength(0) && c.Y < _wall.GetLength(1) ? c : null;
	}

	private void MarkWet(Vector2 at, float radius, float strength)
	{
		if (CellAt(at) is not Vector2I c)
			return;
		int r = Mathf.FloorToInt(radius / Cell);
		for (int x = c.X - r; x <= c.X + r; x++)
			for (int y = c.Y - r; y <= c.Y + r; y++)
				if (!IsWall(new Vector2I(x, y)) && new Vector2(x - c.X, y - c.Y).Length() <= r + 0.5f)
					_wet[x, y] = Mathf.Max(_wet[x, y], strength);
	}

	private void FindWalls()
	{
		int gw = Mathf.CeilToInt(_area.Size.X / Cell), gh = Mathf.CeilToInt(_area.Size.Y / Cell);
		_wall = new bool[gw, gh];
		_wet = new float[gw, gh];
		LevelGrid.ReadWalls(GetParent(), _area.Position, _wall);
		foreach (Node node in GetTree().GetNodesInGroup("glass"))
		{
			var pane = (Glass)node;
			Vector2 along = pane.GlobalTransform.X.Normalized() * pane.Length;
			for (float t = -0.5f; t <= 0.5f; t += 0.125f)
				if (CellAt(pane.GlobalPosition + along * t) is Vector2I c)
					_wall[c.X, c.Y] = true;
		}
		var mask = new byte[gw * gh];
		for (int y = 0; y < gh; y++)
			for (int x = 0; x < gw; x++)
				if (_wall[x, y])
					mask[y * gw + x] = 255;
		_stampMat.SetShaderParameter("walls", ImageTexture.CreateFromImage(Image.CreateFromData(gw, gh, false, Image.Format.L8, mask)));
		_stampMat.SetShaderParameter("area_pos", _area.Position);
		_stampMat.SetShaderParameter("area_size", new Vector2(gw * Cell, gh * Cell));
	}
}
