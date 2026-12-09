using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static RentDay.Style;

namespace RentDay;

// Interactive color-coded visual Keymap & remapper (Ctrl in a floor, KEYMAP in Skills, or Settings -> Controls).
// Modular and expandable: add a new KeyAction to KeyActions (or a new KeyGroup to KeyGroups) and it automatically
// appears in its color-coded card (scrolling if a group grows past 6 rows), lights up its bound key(s) on the
// keyboard/mouse diagram, shows its description in the footer, and supports 2-slot keyboard & mouse remapping.
public partial class Menu
{
	public record KeyGroup(string Id, string Title, Color Accent);
	public record KeyAction(string GroupId, string Action, string Label, string ShortLabel, string Description, bool Locked = false);

	private static readonly Color KeyViolet = new("b478ff");
	private static readonly Color KeyIdleFill = new("130f20");
	private static readonly Color KeyIdleBorder = new("2c2440");
	private static readonly Color KeyIdleText = new("6d6685");

	// Modular category definitions: SKILLS is Cyan (matching the skill tree), yellow stays only for "not made yet".
	public static readonly KeyGroup[] KeyGroups =
	{
		new("move", "MOVE", Soft),
		new("combat", "COMBAT", Pink),
		new("skills", "SKILLS", Cyan),
		new("game", "GAME", KeyViolet),
	};

	// Single source of truth for all bindable actions (shared by both Settings -> Controls and Visual Keymap).
	public static readonly KeyAction[] KeyActions =
	{
		// MOVE
		new("move", "move_up", "MOVE UP", "UP", "Walk toward the top of the room."),
		new("move", "move_down", "MOVE DOWN", "DOWN", "Walk toward the bottom of the room."),
		new("move", "move_left", "MOVE LEFT", "LEFT", "Walk toward the left side of the room."),
		new("move", "move_right", "MOVE RIGHT", "RIGHT", "Walk toward the right side of the room."),
		new("move", "look", "LOOK AHEAD", "LOOK", "Shows more of the floor the way you aim."),

		// COMBAT
		new("combat", "shoot", "SHOOT, SWING", "SHOOT", "Fire your gun or swing your melee weapon."),
		new("combat", "grab", "GRAB, THROW", "GRAB", "Pick up a weapon on the floor, or throw yours."),
		new("combat", "execute", "EXECUTE", "EXEC", "Finish off an enemy who's knocked down."),
		new("combat", "shield", "HUMAN SHIELD", "HUMAN SHIELD", "Pick up a downed enemy and hold him in front of you as cover."),

		// SKILLS (descriptions read live from SkillTree so the two pages never drift apart)
		new("skills", "dash", "DASH", "DASH", null),
		new("skills", "blink", "BLINK", "BLINK", null),
		new("skills", "decoy", "DECOY", "DECOY", null),
		new("skills", "barrier", "BARRIER", "BARRIER", null),
		new("skills", "slow_motion", "SLOW MOTION", "SLOW MO", null),
		new("skills", "skill_wheel", "SKILL WHEEL", "SKILL WHEEL", "Opens a radial wheel to trigger any active skill."),

		// GAME
		new("game", "skill_tree", "SKILL TREE", "SKILL TREE", "Open the skills page to switch skills on or off."),
		new("game", "keymap", "KEYMAP", "KEYMAP", "Open this color-coded map of every key and mouse button."),
		new("game", "restart", "RESTART FLOOR", "RESTART", "Instantly retry the current floor from the start."),
		new("game", "next_song", "SONG SKIP", "SONG SKIP", "Skip straight to the next track on the floor."),
		new("game", "ui_cancel", "MENU", "MENU", "Pause the floor and open the Esc menu.", Locked: true),
	};

	// Controls tab rows built directly from KeyGroups + KeyActions (same file to guarantee static init order).
	private static readonly (string Group, string Label, string Action)[] Keys = BuildKeysList();
	private static readonly (string Label, string Action)[] KeyRows = Keys.Where(entry => entry.Group == null).Select(entry => (entry.Label, entry.Action)).ToArray();

	private static (string Group, string Label, string Action)[] BuildKeysList()
	{
		var list = new List<(string, string, string)>();
		foreach (KeyGroup group in KeyGroups)
		{
			list.Add((group.Title, null, null));
			foreach (KeyAction action in KeyActions)
			{
				if (action.GroupId == group.Id)
					list.Add((null, action.Label, action.Action));
			}
		}
		list.Add((null, "RESET TO DEFAULT KEYS", ""));
		return list.ToArray();
	}

