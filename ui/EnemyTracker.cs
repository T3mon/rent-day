using System.Collections.Generic;
using Godot;
using static RentDay.Style;

namespace RentDay;

// HUD overlay for the two enemy-tracking skills:
// - LAST ONE (passive): highlights the single surviving enemy on the floor with hot-pink brackets and a
//   small directional arrow (at the screen edge when off-screen, or bobbing above him when on-screen).
// - PING (active, X): emits a brief cyan pulse ring and points cyan arrows / target markers to every
//   living enemy on the floor for a very short window.
public partial class EnemyTracker : Control
{
	private const float EdgeMargin = 14f;
	private const float OnScreenMargin = 10f;

	private Player _player;
	private readonly List<Enemy> _alive = new();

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

		// Expanding cyan sonar ring from the player when Ping fires.
		if (showPing)
		{
			float total = Mathf.Max(0.01f, _player.PingTime);
			float progress = 1f - (_player.PingLeft / total);
			float pingAlpha = Mathf.Clamp(progress / 0.08f, 0f, 1f) * Mathf.Clamp((1f - progress) / 0.28f, 0f, 1f);

			if (progress < 0.42f)
			{
				float ringT = Ease(progress / 0.42f);
				float radius = Mathf.Lerp(8f, 76f, ringT);
				float ringAlpha = (1f - ringT) * (Settings.Flashes ? 0.85f : 0.55f);
				DrawPixelRing(playerScreen, radius, Cyan with { A = ringAlpha });
			}

			for (int i = 0; i < _alive.Count; i++)
			{
				Enemy enemy = _alive[i];
				if (showLastOne && i == 0)
					continue; // Last One's pink highlight draws cleanly without overlapping Ping's cyan marker
				Vector2 targetScreen = canvas * enemy.GlobalPosition;
				DrawTracker(playerScreen, targetScreen, Cyan, pingAlpha, highlight: false, now: now);
			}
		}

		// Last One passive: hot-pink highlight brackets + small directional arrow.
		if (showLastOne)
		{
			Vector2 targetScreen = canvas * _alive[0].GlobalPosition;
			DrawTracker(playerScreen, targetScreen, Pink, 1f, highlight: true, now: now);
		}
	}

	private void DrawTracker(Vector2 from, Vector2 target, Color color, float alpha, bool highlight, ulong now)
	{
		bool onScreen = target.X >= OnScreenMargin && target.X <= W - OnScreenMargin
			&& target.Y >= OnScreenMargin && target.Y <= H - OnScreenMargin;

		if (onScreen)
		{
			float bob = Settings.Flashes ? Mathf.Round(Mathf.Sin(now / 140f) * 1.5f) : 0f;
			Vector2 pos = new(Mathf.Round(target.X), Mathf.Round(target.Y));

			if (highlight)
			{
				// Pulsing hot-pink corner brackets highlighting the last enemy alive.
				float expand = Settings.Flashes ? Mathf.Round(Mathf.Sin(now / 180f)) : 0f;
				float half = 10f + expand;
				DrawCornerBrackets(pos, half, 4f, color with { A = alpha });
				// Small downward pointer arrow right above the highlight.
				DrawDownArrow(pos + new Vector2(0f, -half - 6f + bob), color with { A = alpha });
			}
			else
			{
				// Compact cyan target brackets + tiny downward pip for Ping's on-screen enemies (reads through walls).
				DrawCornerBrackets(pos, 7f, 3f, color with { A = alpha * 0.9f });
				DrawDownArrow(pos + new Vector2(0f, -12f + bob), color with { A = alpha });
			}
		}
		else
		{
			// Off-screen enemy: small rotated pixel arrow pinned cleanly to the viewport edge.
			Vector2 dir = target - from;
			if (dir.LengthSquared() < 0.01f)
				dir = Vector2.Right;
			dir = dir.Normalized();

			Vector2 edge = ProjectToEdge(from, dir);
			DrawEdgeArrow(edge, dir.Angle(), color with { A = alpha }, highlight);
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
		return new Vector2(Mathf.Round(cx + dir.X * dist), Mathf.Round(cy + dir.Y * dist));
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
		// Ink backing
		this.R(x - 4f, y - 4f, 9f, 2f, outline);
		this.R(x - 3f, y - 2f, 7f, 1f, outline);
		this.R(x - 2f, y - 1f, 5f, 1f, outline);
		this.R(x - 1f, y, 3f, 2f, outline);
		// Filled small downward triangle
		this.R(x - 3f, y - 3f, 7f, 1f, color);
		this.R(x - 2f, y - 2f, 5f, 1f, color);
		this.R(x - 1f, y - 1f, 3f, 1f, color);
		this.R(x, y, 1f, 1f, Colors.White with { A = color.A });
	}

	private void DrawEdgeArrow(Vector2 pos, float angle, Color color, bool emphasized)
	{
		DrawSetTransform(pos, angle, Vector2.One);
		Color outline = Ink with { A = color.A * 0.92f };
		float s = emphasized ? 1.15f : 1f;

		Vector2[] outer =
		{
			new(6f * s, 0f),
			new(-4f * s, -5f * s),
			new(-2f * s, 0f),
			new(-4f * s, 5f * s),
		};
		Vector2[] inner =
		{
			new(4.5f * s, 0f),
			new(-3f * s, -3.5f * s),
			new(-1.5f * s, 0f),
			new(-3f * s, 3.5f * s),
		};

		DrawColoredPolygon(outer, outline);
		DrawColoredPolygon(inner, color);
		// Crisp white tip glint
		this.R(Mathf.Round(2f * s), -0.5f, 2f, 1f, Colors.White with { A = color.A });
		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
	}

	private void DrawPixelRing(Vector2 center, float radius, Color color)
	{
		int steps = Mathf.Clamp((int)(radius * 1.4f), 20, 72);
		for (int i = 0; i < steps; i++)
		{
			float a = i * Mathf.Tau / steps;
			float px = Mathf.Round(center.X + Mathf.Cos(a) * radius);
			float py = Mathf.Round(center.Y + Mathf.Sin(a) * radius);
			this.R(px, py, 1f, 1f, color);
		}
	}
}
