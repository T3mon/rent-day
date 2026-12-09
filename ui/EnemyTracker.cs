using System.Collections.Generic;
using Godot;
using static RentDay.Style;

namespace RentDay;

// HUD overlay for the two enemy-tracking skills:
// - LAST ONE (passive): highlights the single surviving enemy on the floor with hot-pink brackets and a
//   small directional arrow (16-direction pixel-art strip at the screen edge when off-screen, or bobbing
//   above him when on-screen).
// - PING (active, X): points cyan pixel-art edge arrows (merged with a count badge when enemies cluster
//   in the same direction, and kept clear of the top-left HUD corner) and on-screen markers to every
//   living enemy for a very short window. The expanding sonar ring itself is a world-space pixel-art
//   animation (effects/PingPulse.cs).
public partial class EnemyTracker : Control
{
	private const float EdgeMargin = 14f;
	private const float OnScreenMargin = 10f;
	private const float HudSafeX = 114f;     // keeps top-edge arrows clear of ability tiles, keycaps & NOW PLAYING
	private const float HudSafeY = 58f;      // keeps left-edge arrows clear of the top-left HUD corner & NOW PLAYING
	private const float MergeRadius = 16f;   // off-screen arrows closer than this merge into one with a count
	private const int ArrowCell = 11;
	private const int ArrowDirs = 16;

	private static readonly Texture2D ArrowStrip = GD.Load<Texture2D>("res://art/icons/tracker_arrows.png");

	private struct EdgeCluster
	{
		public Vector2 PosSum;
		public Vector2 DirSum;
		public int Count;
	}

	private Player _player;
	private readonly List<Enemy> _alive = new();
	private readonly List<EdgeCluster> _clusters = new();

