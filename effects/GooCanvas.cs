using System.Collections.Generic;
using Godot;

namespace RentDay;

// All the goo on a level's floor, painted into one canvas that never clears: a splat is
// drawn into it once and forgotten, so a thousand splats cost the same as one. The canvas
// shows on the goo layer (under bodies, walls and furniture); every splat gets its own fixed colour mix.
//   - Splats are clipped in goo_stamp.gdshader against one level-wide 8 px wall and glass texture:
//     goo flows straight through open doorways, never through walls or under glass.
//   - Stamp sprites are pooled on the SubViewport and hidden after each frame instead of spawned and freed.
//   - Drops fly out of a hit, slow down, stop at walls and land as small splats.
//   - Pools spread under a body for a few seconds.
//   - Whoever walks through goo leaves footprints for a few steps.
// Main builds one per level; everything else uses the static calls, like ShakeCamera.Shake.
public partial class GooCanvas : Node2D
{
	private const int Cell = 8;               // wall grid cell: the size of a wall tile
	private const float DropDamping = 380f;   // how quickly a flying drop slows (pixels per second, per second)
	private const float PoolTime = 2.5f;      // seconds a pool keeps spreading
	private const uint WallStops = Layers.World | Layers.Doors | Layers.Glass; // what drops splash against

	private static readonly Texture2D Mask = GD.Load<Texture2D>("res://art/goo_mask.png");
	private static readonly Shader StampShader = GD.Load<Shader>("res://art/goo_stamp.gdshader");
	private static readonly Texture2D Dot = MakeDot(); // the splat texture shrunk this small breaks up, so drops and prints use a plain blob
	private static readonly Vector2I[] Neighbours = [Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down];
	private static GooCanvas _active;

	private struct Drop { public Vector2 Pos, Vel; public float Seed; }
	private struct Pool { public Vector2 At; public float Size, Angle, Seed, Age, NextStamp; }
	private record struct SplatOrder(Vector2 From, Vector2 Offset, float Size, float Angle, float Stretch, float Strength);

	private Rect2 _area;                       // the floor, in world pixels
	private SubViewport _canvas;
	private ShaderMaterial _stampMaterial;
	private bool[,] _wall;                     // which grid cells are wall or glass
	private float[,] _wet;                     // how much goo lies in each cell, for footprints
	private readonly PhysicsRayQueryParameters2D _ray = new();
	private readonly List<Sprite2D> _stamps = new(); // pooled stamp sprites reused across frames
	private int _usedStamps;
	private readonly List<Drop> _drops = new();
	private readonly List<Pool> _pools = new();
	private readonly List<SplatOrder> _orders = new(); // placed on the next physics tick, when wall checks are allowed
	private bool _drewDrops;                   // true if the last _Draw painted flying drops, so we redraw once when they finish landing

	// floorArea is in world pixels (the level's root sits at (0, 0)).
	public static void Build(Node2D level, Rect2 floorArea) =>
		level.AddChild(new GooCanvas { Name = "Goo", _area = floorArea, ZIndex = 6 }); // flying drops draw over walls and everyone (bullets and slow motion's look sit higher)

	// A splat `size` pixels across, `offset` away from `from` (where the goo comes from), but
	// never past a wall in between. stretch > 1 smears it along `angle`.
	public static void Splat(Vector2 from, Vector2 offset, float size, float angle, float stretch = 1f, float strength = 1f) =>
		_active?._orders.Add(new SplatOrder(from, offset, size, angle, stretch, strength));

	// `count` drops flying out along `direction`, fanning out by up to `spread` radians.
	public static void Spray(Vector2 at, Vector2 direction, int count, float spread = 0.6f, float speedMin = 70f, float speedMax = 350f)
	{
		for (int i = 0; i < count && _active != null; i++)
		{
			Vector2 dir = direction.Rotated((float)GD.RandRange(-spread, spread));
			_active._drops.Add(new Drop { Pos = at, Vel = dir * (float)GD.RandRange(speedMin, speedMax), Seed = GD.Randf() });
		}
	}

	// A pool that spreads under a body for a few seconds.
	public static void PoolUnder(Vector2 at, float size) =>
		_active?._pools.Add(new Pool { At = at, Size = size, Angle = GD.Randf() * Mathf.Tau, Seed = GD.Randf() });

