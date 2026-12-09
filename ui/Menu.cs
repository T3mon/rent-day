using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static RentDay.Style;

namespace RentDay;

// The main menu and the Esc menu, drawn like a VCR's on-screen display: PLAY or PAUSE in the
// corner, a running timecode, scanlines and a rolling tracking band, the picked line inverted.
// Mouse, keyboard and gamepad all work. Paused = true makes it the Esc menu: it sits over the
// frozen floor, and the game stays paused until it closes. It is also the loading screen (MenuLoading.cs).
public partial class Menu : Control
{
	public const string ScenePath = "res://ui/menu.tscn";

	[Export] public bool Paused;

	private enum View { Main, Pause, Load, NewGame, Settings, Confirm, Music, Loading, Skills, Keymap }

	private static readonly string[] PauseItems = { "RESUME", "SKILLS", "LOAD GAME", "MUSIC", "SETTINGS", "QUIT TO MENU" };
	private static readonly string[] MusicRows = { "PLAYER", "SHUFFLE", "LOOP", "VOLUME", "BACK" }; // PLAYER: back, pause, next

	// The Settings page: each row's value is in Settings.Values, under its key.
	private record Row(string Label, string Key, string Kind, params string[] Choices);
	private static readonly string[] Tabs = { "DISPLAY", "AUDIO", "CONTROLS", "ACCESS" };
	private const int ControlsTab = 2;
	private static readonly Row[][] Rows =
	{
		new Row[]
		{
			new("SCREEN MODE", "screen", "choice", "WINDOWED", "FULLSCREEN WINDOW", "FULLSCREEN"),
			new("RESOLUTION", "resolution", "choice", Settings.Resolutions),
			new("VSYNC", "vsync", "toggle"),
			new("FPS CAP", "fps", "choice", "OFF", "30", "60", "120"),
			new("BRIGHTNESS", "brightness", "bar"),
		},
		new Row[] { new("MASTER", "master", "bar"), new("MUSIC", "music", "bar"), new("EFFECTS", "sfx", "bar") },
		null, // the controls tab lists Keys instead
		new Row[]
		{
			new("SCREEN SHAKE", "shake", "bar"),
			new("FLASHES", "flash", "toggle"),
			new("DIFFICULTY", "difficulty", "choice", "EASY", "NORMAL", "HARD"),
			new("GAME SPEED", "game_speed", "choice", "70%", "80%", "90%", "100%"),
			new("COLORBLIND", "colorblind", "choice", "OFF", "PROTANOPIA", "DEUTERANOPIA", "TRITANOPIA"),
			new("CROSSHAIR", "crosshair", "choice", "GREEN", "WHITE", "YELLOW", "CYAN", "PINK"),
			new("SLOW MOTION", "slow_toggle", "choice", "HOLD", "TOGGLE"),
			new("LOOK AHEAD", "look_toggle", "choice", "HOLD", "TOGGLE"),
			new("SKILL WHEEL", "wheel_toggle", "choice", "HOLD", "TOGGLE"),
			new("SOUND ALERTS", "sound_alerts", "toggle"),
			new("RESET ALL SETTINGS", "", "action"),
		},
	};

	// Controls tab rows (Keys, KeyRows) are built from KeyGroups + KeyActions in ui/MenuKeymap.cs.

	private View _view;
	private readonly Stack<(View View, int Sel)> _back = new();
	private int _sel, _tab, _col, _scroll; // _sel -1 = the settings tabs
	private bool _rebinding; // the picked key box is waiting for its new key
	private string _name;    // the new playthrough's name, as it's typed
	private string _askLine, _askSub;
	private Action _onYes;
	private string _toast;
	private ulong _toastUntil, _opened;
	private List<SaveGame.Entry> _saves = new();
	private readonly List<(Rect2 Rect, int Index, int Tab, int Col)> _hits = new(); // rebuilt every draw

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always; // keeps running while the game is paused
		_opened = Time.GetTicksMsec();
		if (_loading != null)
		{
			ReadyLoading();
			return;
		}
		_view = StartOnKeymap ? View.Keymap : StartOnSkills ? View.Skills : Paused ? View.Pause : View.Main;
		_keymapAction = KeyActions[0].Action;
		_saves = SaveGame.All();
		if (!Paused)
		{
			Music.Menu(this);
		}
		else // the frozen floor behind, washed out
		{
			var wash = new ColorRect { ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://ui/pause.gdshader") } };
			wash.SetAnchorsPreset(LayoutPreset.FullRect);
			AddChild(wash);
		}
	}

	public override void _Process(double delta)
	{
		QueueRedraw();
		if (_loading != null)
			PollLoading();
	}

	// ---------------------------------------------------------------- what's on each page
	private string[] MainItems()
	{
		var items = new List<string> { "NEW GAME", "LOAD", "SETTINGS", "QUIT" };
		if (_saves.Count > 0)
			items.Insert(0, "CONTINUE");
		if (OS.IsDebugBuild() && ResourceLoader.Exists(Main.TestLevelPath)) // the test level's NEW room; exports leave it out
			items.Insert(items.Count - 1, "TEST ROOM");
		return items.ToArray();
	}

	private int Count() => _view switch
	{
		View.Main => MainItems().Length,
		View.Pause => PauseItems.Length,
		View.Load => _saves.Count + 1,
		View.NewGame => 3, // START, NEW NAME, BACK
		View.Settings => (_tab == ControlsTab ? KeyRows.Length : Rows[_tab].Length) + 1,
		View.Music => Music.Songs.Length + MusicRows.Length, // the song list, then the player's rows
		View.Skills => SkillTree.Nodes.Length,
		_ => 2,
	};

