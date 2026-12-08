using System.Collections.Generic;
using Godot;

namespace RentDay;

// Enemy navigation map: 8 px grid built in pure C# on frame 0, cached across restarts,
// with integer-DDA line-of-sight string-pulling over AStarGrid2D.
public static class LevelGrid
{
	private const int Cell = 8;
	private const float Room = 10f;
	private const float SafeRoom = 12.8f; // clearance for cell-centre DDA so straight lines never clip corners
	private const float Body = 7.5f;

	private static Node2D _level;
	private static Vector2I _origin, _size;
	private static AStarGrid2D _grid;
	private static bool[,] _open, _safe;
	private static string _gridFor;
	private static readonly PhysicsShapeQueryParameters2D _bodyQuery = new() { Shape = new CircleShape2D { Radius = Body } };
	private static readonly PhysicsRayQueryParameters2D _rayQuery = new();

	public static void Build(Node2D level, Rect2 floorArea)
	{
		_level = level;
		if (_grid != null && level.SceneFilePath != "" && level.SceneFilePath == _gridFor)
			return;

		_origin = new Vector2I(Mathf.FloorToInt(floorArea.Position.X / Cell), Mathf.FloorToInt(floorArea.Position.Y / Cell));
		_size = new Vector2I(Mathf.CeilToInt(floorArea.Size.X / Cell), Mathf.CeilToInt(floorArea.Size.Y / Cell));
		int w = _size.X, h = _size.Y;
		_open = new bool[w, h];
		_safe = new bool[w, h];
		var minDistSq = new float[w, h];

		_grid = new AStarGrid2D
		{
			Region = new Rect2I(_origin, _size),
			DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles,
		};
		_grid.Update();

		float left = floorArea.Position.X, top = floorArea.Position.Y, right = floorArea.End.X, bottom = floorArea.End.Y;
		for (int ix = 0; ix < w; ix++)
		{
			float mx = (_origin.X + ix) * Cell + Cell * 0.5f;
			float dxEdge = Mathf.Min(mx - left, right - mx);
			for (int iy = 0; iy < h; iy++)
			{
				float my = (_origin.Y + iy) * Cell + Cell * 0.5f;
				float edge = Mathf.Min(dxEdge, Mathf.Min(my - top, bottom - my));
				minDistSq[ix, iy] = edge <= 0f ? 0f : edge * edge;
			}
		}

		var wall = new bool[w, h];
		ReadWalls(level, new Vector2(_origin.X * Cell, _origin.Y * Cell), wall);
		for (int ix = 0; ix < w; ix++)
			for (int iy = 0; iy < h; iy++)
				if (wall[ix, iy])
					AddAabb(minDistSq, (_origin.X + ix) * Cell + Cell * 0.5f, (_origin.Y + iy) * Cell + Cell * 0.5f, Cell * 0.5f, Cell * 0.5f);
		ScanBodies(level, minDistSq);

		const float roomSq = Room * Room, safeSq = SafeRoom * SafeRoom;
		for (int ix = 0; ix < w; ix++)
			for (int iy = 0; iy < h; iy++)
			{
				float d2 = minDistSq[ix, iy];
				if (d2 >= roomSq)
				{
					_open[ix, iy] = true;
					_safe[ix, iy] = d2 >= safeSq;
				}
				else
					_grid.SetPointSolid(_origin + new Vector2I(ix, iy));
			}

		_gridFor = level.SceneFilePath;
	}