	public int LastOneTargetCount { get; private set; }
	public int PingArrowCount { get; private set; }

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);
	}

	public void Bind(Player player) => _player = player;

	public override void _Process(double delta)
	{
		_alive.Clear();
		if (_player != null && GodotObject.IsInstanceValid(_player) && !_player.IsDead)
		{
			for (int i = 0; i < Enemy.All.Count; i++)
			{
				Enemy enemy = Enemy.All[i];
				if (GodotObject.IsInstanceValid(enemy) && !enemy.IsDead)
					_alive.Add(enemy);
			}
		}

		bool showLastOne = _alive.Count == 1 && SkillTree.Has("last_one");
		bool showPing = _alive.Count > 0 && _player != null && GodotObject.IsInstanceValid(_player) && !_player.IsDead && _player.PingUp;

		LastOneTargetCount = showLastOne ? 1 : 0;
		PingArrowCount = showPing ? _alive.Count : 0;

		bool any = showLastOne || showPing;
		Visible = any;
		if (any)
			QueueRedraw();
	}

	public override void _Draw()
	{
		if (_player == null || !GodotObject.IsInstanceValid(_player) || _player.IsDead || _alive.Count == 0)
			return;

		Transform2D canvas = GetViewport().GetCanvasTransform();
		Vector2 playerScreen = canvas * _player.GlobalPosition;
		ulong now = Time.GetTicksMsec();
		bool showLastOne = _alive.Count == 1 && SkillTree.Has("last_one");
		bool showPing = _player.PingUp;

		if (showPing)
		{
			float total = Mathf.Max(0.01f, _player.PingTime);
			float progress = 1f - (_player.PingLeft / total);
			float pingAlpha = Mathf.Clamp(progress / 0.08f, 0f, 1f) * Mathf.Clamp((1f - progress) / 0.28f, 0f, 1f);

			_clusters.Clear();
			for (int i = 0; i < _alive.Count; i++)
			{
				if (showLastOne && i == 0)
					continue; // Last One's pink highlight draws cleanly without overlapping Ping's cyan marker
				Vector2 targetScreen = canvas * _alive[i].GlobalPosition;
				if (IsOnScreen(targetScreen))
				{
					DrawOnScreenMarker(targetScreen, Cyan, pingAlpha, highlight: false, now: now);
				}
				else
				{
					Vector2 dir = Direction(playerScreen, targetScreen);
					Vector2 edge = ProjectToEdge(playerScreen, dir);
					AddToCluster(edge, dir);
				}
			}

			for (int i = 0; i < _clusters.Count; i++)
			{
				EdgeCluster c = _clusters[i];
				Vector2 avgPos = KeepOutOfHud(new Vector2(Mathf.Round(c.PosSum.X / c.Count), Mathf.Round(c.PosSum.Y / c.Count)));
				Vector2 avgDir = c.DirSum.LengthSquared() > 0.0001f ? c.DirSum.Normalized() : Vector2.Right;
				DrawPixelEdgeArrow(avgPos, avgDir.Angle(), row: 0, pingAlpha, c.Count, Cyan);
			}
		}

		// Last One passive: hot-pink highlight brackets + small directional pixel-art arrow.
		if (showLastOne)
		{
			Vector2 targetScreen = canvas * _alive[0].GlobalPosition;
			if (IsOnScreen(targetScreen))
			{
				DrawOnScreenMarker(targetScreen, Pink, 1f, highlight: true, now: now);
			}
			else
			{
				Vector2 dir = Direction(playerScreen, targetScreen);
				Vector2 edge = ProjectToEdge(playerScreen, dir);
				DrawPixelEdgeArrow(edge, dir.Angle(), row: 1, 1f, 1, Pink);
			}
		}
	}

	private static bool IsOnScreen(Vector2 pos) =>
		pos.X >= OnScreenMargin && pos.X <= W - OnScreenMargin
		&& pos.Y >= OnScreenMargin && pos.Y <= H - OnScreenMargin;

	private static Vector2 Direction(Vector2 from, Vector2 to)
	{
		Vector2 d = to - from;
		return d.LengthSquared() < 0.01f ? Vector2.Right : d.Normalized();
	}

	private void AddToCluster(Vector2 edge, Vector2 dir)
	{
		float mergeSq = MergeRadius * MergeRadius;
		for (int i = 0; i < _clusters.Count; i++)
		{
			EdgeCluster c = _clusters[i];
			Vector2 center = c.PosSum / c.Count;
			if (center.DistanceSquaredTo(edge) <= mergeSq)
			{
				c.PosSum += edge;
				c.DirSum += dir;
				c.Count++;
				_clusters[i] = c;
				return;
			}
		}
		_clusters.Add(new EdgeCluster { PosSum = edge, DirSum = dir, Count = 1 });
	}

	private void DrawOnScreenMarker(Vector2 target, Color color, float alpha, bool highlight, ulong now)
	{
		float bob = Settings.Flashes ? Mathf.Round(Mathf.Sin(now / 140f) * 1.5f) : 0f;
		Vector2 pos = new(Mathf.Round(target.X), Mathf.Round(target.Y));

		if (highlight)
		{
			float expand = Settings.Flashes ? Mathf.Round(Mathf.Sin(now / 180f)) : 0f;
			float half = 10f + expand;
			DrawCornerBrackets(pos, half, 4f, color with { A = alpha });
			DrawDownArrow(pos + new Vector2(0f, -half - 6f + bob), color with { A = alpha });
		}
		else
		{
			DrawCornerBrackets(pos, 7f, 3f, color with { A = alpha * 0.9f });
			DrawDownArrow(pos + new Vector2(0f, -12f + bob), color with { A = alpha });
		}
	}

	private static Vector2 ProjectToEdge(Vector2 origin, Vector2 dir)
	{
		float minX = EdgeMargin, maxX = W - EdgeMargin;
		float minY = EdgeMargin, maxY = H - EdgeMargin;
		float cx = Mathf.Clamp(origin.X, minX + 1f, maxX - 1f);
		float cy = Mathf.Clamp(origin.Y, minY + 1f, maxY - 1f);

		float tx = float.PositiveInfinity;
		if (dir.X > 0.0001f) tx = (maxX - cx) / dir.X;
		else if (dir.X < -0.0001f) tx = (minX - cx) / dir.X;

		float ty = float.PositiveInfinity;
		if (dir.Y > 0.0001f) ty = (maxY - cy) / dir.Y;
		else if (dir.Y < -0.0001f) ty = (minY - cy) / dir.Y;

		float dist = Mathf.Min(tx, ty);
		Vector2 edge = new(Mathf.Round(cx + dir.X * dist), Mathf.Round(cy + dir.Y * dist));
		return KeepOutOfHud(edge);
	}

	// Slides arrows out of the top-left HUD corner so they never overlap ability tiles, keycaps, or NOW PLAYING.
	private static Vector2 KeepOutOfHud(Vector2 edge)
	{
		if (edge.X >= HudSafeX || edge.Y >= HudSafeY)
			return edge;
		// Slide along whichever edge the arrow sits on (top edge slides right; left edge slides down).
		if (edge.Y <= EdgeMargin + 2f)
			return new Vector2(HudSafeX, edge.Y);
		return new Vector2(edge.X, HudSafeY);
	}

	private void DrawCornerBrackets(Vector2 center, float half, float arm, Color color)
	{
		Color outline = Ink with { A = color.A * 0.85f };
		float l = center.X - half;
		float r = center.X + half;
		float t = center.Y - half;
		float b = center.Y + half;

		// Subtle 1 px ink shadow for contrast over bright marble tiles.
		this.R(l + 1f, t + 1f, arm, 1f, outline);
		this.R(l + 1f, t + 1f, 1f, arm, outline);
		this.R(r - arm + 1f, t + 1f, arm, 1f, outline);
		this.R(r, t + 1f, 1f, arm, outline);
		this.R(l + 1f, b, arm, 1f, outline);
		this.R(l + 1f, b - arm + 1f, 1f, arm, outline);
		this.R(r - arm + 1f, b, arm, 1f, outline);
		this.R(r, b - arm + 1f, 1f, arm, outline);

		// Crisp coloured brackets.
		this.R(l, t, arm, 1f, color);
		this.R(l, t, 1f, arm, color);
		this.R(r - arm, t, arm, 1f, color);
		this.R(r - 1f, t, 1f, arm, color);
		this.R(l, b - 1f, arm, 1f, color);
		this.R(l, b - arm, 1f, arm, color);
		this.R(r - arm, b - 1f, arm, 1f, color);
		this.R(r - 1f, b - arm, 1f, arm, color);
	}

	private void DrawDownArrow(Vector2 tip, Color color)
	{
		Color outline = Ink with { A = color.A * 0.9f };
		float x = Mathf.Round(tip.X);
		float y = Mathf.Round(tip.Y);
		this.R(x - 4f, y - 4f, 9f, 2f, outline);
		this.R(x - 3f, y - 2f, 7f, 1f, outline);
		this.R(x - 2f, y - 1f, 5f, 1f, outline);
		this.R(x - 1f, y, 3f, 2f, outline);
		this.R(x - 3f, y - 3f, 7f, 1f, color);
		this.R(x - 2f, y - 2f, 5f, 1f, color);
		this.R(x - 1f, y - 1f, 3f, 1f, color);
		this.R(x, y, 1f, 1f, Colors.White with { A = color.A });
	}

	// Draws one of the 16 pre-rendered pixel-art arrows at whole-pixel coordinates with zero rotation.
	private void DrawPixelEdgeArrow(Vector2 pos, float angle, int row, float alpha, int count, Color accent)
	{
		int dirIdx = ((int)Mathf.Round(angle / (Mathf.Tau / ArrowDirs)) % ArrowDirs + ArrowDirs) % ArrowDirs;
		float left = Mathf.Round(pos.X - ArrowCell * 0.5f);
		float top = Mathf.Round(pos.Y - ArrowCell * 0.5f);
		var dst = new Rect2(left, top, ArrowCell, ArrowCell);
		var src = new Rect2(dirIdx * ArrowCell, row * ArrowCell, ArrowCell, ArrowCell);
		DrawTextureRectRegion(ArrowStrip, dst, src, new Color(1f, 1f, 1f, alpha));

		if (count > 1)
		{
			// Tuck the count badge slightly inward from the viewport edge so it never clips.
			string label = count.ToString();
			float w = Mathf.Round(Width(label, SmallFont, 8)) + 4f;
			float bx = pos.X > W - 32f ? left - w - 1f : pos.X < 32f ? left + ArrowCell + 1f : Mathf.Round(pos.X - w * 0.5f);
			float by = pos.Y <= EdgeMargin + 4f ? top + ArrowCell + 1f
				: pos.Y >= H - EdgeMargin - 4f ? top - 10f
				: Mathf.Round(pos.Y - 4f);
			this.R(bx, by, w, 9f, Ink with { A = 0.88f * alpha });
			this.Text(label, bx + w * 0.5f, by + 7f, SmallFont, 8, accent with { A = alpha }, HorizontalAlignment.Center);
		}
	}
}