	private bool IsBack(int index) => _view is View.Load or View.NewGame or View.Settings or View.Music && index == Count() - 1;

	private void Activate()
	{
		if (_sel < 0)
			return;
		if (IsBack(_sel))
		{
			Back();
			return;
		}
		switch (_view)
		{
			case View.Main or View.Pause:
				switch (_view == View.Main ? MainItems()[_sel] : PauseItems[_sel])
				{
					case "CONTINUE":
						Main.Continue(GetTree(), _saves[0]);
						break;
					case "NEW GAME":
						_name = SaveGame.RandomName();
						Go(View.NewGame);
						break;
					case "LOAD" or "LOAD GAME":
						_saves = SaveGame.All();
						Go(View.Load);
						_col = 0;
						break;
					case "SETTINGS":
						Go(View.Settings);
						break;
					case "TEST ROOM":
						Main.GoToTestRoom(GetTree());
						break;
					case "SKILLS":
						Go(View.Skills);
						break;
					case "MUSIC":
						Go(View.Music);
						_sel = Math.Max(Music.Current, 0); // starts on the song playing
						break;
					case "QUIT":
						GetTree().Quit();
						break;
					case "RESUME":
						Resume();
						break;
					case "QUIT TO MENU":
						Ask("EJECT THE TAPE?", "THE FLOOR STARTS OVER NEXT TIME", () => LoadScene(GetTree(), ScenePath));
						break;
				}
				break;
			case View.Load: // a save, or its DELETE box
				SaveGame.Entry entry = _saves[_sel];
				if (_col == 0)
					Main.Continue(GetTree(), entry);
				else if (Paused && entry.Id == Main.CurrentSave)
					Toast("THAT'S THE ONE YOU'RE PLAYING");
				else
					Ask($"DELETE {entry.Name}?", $"FLOOR {entry.Data.Floor}, SAVED {entry.Data.Saved:MM/dd HH:mm}", () =>
					{
						SaveGame.Delete(entry.Id);
						_saves = SaveGame.All();
						Back();
						_col = 0;
						_sel = Math.Min(_sel, Count() - 1);
					});
				break;
			case View.NewGame:
				if (_sel == 0)
					Main.NewGame(GetTree(), _name.Trim() is { Length: > 0 } typed ? typed : SaveGame.RandomName());
				else
					_name = SaveGame.RandomName(); // NEW NAME
				break;
			case View.Settings:
				if (_tab != ControlsTab)
				{
					Row row = Rows[_tab][_sel];
					if (row.Kind == "action")
					{
						Ask("RESET ALL SETTINGS?", "EVERY SETTING AND KEY BACK TO NORMAL", () =>
						{
							Settings.ResetAll();
							Back();
						});
					}
					else if (row.Kind != "bar") // a bar: left and right, or the mouse (SetBarAt)
						Change(row, 1);
				}
				else if (KeyRows[_sel].Action == "")
				{
					Ask("RESET EVERY KEY?", "BACK TO THE KEYS THE GAME CAME WITH", () =>
					{
						Settings.ResetKeys();
						Back();
					});
				}
				else if (KeyRows[_sel].Action == "ui_cancel")
					Toast("MENU IS ALWAYS ESC");
				else
					_rebinding = true;
				break;
			case View.Skills:
				SwitchSkill();
				break;
			case View.Music:
				if (_sel < Music.Songs.Length)
					Music.PlaySong(_sel);
				else
					MusicRow(_sel - Music.Songs.Length, 1, enter: true);
				break;
			case View.Confirm:
				if (_sel == 1)
					_onYes();
				else
					Back();
				break;
		}
	}

	private void Change(Row row, int dir)
	{
		if (Settings.Locked(row.Key) is string why)
		{
			Toast(why);
			return;
		}
		int value = Settings.Values[row.Key];
		Settings.Set(row.Key, row.Kind switch
		{
			"toggle" => value == 1 ? 0 : 1,
			"choice" => (Math.Min(value, row.Choices.Length - 1) + dir + row.Choices.Length) % row.Choices.Length,
			_ => Math.Clamp(value + dir, 0, 10),
		});
	}

	// The picked key box gets `key`. If another action has it, that's asked first, and it loses it there.
	private void Rebind(InputEvent key)
	{
		_rebinding = false;
		string action = KeyRows[_sel].Action;
		int slot = _col;
		var (label, other) = KeyRows.FirstOrDefault(row => row.Action != action && row.Action != "" && Settings.KeysOf(row.Action).Any(bound => Settings.Same(bound, key)));
		if (other == null)
		{
			Settings.Bind(action, slot, key);
		}
		else
		{
			Ask($"{KeyLabel(key)} IS ALREADY {label}", "USE IT HERE INSTEAD?", () =>
			{
				Settings.Bind(action, slot, key, other);
				Back();
			});
		}
	}

	// Typing the new playthrough's name: letters, digits and spaces (in capitals); Backspace deletes. False
	// for any other key, which works the page as usual (arrows, Enter, Esc).
	private bool Typed(InputEventKey key)
	{
		char letter = char.ToUpperInvariant((char)key.Unicode);
		if (key.Keycode == Key.Backspace)
		{
			if (_name.Length > 0)
				_name = _name[..^1];
			return true;
		}
		if (letter is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or ' ')
		{
			if (_name.Length < SaveGame.NameLength)
				_name += letter;
			return true;
		}
		return false;
	}

	private void Go(View view)
	{
		_back.Push((_view, _sel));
		_view = view;
		_sel = 0;
		_scroll = 0;
	}

