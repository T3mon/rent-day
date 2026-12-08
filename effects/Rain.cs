using System;
using System.Collections.Generic;
using Godot;

namespace RentDay;

// Native pixel-art rain for outdoor areas of a level (currently placed in level_1.tscn).
// Reads the level's Floor tilemap (atlas rows 0 and 1 = outdoor street and sidewalk) so rain,
// puddles, ripples, and splashes appear strictly outdoors and never inside the building.
// Draws across two z-ordered child layers:
//   RainGround (z 1): wet outdoor wash, reflective neon puddles, ground splashes, and puddle ripples.
//   RainAir    (z 6): far and near diagonal pixel-art raindrop streaks (below SlowMotion z 7 and HUD).
public partial class Rain : Node2D
{
	private const int FloorTileSize = 16;
	private const int WallTileSize = 8;
	private const int NearDropCount = 55;
	private const int FarDropCount = 75;
	private const float SplashDuration = 0.18f;
	private const float RippleDuration = 0.42f;
	private static readonly Vector2 FallDir = new Vector2(-1f, 3f).Normalized(); // crisp 1:3 pixel slope

	private struct RainDrop
	{
		public Vector2 Pos;
		public Vector2 Target;
		public float Speed;
		public bool Near;
		public bool Active;
	}

	private struct GroundEffect
	{
		public Vector2 Pos;
		public float Age;
		public float Duration;
		public bool IsRipple;
	}

	private readonly record struct Puddle(Vector2 Center, int Variant, float RadiusX, float RadiusY);

	private static readonly Texture2D StreakNear = GD.Load<Texture2D>("res://art/rain/streak_near.png");
	private static readonly Texture2D StreakFar = GD.Load<Texture2D>("res://art/rain/streak_far.png");
	private static readonly Texture2D[] Splashes =
	[
		GD.Load<Texture2D>("res://art/rain/splash_0.png"),
		GD.Load<Texture2D>("res://art/rain/splash_1.png"),
		GD.Load<Texture2D>("res://art/rain/splash_2.png"),
		GD.Load<Texture2D>("res://art/rain/splash_3.png"),
	];
	private static readonly Texture2D[] Ripples =
	[
		GD.Load<Texture2D>("res://art/rain/ripple_0.png"),
		GD.Load<Texture2D>("res://art/rain/ripple_1.png"),
		GD.Load<Texture2D>("res://art/rain/ripple_2.png"),
		GD.Load<Texture2D>("res://art/rain/ripple_3.png"),
		GD.Load<Texture2D>("res://art/rain/ripple_4.png"),
	];
	private static readonly Texture2D[] PuddleTextures =
	[
		GD.Load<Texture2D>("res://art/rain/puddle_0.png"),
		GD.Load<Texture2D>("res://art/rain/puddle_1.png"),
		GD.Load<Texture2D>("res://art/rain/puddle_2.png"),
	];

	private Rect2I _gridBounds;
	private bool[,] _outdoor;
	private readonly List<Vector2I> _outdoorCells = [];
	private readonly List<Vector2I> _roofDripCells = [];
	private readonly List<Puddle> _puddles = [];
	private ImageTexture _wetWashTexture;
	private Rect2 _wetWashRect;

	private RainDrop[] _drops;
	private readonly List<GroundEffect> _effects = new(96);
	private readonly Random _rng = new(4242);
	private float _dripWait;

	private RainLayer _groundLayer;
	private RainLayer _airLayer;

	public int OutdoorCellCount => _outdoorCells.Count;
	public int PuddleCount => _puddles.Count;

	public override void _Ready()
	{
		BuildOutdoorMask();
		if (_outdoorCells.Count == 0)
			return;

		PlacePuddles();

		_groundLayer = new RainLayer(DrawGround) { Name = "RainGround", ZIndex = 1, ZAsRelative = false };
		_airLayer = new RainLayer(DrawAir) { Name = "RainAir", ZIndex = 6, ZAsRelative = false };
		AddChild(_groundLayer);
		AddChild(_airLayer);

		_drops = new RainDrop[NearDropCount + FarDropCount];
		Rect2 view = VisibleWorldRect();
		for (int index = 0; index < _drops.Length; index++)
			SpawnDrop(ref _drops[index], near: index < NearDropCount, view, randomProgress: true);
	}