	// Marks every 8 px cell in `wall` occupied by a solid TileMapLayer cell (shared with GooCanvas).
	public static void ReadWalls(Node parent, Vector2 origin, bool[,] wall)
	{
		int gw = wall.GetLength(0), gh = wall.GetLength(1);
		var solid = new Dictionary<(int, Vector2I), bool>();
		foreach (Node child in parent.GetChildren())
		{
			if (child is not TileMapLayer layer || layer.TileSet == null || layer.TileSet.GetPhysicsLayersCount() == 0)
				continue;
			if ((layer.TileSet.GetPhysicsLayerCollisionLayer(0) & (Layers.World | Layers.Furniture)) == 0)
				continue;
			solid.Clear();
			Vector2I ts = layer.TileSet.TileSize;
			Vector2 half = (Vector2)ts * 0.5f, offset = layer.GlobalPosition - origin;
			foreach (Vector2I tile in layer.GetUsedCells())
			{
				var key = (layer.GetCellSourceId(tile), layer.GetCellAtlasCoords(tile));
				if (!solid.TryGetValue(key, out bool hit))
					solid[key] = hit = layer.GetCellTileData(tile)?.GetCollisionPolygonsCount(0) > 0;
				if (!hit)
					continue;
				Vector2 c = offset + new Vector2(tile.X * ts.X + half.X, tile.Y * ts.Y + half.Y);
				for (float x = c.X - half.X + Cell * 0.5f; x < c.X + half.X; x += Cell)
					for (float y = c.Y - half.Y + Cell * 0.5f; y < c.Y + half.Y; y += Cell)
					{
						int ix = Mathf.FloorToInt(x / Cell), iy = Mathf.FloorToInt(y / Cell);
						if ((uint)ix < (uint)gw && (uint)iy < (uint)gh)
							wall[ix, iy] = true;
					}
			}
		}
	}

	private static void ScanBodies(Node parent, float[,] minDistSq)
	{
		foreach (Node node in parent.GetChildren())
		{
			if (node is CollisionObject2D body && body.Name != "MapEdge" && (body.CollisionLayer & (Layers.World | Layers.Furniture)) != 0)
			{
				foreach (Node sub in body.GetChildren())
				{
					if (sub is not CollisionShape2D { Disabled: false, Shape: { } shape } cs)
						continue;
					Transform2D xf = cs.GlobalTransform;
					if (shape is RectangleShape2D rect)
					{
						Vector2 h = rect.Size * 0.5f;
						if (Mathf.Abs(xf.X.Y) < 0.001f && Mathf.Abs(xf.Y.X) < 0.001f)
							AddAabb(minDistSq, xf.Origin.X, xf.Origin.Y, h.X * Mathf.Abs(xf.X.X), h.Y * Mathf.Abs(xf.Y.Y));
						else
							AddObb(minDistSq, xf, h);
					}
					else if (shape is CircleShape2D circle)
						AddCircle(minDistSq, xf.Origin, circle.Radius * Mathf.Abs(xf.Scale.X));
				}
			}
			else if (node.GetChildCount() > 0 && node is not Character)
				ScanBodies(node, minDistSq);
		}
	}