	// Someone killed by a hit: drops burst out the way it went, a big splat, a smear where
	// the body slides, and a pool spreading under it (unless pool is false: the body still has somewhere to go).
	public static void Bleed(Vector2 at, Vector2 direction, bool pool = true)
	{
		Splat(at, direction * 12f, (float)GD.RandRange(70.0, 100.0), direction.Angle() + (float)GD.RandRange(-0.4, 0.4));
		Splat(at, direction * 14f, 30f, direction.Angle(), stretch: 2.5f, strength: 0.8f);
		Spray(at, direction, 16);
		if (pool)
			PoolUnder(at, 60f);
	}

	// Walking through goo leaves a few footprints, fading out (prints don't refill your feet).
	public static void Footprint(Vector2 at, float angle, float strength) =>
		_active?.Paint(at, 7f, angle, 1.4f, strength * 0.9f, GD.Randf(), wet: false);

	public static bool IsWet(Vector2 at) => _active is { } goo && goo.CellAt(at) is Vector2I cell && goo._wet[cell.X, cell.Y] > 0.3f;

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
			RenderTargetClearMode = SubViewport.ClearMode.Once, // clear when made, then never again
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once, // drawn again only when a splat lands (Paint)
		};
		AddChild(_canvas);
		_canvas.CanvasTransform = Transform2D.Identity.Translated(-_area.Position); // world pixels in, canvas pixels out (only once it's in the tree)
		var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/goo_canvas.gdshader") };
		look.SetShaderParameter("all_red", DevSettings.Current.RedGoo);
		AddChild(new Sprite2D
		{
			Texture = _canvas.GetTexture(),
			Centered = false,
			Position = _area.Position,
			TextureFilter = TextureFilterEnum.Nearest,
			ZAsRelative = false,
			ZIndex = 1, // the goo layer
			Material = look,
		});
		_stampMaterial = new ShaderMaterial { Shader = StampShader };
		FindWalls();
		RenderingServer.FramePostDraw += ForgetPainted;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		PhysicsDirectSpaceState2D space = null;

		foreach (SplatOrder order in _orders)
		{
			Vector2 to = order.From + order.Offset;
			Vector2 at = to;
			// Only raycast when the offset actually touches a wall or glass cell in our 8 px grid.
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
			// Skip physics raycasts while flying over open floor far from doors; only raycast on wall/door contact.
			if (GridBlocked(drop.Pos, next) || NearDoor(next))
			{
				var hit = Raycast(ref space, drop.Pos, next, WallStops);
				if (hit.Count > 0)
				{
					// Splashes against the wall, smeared along it.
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
			{
				_drops[i] = drop;
			}
		}

		for (int i = _pools.Count - 1; i >= 0; i--)
		{
			// A pool is painted over and over, a little bigger each time, so it creeps outward.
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

		// Redraw while drops are in flight, and once more when the last drop lands so no stale dots stay on screen.
		if (_drops.Count > 0 || _drewDrops)
			QueueRedraw();
	}

	private static void RemoveAtSwap<T>(List<T> list, int index)
	{
		list[index] = list[^1];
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

	// Quick grid check so flying drops skip physics raycasts over open floor.
	private bool GridBlocked(Vector2 from, Vector2 to)
	{
		int steps = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(to) / (Cell * 0.5f)));
		for (int step = 0; step <= steps; step++)
		{
			if (CellAt(from.Lerp(to, (float)step / steps)) is not Vector2I cell || _wall[cell.X, cell.Y])
				return true;
		}
		return false;
	}

	private static bool NearDoor(Vector2 at)
	{
		for (int i = 0; i < Door.All.Count; i++)
		{
			Door door = Door.All[i];
			float reach = door.Length + 6f;
			if (at.DistanceSquaredTo(door.GlobalPosition) <= reach * reach)
				return true;
		}
		return false;
	}

	// The drops still in the air.
	public override void _Draw()
	{
		_drewDrops = _drops.Count > 0;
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
			stamp = new Sprite2D { Material = _stampMaterial };
			_canvas.AddChild(stamp);
			_stamps.Add(stamp);
		}
		_usedStamps++;
		stamp.Texture = texture;
		stamp.Position = at;
		stamp.Rotation = angle;
		stamp.Scale = new Vector2(size * stretch, size) / texture.GetWidth();
		stamp.Modulate = new Color(1f, seed, Mathf.PosMod(seed * 7.31f + 0.37f, 1f), strength); // the splat's two colour seeds ride in green and blue
		_canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		if (wet)
			MarkWet(at, size * 0.35f, strength);
	}

	// If a splat landed right inside a wall cell's edge, nudge its centre onto the floor beside it so the shader ray starts on open floor.
	private Vector2 SnapToFloor(Vector2 at)
	{
		if (CellAt(at) is not Vector2I cell || !_wall[cell.X, cell.Y])
			return at;
		foreach (Vector2I offset in Neighbours)
		{
			if (!IsWall(cell + offset))
				return _area.Position + ((Vector2)(cell + offset) + new Vector2(0.5f, 0.5f) - (Vector2)offset * 0.4f) * Cell;
		}
		return at;
	}

	// A small soft round blob, bright in the middle.
	private static Texture2D MakeDot()
	{
		var dot = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
		for (int x = 0; x < 8; x++)
		{
			for (int y = 0; y < 8; y++)
			{
				float edge = 1f - new Vector2(x - 3.5f, y - 3.5f).Length() / 4f;
				dot.SetPixel(x, y, new Color(0.5f + edge * 0.5f, 0f, 0f, Mathf.Clamp(edge * 3f, 0f, 1f)));
			}
		}
		return ImageTexture.CreateFromImage(dot);
	}

	// Once a frame is drawn, its new splats are in the canvas for good: hide the pooled stamps until the next splat.
	private void ForgetPainted()
	{
		for (int i = 0; i < _usedStamps; i++)
			_stamps[i].Visible = false;
		_usedStamps = 0;
	}

	// Outside the floor counts as wall: goo never leaves the level.
	private bool IsWall(Vector2I cell) => cell.X < 0 || cell.Y < 0 || cell.X >= _wall.GetLength(0) || cell.Y >= _wall.GetLength(1) || _wall[cell.X, cell.Y];

	private Vector2I? CellAt(Vector2 world)
	{
		Vector2 local = (world - _area.Position) / Cell;
		var cell = new Vector2I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y));
		return cell.X >= 0 && cell.Y >= 0 && cell.X < _wall.GetLength(0) && cell.Y < _wall.GetLength(1) ? cell : null;
	}

	private void MarkWet(Vector2 at, float radius, float strength)
	{
		if (CellAt(at) is not Vector2I cell)
			return;
		int range = Mathf.FloorToInt(radius / Cell);
		for (int x = cell.X - range; x <= cell.X + range; x++)
		{
			for (int y = cell.Y - range; y <= cell.Y + range; y++)
			{
				if (!IsWall(new Vector2I(x, y)) && new Vector2(x - cell.X, y - cell.Y).Length() <= range + 0.5f)
					_wet[x, y] = Mathf.Max(_wet[x, y], strength);
			}
		}
	}

	// Every wall tile in the level marks its grid cells (via LevelGrid.ReadWalls), and so does every glass pane,
	// whole or broken: goo never flows under one. Uploaded once as an L8 texture for goo_stamp.gdshader.
	private void FindWalls()
	{
		int gridWidth = Mathf.CeilToInt(_area.Size.X / Cell);
		int gridHeight = Mathf.CeilToInt(_area.Size.Y / Cell);
		_wall = new bool[gridWidth, gridHeight];
		_wet = new float[gridWidth, gridHeight];
		LevelGrid.ReadWalls(GetParent(), _area.Position, _wall);
		foreach (Node node in GetTree().GetNodesInGroup("glass"))
		{
			var pane = (Glass)node;
			Vector2 along = pane.GlobalTransform.X.Normalized() * pane.Length;
			for (float t = -0.5f; t <= 0.5f; t += 0.125f) // every 4 px along it
			{
				if (CellAt(pane.GlobalPosition + along * t) is Vector2I cell)
					_wall[cell.X, cell.Y] = true;
			}
		}
		var mask = new byte[gridWidth * gridHeight];
		for (int y = 0; y < gridHeight; y++)
		{
			for (int x = 0; x < gridWidth; x++)
			{
				if (_wall[x, y])
					mask[y * gridWidth + x] = 255;
			}
		}
		_stampMaterial.SetShaderParameter("walls", ImageTexture.CreateFromImage(Image.CreateFromData(gridWidth, gridHeight, false, Image.Format.L8, mask)));
		_stampMaterial.SetShaderParameter("area_pos", _area.Position);
		_stampMaterial.SetShaderParameter("area_size", new Vector2(gridWidth * Cell, gridHeight * Cell));
	}
}