	private readonly record struct VisualKey(string Label, Key Keycode, MouseButton Mouse, Rect2 Rect);

	// 65% compact ANSI keyboard + mouse layout fitted pixel-perfectly to 400 x 225.
	private static readonly VisualKey[] BoardKeys = BuildBoardKeys();

	private static VisualKey[] BuildBoardKeys()
	{
		var keys = new List<VisualKey>();
		void AddRow(float y, (string Label, Key Code, float W)[] row)
		{
			float x = 7;
			foreach (var (label, code, w) in row)
			{
				keys.Add(new VisualKey(label, code, MouseButton.None, new Rect2(x, y, w, 15)));
				x += w + 2;
			}
		}

		AddRow(107, new[]
		{
			("ESC", Key.Escape, 24f), ("1", Key.Key1, 19f), ("2", Key.Key2, 19f), ("3", Key.Key3, 19f),
			("4", Key.Key4, 19f), ("5", Key.Key5, 19f), ("6", Key.Key6, 19f), ("7", Key.Key7, 19f),
			("8", Key.Key8, 19f), ("9", Key.Key9, 19f), ("0", Key.Key0, 19f), ("-", Key.Minus, 19f),
			("=", Key.Equal, 19f), ("BKSP", Key.Backspace, 41f),
		});
		AddRow(124, new[]
		{
			("TAB", Key.Tab, 30f), ("Q", Key.Q, 19f), ("W", Key.W, 19f), ("E", Key.E, 19f),
			("R", Key.R, 19f), ("T", Key.T, 19f), ("Y", Key.Y, 19f), ("U", Key.U, 19f),
			("I", Key.I, 19f), ("O", Key.O, 19f), ("P", Key.P, 19f), ("[", Key.Bracketleft, 19f),
			("]", Key.Bracketright, 19f), ("\\", Key.Backslash, 35f),
		});
		AddRow(141, new[]
		{
			("CAPS", Key.Capslock, 36f), ("A", Key.A, 19f), ("S", Key.S, 19f), ("D", Key.D, 19f),
			("F", Key.F, 19f), ("G", Key.G, 19f), ("H", Key.H, 19f), ("J", Key.J, 19f),
			("K", Key.K, 19f), ("L", Key.L, 19f), (";", Key.Semicolon, 19f), ("'", Key.Apostrophe, 19f),
			("ENT", Key.Enter, 50f),
		});
		AddRow(158, new[]
		{
			("SHFT", Key.Shift, 46f), ("Z", Key.Z, 19f), ("X", Key.X, 19f), ("C", Key.C, 19f),
			("V", Key.V, 19f), ("B", Key.B, 19f), ("N", Key.N, 19f), ("M", Key.M, 19f),
			(",", Key.Comma, 19f), (".", Key.Period, 19f), ("/", Key.Slash, 19f), ("^", Key.Up, 19f),
			("SHFT", Key.Shift, 40f),
		});
		AddRow(175, new[]
		{
			("CTRL", Key.Ctrl, 32f), ("ALT", Key.Alt, 28f), ("SPACE", Key.Space, 124f),
			("ALT", Key.Alt, 28f), ("<", Key.Left, 19f), ("v", Key.Down, 19f),
			(">", Key.Right, 19f), ("CTRL", Key.Ctrl, 36f),
		});

		// Interactive Mouse buttons on the right (x = 336..392, y = 109..183)
		keys.Add(new VisualKey("LMB", Key.None, MouseButton.Left, new Rect2(342, 111, 18, 30)));
		keys.Add(new VisualKey("MMB", Key.None, MouseButton.Middle, new Rect2(361, 115, 8, 21)));
		keys.Add(new VisualKey("RMB", Key.None, MouseButton.Right, new Rect2(370, 111, 18, 30)));
		keys.Add(new VisualKey("M4", Key.None, MouseButton.Xbutton1, new Rect2(336, 143, 5, 11)));
		keys.Add(new VisualKey("M5", Key.None, MouseButton.Xbutton2, new Rect2(336, 156, 5, 11)));
		return keys.ToArray();
	}

	// Opens straight on the KEYMAP page; closing it goes back to the game.
	public bool StartOnKeymap;

