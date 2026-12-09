using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace RentDay;

// Radial skill wheel opened by holding the middle mouse button (`skill_wheel`).
// Reads Player.ActiveSkills dynamically so any newly added or unlocked skill appears automatically,
// and scales its ring radius and card size to fit however many active skills the player has.
public partial class SkillWheel : Control
{
	private readonly record struct WheelLayout(
		int TileSize,
		float RingRadius,
		float BackRadius,
		bool ShowAllNames);

	private const float MinRingRadius = 46f;
	private const float MaxRingRadius = 78f;
	private const float Deadzone = 12f;    // releasing inside this radius cancels without firing a skill
	private const float OpenTime = 0.09f;  // quick snap-open pop animation in seconds

	private static readonly Dictionary<string, Texture2D> IconCache = new();

	private Player _player;
	private bool _open;
	private float _openProgress;
	private Vector2 _center; // wheel center in 400x225 HUD pixels (where the cursor was on press, clamped on-screen)
	private int _hovered = -1;

	public bool IsOpen => _open;
	public int SlotCount => Skills.Count;
	public int CurrentTileSize => ComputeLayout(Skills.Count).TileSize;

	private IReadOnlyList<ActiveSkill> Skills => _player?.ActiveSkills.Where(skill => SkillTree.Allows(skill.Id)).ToList() ?? (IReadOnlyList<ActiveSkill>)Array.Empty<ActiveSkill>(); // only skills switched on in the tree

	public void Bind(Player player) => _player = player;

