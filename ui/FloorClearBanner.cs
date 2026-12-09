using Godot;
using static RentDay.Style;

namespace RentDay;

// The tilted VHS-slash banner shown when a floor is cleared ("FLOOR CLEAR") or the last floor is won
// ("RENT COLLECTED"). Drawn on the HUD with the game's own VCR/OSD pieces (Style): real-time beats so
// hit-stop and slow motion never stretch it, colour-split lock-in like DeathScreen, scanlines, neon rails,
// and chasing forward arrows.
public partial class FloorClearBanner : Control
{
	private const float Angle = -0.058f;      // ~ -3.3 deg kinetic tilt
	private const float CenterY = 96f;
	private const float RibbonW = 460f;
	private const float RibbonH = 42f;
	private const float EnterMs = 220f;
	private const float DefaultHoldEndMs = 1580f;
	private const float ExitMs = 280f;

	private static readonly Color StripFill = new(0.055f, 0.024f, 0.11f, 0.62f);

	private string _title = "";
	private string _subtitle = "";
	private string _tag = "";
	private float _holdEndMs = DefaultHoldEndMs;
	private bool _active;
	private double _ms;
	private ulong _last;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);
		Visible = false;
	}

	public void ShowBanner(string title, string subtitle, string tag, float holdEndMs = DefaultHoldEndMs)
	{
		_title = title;
		_subtitle = subtitle;
		_tag = tag;
		_holdEndMs = holdEndMs;
		_active = true;
		_ms = 0.0;
		_last = Time.GetTicksUsec();
		Visible = true;
		QueueRedraw();
	}

	public void Dismiss()
	{
		_active = false;
		Visible = false;
	}

	public override void _Process(double delta)
	{
		if (!_active)
			return;
		ulong now = Time.GetTicksUsec();
		_ms += Mathf.Min((now - _last) / 1000.0, 100.0);
		_last = now;
		if (_ms >= _holdEndMs + ExitMs)
		{
			Dismiss();
			return;
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (!_active)
			return;

		float t = (float)_ms;
		float enter = Ease(t / EnterMs);
		float exit = t > _holdEndMs ? Ease((t - _holdEndMs) / ExitMs) : 0f;

		// Vertical unroll from a 2 px neon seam -> full 42 px ribbon, then collapse back on exit.
		float open = enter * (1f - exit);
		float h = Mathf.Max(2f, Mathf.Round(RibbonH * open));
		float halfH = h * 0.5f;

		// Horizontal slash-in from center, then quick slice-out to the right on exit.
		float w = Mathf.Round(RibbonW * Mathf.Clamp(enter * 1.15f, 0f, 1f));
		float slideX = exit > 0f ? Mathf.Round(exit * exit * 260f) : 0f;

		// Subtle 1-2 px impact thud along the ribbon axis right as it locks in.
		float shakeX = (Settings.Flashes && t < 170f)
			? Mathf.Round(Mathf.Sin(t * 0.095f) * (1f - t / 170f) * 2f)
			: 0f;

		DrawSetTransform(new Vector2(W * 0.5f + slideX + shakeX, CenterY), Angle, Vector2.One);

		float left = -w * 0.5f;

		// Soft drop shadow under the tilted ribbon so it lifts off bright floors without blocking the action.
		this.R(left, -halfH + 3f, w, h, new Color(Ink.R, Ink.G, Ink.B, 0.26f * open));

		// Translucent VHS dark-violet ribbon body.
		this.R(left, -halfH, w, h, StripFill);

		// Subtle 1 px scanlines inside the ribbon (matches Style.Lines).
		if (h >= 8f)
		{
			var scan = new Color(0f, 0f, 0f, 0.15f);
			for (float sy = -halfH + 2f; sy < halfH - 2f; sy += 2f)
				this.R(left, sy, w, 1f, scan);
		}

		// Travelling faint VHS tracking sheen across the ribbon.
		if (h >= 12f)
		{
			uint seed = (uint)(t / 55f);
			float bandY = -halfH + 4f + ((t * 0.03f) % Mathf.Max(4f, h - 10f));
			this.R(left, bandY, w, 3f, new Color(0.86f, 0.86f, 1f, 0.06f));
			for (uint i = 0; i < 10; i++)
			{
				seed = Hash(seed + i * 13u);
				float sx = left + (seed % (uint)Mathf.Max(1, (int)w));
				float sy = -halfH + 3f + ((seed >> 8) % (uint)Mathf.Max(1, (int)(h - 6f)));
				float sw = 3f + ((seed >> 4) % 12u);
				this.R(sx, sy, sw, 1f, new Color(1f, 1f, 1f, 0.22f));
			}
		}

		// Neon top (Pink) and bottom (Cyan) rails + travelling highlight glint.
		this.R(left, -halfH, w, 2f, Pink);
		this.R(left, halfH - 2f, w, 2f, Cyan);
		if (w > 28f)
		{
			float glintX = left + ((t * 0.42f) % (w + 80f)) - 40f;
			this.R(Mathf.Clamp(glintX, left, left + w - 24f), -halfH, 24f, 1f, new Color(1f, 1f, 1f, 0.75f));
			this.R(Mathf.Clamp(left + w - (glintX - left) - 24f, left, left + w - 24f), halfH - 1f, 24f, 1f, new Color(1f, 1f, 1f, 0.75f));
		}

		// Brief white/cyan center flash seam on entrance (respects Flashes setting).
		if (Settings.Flashes && t < 110f)
		{
			float flashA = (1f - t / 110f) * 0.75f;
			this.R(left, -1f, w, 2f, new Color(1f, 1f, 1f, flashA));
		}

		// Speed-lines drifting just outside the rails, clamped to the ribbon's current span.
		if (w > 64f)
		{
			float drift = (t * 0.14f) % 44f;
			float topX = Mathf.Clamp(-195f + drift, left, left + w - 26f);
			float botX = Mathf.Clamp(169f - drift, left, left + w - 26f);
			this.R(topX, -halfH - 4f, 26f, 1f, new Color(Pink.R, Pink.G, Pink.B, 0.85f * open));
			this.R(botX, halfH + 3f, 26f, 1f, new Color(Cyan.R, Cyan.G, Cyan.B, 0.85f * open));
		}

		// Impact sparks shooting outward along the ribbon axis.
		if (t < 580f)
		{
			float sp = Ease(t / 580f);
			float spAlpha = 1f - Mathf.Clamp((t - 240f) / 340f, 0f, 1f);
			for (int i = 0; i < 14; i++)
			{
				uint hsh = Hash((uint)(i * 31 + 7));
				float dir = (i % 2 == 0) ? -1f : 1f;
				float dist = 96f + sp * (56f + (hsh % 64u));
				float sy = ((hsh >> 6) % 28u) - 14f;
				Color col = (i % 3) switch
				{
					0 => Cyan,
					1 => Pink,
					_ => Colors.White
				};
				this.R(Mathf.Round(dir * dist), Mathf.Round(sy), sp < 0.45f ? 3f : 2f, 1f, col with { A = spAlpha });
			}
		}

		// Inner VHS framing & typography once the ribbon has opened enough to hold them.
		if (open > 0.55f)
		{
			float contentA = Mathf.Clamp((open - 0.55f) / 0.35f, 0f, 1f);
			const float FrameHalfW = 166f;
			float topIn = -halfH + 5f;
			float botIn = halfH - 6f;

			// Minimal 1 px VHS corner brackets.
			Color bracket = new(1f, 1f, 1f, 0.55f * contentA);
			this.R(-FrameHalfW, topIn, 7f, 1f, bracket);
			this.R(-FrameHalfW, topIn, 1f, 6f, bracket);
			this.R(-FrameHalfW, botIn, 7f, 1f, bracket);
			this.R(-FrameHalfW, botIn - 5f, 1f, 6f, bracket);
			this.R(FrameHalfW - 7f, topIn, 7f, 1f, bracket);
			this.R(FrameHalfW - 1f, topIn, 1f, 6f, bracket);
			this.R(FrameHalfW - 7f, botIn, 7f, 1f, bracket);
			this.R(FrameHalfW - 1f, botIn - 5f, 1f, 6f, bracket);

			// Left hot-pink pill badge (CLEAR / DONE).
			if (!string.IsNullOrEmpty(_tag))
			{
				float tagW = Mathf.Round(Width(_tag, SmallFont, 8)) + 8f;
				float tagX = -FrameHalfW + 8f;
				this.R(tagX + 1f, -5f, tagW, 11f, Ink with { A = 0.8f * contentA });
				this.R(tagX, -6f, tagW, 11f, Pink with { A = contentA });
				this.Text(_tag, tagX + tagW * 0.5f, 2f, SmallFont, 8, Ink with { A = contentA }, HorizontalAlignment.Center);
			}

			// Right pulsing forward triangles (▶ ▶ ▶) — mirrors DeathScreen's ◀◀ rewind arrows.
			int phase = Settings.Flashes ? (int)(t / 150f) % 3 : -1;
			float arrowBaseX = FrameHalfW - 32f;
			for (int i = 0; i < 3; i++)
			{
				Color triCol = (i == phase ? Colors.White : Cyan) with { A = contentA };
				this.Tri(arrowBaseX + i * 8f, -4f, triCol, left: false, size: 7, scale: 1);
			}

			// Main headline with VCR tracking colour-split lock-in (wide -> crisp 1 px, exact DeathScreen DNA).
			int split = 1 + Mathf.RoundToInt(7f * (1f - Ease(t / 240f)));
			float titleY = string.IsNullOrEmpty(_subtitle) ? 9f : 5f;
			this.Text(_title, 2f, titleY + 2f, OsdFont, 32, Ink with { A = 0.9f * contentA }, HorizontalAlignment.Center);
			if (contentA >= 0.99f)
			{
				this.Osd(_title, 0f, titleY, Colors.White, HorizontalAlignment.Center, OsdFont, 32, split);
			}
			else
			{
				this.Text(_title, -split, titleY, OsdFont, 32, Pink with { A = contentA }, HorizontalAlignment.Center);
				this.Text(_title, split, titleY, OsdFont, 32, Cyan with { A = contentA }, HorizontalAlignment.Center);
				this.Text(_title, 0f, titleY, OsdFont, 32, Colors.White with { A = contentA }, HorizontalAlignment.Center);
			}

			// Crisp sub-caption underneath.
			if (!string.IsNullOrEmpty(_subtitle))
			{
				Color subCol = (Settings.Flashes && ((int)(t / 320f) % 2 == 0) ? Soft : Cyan) with { A = contentA };
				this.Text(_subtitle, 0f, 15f, SmallFont, 8, subCol, HorizontalAlignment.Center);
			}
		}

		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
	}
}