	public override void _Process(double delta)
	{
		if (_drops == null || _outdoorCells.Count == 0)
			return;

		float dt = (float)delta;
		Rect2 view = VisibleWorldRect();

		for (int index = 0; index < _drops.Length; index++)
		{
			ref RainDrop drop = ref _drops[index];
			if (!drop.Active)
			{
				SpawnDrop(ref drop, drop.Near, view, randomProgress: false);
				continue;
			}

			drop.Pos += FallDir * (drop.Speed * dt);
			if (drop.Pos.Y >= drop.Target.Y)
			{
				if (IsOutdoor(drop.Target) && view.HasPoint(drop.Target))
				{
					bool inPuddle = IsInsidePuddle(drop.Target);
					if (inPuddle || drop.Near || _rng.NextDouble() < 0.45)
					{
						_effects.Add(new GroundEffect
						{
							Pos = drop.Target.Round(),
							Age = 0f,
							Duration = inPuddle ? RippleDuration : SplashDuration,
							IsRipple = inPuddle,
						});
					}
				}
				SpawnDrop(ref drop, drop.Near, view, randomProgress: false);
			}
		}

		// Subtle extra splashes along the building's south roof/wall drip line.
		if (_roofDripCells.Count > 0)
		{
			_dripWait -= dt;
			if (_dripWait <= 0f)
			{
				_dripWait = 0.05f + (float)_rng.NextDouble() * 0.07f;
				Vector2I cell = _roofDripCells[_rng.Next(_roofDripCells.Count)];
				Vector2 at = new(
					cell.X * FloorTileSize + (float)_rng.NextDouble() * FloorTileSize,
					cell.Y * FloorTileSize + 1f + (float)_rng.NextDouble() * 4f);
				if (view.HasPoint(at))
				{
					_effects.Add(new GroundEffect
					{
						Pos = at.Round(),
						Age = 0f,
						Duration = SplashDuration,
						IsRipple = false,
					});
				}
			}
		}

		for (int index = _effects.Count - 1; index >= 0; index--)
		{
			GroundEffect effect = _effects[index];
			effect.Age += dt;
			if (effect.Age >= effect.Duration)
				_effects.RemoveAt(index);
			else
				_effects[index] = effect;
		}

		_groundLayer.QueueRedraw();
		_airLayer.QueueRedraw();
	}

	// Returns true when `worldPos` lies over an outdoor street or sidewalk floor tile (never inside rooms).
	public bool IsOutdoor(Vector2 worldPos)
	{
		if (_outdoor == null)
			return false;
		int gx = Mathf.FloorToInt(worldPos.X / FloorTileSize) - _gridBounds.Position.X;
		int gy = Mathf.FloorToInt(worldPos.Y / FloorTileSize) - _gridBounds.Position.Y;
		if (gx < 0 || gy < 0 || gx >= _gridBounds.Size.X || gy >= _gridBounds.Size.Y)
			return false;
		return _outdoor[gx, gy];
	}