	public override void _Ready()
	{
		SetAnchorsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public override void _Process(double delta)
	{
		if (_player == null || _player.IsDead || Skills.Count == 0)
		{
			if (_open)
				Close(trigger: false);
			return;
		}

		bool justPressed = Input.IsActionJustPressed("skill_wheel");
		if (justPressed && !_open)
		{
			OpenAt(GetViewport().GetMousePosition());
			return; // avoid closing on the same press in toggle mode
		}

		if (!_open)
			return;

		_openProgress = Mathf.Min(_openProgress + (float)delta / OpenTime, 1f);
		_hovered = HoveredSlot(GetViewport().GetMousePosition());
		if (Input.IsActionJustPressed("shoot") && _hovered >= 0)
			Close(trigger: true);
		else if (Settings.WheelToggle)
		{
			if (justPressed)
				Close(trigger: _hovered >= 0);
			else if (Input.IsActionJustPressed("grab"))
				Close(trigger: false);
		}
		else if (!Input.IsActionPressed("skill_wheel"))
			Close(trigger: _hovered >= 0);
		QueueRedraw();
	}

	// Opens the wheel centered at `screenPos` (exposed for automated tests as well as middle-click).
	public void OpenAt(Vector2 screenPos)
	{
		IReadOnlyList<ActiveSkill> skills = Skills;
		if (skills.Count == 0)
			return;

		WheelLayout layout = ComputeLayout(skills.Count);
		float marginX = Mathf.Min(layout.BackRadius + 12f, Style.W * 0.5f);
		float marginY = Mathf.Min(layout.BackRadius + 6f, Style.H * 0.5f);
		_center = new Vector2(
			Mathf.Clamp(Mathf.Round(screenPos.X), marginX, Style.W - marginX),
			Mathf.Clamp(Mathf.Round(screenPos.Y), marginY, Style.H - marginY));
		_open = true;
		_openProgress = 0f;
		_hovered = -1;
		if (_player != null)
			_player.SkillWheelOpen = true;
		QueueRedraw();
	}

	// Closes the wheel; when `trigger` is true, fires the currently hovered skill.
	public void Close(bool trigger)
	{
		IReadOnlyList<ActiveSkill> skills = Skills;
		int chosen = trigger ? _hovered : -1;
		_open = false;
		_hovered = -1;
		if (_player != null)
			_player.SkillWheelOpen = false;
		if (chosen >= 0 && chosen < skills.Count)
			skills[chosen].Trigger();
		QueueRedraw();
	}

	// Selects a slot by cursor position (used in live play and automated tests).
	public int HoveredSlot(Vector2 cursor)
	{
		IReadOnlyList<ActiveSkill> skills = Skills;
		Vector2 offset = cursor - _center;
		if (offset.Length() < Deadzone || skills.Count == 0)
			return -1;
		if (skills.Count == 1)
			return 0;

		float ringRadius = ComputeLayout(skills.Count).RingRadius;
		int best = -1;
		float bestDistSq = float.MaxValue;
		for (int index = 0; index < skills.Count; index++)
		{
			float distSq = cursor.DistanceSquaredTo(SlotCenter(index, skills.Count, ringRadius));
			if (distSq < bestDistSq)
			{
				bestDistSq = distSq;
				best = index;
			}
		}
		return best;
	}

	// Full-open screen position of slot `index` (exposed for automated layout checks).
	public Vector2 SlotCenterFor(int index)
	{
		IReadOnlyList<ActiveSkill> skills = Skills;
		return SlotCenter(index, skills.Count, ComputeLayout(skills.Count).RingRadius);
	}

	private static WheelLayout ComputeLayout(int count)
	{
		int tileSize = count <= 6 ? 24 : count <= 9 ? 20 : 18;
		bool showAllNames = count <= 9;
		float minChord = count <= 6 ? 48f : count <= 9 ? 46f : 26f;
		float baseRing = count <= 3 ? MinRingRadius : 50f;
		float neededRing = count <= 1 ? baseRing : minChord / (2f * Mathf.Sin(Mathf.Pi / count));
		float ringRadius = Mathf.Clamp(Mathf.Max(baseRing, neededRing), MinRingRadius, MaxRingRadius);
		float backRadius = Mathf.Min(ringRadius + tileSize * 0.5f + 8f, Style.H * 0.5f - 6f);
		return new WheelLayout(tileSize, ringRadius, backRadius, showAllNames);
	}

	private Vector2 SlotCenter(int index, int count, float radius)
	{
		// Start at 12 o'clock (-90 deg) and step evenly clockwise around the wheel.
		float angle = -Mathf.Pi / 2f + Mathf.Tau * index / Mathf.Max(count, 1);
		return (_center + Vector2.FromAngle(angle) * radius).Round();
	}

	private static Texture2D LoadIcon(string iconPath)
	{
		if (string.IsNullOrEmpty(iconPath))
			return null;
		if (!IconCache.TryGetValue(iconPath, out Texture2D icon))
		{
			icon = ResourceLoader.Exists(iconPath) ? GD.Load<Texture2D>(iconPath) : null;
			IconCache[iconPath] = icon;
		}
		return icon;
	}

	public override void _Draw()
	{
		if (!_open || _player == null || _player.IsDead || Skills.Count == 0)
			return;
		DrawWheel();
	}

	private void DrawWheel()
	{
		IReadOnlyList<ActiveSkill> skills = Skills;
		WheelLayout layout = ComputeLayout(skills.Count);
		float pop = 0.72f + 0.28f * Style.Ease(_openProgress);
		float ringRadius = layout.RingRadius * pop;
		float backRadius = layout.BackRadius * pop;
		int tileSize = layout.TileSize;
		int hovered = _hovered >= 0 && _hovered < skills.Count ? _hovered : -1;

		// 1. Dark pixel-stepped backing disc + subtle inner ring so all slots read as one cohesive wheel.
		DrawPixelDisc(_center, Mathf.RoundToInt(backRadius), Style.Ink with { A = 0.62f });
		DrawPixelRing(_center, Mathf.RoundToInt(backRadius), Style.Faint);
		DrawPixelRing(_center, Mathf.RoundToInt(ringRadius), Style.Track);

		// 2. Pixel-stepped spokes from center hub to each slot; hovered spoke lights up in cyan or pink.
		for (int index = 0; index < skills.Count; index++)
		{
			bool isHovered = index == hovered;
			bool ready = skills[index].IsReady();
			Color spoke = isHovered ? (ready ? Style.Cyan : Style.Pink) : Style.Track;
			DrawPixelLine(_center, SlotCenter(index, skills.Count, ringRadius), spoke);
		}

		// 3. Center hub: crisp VCR badge sized to fit any skill name, showing ready/cooldown state or "SKILLS".
		bool hasHover = hovered >= 0;
		bool hubReady = hasHover && skills[hovered].IsReady();
		Color hubFrame = hasHover ? (hubReady ? Style.Cyan : Style.Pink) : Style.Soft;
		float hubW = hasHover ? Mathf.Max(58f, Style.Width(skills[hovered].Name, Style.OsdFont, 16) + 12f) : 48f;
		float hubH = hasHover ? 24f : 15f;
		float hubX = Mathf.Round(_center.X - hubW / 2f);
		float hubY = Mathf.Round(_center.Y - hubH / 2f);
		this.R(hubX + 2, hubY + 2, hubW, hubH, Style.Ink);
		this.R(hubX, hubY, hubW, hubH, hubFrame);
		this.R(hubX + 1, hubY + 1, hubW - 2, hubH - 2, Style.Ink);
		if (hasHover)
		{
			ActiveSkill chosen = skills[hovered];
			this.Osd(chosen.Name, _center.X, hubY + 12f, hubReady ? Colors.White : Style.Dim, HorizontalAlignment.Center, Style.OsdFont, 16, split: 1);
			string status = hubReady ? "READY" : $"{Mathf.CeilToInt(chosen.Wait())}S";
			this.Text(status, _center.X, hubY + 21f, Style.SmallFont, 8, hubReady ? Style.Cyan : Style.Pink, HorizontalAlignment.Center);
		}
		else
		{
			this.Osd("SKILLS", _center.X, hubY + 12f, Style.Soft, HorizontalAlignment.Center, Style.OsdFont, 16, split: 1);
		}

		// 4. Skill cards around the ring: icon, keycap tag, cooldown overlay, and skill name pill.
		int iconSize = 14;
		int iconPad = (tileSize - iconSize) / 2;
		for (int index = 0; index < skills.Count; index++)
		{
			ActiveSkill slot = skills[index];
			Vector2 at = SlotCenter(index, skills.Count, ringRadius);
			bool isHovered = index == hovered;
			bool ready = slot.IsReady();
			float wait = slot.Wait();

			float left = at.X - tileSize / 2f;
			float top = at.Y - tileSize / 2f;
			Color frame = isHovered ? (ready ? Style.Cyan : Style.Pink) : (ready ? Style.Soft : Style.Dim);

			// Drop shadow, outer frame, dark interior, and subtle hover glow.
			this.R(left + 2, top + 2, tileSize, tileSize, Style.Ink);
			this.R(left, top, tileSize, tileSize, frame);
			this.R(left + 1, top + 1, tileSize - 2, tileSize - 2, Style.Ink);
			if (isHovered)
				this.R(left + 1, top + 1, tileSize - 2, tileSize - 2, (ready ? Style.Cyan : Style.Pink) with { A = 0.22f });

			// Centered 14 px native skill icon (or crisp fallback initial if a new skill has no icon yet).
			Texture2D icon = LoadIcon(slot.IconPath);
			if (icon != null)
				DrawTextureRect(icon, new Rect2(left + iconPad, top + iconPad, iconSize, iconSize), false, ready ? Colors.White : Style.Dim);
			else if (!string.IsNullOrEmpty(slot.Name))
				this.Osd(slot.Name[..1], at.X, top + tileSize - 5f, ready ? Colors.White : Style.Dim, HorizontalAlignment.Center, Style.OsdFont, 16, split: 0);

			if (wait > 0f)
			{
				float frac = Mathf.Clamp(wait / Mathf.Max(slot.Cooldown(), 0.01f), 0f, 1f);
				float coverH = Mathf.Round((tileSize - 2) * frac);
				this.R(left + 1, top + 1, tileSize - 2, coverH, Style.Ink with { A = 0.72f });
				string secs = Mathf.CeilToInt(wait).ToString();
				float timerY = top + tileSize - 6f;
				DrawStringOutline(Style.OsdFont, new Vector2(left, timerY), secs, HorizontalAlignment.Center, tileSize, 16, 3, Style.Ink);
				DrawString(Style.OsdFont, new Vector2(left, timerY), secs, HorizontalAlignment.Center, tileSize, 16, Style.Soft);
			}

			// Compact hotkey badge tucked on the top-right corner of the card.
			string key = string.IsNullOrEmpty(slot.Action) ? "" : ShortKey(Menu.KeyName(slot.Action, 0));
			if (key != "")
			{
				float keyW = Mathf.Max(9f, Style.Width(key, Style.SmallFont, 8) + 3f);
				float keyX = Mathf.Round(left + tileSize - keyW + 3f);
				float keyY = top - 4f;
				this.R(keyX + 1, keyY + 1, keyW, 9, Style.Ink);
				this.R(keyX, keyY, keyW, 9, isHovered ? Colors.White : Style.Soft);
				this.Text(key, keyX + keyW / 2f, keyY + 7f, Style.SmallFont, 8, Style.Ink, HorizontalAlignment.Center);
			}

			// Skill name pill directly under every slot (for <= 9 skills, or on the hovered slot when denser).
			if (layout.ShowAllNames || isHovered)
			{
				float nameW = Style.Width(slot.Name, Style.SmallFont, 8) + 6f;
				float nameX = Mathf.Round(at.X - nameW / 2f);
				float nameTop = top + tileSize + 2f;
				Color nameCol = isHovered ? (ready ? Style.Cyan : Style.Pink) : (ready ? Style.Soft : Style.Dim);
				this.R(nameX, nameTop, nameW, 9, Style.Ink with { A = 0.85f });
				this.Text(slot.Name, at.X, nameTop + 7f, Style.SmallFont, 8, nameCol, HorizontalAlignment.Center);
			}
		}
	}

	// Filled pixel-stepped circle using horizontal 1 px scanlines (matches 400x225 grid with zero vector blur).
	private void DrawPixelDisc(Vector2 center, int radius, Color color)
	{
		int cx = Mathf.RoundToInt(center.X);
		int cy = Mathf.RoundToInt(center.Y);
		int rSq = radius * radius;
		for (int dy = -radius; dy <= radius; dy++)
		{
			int half = Mathf.FloorToInt(Mathf.Sqrt(Mathf.Max(0, rSq - dy * dy)));
			if (half > 0)
				this.R(cx - half, cy + dy, half * 2, 1, color);
		}
	}

	// 1 px stepped circle outline (midpoint pixels, crisp at 400x225).
	private void DrawPixelRing(Vector2 center, int radius, Color color)
	{
		int cx = Mathf.RoundToInt(center.X);
		int cy = Mathf.RoundToInt(center.Y);
		int x = radius;
		int y = 0;
		int err = 1 - x;
		while (x >= y)
		{
			PlotRingOctants(cx, cy, x, y, color);
			y++;
			if (err < 0)
			{
				err += 2 * y + 1;
			}
			else
			{
				x--;
				err += 2 * (y - x) + 1;
			}
		}
	}

	private void PlotRingOctants(int cx, int cy, int x, int y, Color color)
	{
		this.R(cx + x, cy + y, 1, 1, color);
		this.R(cx + y, cy + x, 1, 1, color);
		this.R(cx - y, cy + x, 1, 1, color);
		this.R(cx - x, cy + y, 1, 1, color);
		this.R(cx - x, cy - y, 1, 1, color);
		this.R(cx - y, cy - x, 1, 1, color);
		this.R(cx + y, cy - x, 1, 1, color);
		this.R(cx + x, cy - y, 1, 1, color);
	}

	// 1 px Bresenham line between two integer HUD coordinates.
	private void DrawPixelLine(Vector2 from, Vector2 to, Color color)
	{
		int x0 = Mathf.RoundToInt(from.X);
		int y0 = Mathf.RoundToInt(from.Y);
		int x1 = Mathf.RoundToInt(to.X);
		int y1 = Mathf.RoundToInt(to.Y);
		int dx = Mathf.Abs(x1 - x0);
		int dy = Mathf.Abs(y1 - y0);
		int sx = x0 < x1 ? 1 : -1;
		int sy = y0 < y1 ? 1 : -1;
		int err = dx - dy;

		while (true)
		{
			this.R(x0, y0, 1, 1, color);
			if (x0 == x1 && y0 == y1)
				break;
			int e2 = 2 * err;
			if (e2 > -dy)
			{
				err -= dy;
				x0 += sx;
			}
			if (e2 < dx)
			{
				err += dx;
				y0 += sy;
			}
		}
	}

	private static string ShortKey(string key) => key switch
	{
		"SPACE" => "SPC",
		"LEFT" => "LMB",
		"RIGHT" => "RMB",
		"MIDDLE" => "MMB",
		"MOUSE 3" => "MMB",
		"ESCAPE" => "ESC",
		_ when key.StartsWith("MOUSE ") => "M" + key[6..],
		_ => key.Length > 4 ? key[..4] : key,
	};
}
