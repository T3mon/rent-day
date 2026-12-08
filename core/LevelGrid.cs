using System.Collections.Generic;
using Godot;

namespace RentDay;

// The map enemies find their way around with: graph paper laid over the floor, 8 px squares,
// each open or closed. A square is closed if an enemy standing in its middle would touch or come
// closer than Room pixels to a wall, furniture or the edge of the floor. Doors don't count: enemies
// walk through them, pushing them open.
// Built directly on frame 0 from wall tiles (ReadWalls, shared with GooCanvas) and static furniture
// shapes (ScanBodies), and kept when the same floor restarts since walls and furniture never move.
// A route runs square to square (Godot's AStarGrid2D), then gets pulled straight along open squares
// (ClearGridLine), so an enemy cuts across a room instead of zig-zagging.
// Main builds it once per level; enemies use the static calls.
public static class LevelGrid
{
	private const int Cell = 8;
	private const float Room = 10f;     // an enemy's body (8 px) plus a little to spare, so he never scrapes a corner
	private const float SafeRoom = 12.8f; // extra clearance for grid-line straightening so straight paths never clip a corner
	private const float Body = 7.5f;    // an enemy's body, a hair under, so touching a wall isn't being in it

	private static Node2D _level;
	private static Vector2I _origin;
	private static Vector2I _size;
	private static AStarGrid2D _grid;
	private static bool[,] _open;
	private static bool[,] _safe;
	private static string _gridFor;     // the floor scene _grid was made for
	private static readonly PhysicsShapeQueryParameters2D _bodyQuery = new() { Shape = new CircleShape2D { Radius = Body } };
	private static readonly PhysicsRayQueryParameters2D _rayQuery = new();

	// floorArea is in world pixels (the level's root sits at (0, 0)).
	public static void Build(Node2D level, Rect2 floorArea)
	{
		_level = level;
		if (_grid != null && level.SceneFilePath != "" && level.SceneFilePath == _gridFor)
			return; // the same floor again (a restart): walls and furniture haven't moved, so the squares still hold

		_origin = new Vector2I(Mathf.FloorToInt(floorArea.Position.X / Cell), Mathf.FloorToInt(floorArea.Position.Y / Cell));
		_size = new Vector2I(Mathf.CeilToInt(floorArea.Size.X / Cell), Mathf.CeilToInt(floorArea.Size.Y / Cell));
		int width = _size.X;
		int height = _size.Y;
		_open = new bool[width, height];
		_safe = new bool[width, height];
		var minDistSq = new float[width, height];

		_grid = new AStarGrid2D
		{
			Region = new Rect2I(_origin, _size),
			DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles, // never diagonally past a corner
		};
		_grid.Update();

		// Start each cell with its squared distance to the nearest edge of the floor.
		float left = floorArea.Position.X;
		float top = floorArea.Position.Y;
		float right = floorArea.End.X;
		float bottom = floorArea.End.Y;
		for (int ix = 0; ix < width; ix++)
		{
			float middleX = (_origin.X + ix) * Cell + Cell * 0.5f;
			float edgeX = Mathf.Min(middleX - left, right - middleX);
			for (int iy = 0; iy < height; iy++)
			{
				float middleY = (_origin.Y + iy) * Cell + Cell * 0.5f;
				float edge = Mathf.Min(edgeX, Mathf.Min(middleY - top, bottom - middleY));
				minDistSq[ix, iy] = edge <= 0f ? 0f : edge * edge;
			}
		}

		// Pull distance down around every solid wall tile and every piece of static furniture.
		var wall = new bool[width, height];
		ReadWalls(level, new Vector2(_origin.X * Cell, _origin.Y * Cell), wall);
		for (int ix = 0; ix < width; ix++)
		{
			for (int iy = 0; iy < height; iy++)
			{
				if (wall[ix, iy])
					AddBox(minDistSq, (_origin.X + ix) * Cell + Cell * 0.5f, (_origin.Y + iy) * Cell + Cell * 0.5f, Cell * 0.5f, Cell * 0.5f);
			}
		}
		ScanBodies(level, minDistSq);

		// Match the physics circle check: touching at exactly Room counts as blocked, with a 0.01 px margin for rotated-box float rounding.
		const float roomSq = (Room + 0.01f) * (Room + 0.01f);
		const float safeSq = (SafeRoom + 0.01f) * (SafeRoom + 0.01f);
		for (int ix = 0; ix < width; ix++)
		{
			for (int iy = 0; iy < height; iy++)
			{
				float distSq = minDistSq[ix, iy];
				if (distSq > roomSq)
				{
					_open[ix, iy] = true;
					_safe[ix, iy] = distSq > safeSq;
				}
				else
				{
					_grid.SetPointSolid(_origin + new Vector2I(ix, iy));
				}
			}
		}

		_gridFor = level.SceneFilePath;
	}

