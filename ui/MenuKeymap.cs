using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static RentDay.Style;

namespace RentDay;

// Interactive color-coded visual Keymap & remapper (Ctrl in a floor, KEYMAP in Skills, or Settings -> Controls).
// Modular and expandable: add a new KeyAction to KeyActions (or a new KeyGroup to KeyGroups) and it automatically
// appears in its color-coded card, lights up its bound key(s) on the keyboard/mouse diagram, and supports click-to-remap.
public partial class Menu
{
	public record KeyGroup(string Id, string Title, Color Accent);
	public record KeyAction(string GroupId, string Action, string Label, string ShortLabel, bool Locked = false);

	private static readonly Color KeyGold = new("ffe84c");
	private static readonly Color KeyViolet = new("b478ff");
	private static readonly Color KeyIdleFill = new("130f20");
	private static readonly Color KeyIdleBorder = new("2c2440");
	private static readonly Color KeyIdleText = new("6d6685");

	// Modular category definitions (color-coordinated with the game's palette; no green).
	public static readonly KeyGroup[] KeyGroups =
	{
		new("move", "MOVE", Cyan),
		new("combat", "COMBAT", Pink),
		new("skills", "SKILLS", KeyGold),
		new("game", "GAME", KeyViolet),
	};

	// Single source of truth for all bindable actions (shared by both Settings -> Controls and Visual Keymap).
	public static readonly KeyAction[] KeyActions =
	{
		// MOVE
		new("move", "move_up", "MOVE UP", "UP"),
		new("move", "move_down", "MOVE DOWN", "DOWN"),
		new("move", "move_left", "MOVE LEFT", "LEFT"),
		new("move", "move_right", "MOVE RIGHT", "RIGHT"),
		new("move", "look", "LOOK AHEAD", "LOOK"),

		// COMBAT
		new("combat", "shoot", "SHOOT, SWING", "SHOOT"),
		new("combat", "grab", "GRAB, THROW", "GRAB"),
		new("combat", "execute", "EXECUTE", "EXEC"),
		new("combat", "shield", "HUMAN SHIELD", "HUMAN SHIELD"),

		// SKILLS
		new("skills", "dash", "DASH", "DASH"),
		new("skills", "blink", "BLINK", "BLINK"),
		new("skills", "decoy", "DECOY", "DECOY"),
		new("skills", "barrier", "BARRIER", "BARRIER"),
		new("skills", "slow_motion", "SLOW MOTION", "SLOW MO"),
		new("skills", "skill_wheel", "SKILLS WHEEL", "SKILLS WHEEL"),

		// GAME
		new("game", "skill_tree", "SKILL TREE", "SKILLS"),
		new("game", "keymap", "KEYMAP", "KEYMAP"),
		new("game", "restart", "RESTART FLOOR", "RESTART"),
		new("game", "next_song", "SONG SKIP", "SONG SKIP"),
		new("game", "ui_cancel", "MENU", "MENU", Locked: true),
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

		AddRow(118, new[]
		{
			("ESC", Key.Escape, 24f), ("1", Key.Key1, 19f), ("2", Key.Key2, 19f), ("3", Key.Key3, 19f),
			("4", Key.Key4, 19f), ("5", Key.Key5, 19f), ("6", Key.Key6, 19f), ("7", Key.Key7, 19f),
			("8", Key.Key8, 19f), ("9", Key.Key9, 19f), ("0", Key.Key0, 19f), ("-", Key.Minus, 19f),
			("=", Key.Equal, 19f), ("BKSP", Key.Backspace, 41f),
		});
		AddRow(136, new[]
		{
			("TAB", Key.Tab, 30f), ("Q", Key.Q, 19f), ("W", Key.W, 19f), ("E", Key.E, 19f),
			("R", Key.R, 19f), ("T", Key.T, 19f), ("Y", Key.Y, 19f), ("U", Key.U, 19f),
			("I", Key.I, 19f), ("O", Key.O, 19f), ("P", Key.P, 19f), ("[", Key.Bracketleft, 19f),
			("]", Key.Bracketright, 19f), ("\\", Key.Backslash, 35f),
		});
		AddRow(154, new[]
		{
			("CAPS", Key.Capslock, 36f), ("A", Key.A, 19f), ("S", Key.S, 19f), ("D", Key.D, 19f),
			("F", Key.F, 19f), ("G", Key.G, 19f), ("H", Key.H, 19f), ("J", Key.J, 19f),
			("K", Key.K, 19f), ("L", Key.L, 19f), (";", Key.Semicolon, 19f), ("'", Key.Apostrophe, 19f),
			("ENT", Key.Enter, 50f),
		});
		AddRow(172, new[]
		{
			("SHFT", Key.Shift, 46f), ("Z", Key.Z, 19f), ("X", Key.X, 19f), ("C", Key.C, 19f),
			("V", Key.V, 19f), ("B", Key.B, 19f), ("N", Key.N, 19f), ("M", Key.M, 19f),
			(",", Key.Comma, 19f), (".", Key.Period, 19f), ("/", Key.Slash, 19f), ("^", Key.Up, 19f),
			("SHFT", Key.Shift, 40f),
		});
		AddRow(190, new[]
		{
			("CTRL", Key.Ctrl, 32f), ("ALT", Key.Alt, 28f), ("SPACE", Key.Space, 124f),
			("ALT", Key.Alt, 28f), ("<", Key.Left, 19f), ("v", Key.Down, 19f),
			(">", Key.Right, 19f), ("CTRL", Key.Ctrl, 36f),
		});

		// Interactive Mouse buttons on the right (x = 336..392, y = 118..206)
		keys.Add(new VisualKey("LMB", Key.None, MouseButton.Left, new Rect2(342, 122, 18, 31)));
		keys.Add(new VisualKey("MMB", Key.None, MouseButton.Middle, new Rect2(361, 126, 8, 22)));
		keys.Add(new VisualKey("RMB", Key.None, MouseButton.Right, new Rect2(370, 122, 18, 31)));
		keys.Add(new VisualKey("M4", Key.None, MouseButton.Xbutton1, new Rect2(336, 155, 5, 11)));
		keys.Add(new VisualKey("M5", Key.None, MouseButton.Xbutton2, new Rect2(336, 168, 5, 11)));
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

	private int _keymapFilter = -1; // -1 = ALL, 0..KeyGroups.Length-1 = focused category
	private string _keymapAction;   // currently highlighted/selected action id
	private int _keymapHoverBoard = -1; // hovered index in BoardKeys
	private string _keymapRebind;   // non-null while waiting for a new key/mouse button for this action
	private int _keymapRebindSlot;  // 0 = primary key, 1 = secondary (alt) key

	public void OpenKeymap(string focusAction = null)
	{
		_keymapFilter = -1;
		_keymapHoverBoard = -1;
		_keymapRebind = null;
		_keymapAction = focusAction ?? KeyActions[0].Action;
		Go(View.Keymap);
	}

	private static KeyGroup GroupOf(string groupId) =>
		KeyGroups.FirstOrDefault(g => g.Id == groupId) ?? KeyGroups[0];

	private static KeyAction ActionById(string action) =>
		KeyActions.FirstOrDefault(a => a.Action == action);

	// Finds which KeyAction currently owns a given visual keyboard key or mouse button.
	private static KeyAction OwnerOf(VisualKey vk)
	{
		InputEvent probe = vk.Mouse != MouseButton.None
			? new InputEventMouseButton { ButtonIndex = vk.Mouse }
			: new InputEventKey { Keycode = vk.Keycode };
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
		InputEvent probe = vk.Mouse != MouseButton.None
			? new InputEventMouseButton { ButtonIndex = vk.Mouse }
			: new InputEventKey { Keycode = vk.Keycode };
		return Settings.KeysOf(actionId).Any(bound => Settings.Same(bound, probe));
	}

	private static string CompactKeyName(string action, int slot = 0)
	{
		string raw = KeyName(action, slot);
		return raw switch
		{
			"SPACE" => "SPC",
			"SHIFT" => "SHFT",
			"CONTROL" => "CTRL",
			"BACKSPACE" => "BKSP",
			"MOUSE 3" => "MMB",
			"MOUSE 4" => "M4",
			"MOUSE 5" => "M5",
			"" => slot == 0 ? "--" : "+",
			_ => raw.Length > 4 ? raw[..4] : raw,
		};
	}

	private static int SlotOfKey(string actionId, VisualKey vk)
	{
		InputEvent probe = vk.Mouse != MouseButton.None
			? new InputEventMouseButton { ButtonIndex = vk.Mouse }
			: new InputEventKey { Keycode = vk.Keycode };
		List<InputEvent> keys = Settings.KeysOf(actionId);
		for (int i = 0; i < keys.Count; i++)
		{
			if (Settings.Same(keys[i], probe))
				return i;
		}
		return 0;
	}

	private void DrawKeymap(ulong now)
	{
		this.R(0, 0, W, H, Ink);
		this.Osd("KEYMAP", 7, 16, Colors.White);

		// Category filter pills in the top header
		float fx = 66;
		DrawFilterPill("ALL", -1, Colors.White, ref fx);
		for (int g = 0; g < KeyGroups.Length; g++)
			DrawFilterPill(KeyGroups[g].Title, g, KeyGroups[g].Accent, ref fx);

		// Reset button on the top-right
		const float resetW = 38;
		float resetX = W - 7 - resetW;
		bool resetHover = _sel == KeymapHitReset;
		this.R(resetX, 5, resetW, 11, resetHover ? Pink : KeyIdleFill);
		this.Outline(resetX, 5, resetW, 11, resetHover ? Colors.White : Pink with { A = 0.7f });
		this.Text("RESET", resetX + resetW / 2f, 13, SmallFont, 8, resetHover ? Ink : Pink, HorizontalAlignment.Center);
		_hits.Add((new Rect2(resetX, 5, resetW, 11), KeymapHitReset, -1, -1));

		// Top half: modular color-coded category cards
		DrawKeymapCards(now);

		// Bottom half: interactive keyboard + mouse diagram
		DrawKeyboardAndMouse(now);

		// Bottom status bar
		DrawKeymapFooter(now);
	}

	private void DrawFilterPill(string label, int filterIndex, Color accent, ref float x)
	{
		float w = Width(label, SmallFont, 8) + 8;
		bool active = _keymapFilter == filterIndex;
		this.R(x, 5, w, 11, active ? accent : KeyIdleFill);
		this.Outline(x, 5, w, 11, active ? Colors.White : accent with { A = 0.55f });
		this.Text(label, x + w / 2f, 13, SmallFont, 8, active ? Ink : accent, HorizontalAlignment.Center);
		_hits.Add((new Rect2(x, 5, w, 11), KeymapHitFilter + filterIndex, -1, -1));
		x += w + 3;
	}

	private void DrawKeymapCards(ulong now)
	{
		int groupCount = KeyGroups.Length;
		const float totalW = 390f, gap = 2f, top = 21f, cardH = 92f;
		float cardW = Mathf.Floor((totalW - (groupCount - 1) * gap) / groupCount);
		float startX = 5f;

		for (int g = 0; g < groupCount; g++)
		{
			KeyGroup group = KeyGroups[g];
			float cx = startX + g * (cardW + gap);
			bool dimmed = _keymapFilter >= 0 && _keymapFilter != g;
			Color accent = dimmed ? group.Accent with { A = 0.30f } : group.Accent;

			this.R(cx, top, cardW, cardH, PanelFill);
			this.R(cx, top, cardW, 11, accent);
			this.Text(group.Title, cx + cardW / 2f, top + 8, SmallFont, 8, Ink, HorizontalAlignment.Center);
			this.Outline(cx, top, cardW, cardH, dimmed ? KeyIdleBorder : group.Accent with { A = 0.72f });

			int row = 0;
			for (int i = 0; i < KeyActions.Length; i++)
			{
				KeyAction item = KeyActions[i];
				if (item.GroupId != group.Id)
					continue;
				float ry = top + 13 + row * 12.5f;
				if (ry + 11 > top + cardH)
					break;

				bool rebindingThis = _keymapRebind == item.Action;
				bool selected = _keymapAction == item.Action;
				Color rowBg = rebindingThis
					? (now / 160 % 2 == 0 ? group.Accent with { A = 0.55f } : group.Accent with { A = 0.25f })
					: selected
						? group.Accent with { A = 0.28f }
						: group.Accent with { A = row % 2 == 0 ? 0.08f : 0.02f };
				this.R(cx + 1, ry, cardW - 2, 11, dimmed && !selected ? PanelFill : rowBg);
				if (selected || rebindingThis)
					this.R(cx + 1, ry, 2, 11, Colors.White);

				// Mini color-coded keycap badge on the left of the row
				string badge = rebindingThis ? "..." : CompactKeyName(item.Action);
				const float badgeW = 24f;
				Color badgeFill = rebindingThis ? Colors.White : selected ? group.Accent : accent with { A = dimmed ? 0.25f : 0.85f };
				this.R(cx + 2, ry + 1, badgeW, 9, badgeFill);
				this.Text(badge, cx + 2 + badgeW / 2f, ry + 8, SmallFont, 8, Ink, HorizontalAlignment.Center);

				// Action label (compact margin so labels like HUMAN SHIELD, SKILLS WHEEL, and SONG SKIP fit cleanly)
				Color labelColor = rebindingThis || selected ? Colors.White : dimmed ? Dim with { A = 0.45f } : Soft;
				this.Text(item.ShortLabel, cx + 28, ry + 8, SmallFont, 8, labelColor);

				_hits.Add((new Rect2(cx + 1, ry, cardW - 2, 12), KeymapHitAction + i, -1, -1));
				row++;
			}
		}
	}

	private void DrawKeyboardAndMouse(ulong now)
	{
		// Mouse silhouette behind the mouse buttons (x = 340..389, y = 120..195)
		this.R(363, 116, 3, 5, KeyIdleBorder); // cable stub
		this.R(341, 120, 48, 76, KeyIdleFill);
		this.Outline(341, 120, 48, 76, KeyIdleBorder);
		this.R(342, 154, 46, 1, KeyIdleBorder); // palm divider
		this.Text("MOUSE", 365, 204, SmallFont, 8, Dim, HorizontalAlignment.Center);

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
			// Physical keycap drop bevel + body + outline
			this.R(r.Position.X, r.Position.Y + r.Size.Y, r.Size.X, 1, Ink);
			this.R(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, fill);
			this.Outline(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, border);

			// Shorten mouse button labels inside the mouse diagram so they fit cleanly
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
		const float barY = 210f;
		if (_keymapRebind != null)
		{
			KeyAction target = ActionById(_keymapRebind);
			KeyGroup grp = target != null ? GroupOf(target.GroupId) : KeyGroups[0];
			string slotTag = _keymapRebindSlot == 1 ? " (2ND KEY)" : "";
			this.R(0, barY, W, H - barY, grp.Accent with { A = now / 200 % 2 == 0 ? 0.32f : 0.18f });
			this.Text($"PRESS A KEY OR CLICK A KEYCAP FOR {target?.Label ?? _keymapRebind}{slotTag}   (ESC CANCELS)", W / 2f, 221, SmallFont, 8, Colors.White, HorizontalAlignment.Center);
			return;
		}

		this.R(0, barY, W, H - barY, PanelFill);
		this.R(0, barY, W, 1, KeyIdleBorder);

		KeyAction active = ActionById(_keymapAction);
		if (_keymapHoverBoard >= 0 && _keymapHoverBoard < BoardKeys.Length && OwnerOf(BoardKeys[_keymapHoverBoard]) == null)
		{
			VisualKey vk = BoardKeys[_keymapHoverBoard];
			this.Text($"[{vk.Label}]  UNBOUND   CLICK AN ACTION ABOVE TO ASSIGN", 8, 221, SmallFont, 8, Dim);
		}
		else if (active != null)
		{
			KeyGroup grp = GroupOf(active.GroupId);
			float x = 8f;
			x += this.Text(active.Label, x, 221, SmallFont, 8, grp.Accent) + 8f;
			if (active.Locked)
			{
				this.Text("LOCKED TO ESC", x, 221, SmallFont, 8, Dim);
			}
			else
			{
				DrawFooterSlot("1", CompactKeyName(active.Action, 0), KeymapHitSlot0, grp.Accent, ref x);
				x += 5f;
				DrawFooterSlot("2", CompactKeyName(active.Action, 1), KeymapHitSlot1, grp.Accent, ref x);
			}
		}
		else
		{
			this.Text("CLICK ANY ACTION OR KEY TO REBIND", 8, 221, SmallFont, 8, Soft);
		}

		this.Text($"{CompactKeyName("keymap")} / ESC  CLOSE", W - 8, 221, SmallFont, 8, Dim, HorizontalAlignment.Right);
	}

	private void DrawFooterSlot(string slotNum, string keyText, int hitIndex, Color accent, ref float x)
	{
		x += this.Text(slotNum + ":", x, 221, SmallFont, 8, Dim) + 2f;
		float pillW = Mathf.Max(18f, Width(keyText, SmallFont, 8) + 8f);
		bool hovered = _sel == hitIndex;
		bool empty = keyText == "+";
		this.R(x, 212, pillW, 11, hovered ? accent : empty ? KeyIdleFill : accent with { A = 0.22f });
		this.Outline(x, 212, pillW, 11, hovered ? Colors.White : empty ? KeyIdleBorder : accent);
		this.Text(keyText, x + pillW / 2f, 220, SmallFont, 8, hovered ? Ink : empty ? Dim : Colors.White, HorizontalAlignment.Center);
		_hits.Add((new Rect2(x, 212, pillW, 11), hitIndex, -1, -1));
		x += pillW;
	}

	private void HandleKeymapHover(int hitIndex)
	{
		_sel = hitIndex;
		if (hitIndex >= KeymapHitBoard && hitIndex < KeymapHitBoard + BoardKeys.Length)
		{
			_keymapHoverBoard = hitIndex - KeymapHitBoard;
			if (OwnerOf(BoardKeys[_keymapHoverBoard]) is { } owner)
				_keymapAction = owner.Action;
		}
		else
		{
			_keymapHoverBoard = -1;
			if (hitIndex >= KeymapHitAction && hitIndex < KeymapHitAction + KeyActions.Length)
				_keymapAction = KeyActions[hitIndex - KeymapHitAction].Action;
		}
	}

	private void HandleKeymapClick(int hitIndex)
	{
		if (_keymapRebind != null)
		{
			if (hitIndex >= KeymapHitBoard && hitIndex < KeymapHitBoard + BoardKeys.Length)
			{
				VisualKey vk = BoardKeys[hitIndex - KeymapHitBoard];
				InputEvent ev = vk.Mouse != MouseButton.None
					? new InputEventMouseButton { ButtonIndex = vk.Mouse }
					: new InputEventKey { Keycode = vk.Keycode };
				ApplyKeymapBind(ev);
			}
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
			_keymapFilter = _keymapFilter == picked ? -1 : picked;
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

	private void StartKeymapRebind(KeyAction action, int slot = 0)
	{
		_keymapAction = action.Action;
		if (action.Locked)
		{
			Toast("MENU IS ALWAYS ESC");
			return;
		}
		_keymapRebind = action.Action;
		_keymapRebindSlot = Math.Clamp(slot, 0, 1);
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

		if (e is InputEventKey { Pressed: true, Keycode: Key.Tab })
		{
			_keymapFilter = _keymapFilter + 1 >= KeyGroups.Length ? -1 : _keymapFilter + 1;
			return true;
		}

		int idx = Array.FindIndex(KeyActions, a => a.Action == _keymapAction);
		if (idx < 0)
			idx = 0;

		if (Pressed(e, "ui_down", "move_down"))
		{
			_keymapAction = KeyActions[(idx + 1) % KeyActions.Length].Action;
			_keymapHoverBoard = -1;
			return true;
		}
		if (Pressed(e, "ui_up", "move_up"))
		{
			_keymapAction = KeyActions[(idx - 1 + KeyActions.Length) % KeyActions.Length].Action;
			_keymapHoverBoard = -1;
			return true;
		}
		if (e.IsActionPressed("ui_accept"))
		{
			StartKeymapRebind(KeyActions[idx]);
			return true;
		}
		return false;
	}
}