	private const int KeymapHitAction = 100; // Index = KeymapHitAction + actionIndex
	private const int KeymapHitFilter = 200; // Index = KeymapHitFilter + groupIndex (-1 = ALL -> 199)
	private const int KeymapHitBoard = 300;  // Index = KeymapHitBoard + boardKeyIndex
	private const int KeymapHitReset = -3;
	private const int KeymapHitOpenFromSkills = -4;
	private const int KeymapHitOpenFromControls = -5;
	private const int KeymapHitSlot0 = -6;
	private const int KeymapHitSlot1 = -7;
	private const int KeymapVisibleRows = 6; // cards scroll cleanly whenever a group has more than 6 actions

	private int _keymapFilter = -1; // -1 = ALL, 0..KeyGroups.Length-1 = focused category
	private string _keymapAction;   // currently highlighted/selected action id
	private int _keymapSlot;        // 0 = primary key, 1 = secondary (alt) key (changed with Left/Right or clicking slot pills)
	private int _keymapHoverBoard = -1; // hovered index in BoardKeys
	private string _keymapRebind;   // non-null while waiting for a new key/mouse button for this action
	private int _keymapRebindSlot;  // slot being rebound
	private readonly int[] _keymapCardScroll = new int[KeyGroups.Length];
	private readonly Rect2[] _keymapCardRects = new Rect2[KeyGroups.Length];

	public void OpenKeymap(string focusAction = null)
	{
		_keymapFilter = -1;
		_keymapSlot = 0;
		_keymapHoverBoard = -1;
		_keymapRebind = null;
		_keymapAction = focusAction ?? KeyActions[0].Action;
		Array.Clear(_keymapCardScroll, 0, _keymapCardScroll.Length);
		EnsureSelectedCardRowVisible();
		Go(View.Keymap);
	}

	// Returns every KeyAction belonging to a group (used by both drawing and tests to verify no action is ever dropped).
	internal static KeyAction[] GroupActions(string groupId) =>
		KeyActions.Where(a => a.GroupId == groupId).ToArray();

	// Skills pull their description straight from SkillTree so the two pages can never drift apart.
	internal static string Describe(KeyAction action) =>
		SkillTree.Nodes.FirstOrDefault(n => n.Id == action.Action)?.Text ?? action.Description;

	// A skill switched off on the skill tree: its key does nothing, so the map shows it dimmed with OFF.
	private static bool SkillOff(KeyAction action) => action != null && !SkillTree.Allows(action.Action);

	private static KeyGroup GroupOf(string groupId) =>
		KeyGroups.FirstOrDefault(g => g.Id == groupId) ?? KeyGroups[0];

	private static KeyAction ActionById(string action) =>
		KeyActions.FirstOrDefault(a => a.Action == action);

	private static InputEvent Probe(VisualKey vk) => vk.Mouse != MouseButton.None
		? new InputEventMouseButton { ButtonIndex = vk.Mouse }
		: new InputEventKey { Keycode = vk.Keycode };

	// Finds which KeyAction currently owns a given visual keyboard key or mouse button.
	private static KeyAction OwnerOf(VisualKey vk)
	{
		InputEvent probe = Probe(vk);
		foreach (KeyAction action in KeyActions)
		{
			if (Settings.KeysOf(action.Action).Any(bound => Settings.Same(bound, probe)))
				return action;
		}
		return null;
	}

	private static bool ActionUsesKey(string actionId, VisualKey vk)
	{
		if (string.IsNullOrEmpty(actionId))
			return false;
		InputEvent probe = Probe(vk);
		return Settings.KeysOf(actionId).Any(bound => Settings.Same(bound, probe));
	}

	private static string CompactKeyName(string action, int slot = 0)
	{
		string raw = KeyName(action, slot);
		return raw switch
		{
			"SPACE" => "SPC",
			"SHIFT" => "SHFT",
			"BACKSPACE" => "BKSP",
			"" => slot == 0 ? "--" : "+",
			_ => raw.Length > 4 ? raw[..4] : raw,
		};
	}

	private static int SlotOfKey(string actionId, VisualKey vk)
	{
		InputEvent probe = Probe(vk);
		List<InputEvent> keys = Settings.KeysOf(actionId);
		for (int i = 0; i < keys.Count; i++)
		{
			if (Settings.Same(keys[i], probe))
				return i;
		}
		return 0;
	}