	// Marks every 8 px cell in `wall` occupied by a solid wall tile; shared with GooCanvas so tiles are scanned once per tileset key.
	public static void ReadWalls(Node parent, Vector2 origin, bool[,] wall)
	{
		int gridWidth = wall.GetLength(0);
		int gridHeight = wall.GetLength(1);
		var solidCache = new Dictionary<(int Source, Vector2I Atlas), bool>();
		foreach (Node child in parent.GetChildren())
		{
			if (child is not TileMapLayer layer || layer.TileSet == null || layer.TileSet.GetPhysicsLayersCount() == 0)
				continue;
			if ((layer.TileSet.GetPhysicsLayerCollisionLayer(0) & (Layers.World | Layers.Furniture)) == 0)
				continue;
			solidCache.Clear();
			Vector2I tileSize = layer.TileSet.TileSize;
			Vector2 half = (Vector2)tileSize * 0.5f;
			Vector2 offset = layer.GlobalPosition - origin;
			foreach (Vector2I tile in layer.GetUsedCells())
			{
				var key = (layer.GetCellSourceId(tile), layer.GetCellAtlasCoords(tile));
				if (!solidCache.TryGetValue(key, out bool hasCollision))
					solidCache[key] = hasCollision = layer.GetCellTileData(tile)?.GetCollisionPolygonsCount(0) > 0;
				if (!hasCollision)
					continue;
				Vector2 center = offset + new Vector2(tile.X * tileSize.X + half.X, tile.Y * tileSize.Y + half.Y);
				for (float x = center.X - half.X + Cell * 0.5f; x < center.X + half.X; x += Cell)
				{
					for (float y = center.Y - half.Y + Cell * 0.5f; y < center.Y + half.Y; y += Cell)
					{
						int ix = Mathf.FloorToInt(x / Cell);
						int iy = Mathf.FloorToInt(y / Cell);
						if ((uint)ix < (uint)gridWidth && (uint)iy < (uint)gridHeight)
							wall[ix, iy] = true;
					}
				}
			}
		}
	}

	// Walks static furniture and world collision shapes (skipping characters and the outer MapEdge fence) to close nearby cells.
	private static void ScanBodies(Node parent, float[,] minDistSq)
	{
		foreach (Node node in parent.GetChildren())
		{
			if (node is CollisionObject2D body && body.Name != "MapEdge" && (body.CollisionLayer & (Layers.World | Layers.Furniture)) != 0)
			{
				foreach (Node child in body.GetChildren())
				{
					if (child is not CollisionShape2D { Disabled: false, Shape: { } shape } collision)
						continue;
					Transform2D transform = collision.GlobalTransform;
					if (shape is RectangleShape2D rect)
					{
						Vector2 half = rect.Size * 0.5f;
						if (Mathf.Abs(transform.X.Y) < 0.001f && Mathf.Abs(transform.Y.X) < 0.001f)
							AddBox(minDistSq, transform.Origin.X, transform.Origin.Y, half.X * Mathf.Abs(transform.X.X), half.Y * Mathf.Abs(transform.Y.Y));
						else
							AddRotatedBox(minDistSq, transform, half);
					}
					else if (shape is CircleShape2D circle)
					{
						AddCircle(minDistSq, transform.Origin, circle.Radius * Mathf.Abs(transform.Scale.X));
					}
				}
			}
			else if (node.GetChildCount() > 0 && node is not Character)
			{
				ScanBodies(node, minDistSq);
			}
		}
	}

