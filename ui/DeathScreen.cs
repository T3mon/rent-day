using Godot;
using static RentDay.Style;

namespace RentDay;

// What you see when you die (Main adds it): zoom + neon shader on your body, stopped VCR display, REWIND sign.
public partial class DeathScreen : CanvasLayer
{
	public Node2D Body;

	private ShaderMaterial _look;
	private Control _front;
	private string _lasted;
	private double _ms;
	private ulong _last;

	public override void _Ready()
	{
		Layer = 1;
		_last = Time.GetTicksUsec();
		_lasted = Timecode(Time.GetTicksMsec() - Main.FloorStarted);
		_look = new ShaderMaterial { Shader = GD.Load<Shader>("res://ui/death.gdshader") };
		var look = new ColorRect { Material = _look, MouseFilter = Control.MouseFilterEnum.Ignore };
		look.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(look);
		_front = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		_front.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_front.Draw += DrawFront;
		AddChild(_front);
	}

	public override void _Process(double delta)
	{
		ulong now = Time.GetTicksUsec();
		_ms += Mathf.Min((now - _last) / 1000.0, 100.0);
		_last = now;
		float t = (float)_ms;
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_look.SetShaderParameter("amount", Ease(t / 160f));
		_look.SetShaderParameter("flash", Settings.Flashes && t < 50f ? 0.7f * (1f - t / 50f) : 0f);
		_look.SetShaderParameter("body", GetViewport().GetCanvasTransform() * Body.GlobalPosition / size);
		_look.SetShaderParameter("size", size);
		_front.QueueRedraw();
	}

	private void DrawFront()
	{
		float t = (float)_ms;
		if (Settings.Flashes)
			_front.Band(t < 320f ? Mathf.RoundToInt((H + 40) * t / 320f) - 20 : (int)(t / 38f) % (H + 40) - 20, (ulong)t, t < 320f ? 2.5f : 1f);
		if (t >= 60f)
			Counter(_front, _lasted);
		if (t >= 200f)
			Sign(_front, 2 + Mathf.RoundToInt(6f * (1f - Ease((t - 200f) / 150f))), !Settings.Flashes || (int)(t / 500f) % 2 == 0);
		_front.Lines();
	}

	internal static void Counter(CanvasItem on, string count) => on.Osd(count, W - 16, H - 12, Colors.White, HorizontalAlignment.Right);

	internal static void Sign(CanvasItem on, int split, bool arrows, bool pressed = false)
	{
		const int Top = 16, Baseline = 36;
		string key = Menu.KeyName("restart", 0);
		float x = 16f;
		if (key != "")
		{
			float kw = Mathf.Round(Width(key, SmallFont, 16)) + 4f, down = pressed ? 2f : 0f;
			on.R(x + 2, Top + 2, kw, 20, Ink);
			on.R(x + down, Top + down, kw, 20, Colors.White);
			on.Text(key, x + down + kw / 2f, Top + 15 + down, SmallFont, 16, Ink, HorizontalAlignment.Center);
			x += kw + 8f;
		}
		x = Mathf.Round(x + on.Osd("REWIND", x, Baseline, Colors.White, size: 32, split: split) + 14f);
		if (arrows)
		{
			on.Tri(x, Top + 1, Colors.White, left: true, scale: 2);
			on.Tri(x + 10, Top + 1, Colors.White, left: true, scale: 2);
		}
	}
}