	private void EnsureSelectedCardRowVisible()
	{
		KeyAction active = ActionById(_keymapAction);
		if (active == null)
			return;
		int g = Array.FindIndex(KeyGroups, grp => grp.Id == active.GroupId);
		if (g < 0)
			return;
		KeyAction[] items = GroupActions(active.GroupId);
		int rowIdx = Array.FindIndex(items, a => a.Action == active.Action);
		if (rowIdx < 0)
			return;
		int maxScroll = Math.Max(0, items.Length - KeymapVisibleRows);
		_keymapCardScroll[g] = Math.Clamp(_keymapCardScroll[g], 0, maxScroll);
		if (rowIdx < _keymapCardScroll[g])
			_keymapCardScroll[g] = rowIdx;
		else if (rowIdx >= _keymapCardScroll[g] + KeymapVisibleRows)
			_keymapCardScroll[g] = rowIdx - KeymapVisibleRows + 1;
	}

	private void DrawKeymap(ulong now)
	{
		this.R(0, 0, W, H, Ink);
		this.Osd("KEYMAP", 6, 15, Colors.White);

		// Category filter pills in the top header
		float fx = 64;
		DrawFilterPill("ALL", -1, Colors.White, ref fx);
		for (int g = 0; g < KeyGroups.Length; g++)
			DrawFilterPill(KeyGroups[g].Title, g, KeyGroups[g].Accent, ref fx);

		// Reset button on the top-right
		const float resetW = 38;
		float resetX = W - 6 - resetW;
		bool resetHover = _sel == KeymapHitReset;
		this.R(resetX, 4, resetW, 11, resetHover ? Pink : KeyIdleFill);
		this.Outline(resetX, 4, resetW, 11, resetHover ? Colors.White : Pink with { A = 0.7f });
		this.Text("RESET", resetX + resetW / 2f, 12, SmallFont, 8, resetHover ? Ink : Pink, HorizontalAlignment.Center);
		_hits.Add((new Rect2(resetX, 4, resetW, 11), KeymapHitReset, -1, -1));

		// Top half: modular color-coded category cards (scroll cleanly if any group exceeds 6 rows)
		DrawKeymapCards(now);

		// Bottom half: interactive keyboard + mouse diagram
		DrawKeyboardAndMouse(now);

		// Bottom 2-line status bar (selected action, 1:/2: slots, plain-English description, and hints)
		DrawKeymapFooter(now);
	}

	private void DrawFilterPill(string label, int filterIndex, Color accent, ref float x)
	{
		float w = Width(label, SmallFont, 8) + 8;
		bool active = _keymapFilter == filterIndex;
		this.R(x, 4, w, 11, active ? accent : KeyIdleFill);
		this.Outline(x, 4, w, 11, active ? Colors.White : accent with { A = 0.55f });
		this.Text(label, x + w / 2f, 12, SmallFont, 8, active ? Ink : accent, HorizontalAlignment.Center);
		_hits.Add((new Rect2(x, 4, w, 11), KeymapHitFilter + filterIndex, -1, -1));
		x += w + 3;
	}

