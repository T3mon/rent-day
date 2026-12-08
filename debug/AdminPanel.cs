using System;
using System.Linq;
using Godot;

namespace RentDay;

// The admin panel: F1 in a run from the editor, or in a demo build (the export preset's "demo" feature;
// other exports have none). Every testing switch of DevSettings, live, plus tools: a weapon in your hand,
// any floor, a restart, every enemy dead. The game pauses while it's open; F1 or Esc closes it. In editor
// runs switches are saved to the settings file, so the next run starts with them too; a demo forgets them
// when it quits. Drawn at the window's own resolution, so it reads clearly over the pixel art.
//
// Laid out like a settings screen: centred over the dimmed game, switches on the left (label left, switch
// right, a dot on any that differ from a normal game), actions on the right (buttons that wrap), Reset
// alone at the bottom. Every switch explains itself on hover.
public partial class AdminPanel : Control
{
	public int FloorCount = 1;
	public Action Changed; // a switch was flipped: the list of active ones needs redoing

	private const int FontSize = 22;
	private const int SmallSize = 16;
	private const int Gap = 6;
	private const int ColumnWidth = 300;

	// Every weapon in weapons/ but bare fists: guns first.
	private static readonly WeaponData[] Weapons = ResourceLoader.ListDirectory("res://weapons")
		.Where(file => file.EndsWith(".tres") && file != "fists.tres" && file != "heavy_fists.tres")
		.Select(file => GD.Load<Resource>("res://weapons/" + file) as WeaponData)
		.Where(weapon => weapon != null)
		.OrderBy(weapon => weapon.Melee)
		.ThenBy(weapon => weapon.Name)
		.ToArray();

	// The switches: off, a light outline with its knob to the left; on, pink with a white knob to the right.
	// (The default off switch is dark grey, lost on the dark panel.)
	private static readonly Texture2D Off = SwitchPicture(false);
	private static readonly Texture2D On = SwitchPicture(true);
	private static Theme _baseTheme;
	private Label _changedCount;