	private void BuildOutdoorMask()
	{
		Node parent = GetParent();
		if (parent?.FindChild("Floor", true, false) is not TileMapLayer floor)
			return;
		TileMapLayer walls = parent.FindChild("Walls", true, false) as TileMapLayer;

		_gridBounds = floor.GetUsedRect();
		if (_gridBounds.Size.X <= 0 || _gridBounds.Size.Y <= 0)
			return;

		_outdoor = new bool[_gridBounds.Size.X, _gridBounds.Size.Y];
		Image wash = Image.CreateEmpty(_gridBounds.Size.X, _gridBounds.Size.Y, false, Image.Format.Rgba8);
		Color wetTint = new(0.05f, 0.11f, 0.22f, 0.16f);

		foreach (Vector2I cell in floor.GetUsedCells())
		{
			// In levels/floors4.tres, atlas rows 0 and 1 are street asphalt and concrete sidewalk.
			if (floor.GetCellAtlasCoords(cell).Y > 1)
				continue;
			if (walls != null && HasWallInFloorCell(walls, cell))
				continue;

			int gx = cell.X - _gridBounds.Position.X;
			int gy = cell.Y - _gridBounds.Position.Y;
			_outdoor[gx, gy] = true;
			_outdoorCells.Add(cell);
			wash.SetPixel(gx, gy, wetTint);
		}

		// Find outdoor cells directly south of a wall/building roof for subtle roofline drips.
		foreach (Vector2I cell in _outdoorCells)
		{
			int gx = cell.X - _gridBounds.Position.X;
			int gy = cell.Y - _gridBounds.Position.Y;
			if (gy > 0 && !_outdoor[gx, gy - 1])
				_roofDripCells.Add(cell);
		}

		_wetWashTexture = ImageTexture.CreateFromImage(wash);
		_wetWashRect = new Rect2(
			_gridBounds.Position.X * FloorTileSize,
			_gridBounds.Position.Y * FloorTileSize,
			_gridBounds.Size.X * FloorTileSize,
			_gridBounds.Size.Y * FloorTileSize);
	}

	private static bool HasWallInFloorCell(TileMapLayer walls, Vector2I floorCell)
	{
		int baseX = floorCell.X * (FloorTileSize / WallTileSize);
		int baseY = floorCell.Y * (FloorTileSize / WallTileSize);
		for (int oy = 0; oy < 2; oy++)
			for (int ox = 0; ox < 2; ox++)
				if (walls.GetCellSourceId(new Vector2I(baseX + ox, baseY + oy)) != -1)
					return true;
		return false;
	}

	private void PlacePuddles()
	{
		var puddleRng = new Random(1337);
		// Scatter puddles deterministically across open outdoor tiles, keeping clear of walls and each other.
		for (int attempt = 0; attempt < 160 && _puddles.Count < 18; attempt++)
		{
			Vector2I cell = _outdoorCells[puddleRng.Next(_outdoorCells.Count)];
			int variant = puddleRng.Next(PuddleTextures.Length);
			Vector2 texSize = PuddleTextures[variant].GetSize();
			Vector2 center = new(
				cell.X * FloorTileSize + FloorTileSize * 0.5f + puddleRng.Next(-4, 5),
				cell.Y * FloorTileSize + FloorTileSize * 0.5f + puddleRng.Next(-3, 4));
			float rx = texSize.X * 0.42f;
			float ry = texSize.Y * 0.40f;

			// Every corner of the puddle must stay on outdoor pavement/asphalt.
			if (!IsOutdoor(center + new Vector2(-rx, -ry)) ||
				!IsOutdoor(center + new Vector2(rx, -ry)) ||
				!IsOutdoor(center + new Vector2(-rx, ry)) ||
				!IsOutdoor(center + new Vector2(rx, ry)))
				continue;

			bool tooClose = false;
			foreach (Puddle other in _puddles)
			{
				if (other.Center.DistanceTo(center) < 42f)
				{
					tooClose = true;
					break;
				}
			}
			if (!tooClose)
				_puddles.Add(new Puddle(center.Round(), variant, rx, ry));
		}
	}

	private bool IsInsidePuddle(Vector2 worldPos)
	{
		foreach (Puddle puddle in _puddles)
		{
			float dx = (worldPos.X - puddle.Center.X) / puddle.RadiusX;
			float dy = (worldPos.Y - puddle.Center.Y) / puddle.RadiusY;
			if (dx * dx + dy * dy <= 1f)
				return true;
		}
		return false;
	}