	private void DrawKeymapCards(ulong now)
	{
		int groupCount = KeyGroups.Length;
		const float totalW = 392f, gap = 2f, top = 19f, cardH = 84f;
		float cardW = Mathf.Floor((totalW - (groupCount - 1) * gap) / groupCount);
		float startX = 4f;

		for (int g = 0; g < groupCount; g++)
		{
			KeyGroup group = KeyGroups[g];
			float cx = startX + g * (cardW + gap);
			_keymapCardRects[g] = new Rect2(cx, top, cardW, cardH);
			bool dimmed = _keymapFilter >= 0 && _keymapFilter != g;
			Color accent = dimmed ? group.Accent with { A = 0.30f } : group.Accent;

			this.R(cx, top, cardW, cardH, PanelFill);
			this.R(cx, top, cardW, 10, accent);
			this.Text(group.Title, cx + cardW / 2f, top + 8, SmallFont, 8, Ink, HorizontalAlignment.Center);
			this.Outline(cx, top, cardW, cardH, dimmed ? KeyIdleBorder : group.Accent with { A = 0.72f });

			// Collect indices in KeyActions for this group so scrolling stays modular for any number of rows
			var indices = new List<int>();
			for (int i = 0; i < KeyActions.Length; i++)
			{
				if (KeyActions[i].GroupId == group.Id)
					indices.Add(i);
			}

			int maxScroll = Math.Max(0, indices.Count - KeymapVisibleRows);
			_keymapCardScroll[g] = Math.Clamp(_keymapCardScroll[g], 0, maxScroll);
			int scroll = _keymapCardScroll[g];
			int shown = Math.Min(KeymapVisibleRows, indices.Count - scroll);

			for (int row = 0; row < shown; row++)
			{
				int actionIndex = indices[scroll + row];
				KeyAction item = KeyActions[actionIndex];
				float ry = top + 11 + row * 12f;

				bool rebindingThis = _keymapRebind == item.Action;
				bool selected = _keymapAction == item.Action;
				bool off = SkillOff(item);
				Color rowBg = rebindingThis
					? (now / 160 % 2 == 0 ? group.Accent with { A = 0.55f } : group.Accent with { A = 0.25f })
					: selected
						? group.Accent with { A = 0.28f }
						: group.Accent with { A = row % 2 == 0 ? 0.08f : 0.02f };
				this.R(cx + 1, ry, cardW - 2, 11, dimmed && !selected ? PanelFill : rowBg);
				if (selected || rebindingThis)
					this.R(cx + 1, ry, 2, 11, Colors.White);

				// Mini color-coded keycap badge on the left of the row (only show "..." when rebinding slot 0)
				bool rebindingPrimary = rebindingThis && _keymapRebindSlot == 0;
				string badge = rebindingPrimary ? "..." : CompactKeyName(item.Action);
				const float badgeW = 24f;
				Color badgeFill = rebindingPrimary ? Colors.White : selected && !off ? group.Accent : accent with { A = dimmed || off ? 0.25f : 0.85f };
				this.R(cx + 2, ry + 1, badgeW, 9, badgeFill);
				this.Text(badge, cx + 2 + badgeW / 2f, ry + 8, SmallFont, 8, Ink, HorizontalAlignment.Center);

				// Action label with comfortable breathing room from the right card border
				Color labelColor = rebindingThis || selected ? Colors.White : dimmed || off ? Dim with { A = 0.45f } : Soft;
				this.Text(item.ShortLabel, cx + 28, ry + 8, SmallFont, 8, labelColor);
				if (off)
					this.Text("OFF", cx + cardW - 5, ry + 8, SmallFont, 8, Dim, HorizontalAlignment.Right);

				_hits.Add((new Rect2(cx + 1, ry, cardW - 2, 12), KeymapHitAction + actionIndex, -1, -1));
			}

			// Scrollbar indicator if a group grows past 6 rows
			if (maxScroll > 0)
			{
				const float trackH = 70f;
				float thumbH = Math.Max(12f, trackH * KeymapVisibleRows / indices.Count);
				float thumbY = top + 12 + (trackH - thumbH) * scroll / maxScroll;
				this.R(cx + cardW - 3, top + 12, 2, trackH, Track);
				this.R(cx + cardW - 3, thumbY, 2, thumbH, accent);
			}
		}
	}

