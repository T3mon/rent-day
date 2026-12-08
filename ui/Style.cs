using System;
using Godot;

namespace RentDay;

// The game's own look and VCR on-screen display pieces, shared by the menus, death screen,
// rewind, HUD, admin panel and the stairs' arrow: its colours, pixel fonts and drawing helpers.
public static class Style
{
	public const int W = 400;
	public const int H = 225;

	public static readonly Color Ink = new("07030f");      // near black: outlines, text on white
	public static readonly Color Soft = new("d8d2e8");     // pale text
	public static readonly Color Dim = new("8f88a6");      // greyed-out text
	public static readonly Color Pink = new("ff2a6d");     // the titles' red-pink fringe, the admin panel's switches
	public static readonly Color Magenta = new("ff2bd6");  // the song playing, the stairs' arrow
	public static readonly Color Cyan = new("2de2e6");     // the titles' cyan fringe, the slow-motion meter
	public static readonly Color Faint = new(1f, 1f, 1f, 0.3f);  // thin lines
	public static readonly Color Track = new(1f, 1f, 1f, 0.2f);  // under a bar, a scrollbar or a song's progress

	// VT323 for most text, Silkscreen for small print, Blox2 for the title; all drawn pixel-sharp.
	public static readonly FontFile OsdFont = PixelFont("res://ui/fonts/VT323-Regular.ttf");
	public static readonly FontFile SmallFont = PixelFont("res://ui/fonts/Silkscreen-Regular.ttf");
	public static readonly FontFile TitleFont = PixelFont("res://ui/Blox2.ttf");

	private static FontFile PixelFont(string path)
	{
		var font = GD.Load<FontFile>(path);
		font.Antialiasing = TextServer.FontAntialiasing.None;
		font.Hinting = TextServer.Hinting.None;
		font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
		return font;
	}

	public static float Width(string text, Font font = null, int size = 16) =>
		(font ?? OsdFont).GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

	// y is the baseline. Returns the width.
	public static float Text(this CanvasItem on, string text, float x, float y, Font font, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		float width = Width(text, font, size);
		float left = align == HorizontalAlignment.Center ? x - width / 2f : align == HorizontalAlignment.Right ? x - width : x;
		on.DrawString(font, new Vector2(Mathf.Round(left), Mathf.Round(y)), text, HorizontalAlignment.Left, -1, size, color);
		return width;
	}

	// Text with the slight red and cyan colour split of an on-screen display, `split` pixels each way.
	public static float Osd(this CanvasItem on, string text, float x, float y, Color color, HorizontalAlignment align = HorizontalAlignment.Left, Font font = null, int size = 16, int split = 1)
	{
		font ??= OsdFont;
		on.Text(text, x - split, y, font, size, Pink, align);
		on.Text(text, x + split, y, font, size, Cyan, align);
		return on.Text(text, x, y, font, size, color, align);
	}

	public static void R(this CanvasItem on, float x, float y, float w, float h, Color color) => on.DrawRect(new Rect2(x, y, w, h), color);

	public static void Outline(this CanvasItem on, float x, float y, float w, float h, Color color)
	{
		on.R(x, y, w, 1, color);
		on.R(x, y + h - 1, w, 1, color);
		on.R(x, y, 1, h, color);
		on.R(x + w - 1, y, 1, h, color);
	}

	// A solid triangle `size` rows tall (scaled by `scale`), pointing right (or left).
	public static void Tri(this CanvasItem on, float x, float y, Color color, bool left = false, int size = 9, int scale = 1)
	{
		for (int row = 0; row < size; row++)
		{
			int length = row <= size / 2 ? row + 1 : size - row;
			on.R(left ? x + scale * (size / 2 + 1 - length) : x, y + scale * row, scale * length, scale, color);
		}
	}

	public static void PauseSign(this CanvasItem on, float x, float y, Color color)
	{
		on.R(x, y, 3, 9, color);
		on.R(x + 5, y, 3, 9, color);
	}

	// The tracking band, from row y down: a light band with streaks, `strength` times as bright and busy.
	public static void Band(this CanvasItem on, int y, ulong now, float strength = 1f)
	{
		for (int row = 0; row < 7; row++)
			on.R(0, y + row, W, 1, new Color(220 / 255f, 220 / 255f, 1f, Math.Min((0.05f + 0.04f * Mathf.Sin(row + now / 90f)) * strength, 1f)));
		uint seed = (uint)(now / 60);
		for (uint streak = 0; streak < 26 * strength; streak++)
		{
			seed = Hash(seed + streak * 7);
			on.R(seed % W, y + (seed >> 8) % 7, 2 + (seed >> 4) % 10, 1, new Color(1f, 1f, 1f, 0.35f));
		}
	}

	// Scanlines: every other row a little darker.
	public static void Lines(this CanvasItem on)
	{
		for (int y = 0; y < H; y += 2)
			on.R(0, y, W, 1, new Color(0f, 0f, 0f, 0.26f));
	}

	// A tape counter: SP h:mm:ss. The death screen's stops at how long you lasted on the floor.
	public static string Timecode(ulong ms)
	{
		ulong sec = ms / 1000;
		return $"SP {sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}";
	}

	// Quick, then settles (used by the death screen and rewind).
	public static float Ease(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp(x, 0f, 1f), 3f);

	public static uint Hash(uint value)
	{
		value = (value ^ 61) ^ (value >> 16);
		value += value << 3;
		value ^= value >> 4;
		value *= 0x27d4eb2d;
		return value ^ (value >> 15);
	}
}