	private static void AddBox(float[,] minDistSq, float centerX, float centerY, float halfX, float halfY)
	{
		int minX = Mathf.Clamp(Mathf.FloorToInt((centerX - halfX - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int maxX = Mathf.Clamp(Mathf.FloorToInt((centerX + halfX + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int minY = Mathf.Clamp(Mathf.FloorToInt((centerY - halfY - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int maxY = Mathf.Clamp(Mathf.FloorToInt((centerY + halfY + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = minX; ix <= maxX; ix++)
		{
			float dx = Mathf.Max(Mathf.Abs((_origin.X + ix) * Cell + Cell * 0.5f - centerX) - halfX, 0f);
			float dxSq = dx * dx;
			for (int iy = minY; iy <= maxY; iy++)
			{
				float dy = Mathf.Max(Mathf.Abs((_origin.Y + iy) * Cell + Cell * 0.5f - centerY) - halfY, 0f);
				float distSq = dxSq + dy * dy;
				if (distSq < minDistSq[ix, iy])
					minDistSq[ix, iy] = distSq;
			}
		}
	}

	private static void AddRotatedBox(float[,] minDistSq, Transform2D transform, Vector2 half)
	{
		Vector2 extent = new(
			Mathf.Abs(transform.X.X) * half.X + Mathf.Abs(transform.Y.X) * half.Y,
			Mathf.Abs(transform.X.Y) * half.X + Mathf.Abs(transform.Y.Y) * half.Y);
		Transform2D inverse = transform.AffineInverse();
		int minX = Mathf.Clamp(Mathf.FloorToInt((transform.Origin.X - extent.X - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int maxX = Mathf.Clamp(Mathf.FloorToInt((transform.Origin.X + extent.X + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int minY = Mathf.Clamp(Mathf.FloorToInt((transform.Origin.Y - extent.Y - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int maxY = Mathf.Clamp(Mathf.FloorToInt((transform.Origin.Y + extent.Y + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = minX; ix <= maxX; ix++)
		{
			for (int iy = minY; iy <= maxY; iy++)
			{
				Vector2 local = inverse * new Vector2((_origin.X + ix) * Cell + Cell * 0.5f, (_origin.Y + iy) * Cell + Cell * 0.5f);
				float dx = Mathf.Max(Mathf.Abs(local.X) - half.X, 0f);
				float dy = Mathf.Max(Mathf.Abs(local.Y) - half.Y, 0f);
				float distSq = dx * dx + dy * dy;
				if (distSq < minDistSq[ix, iy])
					minDistSq[ix, iy] = distSq;
			}
		}
	}

	private static void AddCircle(float[,] minDistSq, Vector2 center, float radius)
	{
		int minX = Mathf.Clamp(Mathf.FloorToInt((center.X - radius - SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int maxX = Mathf.Clamp(Mathf.FloorToInt((center.X + radius + SafeRoom) / Cell) - _origin.X, 0, _size.X - 1);
		int minY = Mathf.Clamp(Mathf.FloorToInt((center.Y - radius - SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		int maxY = Mathf.Clamp(Mathf.FloorToInt((center.Y + radius + SafeRoom) / Cell) - _origin.Y, 0, _size.Y - 1);
		for (int ix = minX; ix <= maxX; ix++)
		{
			for (int iy = minY; iy <= maxY; iy++)
			{
				float dist = Mathf.Max(new Vector2((_origin.X + ix) * Cell + Cell * 0.5f - center.X, (_origin.Y + iy) * Cell + Cell * 0.5f - center.Y).Length() - radius, 0f);
				float distSq = dist * dist;
				if (distSq < minDistSq[ix, iy])
					minDistSq[ix, iy] = distSq;
			}
		}
	}

	// Is there room for an enemy here? Before the map is built, everywhere is open.
	public static bool IsOpen(Vector2 at) => _grid == null || IsOpen(CellAt(at));

	// True if `to` is connected on foot to `from` through the building's rooms (doors stay open on the grid,
	// while exterior walls seal off the outside, so Blink can phase through interior walls but never leave the building).
	public static bool Reachable(Vector2 from, Vector2 to)
	{
		if (_grid == null)
			return true;
		if (NearestReachable(from, Layers.World | Layers.Furniture) is not Vector2 start
			|| NearestReachable(to, Layers.World | Layers.Furniture) is not Vector2 end)
			return false;
		return _grid.GetPointPath(CellAt(start), CellAt(end)).Length > 0;
	}

	// The corners to walk through from `from` to `to`, ending at `to` (or as near as an enemy fits).
	// Empty if there's no way there.
	public static List<Vector2> Path(Vector2 from, Vector2 to)
	{
		var route = new List<Vector2>();
		if (_grid == null)
			return route;
		// Too close to a wall to stand on the map: start from an open square he can walk straight onto.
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

		// Pull the route straight: jump as far ahead along the A* squares as a clear grid line reaches.
		Vector2 corner = first;
		int current = 0;
		while (current < points.Length - 1)
		{
			int low = current + 1;
			int high = points.Length - 1;
			int best = low;
			if (ClearGridLine(corner, points[high]))
			{
				best = high;
			}
			else
			{
				while (low <= high)
				{
					int mid = (low + high) >> 1;
					if (ClearGridLine(corner, points[mid]))
					{
						best = mid;
						low = mid + 1;
					}
					else
					{
						high = mid - 1;
					}
				}
			}
			corner = points[best];
			route.Add(corner);
			current = best;
		}
		return route;
	}

	// Walks every grid square the straight line from a to b touches (integer DDA) without physics casts;
	// intermediate squares must be in _safe so an enemy's body never clips a corner on the way through.
	private static bool ClearGridLine(Vector2 a, Vector2 b)
	{
		int x0 = Mathf.FloorToInt(a.X / Cell) - _origin.X;
		int y0 = Mathf.FloorToInt(a.Y / Cell) - _origin.Y;
		int x1 = Mathf.FloorToInt(b.X / Cell) - _origin.X;
		int y1 = Mathf.FloorToInt(b.Y / Cell) - _origin.Y;
		int width = _size.X;
		int height = _size.Y;
		if ((uint)x0 >= (uint)width || (uint)y0 >= (uint)height || (uint)x1 >= (uint)width || (uint)y1 >= (uint)height)
			return false;
		if (!_open[x0, y0] || !_open[x1, y1])
			return false;

		int dx = Mathf.Abs(x1 - x0);
		int dy = Mathf.Abs(y1 - y0);
		int stepX = x0 < x1 ? 1 : -1;
		int stepY = y0 < y1 ? 1 : -1;
		int error = dx - dy;
		int x = x0;
		int y = y0;
		while (x != x1 || y != y1)
		{
			if ((x != x0 || y != y0) && !_safe[x, y])
				return false;
			int doubleError = error << 1;
			if (doubleError > -dy && doubleError < dx) // diagonal step: check both side squares so we don't squeeze past a corner
			{
				if (!_open[x + stepX, y] || !_open[x, y + stepY])
					return false;
			}
			if (doubleError > -dy)
			{
				error -= dy;
				x += stepX;
			}
			if (doubleError < dx)
			{
				error += dx;
				y += stepY;
			}
		}
		return true;
	}

	// Is an enemy's body here pressed into a wall or furniture (`mask`), rather than just close to one?
	public static bool Wedged(Vector2 at, uint mask)
	{
		if (_grid == null || !GodotObject.IsInstanceValid(_level))
			return false;
		_bodyQuery.Transform = new Transform2D(0f, at);
		_bodyQuery.CollisionMask = mask;
		return _level.GetWorld2D().DirectSpaceState.IntersectShape(_bodyQuery, 1).Count > 0;
	}

	// Where an enemy wedged in something steps out to: the middle of the nearest open square he can walk
	// straight onto without going through a wall (furniture doesn't count: he may be sitting in it).
	public static Vector2? StepOut(Vector2 from) => NearestReachable(from, Layers.World);

	// The nearest open square, up to 8 squares away, whose middle a straight line from `from` reaches
	// without crossing `blockers`; null if none.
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
			{
				for (int y = -ring; y <= ring; y++)
				{
					Vector2I near = cell + new Vector2I(x, y);
					if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring || !IsOpen(near))
						continue;
					Vector2 middle = Middle(near);
					if ((best == null || from.DistanceSquaredTo(middle) < from.DistanceSquaredTo(best.Value)) && !Between(from, middle, blockers))
						best = middle;
				}
			}
			if (best != null)
				return best;
		}
		return null;
	}

	// How far an enemy walks from `from` to `to`, square by square: straight-line distance before the
	// map is built, infinity if there's no way.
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

	// Is there a wall (not furniture, not a door) on the straight line from a to b?
	public static bool WallBetween(Vector2 a, Vector2 b) => Between(a, b, Layers.World);

	// _level is static, so the floor it was built for may be gone (tests in an empty world).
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
		int ix = cell.X - _origin.X;
		int iy = cell.Y - _origin.Y;
		return (uint)ix < (uint)_size.X && (uint)iy < (uint)_size.Y && _open[ix, iy];
	}

	// The open square nearest to `cell` (itself, if it's open), up to 4 squares away.
	private static Vector2I? NearestOpen(Vector2I cell)
	{
		if (IsOpen(cell))
			return cell;
		for (int ring = 1; ring <= 4; ring++)
		{
			for (int x = -ring; x <= ring; x++)
			{
				for (int y = -ring; y <= ring; y++)
				{
					Vector2I near = cell + new Vector2I(x, y);
					if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == ring && IsOpen(near))
						return near;
				}
			}
		}
		return null;
	}

	private static Vector2I CellAt(Vector2 at) => new(Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Y / Cell));
	private static Vector2 Middle(Vector2I cell) => new(cell.X * Cell + Cell * 0.5f, cell.Y * Cell + Cell * 0.5f);
}
