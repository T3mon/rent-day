using Godot;
using static RentDay.Style;

namespace RentDay;

// What you see when you die (Main adds it). The camera punches in on your body and the floor goes neon
// (ui/death.gdshader). Over that, the Esc menu's tape display has stopped: a tracking band rolls down, the time
// you lasted on the floor stays in the corner, and the top left says REWIND, with the restart key. No sound of
// its own. Its beats are in milliseconds of real time after you die (hit stop and slow motion don't stretch
// them), and it never holds you up: R restarts the floor on any frame, as it always has (Main), and the fresh floor
// plays the try back (Rewind).
public partial class DeathScreen : CanvasLayer
{
	public Node2D Body; // you: the zoom and the neon close in on where you lie

	private ShaderMaterial _look;
	private Control _front;
	private string _lasted; // the tape counter, stopped: how long you lasted on the floor
	private double _ms;     // since you died
	private ulong _last;    // the clock at the last frame, in microseconds

	public override void _Ready()
	{
		Layer = 1; // over the floor and the vignette, under the HUD, the Esc menu and the fade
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
		// The real clock (hit stop changes the game's speed mid-frame), at most 0.1 s a frame, so a pause under
		// the Esc menu doesn't skip it ahead.
		ulong now = Time.GetTicksUsec();
		_ms += Mathf.Min((now - _last) / 1000.0, 100.0);
		_last = now;
		float elapsed = (float)_ms;
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_look.SetShaderParameter("amount", Ease(elapsed / 160f));
		_look.SetShaderParameter("flash", Settings.Flashes && elapsed < 50f ? 0.7f * (1f - elapsed / 50f) : 0f);
		_look.SetShaderParameter("body", GetViewport().GetCanvasTransform() * Body.GlobalPosition / size);
		_look.SetShaderParameter("size", size);
		_front.QueueRedraw();
	}

	// The Esc menu's display (Style), stopped: a tracking band rolls down fast, then slowly as on the menu
	// (flashes only); the tape counter; the restart key and REWIND; scanlines over it all.
	private void DrawFront()
	{
		float elapsed = (float)_ms;
		if (Settings.Flashes)
			_front.Band(elapsed < 320f ? Mathf.RoundToInt((H + 40) * elapsed / 320f) - 20 : (int)(elapsed / 38f) % (H + 40) - 20, (ulong)elapsed, elapsed < 320f ? 2.5f : 1f);
		if (elapsed >= 60f)
			Counter(_front, _lasted);
		if (elapsed >= 200f) // its colour split comes in wide and settles, like a tape tracking in; the arrows blink (flashes only)
			Sign(_front, 2 + Mathf.RoundToInt(6f * (1f - Ease((elapsed - 200f) / 150f))), !Settings.Flashes || (int)(elapsed / 500f) % 2 == 0);
		_front.Lines();
	}

	// The tape counter, where the Esc menu has it. The rewind (Rewind) draws these pieces too.
	internal static void Counter(CanvasItem on, string count) => on.Osd(count, W - 16, H - 12, Colors.White, HorizontalAlignment.Right);

	// Top left, where the Esc menu says PAUSE, at twice its size: the restart key (the HUD's keycap) and REWIND ◀◀,
	// its colour split `split` pixels out. Pressed, the key sits down on its shadow.
	internal static void Sign(CanvasItem on, int split, bool arrows, bool pressed = false)
	{
		const int Top = 16;
		const int Baseline = 36; // REWIND's capitals are 20 px tall
		string key = Menu.KeyName("restart", 0);
		float x = 16f;
		if (key != "") // no key: the word alone
		{
			float keyWidth = Mathf.Round(Width(key, SmallFont, 16)) + 4f;
			float down = pressed ? 2f : 0f;
			on.R(x + 2, Top + 2, keyWidth, 20, Ink);
			on.R(x + down, Top + down, keyWidth, 20, Colors.White);
			on.Text(key, x + down + keyWidth / 2f, Top + 15 + down, SmallFont, 16, Ink, HorizontalAlignment.Center);
			x += keyWidth + 8f;
		}
		x = Mathf.Round(x + on.Osd("REWIND", x, Baseline, Colors.White, size: 32, split: split) + 14f);
		if (arrows)
		{
			on.Tri(x, Top + 1, Colors.White, left: true, scale: 2);
			on.Tri(x + 10, Top + 1, Colors.White, left: true, scale: 2);
		}
	}
}