	private void DrawKeyboardAndMouse(ulong now)
	{
		// Mouse silhouette behind the mouse buttons (x = 340..389, y = 109..184)
		this.R(363, 105, 3, 5, KeyIdleBorder); // cable stub
		this.R(341, 109, 48, 75, KeyIdleFill);
		this.Outline(341, 109, 48, 75, KeyIdleBorder);
		this.R(342, 142, 46, 1, KeyIdleBorder); // palm divider
		this.Text("MOUSE", 365, 192, SmallFont, 8, Dim, HorizontalAlignment.Center);

		for (int i = 0; i < BoardKeys.Length; i++)
		{
			VisualKey vk = BoardKeys[i];
			KeyAction owner = OwnerOf(vk);
			KeyGroup ownerGroup = owner != null ? GroupOf(owner.GroupId) : null;
			int ownerGroupIdx = ownerGroup != null ? Array.IndexOf(KeyGroups, ownerGroup) : -1;
			bool filterDim = _keymapFilter >= 0 && ownerGroupIdx != _keymapFilter;

			bool matchesSelected = ActionUsesKey(_keymapAction, vk);
			bool hovered = _keymapHoverBoard == i;
			bool rebindingMatch = _keymapRebind != null && ActionUsesKey(_keymapRebind, vk);

			Color fill;
			Color border;
			Color text;

			if (rebindingMatch)
			{
				bool pulse = now / 150 % 2 == 0;
				fill = pulse ? Colors.White : (ownerGroup?.Accent ?? Cyan);
				border = Colors.White;
				text = Ink;
			}
			else if (ownerGroup != null && !filterDim && SkillOff(owner) && !matchesSelected && !hovered)
			{
				fill = ownerGroup.Accent with { A = 0.06f };
				border = ownerGroup.Accent with { A = 0.35f };
				text = KeyIdleText;
			}
			else if (ownerGroup != null && !filterDim)
			{
				Color acc = ownerGroup.Accent;
				fill = (matchesSelected || hovered) ? acc with { A = 0.78f } : acc with { A = 0.24f };
				border = (matchesSelected || hovered) ? Colors.White : acc;
				text = (matchesSelected || hovered) ? Ink : Colors.White;
			}
			else
			{
				fill = hovered ? new Color("251d3a") : KeyIdleFill;
				border = hovered ? Soft : KeyIdleBorder;
				text = hovered ? Colors.White : KeyIdleText;
			}

			Rect2 r = vk.Rect;
			this.R(r.Position.X, r.Position.Y + r.Size.Y, r.Size.X, 1, Ink);
			this.R(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, fill);
			this.Outline(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, border);

			string capLabel = vk.Mouse switch
			{
				MouseButton.Left => "L",
				MouseButton.Right => "R",
				MouseButton.Middle => "M",
				MouseButton.Xbutton1 => "",
				MouseButton.Xbutton2 => "",
				_ => vk.Label,
			};
			if (capLabel.Length > 0)
			{
				float textY = r.Position.Y + Mathf.Round(r.Size.Y / 2f) + 3f;
				this.Text(capLabel, r.Position.X + r.Size.X / 2f, textY, SmallFont, 8, text, HorizontalAlignment.Center);
			}

			_hits.Add((r, KeymapHitBoard + i, -1, -1));
		}
	}

	private void DrawKeymapFooter(ulong now)
	{
		const float barY = 196f;
		if (_keymapRebind != null)
		{
			KeyAction target = ActionById(_keymapRebind);
			KeyGroup grp = target != null ? GroupOf(target.GroupId) : KeyGroups[0];
			string slotTag = _keymapRebindSlot == 1 ? " (2ND KEY)" : "";
			this.R(0, barY, W, H - barY, grp.Accent with { A = now / 200 % 2 == 0 ? 0.32f : 0.18f });
			this.Text($"PRESS A KEY OR CLICK A KEYCAP FOR {target?.Label ?? _keymapRebind}{slotTag}", W / 2f, 207, SmallFont, 8, Colors.White, HorizontalAlignment.Center);
			this.Text(target != null ? Describe(target) : "ESC CANCELS", W / 2f, 220, SmallFont, 8, Soft, HorizontalAlignment.Center);
			return;
		}

		this.R(0, barY, W, H - barY, PanelFill);
		this.R(0, barY, W, 1, KeyIdleBorder);

		KeyAction active = ActionById(_keymapAction);
		if (_keymapHoverBoard >= 0 && _keymapHoverBoard < BoardKeys.Length && OwnerOf(BoardKeys[_keymapHoverBoard]) == null)
		{
			VisualKey vk = BoardKeys[_keymapHoverBoard];
			this.Text($"[{vk.Label}]  UNBOUND", 8, 207, SmallFont, 8, Soft);
			this.Text("Pick an action above to bind this key.", 8, 220, SmallFont, 8, Dim);
		}
		else if (active != null)
		{
			KeyGroup grp = GroupOf(active.GroupId);
			float x = 8f;
			x += this.Text(active.Label, x, 207, SmallFont, 8, grp.Accent) + 8f;
			if (active.Locked)
			{
				this.Text("LOCKED TO ESC", x, 207, SmallFont, 8, Dim);
			}
			else
			{
				DrawFooterSlot("1", CompactKeyName(active.Action, 0), KeymapHitSlot0, 0, grp.Accent, ref x);
				x += 5f;
				DrawFooterSlot("2", CompactKeyName(active.Action, 1), KeymapHitSlot1, 1, grp.Accent, ref x);
				if (SkillOff(active))
					this.Text("OFF", x + 8f, 207, SmallFont, 8, Dim); // short: the close hints share this line
			}
			this.Text(Describe(active), 8, 220, SmallFont, 8, Soft);
		}
		else
		{
			this.Text("CLICK ANY ACTION OR KEY TO REBIND", 8, 207, SmallFont, 8, Soft);
		}

		this.Text($"1-{KeyGroups.Length + 1} FILTER   {CompactKeyName("keymap")}/ESC CLOSE", W - 8, 207, SmallFont, 8, Dim, HorizontalAlignment.Right);
	}

