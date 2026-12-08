using Godot;

namespace RentDay;

// Visual sphere around the player while the temporary 1-hit barrier is active, plus the shatter
// burst when an attack pops it. Mixes a warm gold/amber faceted octagon shell with counter-rotating
// magenta and cyan plasma arcs, shifting to warning pink in the final 0.6 s.
public partial class Barrier : Node2D
{
	private const float BaseRadius = 18f;
	private const float WarningWindow = 0.6f; // seconds before expiry when the shell flickers warning pink
	private const float BurstDuration = 0.55f;
	private const int Sides = 8;

	private static readonly Color Gold = new(0.992f, 0.933f, 0.510f);
	private static readonly Color Amber = new(1.0f, 0.604f, 0.290f);
	private static readonly Color Magenta = new(1.0f, 0.169f, 0.839f);
	private static readonly Color Cyan = new(0.176f, 0.886f, 0.902f);
	private static readonly Color Pink = new(1.0f, 0.165f, 0.427f);

	private float _activeLeft;
	private float _age;
	private float _burstLeft;
	private Vector2 _burstOffset; // world-to-local offset so the shatter stays where the hit landed
	private Vector2 _burstWorldPos;
	private readonly Vector2[] _poly = new Vector2[Sides + 1];

	public void SetActive(float secondsLeft)
	{
		_activeLeft = secondsLeft;
		if (_activeLeft > 0f)
			Visible = true;
	}

	// Plays the visual shatter explosion right where the hit was absorbed.
	public void Shatter(Vector2 worldPos)
	{
		_activeLeft = 0f;
		_burstLeft = BurstDuration;
		_burstWorldPos = worldPos;
		Visible = true;
		QueueRedraw();
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_age += dt;
		if (_burstLeft > 0f)
		{
			_burstLeft = Mathf.Max(_burstLeft - dt, 0f);
			_burstOffset = ToLocal(_burstWorldPos);
		}
		Visible = _activeLeft > 0f || _burstLeft > 0f;
		if (Visible)
			QueueRedraw();
	}

	public override void _Draw()
	{
		if (_activeLeft > 0f)
			DrawActiveShell();
		if (_burstLeft > 0f)
			DrawShatterBurst();
	}

	private void DrawActiveShell()
	{
		bool fading = _activeLeft <= WarningWindow;
		float fadeRatio = fading ? 1f - _activeLeft / WarningWindow : 0f;
		float blink = fading ? (Mathf.Sin(_age * 34f) > -0.25f ? 0.92f : 0.3f) : 1f;
		float radius = BaseRadius - fadeRatio * 2.5f + Mathf.Sin(_age * 5f) * 0.5f;
		float rot = _age * 0.95f;

		// Soft translucent interior fill so the player stays crisp and readable inside.
		Color fill = (fading ? Pink : Gold) with { A = 0.12f * blink };
		FillOctagon(Vector2.Zero, radius, rot, fill);

		// Outer rotating warm amber/gold (or warning pink) faceted octagon shell.
		Color outerColor = (fading ? Pink : Amber) with { A = 0.95f * blink };
		StrokeOctagon(Vector2.Zero, radius, rot, outerColor, 1.5f);
		StrokeOctagon(Vector2.Zero, radius - 2f, -rot * 0.6f, Gold with { A = 0.7f * blink }, 1f);

		// Counter-rotating magenta and cyan plasma arcs orbiting the shell.
		Color magentaArc = Magenta with { A = 0.9f * blink };
		for (int i = 0; i < 3; i++)
		{
			float start = _age * 3.6f + i * (Mathf.Tau / 3f);
			DrawArc(Vector2.Zero, radius + 1.5f, start, start + 1.15f, 12, magentaArc, 1.4f);
		}
		Color cyanArc = Cyan with { A = 0.85f * blink };
		for (int i = 0; i < 2; i++)
		{
			float start = -_age * 4.8f + i * Mathf.Pi;
			DrawArc(Vector2.Zero, radius - 3.5f, start, start + 1.7f, 14, cyanArc, 1.1f);
		}

		// Bright white vertex pips on the octagon corners and orbiting plasma nodes.
		Color pip = Colors.White with { A = 0.9f * blink };
		for (int i = 0; i < Sides; i++)
		{
			float angle = rot + i * (Mathf.Tau / Sides);
			Vector2 at = Vector2.FromAngle(angle) * radius;
			DrawRect(new Rect2(at.X - 0.5f, at.Y - 0.5f, 1.5f, 1.5f), pip);
		}
		for (int i = 0; i < 3; i++)
		{
			float angle = _age * 4.5f + i * (Mathf.Tau / 3f);
			Vector2 at = Vector2.FromAngle(angle) * (radius + 1.5f);
			DrawRect(new Rect2(at.X - 1f, at.Y - 1f, 2f, 2f), pip);
		}
	}