	private static void AddAabb(float[,] minDistSq, float cx, float cy, float hx, float hy)
	{
		int x0 = Mathf.Clamp(Mathf.FloorToInt((cx - hx - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int x1 = Mathf.Clamp(Mathf.FloorToInt((cx + hx + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int y0 = Mathf.Clamp(Mathf.FloorToInt((cy - hy - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int y1 = Mathf.Clamp(Mathf.FloorToInt((cy + hy + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = x0; ix <= x1; ix++)
		{
			float dx = Mathf.Max(Mathf.Abs((_origin.X + ix) * Cell + Cell * 0.5f - cx) - hx, 0f);
			float dx2 = dx * dx;
			for (int iy = y0; iy <= y1; iy++)
			{
				float dy = Mathf.Max(Mathf.Abs((_origin.Y + iy) * Cell + Cell * 0.5f - cy) - hy, 0f);
				float d2 = dx2 + dy * dy;
				if (d2 < minDistSq[ix, iy])
					minDistSq[ix, iy] = d2;
			}
		}
	}

	private static void AddObb(float[,] minDistSq, Transform2D xf, Vector2 h)
	{
		Vector2 ex = new(Mathf.Abs(xf.X.X) * h.X + Mathf.Abs(xf.Y.X) * h.Y, Mathf.Abs(xf.X.Y) * h.X + Mathf.Abs(xf.Y.Y) * h.Y);
		Transform2D inv = xf.AffineInverse();
		int x0 = Mathf.Clamp(Mathf.FloorToInt((xf.Origin.X - ex.X - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int x1 = Mathf.Clamp(Mathf.FloorToInt((xf.Origin.X + ex.X + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int y0 = Mathf.Clamp(Mathf.FloorToInt((xf.Origin.Y - ex.Y - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int y1 = Mathf.Clamp(Mathf.FloorToInt((xf.Origin.Y + ex.Y + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = x0; ix <= x1; ix++)
			for (int iy = y0; iy <= y1; iy++)
			{
				Vector2 local = inv * new Vector2((_origin.X + ix) * Cell + Cell * 0.5f, (_origin.Y + iy) * Cell + Cell * 0.5f);
				float dx = Mathf.Max(Mathf.Abs(local.X) - h.X, 0f), dy = Mathf.Max(Mathf.Abs(local.Y) - h.Y, 0f);
				float d2 = dx * dx + dy * dy;
				if (d2 < minDistSq[ix, iy])
					minDistSq[ix, iy] = d2;
			}
	}

	private static void AddCircle(float[,] minDistSq, Vector2 c, float r)
	{
		int x0 = Mathf.Clamp(Mathf.FloorToInt((c.X - r - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int x1 = Mathf.Clamp(Mathf.FloorToInt((c.X + r + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int y0 = Mathf.Clamp(Mathf.FloorToInt((c.Y - r - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int y1 = Mathf.Clamp(Mathf.FloorToInt((c.Y + r + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = x0; ix <= x1; ix++)
			for (int iy = y0; iy <= y1; iy++)
			{
				float d = Mathf.Max(new Vector2((_origin.X + ix) * Cell + Cell * 0.5f - c.X, (_origin.Y + iy) * Cell + Cell * 0.5f - c.Y).Length() - r, 0f);
				float d2 = d * d;
				if (d2 < minDistSq[ix, iy])
					minDistSq[ix, iy] = d2;
			}
	}

	public static bool IsOpen(Vector2 at) => _grid == null || IsOpen(CellAt(at));

	public static List<Vector2> Path(Vector2 from, Vector2 to)
	{
		var route = new List<Vector2>();
		if (_grid == null)
			return route;
		if (NearestReachable(from, Layers.World | Layers.Furniture) is not Vector2 first
			|| NearestOpen(CellAt(to)) is not Vector2I end)
			return route;
		Vector2[] points = _grid.GetPointPath(CellAt(first), end);
		if (points.Length == 0)
			return route;

		for (int i = 0; i < points.Length; i++)
			points[i] = points[i] * Cell + new Vector2(Cell * 0.5f, Cell * 0.5f);
		if (IsOpen(CellAt(to)))
			points[^1] = to;

		Vector2 corner = first;
		int cur = 0;
		while (cur < points.Length - 1)
		{
			// Binary-search / jump forward along the A* path instead of testing every intermediate cell sequentially.
			int lo = cur + 1, hi = points.Length - 1, best = lo;
			if (ClearGridLine(corner, points[hi]))
				best = hi;
			else
			{
				while (lo <= hi)
				{
					int mid = (lo + hi) >> 1;
					if (ClearGridLine(corner, points[mid])) { best = mid; lo = mid + 1; }
					else hi = mid - 1;
				}
			}
			corner = points[best];
			route.Add(corner);
			cur = best;
		}
		return route;
	}

	// Supercover integer DDA on _safe (with endpoints permitted in _open). Zero float divisions per step.
	private static bool ClearGridLine(Vector2 a, Vector2 b)
	{
		int x0 = Mathf.FloorToInt(a.X / Cell) - _origin.X, y0 = Mathf.FloorToInt(a.Y / Cell) - _origin.Y;
		int x1 = Mathf.FloorToInt(b.X / Cell) - _origin.X, y1 = Mathf.FloorToInt(b.Y / Cell) - _origin.Y;
		int w = _size.X, h = _size.Y;
		if ((uint)x0 >= (uint)w || (uint)y0 >= (uint)h || (uint)x1 >= (uint)w || (uint)y1 >= (uint)h)
			return false;
		if (!_open[x0, y0] || !_open[x1, y1])
			return false;
		int dx = Mathf.Abs(x1 - x0), dy = Mathf.Abs(y1 - y0);
		int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
		int err = dx - dy, x = x0, y = y0;
		while (x != x1 || y != y1)
		{
			if ((x != x0 || y != y0) && !_safe[x, y])
				return false;
			int e2 = err << 1;
			if (e2 > -dy && e2 < dx) // diagonal step: check both adjacent orthogonal cells (supercover)
			{
				if (!_open[x + sx, y] || !_open[x, y + sy])
					return false;
			}
			if (e2 > -dy) { err -= dy; x += sx; }
			if (e2 < dx) { err += dx; y += sy; }
		}
		return true;
	}

	public static bool Wedged(Vector2 at, uint mask)
	{
		if (_grid == null || !GodotObject.IsInstanceValid(_level))
			return false;
		_bodyQuery.Transform = new Transform2D(0f, at);
		_bodyQuery.CollisionMask = mask;
		return _level.GetWorld2D().DirectSpaceState.IntersectShape(_bodyQuery, 1).Count > 0;
	}

	public static Vector2? StepOut(Vector2 from) => NearestReachable(from, Layers.World);

	private static Vector2? NearestReachable(Vector2 from, uint blockers)
	{
		if (_grid == null)
			return null;
		Vector2I cell = CellAt(from);
		if (IsOpen(cell))
			return from;
		for (int ring = 1; ring <= 8; ring++)
		{
			Vector2? best = null;
			for (int x = -ring; x <= ring; x++)
				for (int y = -ring; y <= ring; y++)
				{
					Vector2I near = cell + new Vector2I(x, y);
					if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring || !IsOpen(near))
						continue;
					Vector2 middle = Middle(near);
					if ((best == null || from.DistanceSquaredTo(middle) < from.DistanceSquaredTo(best.Value)) && !Between(from, middle, blockers))
						best = middle;
				}
			if (best != null)
				return best;
		}
		return null;
	}

	public static float WalkLength(Vector2 from, Vector2 to)
	{
		if (_grid == null)
			return from.DistanceTo(to);
		if (NearestOpen(CellAt(from)) is not Vector2I start || NearestOpen(CellAt(to)) is not Vector2I end)
			return float.PositiveInfinity;
		Vector2[] cells = _grid.GetPointPath(start, end);
		if (cells.Length == 0)
			return float.PositiveInfinity;
		float length = 0f;
		for (int i = 1; i < cells.Length; i++)
			length += (cells[i] - cells[i - 1]).Length() * Cell;
		return length;
	}

	public static bool WallBetween(Vector2 a, Vector2 b) => Between(a, b, Layers.World);

	private static bool Between(Vector2 a, Vector2 b, uint mask)
	{
		if (!GodotObject.IsInstanceValid(_level))
			return false;
		_rayQuery.From = a;
		_rayQuery.To = b;
		_rayQuery.CollisionMask = mask;
		return _level.GetWorld2D().DirectSpaceState.IntersectRay(_rayQuery).Count > 0;
	}

	private static bool IsOpen(Vector2I cell)
	{
		int ix = cell.X - _origin.X, iy = cell.Y - _origin.Y;
		return (uint)ix < (uint)_size.X && (uint)iy < (uint)_size.Y && _open[ix, iy];
	}

	private static Vector2I? NearestOpen(Vector2I cell)
	{
		if (IsOpen(cell))
			return cell;
		for (int ring = 1; ring <= 4; ring++)
			for (int x = -ring; x <= ring; x++)
				for (int y = -ring; y <= ring; y++)
				{
					Vector2I near = cell + new Vector2I(x, y);
					if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == ring && IsOpen(near))
						return near;
				}
		return null;
	}

	private static Vector2I CellAt(Vector2 at) => new(Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Y / Cell));
	private static Vector2 Middle(Vector2I cell) => new(cell.X * Cell + Cell * 0.5f, cell.Y * Cell + Cell * 0.5f);
}