	private void DrawFooterSlot(string slotNum, string keyText, int hitIndex, int slot, Color accent, ref float x)
	{
		x += this.Text(slotNum + ":", x, 207, SmallFont, 8, Dim) + 2f;
		float pillW = Mathf.Max(18f, Width(keyText, SmallFont, 8) + 8f);
		bool hovered = _sel == hitIndex;
		bool focused = _keymapSlot == slot;
		bool empty = keyText == "+";
		this.R(x, 198, pillW, 11, hovered ? accent : empty ? KeyIdleFill : accent with { A = focused ? 0.34f : 0.18f });
		this.Outline(x, 198, pillW, 11, hovered || focused ? Colors.White : empty ? KeyIdleBorder : accent);
		this.Text(keyText, x + pillW / 2f, 206, SmallFont, 8, hovered ? Ink : empty ? Dim : Colors.White, HorizontalAlignment.Center);
		_hits.Add((new Rect2(x, 198, pillW, 11), hitIndex, -1, -1));
		x += pillW;
	}

	private void HandleKeymapHover(int hitIndex)
	{
		_sel = hitIndex;
		if (hitIndex == KeymapHitSlot0)
			_keymapSlot = 0;
		else if (hitIndex == KeymapHitSlot1)
			_keymapSlot = 1;

		if (hitIndex >= KeymapHitBoard && hitIndex < KeymapHitBoard + BoardKeys.Length)
		{
			_keymapHoverBoard = hitIndex - KeymapHitBoard;
			if (OwnerOf(BoardKeys[_keymapHoverBoard]) is { } owner)
			{
				_keymapAction = owner.Action;
				_keymapSlot = Math.Clamp(SlotOfKey(owner.Action, BoardKeys[_keymapHoverBoard]), 0, 1);
				EnsureSelectedCardRowVisible();
			}
		}
		else
		{
			_keymapHoverBoard = -1;
			if (hitIndex >= KeymapHitAction && hitIndex < KeymapHitAction + KeyActions.Length)
				_keymapAction = KeyActions[hitIndex - KeymapHitAction].Action;
		}
	}

	private void HandleKeymapScroll(Vector2 pos, int dir)
	{
		for (int g = 0; g < KeyGroups.Length; g++)
		{
			if (!_keymapCardRects[g].HasPoint(pos))
				continue;
			int maxScroll = Math.Max(0, GroupActions(KeyGroups[g].Id).Length - KeymapVisibleRows);
			_keymapCardScroll[g] = Math.Clamp(_keymapCardScroll[g] + dir, 0, maxScroll);
			return;
		}
	}

	private void HandleKeymapClick(int hitIndex)
	{
		if (_keymapRebind != null)
		{
			if (hitIndex >= KeymapHitBoard && hitIndex < KeymapHitBoard + BoardKeys.Length)
				ApplyKeymapBind(Probe(BoardKeys[hitIndex - KeymapHitBoard]));
			return;
		}

		if (hitIndex == KeymapHitReset)
		{
			Ask("RESET EVERY KEY?", "BACK TO THE KEYS THE GAME CAME WITH", () =>
			{
				Settings.ResetKeys();
				Back();
			});
			return;
		}

		if (hitIndex >= KeymapHitFilter - 1 && hitIndex < KeymapHitFilter + KeyGroups.Length)
		{
			int picked = hitIndex - KeymapHitFilter;
			SetKeymapFilter(_keymapFilter == picked ? -1 : picked);
			return;
		}

		if (hitIndex == KeymapHitSlot0 || hitIndex == KeymapHitSlot1)
		{
			if (ActionById(_keymapAction) is { } active)
				StartKeymapRebind(active, hitIndex == KeymapHitSlot1 ? 1 : 0);
			return;
		}

		if (hitIndex >= KeymapHitAction && hitIndex < KeymapHitAction + KeyActions.Length)
		{
			StartKeymapRebind(KeyActions[hitIndex - KeymapHitAction], 0);
			return;
		}

		if (hitIndex >= KeymapHitBoard && hitIndex < KeymapHitBoard + BoardKeys.Length)
		{
			VisualKey vk = BoardKeys[hitIndex - KeymapHitBoard];
			if (OwnerOf(vk) is { } owner)
				StartKeymapRebind(owner, SlotOfKey(owner.Action, vk));
			else
				Toast($"{vk.Label} IS UNBOUND — PICK AN ACTION ABOVE");
		}
	}