	private void DrawShatterBurst()
	{
		float progress = 1f - _burstLeft / BurstDuration;
		float ease = 1f - Mathf.Pow(1f - progress, 3f);
		float alpha = 1f - progress;
		Vector2 origin = _burstOffset;

		// Brief bright gold-white core flash on impact.
		if (progress < 0.22f)
		{
			float flashAlpha = (1f - progress / 0.22f) * 0.85f;
			FillOctagon(origin, BaseRadius + progress * 48f, progress * 2.5f, Gold with { A = flashAlpha });
		}

		// Double shockwave: outer faceted amber-magenta octagon + inner cyan ring.
		StrokeOctagon(origin, BaseRadius + ease * 36f, progress * 1.4f, Amber with { A = alpha }, 2.6f * alpha + 0.5f);
		DrawArc(origin, BaseRadius * 0.8f + ease * 28f, 0f, Mathf.Tau, 32, Magenta with { A = alpha * 0.9f }, 1.8f * alpha + 0.4f);
		DrawArc(origin, BaseRadius * 0.65f + ease * 22f, 0f, Mathf.Tau, 28, Cyan with { A = alpha * 0.9f }, 1.3f * alpha + 0.3f);

		// Crackling plasma bolts in the first half of the shatter.
		if (progress < 0.45f)
		{
			int seed = Mathf.FloorToInt(progress * 24f);
			for (int i = 0; i < 6; i++)
			{
				float angle = i * (Mathf.Tau / 6f) + seed * 0.35f;
				DrawBolt(origin, angle, 18f + ease * 26f, i + seed, (i % 2 == 0 ? Cyan : Magenta) with { A = alpha });
			}
		}

		// Flying golden armor plates and neon cyan/magenta sparks.
		for (int i = 0; i < 8; i++)
		{
			float angle = i * (Mathf.Tau / 8f);
			Vector2 plateAt = origin + Vector2.FromAngle(angle) * (14f + ease * 32f);
			Color plateColor = (i % 2 == 0 ? Gold : Amber) with { A = alpha };
			DrawRect(new Rect2(plateAt.X - 1.5f, plateAt.Y - 1.5f, 3f, 3f), plateColor);

			Vector2 sparkAt = origin + Vector2.FromAngle(angle + 0.38f) * (10f + ease * (24f + (i % 3) * 8f));
			Color sparkColor = (i % 2 == 0 ? Cyan : Magenta) with { A = alpha };
			DrawRect(new Rect2(sparkAt.X - 1f, sparkAt.Y - 1f, 2f, 2f), sparkColor);
		}
	}

	private void DrawBolt(Vector2 origin, float angle, float length, int seed, Color color)
	{
		Vector2 dir = Vector2.FromAngle(angle);
		Vector2 side = dir.Orthogonal();
		Vector2 previous = origin;
		for (int step = 1; step <= 4; step++)
		{
			float frac = step / 4f;
			float jitter = Mathf.Sin(seed * 19f + step * 7f) * 4f;
			Vector2 next = origin + dir * (length * frac) + side * jitter;
			DrawLine(previous, next, color, 1.2f);
			previous = next;
		}
	}

	private void FillOctagon(Vector2 center, float radius, float rotation, Color color)
	{
		var verts = new Vector2[Sides];
		for (int i = 0; i < Sides; i++)
			verts[i] = center + Vector2.FromAngle(rotation + i * (Mathf.Tau / Sides)) * radius;
		DrawColoredPolygon(verts, color);
	}

	private void StrokeOctagon(Vector2 center, float radius, float rotation, Color color, float width)
	{
		for (int i = 0; i <= Sides; i++)
			_poly[i] = center + Vector2.FromAngle(rotation + (i % Sides) * (Mathf.Tau / Sides)) * radius;
		DrawPolyline(_poly, color, width);
	}
}