	private static ImageTexture SwitchPicture(bool on)
	{
		const int Width = 36;
		const int Height = 20;
		const int Radius = Height / 2;
		var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				var at = new Vector2(x + 0.5f, y + 0.5f);
				float pill = at.DistanceTo(new Vector2(Mathf.Clamp(at.X, Radius, Width - Radius), Radius));
				float knob = at.DistanceTo(new Vector2(on ? Width - Radius : Radius, Radius));
				if (knob <= Radius - 4)
					image.SetPixel(x, y, on ? Colors.White : Style.Soft);
				else if (pill <= Radius && (on || pill > Radius - 2))
					image.SetPixel(x, y, on ? Style.Pink : Style.Soft);
			}
		}
		return ImageTexture.CreateFromImage(image);
	}

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always; // it runs while the game is paused
		DevSettings settings = DevSettings.Current;
		DevSettings normal = DevSettings.Normal;

		// The paused game, dimmed: the panel is the only thing to look at.
		AddChild(new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f), MouseFilter = MouseFilterEnum.Stop, Size = GetViewport().GetVisibleRect().Size });

		var page = new VBoxContainer();
		page.AddThemeConstantOverride("separation", 10);

		// Title bar: what this is, how many switches differ from a normal game, how to close it.
		var title = new HBoxContainer();
		title.AddChild(new Label { Text = "ADMIN PANEL", ThemeTypeVariation = "Title" });
		_changedCount = new Label { ThemeTypeVariation = "Hint", SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
		title.AddChild(_changedCount);
		title.AddChild(new Label { Text = "F1 / Esc  close", ThemeTypeVariation = "Hint", VerticalAlignment = VerticalAlignment.Center });
		page.AddChild(title);
		page.AddChild(new HSeparator());

		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 24);
		page.AddChild(columns);
		VBoxContainer left = Column(columns);
		VBoxContainer right = Column(columns);

		// Build every boolean switch row from DevSettings.Switches so new switches appear here automatically.
		string currentGroup = null;
		foreach (DevSettings.SwitchDef entry in DevSettings.Switches)
		{
			if (entry.Group != currentGroup)
			{
				currentGroup = entry.Group;
				Section(left, currentGroup);
			}
			bool normalValue = entry.Get(normal);
			var row = new HBoxContainer();
			ColorRect dot = Dot(row, entry.Get(settings) != normalValue);
			var toggle = new CheckButton { Text = entry.Label, ButtonPressed = entry.Get(settings), TooltipText = entry.Tip, SizeFlagsHorizontal = SizeFlags.ExpandFill };
			toggle.AddThemeIconOverride("checked", On);
			toggle.AddThemeIconOverride("unchecked", Off);
			toggle.Toggled += value =>
			{
				entry.Set(settings, value);
				dot.Modulate = Shown(value != normalValue);
				Flipped();
			};
			row.AddChild(toggle);
			left.AddChild(row);
		}

		Section(right, "WEAPONS");
		Hint(right, "Put in your hand now");
		HFlowContainer give = Flow(right);
		foreach (WeaponData weapon in Weapons)
		{
			WeaponData chosen = weapon;
			AddButton(give, chosen.Name, "Equip it with a full load.", () => (GetTree().GetFirstNodeInGroup("player") as Player)?.Equip(chosen, chosen.Ammo));
		}
		Choice(right, "Start floors with", "Every floor starts with this in your hand.",
			["Nothing", .. Weapons.Select(weapon => weapon.Name)], Array.IndexOf(Weapons, settings.StartWeapon) + 1,
			index => settings.StartWeapon = index == 0 ? null : Weapons[index - 1], () => settings.StartWeapon != normal.StartWeapon);

		Section(right, "FLOORS");
		Hint(right, "Go to (closes the panel)");
		HFlowContainer go = Flow(right);
		for (int floor = 1; floor <= FloorCount; floor++)
		{
			int targetFloor = floor;
			AddButton(go, targetFloor.ToString(), $"Start floor {targetFloor}.", () => Close(() => Main.GoTo(GetTree(), targetFloor)));
		}
		if (ResourceLoader.Exists(Main.TestLevelPath)) // left out of exports
			AddButton(go, "Test level", "The gym: every weapon, a room per enemy type.", () => Close(() => Main.GoToTestLevel(GetTree())));
		Choice(right, "New game starts on", "Floor a new game begins on.",
			Enumerable.Range(1, FloorCount).Select(floor => "Floor " + floor).ToArray(), Math.Clamp(settings.StartFloor, 1, FloorCount) - 1,
			index => settings.StartFloor = index + 1, () => settings.StartFloor != normal.StartFloor);

		Section(right, "THIS FLOOR");
		HFlowContainer tools = Flow(right);
		AddButton(tools, "Restart floor", "Start this floor over. Closes the panel.", () => Close(() => GetTree().ReloadCurrentScene()));
		AddButton(tools, "Kill all enemies", "Every enemy on this floor dies. Closes the panel.", () => Close(() =>
		{
			foreach (Enemy enemy in GetTree().GetNodesInGroup("enemies").OfType<Enemy>().Where(enemy => !enemy.IsDead))
				enemy.Die(Vector2.Right);
		}));

		// Reset: apart from everything else, at the bottom, so it's never hit by accident.
		page.AddChild(new HSeparator());
		var bottom = new HBoxContainer();
		var reset = new Button { Text = "Reset all to normal", TooltipText = "Every switch back to how a normal game plays.", ThemeTypeVariation = "Danger" };
		reset.Pressed += () =>
		{
			settings.Reset();
			Flipped();
			GetParent().AddChild(new AdminPanel { FloorCount = FloorCount, Changed = Changed }); // drawn anew, showing the normal values
			QueueFree();
		};
		bottom.AddChild(reset);
		bottom.AddChild(new Label { Text = OS.IsDebugBuild() ? "Switches are kept for the next run." : "Switches last until you quit.", ThemeTypeVariation = "Hint", SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
		page.AddChild(bottom);

		var box = new PanelContainer { Theme = (_baseTheme ??= PanelTheme()).Duplicate() as Theme };
		var margin = new MarginContainer();
		foreach (string side in new[] { "left", "top", "right", "bottom" })
			margin.AddThemeConstantOverride("margin_" + side, 18);
		margin.AddChild(page);
		box.AddChild(margin);
		AddChild(box);
		CountChanged();

		// One unit a window pixel, not a pixel of the art (which the window scales up); centred.
		// A small window shrinks it to fit.
		Vector2 screen = GetViewport().GetVisibleRect().Size;
		box.ResetSize();
		float scale = screen.Y / Math.Max(DisplayServer.WindowGetSize().Y, 1);
		scale = Math.Min(scale, Math.Min(screen.X * 0.96f / box.Size.X, screen.Y * 0.96f / box.Size.Y));
		box.Scale = new Vector2(scale, scale);
		box.Position = ((screen - box.Size * scale) / 2f).Floor();

		// Tooltips pop up outside the scaled box, so they get the same scale by hand.
		var tip = new StyleBoxFlat { BgColor = Style.Ink };
		tip.SetContentMarginAll(4f * scale);
		tip.ContentMarginLeft = tip.ContentMarginRight = 8f * scale;
		box.Theme.SetStylebox("panel", "TooltipPanel", tip);
		box.Theme.SetFontSize("font_size", "TooltipLabel", Mathf.Max(1, Mathf.RoundToInt(18 * scale)));

		// Keyboard and gamepad work too: start on the first switch.
		left.GetChildren().OfType<Control>().SelectMany(row => row.GetChildren().OfType<CheckButton>()).FirstOrDefault()?.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e.IsActionPressed("admin_panel") || e.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			Close();
		}
	}

	// Back to the game, then `then` (a tool that reloads or kills runs on the unpaused game).
	private void Close(Action then = null)
	{
		GetTree().Paused = false;
		QueueFree();
		then?.Invoke();
	}

	private void Flipped()
	{
		DevSettings.Current.Save();
		Changed?.Invoke();
		CountChanged();
	}

	// "3 changed" in the title: how far this run is from a normal game.
	private void CountChanged()
	{
		string summary = DevSettings.Current.ActiveSummary();
		int count = summary == "" ? 0 : summary.Split("  ").Length;
		_changedCount.Text = count == 0 ? "   all normal" : $"   {count} changed";
	}

	// The panel's look: the game's pixel font and colours, flat dark boxes, a pink frame and focus ring.
	private static Theme PanelTheme()
	{
		static StyleBoxFlat Box(Color fill, Color border, int width = 1, int pad = 6)
		{
			var style = new StyleBoxFlat { BgColor = fill, BorderColor = border };
			style.SetBorderWidthAll(width);
			style.SetContentMarginAll(pad);
			style.ContentMarginLeft = style.ContentMarginRight = pad + 4;
			return style;
		}

		var theme = new Theme { DefaultFont = Style.OsdFont, DefaultFontSize = FontSize };
		theme.SetStylebox("panel", "PanelContainer", Box(new Color(0.05f, 0.01f, 0.13f, 0.97f), Style.Pink, 2, 0));

		StyleBoxFlat normal = Box(new Color(1f, 1f, 1f, 0.06f), Style.Faint);
		StyleBoxFlat hover = Box(new Color(1f, 1f, 1f, 0.14f), Style.Soft);
		StyleBoxFlat pressed = Box(new Color(Style.Pink, 0.35f), Style.Pink);
		StyleBoxFlat focus = Box(Colors.Transparent, Style.Cyan, 2);
		focus.DrawCenter = false;
		StyleBoxFlat flat = Box(Colors.Transparent, Colors.Transparent, 0, 2);
		StyleBoxFlat flatHover = Box(new Color(1f, 1f, 1f, 0.06f), Colors.Transparent, 0, 2);

		foreach (string type in new[] { "Button", "OptionButton" })
		{
			theme.SetStylebox("normal", type, normal);
			theme.SetStylebox("hover", type, hover);
			theme.SetStylebox("pressed", type, pressed);
			theme.SetStylebox("hover_pressed", type, pressed);
			theme.SetStylebox("focus", type, focus);
			theme.SetColor("font_color", type, Style.Soft);
			theme.SetColor("font_hover_color", type, Colors.White);
			theme.SetColor("font_pressed_color", type, Colors.White);
		}
		theme.SetStylebox("normal", "CheckButton", flat);
		theme.SetStylebox("hover", "CheckButton", flatHover);
		theme.SetStylebox("pressed", "CheckButton", flat);
		theme.SetStylebox("hover_pressed", "CheckButton", flatHover);
		theme.SetStylebox("focus", "CheckButton", focus);
		foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
			theme.SetColor(state, "CheckButton", Style.Soft);

		// Reset: outlined in pink, so it reads as the one button that undoes things.
		theme.SetTypeVariation("Danger", "Button");
		theme.SetStylebox("normal", "Danger", Box(Colors.Transparent, Style.Pink));
		theme.SetStylebox("hover", "Danger", Box(new Color(Style.Pink, 0.25f), Style.Pink));
		theme.SetColor("font_color", "Danger", Style.Pink);

		theme.SetColor("font_color", "Label", Style.Soft);
		theme.SetTypeVariation("Title", "Label");
		theme.SetColor("font_color", "Title", Colors.White);
		theme.SetFontSize("font_size", "Title", 28);
		theme.SetTypeVariation("Section", "Label");
		theme.SetColor("font_color", "Section", Style.Pink);
		theme.SetFont("font", "Section", Style.SmallFont);
		theme.SetFontSize("font_size", "Section", SmallSize);
		theme.SetTypeVariation("Hint", "Label");
		theme.SetColor("font_color", "Hint", Style.Dim);
		theme.SetFontSize("font_size", "Hint", 20);

		theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Style.Faint, Thickness = 1 });
		theme.SetColor("font_color", "TooltipLabel", Style.Soft); // its box and size: scaled in _Ready
		theme.SetStylebox("panel", "PopupMenu", Box(Style.Ink, Style.Pink));
		return theme;
	}

	private static VBoxContainer Column(Container columns)
	{
		var column = new VBoxContainer { CustomMinimumSize = new Vector2(ColumnWidth, 0) };
		column.AddThemeConstantOverride("separation", Gap);
		columns.AddChild(column);
		return column;
	}

	// A small pink heading with space above it, so the sections read as groups.
	private static void Section(Container column, string text)
	{
		if (column.GetChildCount() > 0)
			column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
		column.AddChild(new Label { Text = text, ThemeTypeVariation = "Section" });
	}

	// A small cyan square: "changed from a normal game".
	private static ColorRect Dot(Container row, bool shown)
	{
		var holder = new CenterContainer { CustomMinimumSize = new Vector2(14, 0), TooltipText = "Changed from a normal game" };
		var dot = new ColorRect { Color = Style.Cyan, CustomMinimumSize = new Vector2(6, 6), MouseFilter = MouseFilterEnum.Ignore, Modulate = Shown(shown) };
		holder.AddChild(dot);
		row.AddChild(holder);
		return dot;
	}

	private static Color Shown(bool shown) => shown ? Colors.White : Colors.Transparent;

	private void Choice(Container column, string text, string tip, string[] items, int picked, Action<int> set, Func<bool> changed)
	{
		var row = new HBoxContainer();
		ColorRect dot = Dot(row, changed());
		row.AddChild(new Label { Text = text, TooltipText = tip, MouseFilter = MouseFilterEnum.Stop, SizeFlagsHorizontal = SizeFlags.ExpandFill });
		var choice = new OptionButton { TooltipText = tip, CustomMinimumSize = new Vector2(120, 0) };
		foreach (string item in items)
			choice.AddItem(item);
		choice.Selected = picked;
		choice.ItemSelected += index =>
		{
			set((int)index);
			dot.Modulate = Shown(changed());
			Flipped();
		};
		row.AddChild(choice);
		column.AddChild(row);
	}

	// Buttons that wrap onto the next line instead of widening the panel.
	private static HFlowContainer Flow(Container column)
	{
		var flow = new HFlowContainer();
		flow.AddThemeConstantOverride("h_separation", Gap);
		flow.AddThemeConstantOverride("v_separation", Gap);
		Indent(column).AddChild(flow);
		return flow;
	}

	private static void Hint(Container column, string text) =>
		Indent(column).AddChild(new Label { Text = text, ThemeTypeVariation = "Hint" });

	// In line with the rows, past their "changed" square.
	private static MarginContainer Indent(Container column)
	{
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 18);
		column.AddChild(margin);
		return margin;
	}

	private static void AddButton(Container row, string text, string tip, Action pressed)
	{
		var button = new Button { Text = text, TooltipText = tip, CustomMinimumSize = new Vector2(44, 32) };
		button.Pressed += pressed;
		row.AddChild(button);
	}
}