	private void SetKeymapFilter(int filter)
	{
		_keymapFilter = filter;
		if (filter >= 0)
		{
			string groupId = KeyGroups[filter].Id;
			if (ActionById(_keymapAction)?.GroupId != groupId)
			{
				KeyAction first = KeyActions.FirstOrDefault(a => a.GroupId == groupId);
				if (first != null)
					_keymapAction = first.Action;
			}
			EnsureSelectedCardRowVisible();
		}
	}

	private void StartKeymapRebind(KeyAction action, int slot = 0)
	{
		_keymapAction = action.Action;
		_keymapSlot = Math.Clamp(slot, 0, 1);
		EnsureSelectedCardRowVisible();
		if (action.Locked)
		{
			Toast("MENU IS ALWAYS ESC");
			return;
		}
		_keymapRebind = action.Action;
		_keymapRebindSlot = _keymapSlot;
	}

	private void ApplyKeymapBind(InputEvent key)
	{
		string action = _keymapRebind;
		int slot = _keymapRebindSlot;
		_keymapRebind = null;
		if (string.IsNullOrEmpty(action))
			return;
		if (key is InputEventKey { Keycode: Key.Escape })
			return;

		KeyAction conflict = KeyActions.FirstOrDefault(row =>
			row.Action != action && Settings.KeysOf(row.Action).Any(bound => Settings.Same(bound, key)));
		if (conflict == null)
		{
			Settings.Bind(action, slot, key);
		}
		else if (conflict.Locked)
		{
			Toast($"{KeyLabel(key)} IS LOCKED TO {conflict.Label}");
		}
		else
		{
			Ask($"{KeyLabel(key)} IS ALREADY {conflict.Label}", "USE IT HERE INSTEAD?", () =>
			{
				Settings.Bind(action, slot, key, conflict.Action);
				Back();
			});
		}
	}

	private bool HandleKeymapKey(InputEvent e)
	{
		if (_keymapRebind != null)
		{
			if (e.IsActionPressed("ui_cancel"))
				_keymapRebind = null;
			else if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode != Key.None)
				ApplyKeymapBind(new InputEventKey { Keycode = key.Keycode });
			return true;
		}

		if (e.IsActionPressed("keymap") || e.IsActionPressed("ui_cancel"))
		{
			Back();
			return true;
		}

		if (e is InputEventKey { Pressed: true, Echo: false } numKey)
		{
			int digit = (int)numKey.Keycode - (int)Key.Key1;
			if (digit >= 0 && digit <= KeyGroups.Length)
			{
				SetKeymapFilter(digit - 1); // 1 = ALL (-1), 2..N+1 = group 0..N-1
				return true;
			}
		}

		if (Pressed(e, "ui_left", "move_left") || Pressed(e, "ui_right", "move_right"))
		{
			_keymapSlot = 1 - _keymapSlot;
			return true;
		}

		KeyAction[] visible = _keymapFilter >= 0
			? GroupActions(KeyGroups[_keymapFilter].Id)
			: KeyActions;
		if (visible.Length == 0)
			return false;
		int idx = Array.FindIndex(visible, a => a.Action == _keymapAction);
		if (idx < 0)
			idx = 0;

		if (Pressed(e, "ui_down", "move_down"))
		{
			_keymapAction = visible[(idx + 1) % visible.Length].Action;
			_keymapHoverBoard = -1;
			EnsureSelectedCardRowVisible();
			return true;
		}
		if (Pressed(e, "ui_up", "move_up"))
		{
			_keymapAction = visible[(idx - 1 + visible.Length) % visible.Length].Action;
			_keymapHoverBoard = -1;
			EnsureSelectedCardRowVisible();
			return true;
		}
		if (e.IsActionPressed("ui_accept"))
		{
			StartKeymapRebind(visible[idx], _keymapSlot);
			return true;
		}
		return false;
	}
}
