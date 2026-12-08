using System;
using Godot;

namespace RentDay;

// The game's own look and VCR on-screen display pieces, shared by the menus, death screen, rewind, HUD and admin panel.
public static class Style
{
	public const int W = 400, H = 225;

	public static readonly Color Ink = new("07030f");      // near black: outlines, text on white
	public static readonly Color Soft = new("d8d2e8");     // pale text
	public static readonly Color Dim = new("8f88a6");      // greyed-out text
	public static readonly Color Pink = new("ff2a6d");     // the titles' red-pink fringe, the admin panel's switches
	public static readonly Color Magenta = new("ff2bd6");  // the song playing, the stairs' arrow
	public static readonly Color Cyan = new("2de2e6");     // the titles' cyan fringe, the slow-motion meter
	public static readonly Color Faint = new(1f, 1f, 1f, 0.3f);
	public static readonly Color Track = new(1f, 1f, 1f, 0.2f);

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

	public static float Text(this CanvasItem on, string text, float x, float y, Font font, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		float w = Width(text, font, size);
		float left = align == HorizontalAlignment.Center ? x - w / 2f : align == HorizontalAlignment.Right ? x - w : x;
		on.DrawString(font, new Vector2(Mathf.Round(left), Mathf.Round(y)), text, HorizontalAlignment.Left, -1, size, color);
		return w;
	}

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

	public static void Tri(this CanvasItem on, float x, float y, Color color, bool left = false, int size = 9, int scale = 1)
	{
		for (int r = 0; r < size; r++)
		{
			int len = r <= size / 2 ? r + 1 : size - r;
			on.R(left ? x + scale * (size / 2 + 1 - len) : x, y + scale * r, scale * len, scale, color);
		}
	}

	public static void PauseSign(this CanvasItem on, float x, float y, Color color)
	{
		on.R(x, y, 3, 9, color);
		on.R(x + 5, y, 3, 9, color);
	}

	public static void Band(this CanvasItem on, int y, ulong now, float strength = 1f)
	{
		for (int k = 0; k < 7; k++)
			on.R(0, y + k, W, 1, new Color(220 / 255f, 220 / 255f, 1f, Math.Min((0.05f + 0.04f * Mathf.Sin(k + now / 90f)) * strength, 1f)));
		uint s = (uint)(now / 60);
		for (uint k = 0; k < 26 * strength; k++)
		{
			s = Hash(s + k * 7);
			on.R(s % W, y + (s >> 8) % 7, 2 + (s >> 4) % 10, 1, new Color(1f, 1f, 1f, 0.35f));
		}
	}

	public static void Lines(this CanvasItem on)
	{
		for (int y = 0; y < H; y += 2)
			on.R(0, y, W, 1, new Color(0f, 0f, 0f, 0.26f));
	}

	public static string Timecode(ulong ms)
	{
		ulong sec = ms / 1000;
		return $"SP {sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}";
	}

	public static float Ease(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp(x, 0f, 1f), 3f);

	public static uint Hash(uint n)
	{
		n = (n ^ 61) ^ (n >> 16);
		n += n << 3;
		n ^= n >> 4;
		n *= 0x27d4eb2d;
		return n ^ (n >> 15);
	}
}