	private void SpawnDrop(ref RainDrop drop, bool near, Rect2 view, bool randomProgress)
	{
		drop.Near = near;
		drop.Speed = near
			? 330f + (float)_rng.NextDouble() * 85f
			: 210f + (float)_rng.NextDouble() * 60f;

		// Prefer spawning drops targeting visible outdoor tiles so the rain feels lush wherever you look.
		Vector2 target = Vector2.Zero;
		bool found = false;
		for (int tries = 0; tries < 10; tries++)
		{
			float x = view.Position.X + (float)_rng.NextDouble() * view.Size.X;
			float y = view.Position.Y + (float)_rng.NextDouble() * view.Size.Y;
			Vector2 candidate = new(x, y);
			if (IsOutdoor(candidate))
			{
				target = candidate;
				found = true;
				break;
			}
		}

		if (!found)
		{
			drop.Active = false;
			return;
		}

		float fallDistance = near
			? 68f + (float)_rng.NextDouble() * 44f
			: 56f + (float)_rng.NextDouble() * 38f;
		float progress = randomProgress ? (float)_rng.NextDouble() : 0f;
		drop.Target = target;
		drop.Pos = target - FallDir * (fallDistance * (1f - progress));
		drop.Active = true;
	}

	private Rect2 VisibleWorldRect()
	{
		Camera2D cam = GetViewport()?.GetCamera2D();
		Vector2 center = cam != null ? cam.GetScreenCenterPosition() : _wetWashRect.GetCenter();
		const float Pad = 48f;
		return new Rect2(
			center.X - Style.W * 0.5f - Pad,
			center.Y - Style.H * 0.5f - Pad,
			Style.W + Pad * 2f,
			Style.H + Pad * 2f);
	}

	private void DrawGround(CanvasItem canvas)
	{
		if (_wetWashTexture != null)
			canvas.DrawTextureRect(_wetWashTexture, _wetWashRect, false);

		Rect2 view = VisibleWorldRect();
		foreach (Puddle puddle in _puddles)
		{
			if (!view.HasPoint(puddle.Center))
				continue;
			Texture2D tex = PuddleTextures[puddle.Variant];
			canvas.DrawTexture(tex, (puddle.Center - tex.GetSize() * 0.5f).Round());
		}

		foreach (GroundEffect effect in _effects)
		{
			Texture2D[] frames = effect.IsRipple ? Ripples : Splashes;
			int frame = Mathf.Clamp((int)(effect.Age / effect.Duration * frames.Length), 0, frames.Length - 1);
			Texture2D tex = frames[frame];
			canvas.DrawTexture(tex, (effect.Pos - tex.GetSize() * 0.5f).Round());
		}
	}

	private void DrawAir(CanvasItem canvas)
	{
		if (_drops == null)
			return;
		Rect2 view = VisibleWorldRect();

		// Draw far drops first, then bright near drops on top.
		for (int pass = 0; pass < 2; pass++)
		{
			bool drawNear = pass == 1;
			Texture2D tex = drawNear ? StreakNear : StreakFar;
			Vector2 offset = new(-1f, -(tex.GetHeight() - 1f)); // anchor bottom-left tip of streak at drop.Pos

			int texW = tex.GetWidth();
			int texH = tex.GetHeight();
			for (int index = 0; index < _drops.Length; index++)
			{
				RainDrop drop = _drops[index];
				if (!drop.Active || drop.Near != drawNear)
					continue;
				if (!view.HasPoint(drop.Pos) || !IsOutdoor(drop.Pos))
					continue;

				// Crop any upper tail pixels that reach back over a building roof/wall so drops emerge cleanly from the eaves.
				Vector2 topLeft = (drop.Pos + offset).Round();
				int startRow = 0;
				while (startRow < texH && !IsOutdoor(new Vector2(topLeft.X + texW - 1 - startRow / 3, topLeft.Y + startRow)))
					startRow++;
				if (startRow >= texH)
					continue;
				if (startRow == 0)
					canvas.DrawTexture(tex, topLeft);
				else
					canvas.DrawTextureRectRegion(
						tex,
						new Rect2(topLeft.X, topLeft.Y + startRow, texW, texH - startRow),
						new Rect2(0, startRow, texW, texH - startRow));
			}
		}
	}

	private sealed partial class RainLayer : Node2D
	{
		private readonly Action<CanvasItem> _draw;
		public RainLayer() { }
		public RainLayer(Action<CanvasItem> draw) => _draw = draw;
		public override void _Draw() => _draw?.Invoke(this);
	}
}