	private void Back()
	{
		if (_back.Count > 0)
			(_view, _sel) = _back.Pop();
		else if (Paused)
			Resume();
	}

	private void Ask(string line, string sub, Action yes)
	{
		(_askLine, _askSub, _onYes) = (line, sub, yes);
		Go(View.Confirm);
	}

	private void Toast(string text)
	{
		_toast = text;
		_toastUntil = Time.GetTicksMsec() + 1700;
	}

	private void Resume()
	{
		GetTree().Paused = false;
		QueueFree();
	}

	// ---------------------------------------------------------------- input
	public override void _UnhandledInput(InputEvent e)
	{
		if (_view == View.Keymap)
		{
			if (HandleKeymapKey(e))
				GetViewport().SetInputAsHandled();
			return;
		}
		if (_rebinding) // the next key goes in the key box; Esc changes nothing
		{
			if (e.IsActionPressed("ui_cancel"))
				_rebinding = false;
			else if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode != Key.None)
				Rebind(new InputEventKey { Keycode = key.Keycode });
			GetViewport().SetInputAsHandled();
			return;
		}
		if (_view == View.NewGame && e is InputEventKey { Pressed: true } typed && Typed(typed))
		{
			GetViewport().SetInputAsHandled();
			return;
		}
		if (e is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion))
			return; // the mouse comes through _GuiInput
		Viewport viewport = GetViewport(); // picking New game or Load takes this menu out of the tree
		bool settings = _view == View.Settings;
		int count = Count();
		if (_view == View.Skills && e.IsActionPressed("skill_tree")) // the key that opened it closes it
			Back();
		else if (_view == View.Skills && e is InputEventKey { Pressed: true, Keycode: Key.Key1 })
			SkillTabTo(0);
		else if (_view == View.Skills && e is InputEventKey { Pressed: true, Keycode: Key.Key2 })
			SkillTabTo(1);
		else if (_view == View.Skills && WalkKey(e) is Vector2 way)
			WalkTree(way);
		else if (_view is View.Main or View.Pause or View.Settings or View.Skills && e.IsActionPressed("keymap"))
			OpenKeymap(_view == View.Skills && Picked.Kind == SkillTree.Kind.Skill ? Picked.Id : null);
		else if (Pressed(e, "ui_up", "move_up"))
			_sel = settings ? Math.Max(-1, _sel - 1) : (_sel - 1 + count) % count;
		else if (Pressed(e, "ui_down", "move_down"))
			_sel = settings ? Math.Min(count - 1, _sel + 1) : (_sel + 1) % count;
		else if (Pressed(e, "ui_left", "move_left"))
			Sideways(-1);
		else if (Pressed(e, "ui_right", "move_right"))
			Sideways(1);
		else if (e.IsActionPressed("ui_accept"))
			Activate();
		else if (e.IsActionPressed("ui_cancel"))
			Back();
		else
			return;
		viewport.SetInputAsHandled();
	}

	private static Vector2? WalkKey(InputEvent e) =>
		Pressed(e, "ui_up", "move_up") ? Vector2.Up : Pressed(e, "ui_down", "move_down") ? Vector2.Down
		: Pressed(e, "ui_left", "move_left") ? Vector2.Left : Pressed(e, "ui_right", "move_right") ? Vector2.Right : null;

	private static bool Pressed(InputEvent e, string action, string alsoAction) =>
		e.IsActionPressed(action, allowEcho: true) || e.IsActionPressed(alsoAction, allowEcho: true);

	// Left and right: the tab, a setting's value, a key box, a save or its DELETE box, or yes and no.
	private void Sideways(int dir)
	{
		if (_view == View.Confirm)
			_sel = 1 - _sel;
		else if (_view == View.Music && !IsBack(_sel) && _sel >= Music.Songs.Length)
			MusicRow(_sel - Music.Songs.Length, dir, enter: false);
		else if (_view == View.Load && !IsBack(_sel))
			_col = dir > 0 ? 1 : 0;
		else if (_view != View.Settings || IsBack(_sel))
			return;
		else if (_sel == -1)
		{
			_tab = (_tab + dir + Tabs.Length) % Tabs.Length;
			_scroll = 0;
		}
		else if (_tab == ControlsTab)
			_col = dir > 0 ? 1 : 0;
		else if (Rows[_tab][_sel].Kind != "action")
			Change(Rows[_tab][_sel], dir);
	}

	public override void _GuiInput(InputEvent e)
	{
		if (_view == View.Keymap)
		{
			if (_keymapRebind != null)
			{
				if (e is InputEventMouseButton { Pressed: true } click && click.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight))
				{
					if (click.ButtonIndex == MouseButton.Left && HitAt(click.Position) is { } boardHit && boardHit.Index >= KeymapHitBoard && boardHit.Index < KeymapHitBoard + BoardKeys.Length)
						HandleKeymapClick(boardHit.Index);
					else
						ApplyKeymapBind(new InputEventMouseButton { ButtonIndex = click.ButtonIndex });
					AcceptEvent();
				}
				return;
			}
			if (e is InputEventMouseMotion kmMotion)
			{
				if (HitAt(kmMotion.Position) is { } kmHover)
					HandleKeymapHover(kmHover.Index);
				else
					_keymapHoverBoard = -1;
				return;
			}
			if (e is InputEventMouseButton { Pressed: true } kmButton)
			{
				AcceptEvent();
				if (kmButton.ButtonIndex == MouseButton.Right)
					Back();
				else if (kmButton.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
					HandleKeymapScroll(kmButton.Position, kmButton.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
				else if (kmButton.ButtonIndex == MouseButton.Left && HitAt(kmButton.Position) is { } kmHit)
					HandleKeymapClick(kmHit.Index);
			}
			return;
		}
		if (_rebinding) // a mouse button goes in the key box (not the wheel)
		{
			if (e is InputEventMouseButton { Pressed: true } click && click.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight))
				Rebind(new InputEventMouseButton { ButtonIndex = click.ButtonIndex });
			if (e is InputEventMouseButton)
				AcceptEvent();
			return;
		}
		if (e is InputEventMouseMotion motion)
		{
			if (HitAt(motion.Position) is { } hover)
			{
				if (hover.Index != PreviewHit && hover.Index != KeymapHitOpenFromSkills && hover.Index != KeymapHitOpenFromControls && (_view != View.Skills || hover.Tab < 0)) // on the SKILLS page a tab only changes on a click
					_sel = hover.Tab >= 0 ? -1 : hover.Index;
				if (hover.Col >= 0)
					_col = hover.Col;
				if (motion.ButtonMask.HasFlag(MouseButtonMask.Left)) // dragging along a bar
					SetBarAt(hover.Index, motion.Position.X);
			}
			return;
		}
		if (e is not InputEventMouseButton { Pressed: true } button)
			return;
		AcceptEvent(); // before acting: picking New game or Load takes this menu out of the tree
		if (button.ButtonIndex == MouseButton.Right)
			Back();
		else if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && _view == View.Skills)
			ScrollTree(button.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
		else if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && _view == View.Settings && (_tab == ControlsTab || Rows[_tab].Length > 6))
			_sel = Math.Clamp(Math.Max(_sel, 0) + (button.ButtonIndex == MouseButton.WheelDown ? 1 : -1), 0, Count() - 1);
		else if (button.ButtonIndex == MouseButton.Left && HitAt(button.Position) is { } hit)
		{
			if (hit.Index == PreviewHit && _view == View.Skills)
			{
				NextPreviewClip(Time.GetTicksMsec());
				return;
			}
			if (hit.Index == KeymapHitOpenFromSkills && _view == View.Skills)
			{
				OpenKeymap(Picked.Kind == SkillTree.Kind.Skill ? Picked.Id : null);
				return;
			}
			if (hit.Index == KeymapHitOpenFromControls && _view == View.Settings)
			{
				OpenKeymap();
				return;
			}
			if (hit.Tab >= 0 && _view == View.Skills)
			{
				SkillTabTo(hit.Tab);
				return;
			}
			if (hit.Tab >= 0)
			{
				_tab = hit.Tab;
				_sel = -1;
				_scroll = 0;
				return;
			}
			_sel = hit.Index;
			if (hit.Col >= 0)
				_col = hit.Col;
			if (BarOn(hit.Index) != null)
				SetBarAt(hit.Index, button.Position.X);
			else if (_view == View.Music && hit.Index == Music.Songs.Length) // the player row: back, pause or next by where you click
				MusicRow(0, button.Position.X < 260 ? -1 : button.Position.X < 300 ? 0 : 1, enter: false);
			else
				Activate();
		}
	}

	private (Rect2 Rect, int Index, int Tab, int Col)? HitAt(Vector2 at)
	{
		foreach (var hit in _hits)
		{
			if (hit.Rect.HasPoint(at))
				return hit;
		}
		return null;
	}

	// ---------------------------------------------------------------- drawing
	public override void _Draw()
	{
		_hits.Clear();
		if (_tree != null)
			_tree.Visible = _view == View.Skills;
		if (_view == View.Loading && _shownAt == 0)
			return; // a quick load never shows the loading screen
		ulong now = Time.GetTicksMsec();
		if (!Paused)
			Backdrop(now);
		switch (_view)
		{
			case View.Main:
				DrawMain(now);
				break;
			case View.Pause:
				DrawPause(now);
				break;
			case View.Load:
				DrawLoad(now);
				break;
			case View.NewGame:
				DrawNewGame(now);
				break;
			case View.Settings:
				DrawSettings(now);
				break;
			case View.Music:
				DrawMusic(now);
				break;
			case View.Skills:
				DrawSkills(now);
				break;
			case View.Keymap:
				DrawKeymap(now);
				break;
			case View.Loading:
				DrawLoading(now);
				break;
			default:
				DrawConfirm(now);
				break;
		}
		// Over everything: a tracking band rolling down (not on settings, skills or keymap, to keep them easy to read) and scanlines.
		if (_view is not (View.Settings or View.Skills or View.Keymap) && Settings.Flashes)
			this.Band((int)(now / 38 % (H + 40)) - 20, now);
		this.Lines();
		if (_toast != null && now < _toastUntil)
		{
			float toastWidth = Width(_toast);
			this.R(200 - toastWidth / 2 - 6, 176, toastWidth + 12, 15, new Color(0f, 0f, 0f, 0.75f));
			this.Osd(_toast, 200, 188, Colors.White, HorizontalAlignment.Center);
		}
	}

	// The main menu's ground: dark, a purple glow from the top, static.
	private void Backdrop(ulong now)
	{
		this.R(0, 0, W, H, Ink);
		for (int y = 0; y < H; y += 3)
			this.R(0, y, W, 3, new Color(60 / 255f, 14 / 255f, 120 / 255f, 0.55f * (1f - (float)y / H)));
		uint seed = (uint)(Settings.Flashes ? now / 50 : 0) * 9301u + 49297u; // with flashes off, still
		for (uint speck = 0; speck < 280; speck++)
		{
			seed = Hash(seed + speck);
			float shade = (90 + seed % 130) / 255f;
			this.R(seed % W, (seed >> 9) % H, 1, 1, new Color(shade, shade, Math.Min(shade + 0.1f, 1f), 0.35f));
		}
	}

	// PLAY or PAUSE in the top left, the timecode in the bottom right (on the Esc menu: time on this floor).
	private void Corner(ulong now)
	{
		float labelWidth = this.Osd(Paused ? "PAUSE" : "PLAY", 16, 26, Colors.White);
		if (Paused)
			this.PauseSign(16 + labelWidth + 7, 15, Colors.White);
		else
			this.Tri(16 + labelWidth + 7, 15, Colors.White);
		this.Osd(Timecode(Paused ? _opened - Main.FloorStarted : now - _opened), W - 16, H - 12, Colors.White, HorizontalAlignment.Right);
	}

	// ---------------------------------------------------------------- the pieces every page is made of
	// A page under the corner: its dark band and its title.
	private void Page(ulong now, string title)
	{
		Corner(now);
		Panel(34, 186);
		this.Osd(title, 34, 56, Colors.White);
	}

	// The dark band a page or a question sits on.
	private void Panel(float top, float height) => this.R(0, top, W, height, new Color(0f, 0f, 0f, 0.6f));

	// One line of a list; the picked one inverted, like a VCR menu: a white bar with a pointer. A `width`
	// sets the bar across the page; 0 fits it to the label. `off`: the label's colour when not picked.
	// `col`: the column a click on it picks, on a page whose lines have boxes (see Box).
	private void Line(string label, int index, float x, float y, float width = 0, Color? off = null, int col = -1)
	{
		float box = width > 0 ? width : Width(label) + 26;
		if (_sel == index)
		{
			this.R(x - 6, y - 12, box, 15, Colors.White);
			this.Tri(x - 1, y - 10, Ink);
			this.Text(label, x + 12, y, OsdFont, 16, Ink);
		}
		else
		{
			this.Osd(label, x + 12, y, off ?? Soft);
		}
		_hits.Add((new Rect2(x - 6, y - 12, width > 0 ? width : Math.Max(240, box), 15), index, -1, col));
	}

	// A small box on line `index`, its column `col` (a key, DELETE): dark, outlined when picked. What's in it
	// is drawn over it.
	private void Box(float x, float y, float width, float height, bool picked, int index, int col)
	{
		this.R(x, y, width, height, new Color(0f, 0f, 0f, 0.4f));
		if (picked)
			this.Outline(x - 1, y - 1, width + 2, height + 2, Colors.White);
		_hits.Add((new Rect2(x - 1, y - 1, width + 2, height + 2), index, -1, col));
	}

	// A value at the right end of its line (ON, OFF, 1600 X 900...); on the picked line between arrows: left
	// and right change it. A locked one is greyed out, with no arrows.
	private void Value(string text, float y, bool on, bool locked = false)
	{
		const float right = 354;
		Color ink = on ? Ink : locked ? Dim : Colors.White;
		float textWidth = on ? this.Text(text, right, y, OsdFont, 16, ink, HorizontalAlignment.Right) : this.Osd(text, right, y, ink, HorizontalAlignment.Right);
		if (!on || locked)
			return;
		this.Tri(right - textWidth - 9, y - 9, ink, left: true, size: 5);
		this.Tri(right + 5, y - 9, ink, size: 5);
	}

	// A value from 0 to 10 as ten blocks, the same on every page (volumes, screen shake). Left and right
	// step it; a click or drag sets the block under the mouse (left of the first block: 0).
	private const float BarLeft = 284;
	private const float BarStep = 8;

	private void Bar(float y, int value, bool on)
	{
		for (int block = 0; block < 10; block++)
			this.R(BarLeft + block * BarStep, y - 10, BarStep - 2, 9, block < value ? (on ? Ink : Colors.White) : on ? new Color("c9c3d8") : Track);
	}

	// What the bar on row `index` of this page sets; null when that row has none.
	private Action<int> BarOn(int index)
	{
		if (_view == View.Music && index == Music.Songs.Length + Array.IndexOf(MusicRows, "VOLUME"))
			return Music.SetVolume;
		if (_view == View.Settings && _tab != ControlsTab && index >= 0 && index < Rows[_tab].Length && Rows[_tab][index].Kind == "bar")
		{
			string key = Rows[_tab][index].Key;
			return value => Settings.Set(key, value);
		}
		return null;
	}

	private void SetBarAt(int index, float x)
	{
		if (x >= BarLeft - 6 && BarOn(index) is { } set)
			set(Math.Clamp((int)Mathf.Floor((x - BarLeft) / BarStep) + 1, 0, 10));
	}

	// A thin bar filling up from the left: how much is done, 0 to 1 (the loading screen, a song).
	private void Progress(float x, float y, float width, float done)
	{
		this.R(x, y, width, 3, Track);
		this.R(x, y, Mathf.Round(width * done), 3, Colors.White);
	}

	// Scrolls a list of `count` lines, `shown` at a time, to keep the picked line in view.
	private void KeepInView(int count, int shown)
	{
		if (_sel >= 0 && _sel < count)
			_scroll = Math.Clamp(_scroll, _sel - shown + 1, _sel);
		_scroll = Math.Clamp(_scroll, 0, Math.Max(0, count - shown));
	}

	// Where you are in a list longer than its view (counted in lines or pixels): a thin track and a thumb.
	private void Scrollbar(float x, int top, int height, int total, int shown, int scroll)
	{
		if (total <= shown)
			return;
		int thumb = Math.Max(10, height * shown / total);
		this.R(x + 1, top, 1, height, Track);
		this.R(x, top + (height - thumb) * scroll / (total - shown), 3, thumb, Colors.White);
	}

	// A vertical list of menu lines with a small gap before the last item (QUIT, QUIT TO MENU, BACK).
	private void DrawList(string[] items, float y)
	{
		for (int i = 0; i < items.Length; i++)
		{
			if (i == items.Length - 1)
				y += 6;
			Line(items[i], i, 34, y);
			y += 17;
		}
	}

	// ---------------------------------------------------------------- the pages
	private void DrawMain(ulong now)
	{
		Corner(now);
		int jitterX = Settings.Flashes && now / 2700 % 3 == 0 && now % 2700 < 140 ? 3 : 0; // now and then the title slips
		this.Osd("RENT DAY", 34 + jitterX, 74, Colors.White, font: TitleFont, size: 32, split: 2);
		DrawList(MainItems().Select(item => item == "CONTINUE" ? $"CONTINUE  {_saves[0].Name}, FLOOR {_saves[0].Data.Floor}" : item).ToArray(), 106);
	}

	private void DrawPause(ulong now)
	{
		Corner(now);
		Panel(76, 125);
		DrawList(PauseItems, 100);
	}

	private void DrawLoad(ulong now)
	{
		const int shown = 5;
		const int top = 80;
		Page(now, "TAPE INDEX");
		if (_saves.Count == 0)
			this.Osd("NO SAVES YET", 46, top, Dim);
		KeepInView(_saves.Count, shown);
		for (int i = _scroll; i < Math.Min(_saves.Count, _scroll + shown); i++)
		{
			SaveGame.Entry save = _saves[i];
			float y = top + (i - _scroll) * 18;
			bool delete = _sel == i && _col == 1;
			Line($"{save.Name,-16}  FL.{save.Data.Floor:00}  {save.Data.Saved:MM/dd HH:mm}", i, 34, y, 270, col: 0);
			Box(306, y - 11, 56, 13, delete, i, 1);
			this.Text("DELETE", 334, y - 2, SmallFont, 8, delete ? Colors.White : Dim, HorizontalAlignment.Center);
		}
		Scrollbar(372, top - 12, shown * 18 - 3, _saves.Count, shown, _scroll);
		Line("BACK", _saves.Count, 34, top + Math.Min(Math.Max(_saves.Count, 1), shown) * 18 + 10);
	}

	// Naming a new playthrough: a made-up name to keep or type over, START, another name, BACK.
	private void DrawNewGame(ulong now)
	{
		Page(now, "NEW GAME");
		this.Osd("NAME", 46, 92, Dim);
		this.R(96, 79, 200, 17, new Color(0f, 0f, 0f, 0.4f));
		float nameWidth = this.Text(_name, 102, 92, OsdFont, 16, Colors.White);
		if (!Settings.Flashes || now / 500 % 2 == 0)
			this.R(103 + nameWidth, 82, 2, 12, Colors.White); // the cursor
		DrawList(new[] { "START", "NEW NAME", "BACK" }, 122);
		this.Text("TYPE TO CHANGE THE NAME", 34, 212, SmallFont, 8, Dim);
	}

	private void DrawSettings(ulong now)
	{
		Page(now, "SETTINGS");
		float x = 34;
		for (int i = 0; i < Tabs.Length; i++)
		{
			float tabWidth = Width(Tabs[i]);
			if (_tab == i)
			{
				this.R(x - 4, 64, tabWidth + 8, 15, Colors.White);
				this.Text(Tabs[i], x, 76, OsdFont, 16, Ink);
			}
			else
			{
				this.Osd(Tabs[i], x, 76, Dim);
			}
			_hits.Add((new Rect2(x - 4, 64, tabWidth + 8, 15), -1, i, -1));
			x += tabWidth + 16;
		}
		if (_sel == -1)
			this.Tri(22, 67, Colors.White);
		this.R(30, 84, 340, 1, Faint);
		if (_tab == ControlsTab)
		{
			DrawKeys();
			return;
		}
		Row[] rows = Rows[_tab];
		const int maxShown = 6;
		bool scrolls = rows.Length > maxShown;
		if (scrolls)
			KeepInView(rows.Length, maxShown);
		int start = scrolls ? _scroll : 0;
		int count = scrolls ? Math.Min(maxShown, rows.Length - start) : rows.Length;
		float width = scrolls ? 338 : 344;
		for (int i = 0; i < count; i++)
		{
			int rowIndex = start + i;
			Row row = rows[rowIndex];
			float y = 100 + i * 15;
			Line(row.Label, rowIndex, 34, y, width);
			if (row.Kind == "action")
				continue;
			int value = Settings.Values[row.Key];
			if (row.Kind == "bar")
				Bar(y, value, _sel == rowIndex);
			else
				Value(Settings.Shown(row.Key) ?? (row.Kind == "toggle" ? (value == 1 ? "ON" : "OFF") : row.Choices[Math.Min(value, row.Choices.Length - 1)]),
					y, _sel == rowIndex, Settings.Locked(row.Key) != null);
		}
		if (scrolls)
			Scrollbar(374, 90, maxShown * 15 - 2, rows.Length, maxShown, _scroll);
		Line("BACK", rows.Length, 34, 100 + count * 15 + 5, width);
	}

	// The MUSIC page: the floor song playing, and back / pause / next, shuffle, loop, volume.
	private static void MusicRow(int row, int dir, bool enter)
	{
		switch (MusicRows[row])
		{
			case "PLAYER":
				if (enter || dir == 0)
					Music.TogglePause();
				else
					Music.Skip(dir);
				break;
			case "SHUFFLE":
				Music.SetShuffle(!Music.Shuffle);
				break;
			case "LOOP":
				Music.SetLoop(!Music.Loop);
				break;
			case "VOLUME":
				if (!enter) // left and right; a click or drag sets it on the bar (SetBarAt)
					Music.SetVolume(Music.Volume + dir);
				break;
		}
	}

	private void DrawMusic(ulong now)
	{
		const int shown = 8;
		const int top = 80;
		int songs = Music.Songs.Length;
		Page(now, "MUSIC");

		// left: the floor songs; pick one to play it
		KeepInView(songs, shown);
		for (int i = _scroll; i < Math.Min(songs, _scroll + shown); i++)
		{
			float y = top + (i - _scroll) * 15;
			bool on = _sel == i;
			bool playing = Music.OnFloorSong && Music.Current == i;
			Line(Music.Songs[i].Replace('_', ' ').ToUpperInvariant(), i, 34, y, 172, playing ? Colors.White : Soft);
			if (playing) // what's playing: a little bar, or a pause sign
			{
				Color mark = on ? Ink : Magenta;
				if (Music.Paused)
				{
					this.PauseSign(186, y - 10, mark);
				}
				else
				{
					for (int bar = 0; bar < 3; bar++)
					{
						int barHeight = (int)(3 + 3 * Mathf.Sin(now / 120f + bar * 2));
						this.R(184 + bar * 3, y - 2 - barHeight, 2, barHeight + 1, mark);
					}
				}
			}
		}
		Scrollbar(202, top - 12, shown * 15, songs, shown, _scroll);
		this.Text("N  NEXT SONG, ANY TIME", 34, 212, SmallFont, 8, Dim);

		// right: what's playing, then the controls
		const float x = 214;
		const float right = 370;
		if (Music.OnFloorSong)
		{
			this.Text("NOW PLAYING", x, 58, SmallFont, 8, Dim);
			this.Osd(Music.Title, x, 76, Colors.White);
			float length = Mathf.Max(Music.Length, 1f);
			float at = Mathf.Min(Music.Position, length);
			Progress(x, 84, right - x, at / length);
			this.Text(Clock(at), x, 99, SmallFont, 8, Dim);
			this.Text(Clock(length), right, 99, SmallFont, 8, Dim, HorizontalAlignment.Right);
		}
		else
		{
			this.Osd("FLOOR CLEARED", x, 76, Dim);
		}

		for (int i = 0; i < MusicRows.Length; i++)
		{
			string row = MusicRows[i];
			int index = songs + i;
			bool on = _sel == index;
			float y = 126 + i * 15 + (row == "BACK" ? 6 : 0);
			Line(row == "PLAYER" ? "" : row, index, x, y, right - x + 8);
			Color ink = on ? Ink : Soft;
			switch (row)
			{
				case "PLAYER": // back, pause or play, next
					this.Tri(x + 18, y - 10, ink, left: true);
					this.Tri(x + 23, y - 10, ink, left: true);
					if (Music.Paused)
						this.Tri(x + 58, y - 10, ink);
					else
						this.PauseSign(x + 58, y - 10, ink);
					this.Tri(x + 98, y - 10, ink);
					this.Tri(x + 103, y - 10, ink);
					break;
				case "SHUFFLE":
					Value(Music.Shuffle ? "ON" : "OFF", y, on);
					break;
				case "LOOP":
					Value(Music.Loop ? "ON" : "OFF", y, on);
					break;
				case "VOLUME":
					Bar(y, Music.Volume, on);
					break;
			}
		}
	}

	private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

	// The controls tab: a scrolling list of groups, each action with its main and second key.
	private void DrawKeys()
	{
		const int top = 88;
		const int bottom = 200;
		const int view = bottom - top;
		const int rowHeight = 14;
		const int headHeight = 16;
		var lines = new List<(int Y, int Height, int Key, string Group)>();
		int y = 0;
		int keyIndex = 0;
		foreach (var entry in Keys)
		{
			lines.Add(entry.Group != null ? (y, headHeight, -1, entry.Group) : (y, rowHeight, keyIndex++, null));
			y += entry.Group != null ? headHeight : rowHeight;
		}
		int total = y;
		int current = lines.FindIndex(line => line.Key == _sel);
		if (current >= 0) // keep the picked line in view, with its group's heading when it's the first in the group
		{
			bool firstInGroup = current > 0 && lines[current - 1].Group != null;
			_scroll = Math.Min(_scroll, firstInGroup ? lines[current].Y - headHeight : lines[current].Y);
			_scroll = Math.Max(_scroll, lines[current].Y + rowHeight - view);
		}
		else if (_sel == -1)
		{
			_scroll = 0;
		}
		_scroll = Math.Clamp(_scroll, 0, total - view);

		foreach (var line in lines)
		{
			int lineY = top + line.Y - _scroll;
			if (lineY < top || lineY + line.Height > bottom)
				continue; // only whole lines
			if (line.Group != null)
			{
				float groupWidth = Width(line.Group);
				this.R(46, lineY + 8, 200 - groupWidth / 2 - 54, 1, Faint);
				this.R(208 + groupWidth / 2, lineY + 8, 154 - groupWidth / 2, 1, Faint);
				this.Osd(line.Group, 200, lineY + 13, Colors.White, HorizontalAlignment.Center);
				continue;
			}
			bool on = _sel == line.Key;
			bool reset = KeyRows[line.Key].Action == "";
			if (on)
			{
				this.R(28, lineY, 344, rowHeight - 1, new Color(1f, 1f, 1f, 0.16f));
				this.Tri(33, lineY + 2, Colors.White);
			}
			this.Osd(KeyRows[line.Key].Label, 46, lineY + 11, on ? Colors.White : Soft);
			_hits.Add((new Rect2(28, lineY, reset ? 344 : 166, rowHeight), line.Key, -1, -1));
			for (int col = 0; col < 2 && !reset; col++)
			{
				float boxX = col == 1 ? 282 : 196;
				const float boxWidth = 80;
				Box(boxX, lineY + 1, boxWidth, rowHeight - 3, on && _col == col, line.Key, col);
				if (on && _col == col && _rebinding)
					this.Text("PRESS A KEY", boxX + boxWidth / 2, lineY + 9, SmallFont, 8, Colors.White, HorizontalAlignment.Center);
				else
					Keycap(KeyName(KeyRows[line.Key].Action, col), boxX + boxWidth / 2, lineY + 6);
			}
		}
		Scrollbar(372, top, view, total, view, _scroll);
		Line("BACK", KeyRows.Length, 34, 212);
		if (_rebinding)
		{
			this.Text("A KEY OR MOUSE BUTTON  ESC CANCELS", 372, 211, SmallFont, 8, Dim, HorizontalAlignment.Right);
		}
		else
		{
			const float kmW = 104, kmH = 12;
			float kmX = 196, kmY = 202;
			this.R(kmX, kmY, kmW, kmH, KeyIdleFill);
			this.Outline(kmX, kmY, kmW, kmH, Cyan);
			this.Text("VISUAL KEYMAP", kmX + kmW / 2f, kmY + 9, SmallFont, 8, Cyan, HorizontalAlignment.Center);
			_hits.Add((new Rect2(kmX, kmY, kmW, kmH), KeymapHitOpenFromControls, -1, -1));
		}
	}

	// A key as a little white keycap; a mouse button as a mouse with that button lit.
	private void Keycap(string key, float centerX, float centerY)
	{
		if (key == "")
			return;
		if (key is "LMB" or "RMB" or "MMB")
		{
			float x = Mathf.Round(centerX) - 3;
			float y = centerY - 5;
			this.R(x + 1, y, 5, 1, Colors.White);
			this.R(x + 1, y + 10, 5, 1, Colors.White);
			this.R(x, y + 1, 1, 9, Colors.White);
			this.R(x + 6, y + 1, 1, 9, Colors.White);
			this.R(x + 1, y + 1, 5, 9, Ink);
			this.R(x + 1, y + 4, 5, 1, Colors.White);
			this.R(x + 3, y + 1, 1, 3, key == "MMB" ? Cyan : Colors.White);
			if (key is "LMB" or "RMB")
				this.R(key == "RMB" ? x + 4 : x + 1, y + 1, 2, 3, Pink);
			return;
		}
		float keyWidth = Math.Max(11, Width(key, SmallFont, 8) + 6);
		float left = Mathf.Round(centerX - keyWidth / 2);
		this.R(left, centerY - 5, keyWidth, 10, Colors.White);
		this.R(left, centerY + 5, keyWidth, 1, Dim);
		this.Text(key, centerX, centerY + 3, SmallFont, 8, Ink, HorizontalAlignment.Center);
	}

	// Cached so drawing the HUD keycap or the Controls tab doesn't query InputMap every frame; cleared by Settings on key changes.
	private static readonly Dictionary<(string Action, int Index), string> KeyCache = new();
	internal static void ClearKeyCache() => KeyCache.Clear();

	public static string KeyName(string action, int index)
	{
		if (KeyCache.TryGetValue((action, index), out string cached))
			return cached;
		List<InputEvent> keys = Settings.KeysOf(action);
		return KeyCache[(action, index)] = index < keys.Count ? KeyLabel(keys[index]) : "";
	}

	private static string KeyLabel(InputEvent key) => key switch
	{
		InputEventMouseButton { ButtonIndex: MouseButton.Left } => "LMB",
		InputEventMouseButton { ButtonIndex: MouseButton.Right } => "RMB",
		InputEventMouseButton { ButtonIndex: MouseButton.Middle } => "MMB",
		InputEventMouseButton { ButtonIndex: MouseButton.Xbutton1 } => "M4",
		InputEventMouseButton { ButtonIndex: MouseButton.Xbutton2 } => "M5",
		InputEventMouseButton mouse => "MOUSE " + (int)mouse.ButtonIndex,
		InputEventKey keyEvent => OS.GetKeycodeString(keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode).ToUpperInvariant().Replace("ESCAPE", "ESC"),
		_ => "",
	};

	private void DrawConfirm(ulong now)
	{
		Corner(now);
		Panel(72, 88);
		this.Osd(_askLine, 200, 102, Colors.White, HorizontalAlignment.Center);
		this.Osd(_askSub, 200, 118, Dim, HorizontalAlignment.Center);
		string[] answers = { "NO", "YES" };
		for (int i = 0; i < answers.Length; i++)
		{
			float x = 170 + i * 60;
			if (_sel == i)
				this.R(x - 18, 130, 36, 15, Colors.White);
			this.Text(answers[i], x, 142, OsdFont, 16, _sel == i ? Ink : Soft, HorizontalAlignment.Center);
			_hits.Add((new Rect2(x - 18, 130, 36, 15), i, -1, -1));
		}
	}
}
