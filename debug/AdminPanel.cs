using System;
using System.Linq;
using Godot;

namespace RentDay;

// The admin panel (F1 in editor runs and demo builds): live switches from DevSettings.Switches plus floor/weapon tools.
public partial class AdminPanel : Control
{
	public int FloorCount = 1;
	public Action Changed;

	private const int FontSize = 22, SmallSize = 16, Gap = 6, ColumnWidth = 300;
	private static readonly WeaponData[] Weapons = ResourceLoader.ListDirectory("res://weapons")
		.Where(f => f.EndsWith(".tres") && f != "fists.tres" && f != "heavy_fists.tres")
		.Select(f => GD.Load<Resource>("res://weapons/" + f) as WeaponData).Where(w => w != null)
		.OrderBy(w => w.Melee).ThenBy(w => w.Name).ToArray();
	private static readonly Texture2D Off = SwitchPicture(false), On = SwitchPicture(true);
	private static Theme _baseTheme;
	private Label _changedCount;

	private static ImageTexture SwitchPicture(bool on)
	{
		const int W = 36, H = 20, R = H / 2;
		var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
		for (int y = 0; y < H; y++)
			for (int x = 0; x < W; x++)
			{
				var at = new Vector2(x + 0.5f, y + 0.5f);
				float pill = at.DistanceTo(new Vector2(Mathf.Clamp(at.X, R, W - R), R));
				if (at.DistanceTo(new Vector2(on ? W - R : R, R)) <= R - 4)
					img.SetPixel(x, y, on ? Colors.White : Style.Soft);
				else if (pill <= R && (on || pill > R - 2))
					img.SetPixel(x, y, on ? Style.Pink : Style.Soft);
			}
		return ImageTexture.CreateFromImage(img);
	}

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		DevSettings s = DevSettings.Current, n = DevSettings.Normal;
		AddChild(new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f), MouseFilter = MouseFilterEnum.Stop, Size = GetViewport().GetVisibleRect().Size });

		var page = new VBoxContainer();
		page.AddThemeConstantOverride("separation", 10);
		var title = new HBoxContainer();
		title.AddChild(new Label { Text = "ADMIN PANEL", ThemeTypeVariation = "Title" });
		title.AddChild(_changedCount = new Label { ThemeTypeVariation = "Hint", SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center });
		title.AddChild(new Label { Text = "F1 / Esc  close", ThemeTypeVariation = "Hint", VerticalAlignment = VerticalAlignment.Center });
		page.AddChild(title);
		page.AddChild(new HSeparator());

		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 24);
		page.AddChild(columns);
		VBoxContainer left = Column(columns), right = Column(columns);

		string lastGroup = null;
		foreach (var sw in DevSettings.Switches)
		{
			if (sw.Group != lastGroup) Section(left, lastGroup = sw.Group);
			bool norm = sw.Get(n);
			var row = new HBoxContainer();
			var dot = Dot(row, sw.Get(s) != norm);
			var toggle = new CheckButton { Text = sw.Label, ButtonPressed = sw.Get(s), TooltipText = sw.Tip, SizeFlagsHorizontal = SizeFlags.ExpandFill };
			toggle.AddThemeIconOverride("checked", On);
			toggle.AddThemeIconOverride("unchecked", Off);
			toggle.Toggled += v => { sw.Set(s, v); dot.Modulate = v != norm ? Colors.White : Colors.Transparent; Flipped(); };
			row.AddChild(toggle);
			left.AddChild(row);
		}

		Section(right, "WEAPONS");
		Hint(right, "Put in your hand now");
		var give = Flow(right);
		foreach (WeaponData w in Weapons)
			AddButton(give, w.Name, "Equip it with a full load.", () => (GetTree().GetFirstNodeInGroup("player") as Player)?.Equip(w, w.Ammo));
		Choice(right, "Start floors with", "Every floor starts with this in your hand.",
			["Nothing", .. Weapons.Select(w => w.Name)], Array.IndexOf(Weapons, s.StartWeapon) + 1,
			i => s.StartWeapon = i == 0 ? null : Weapons[i - 1], () => s.StartWeapon != n.StartWeapon);

		Section(right, "FLOORS");
		Hint(right, "Go to (closes the panel)");
		var go = Flow(right);
		for (int f = 1; f <= FloorCount; f++)
		{
			int to = f;
			AddButton(go, to.ToString(), $"Start floor {to}.", () => Close(() => Main.GoTo(GetTree(), to)));
		}
		if (ResourceLoader.Exists(Main.TestLevelPath))
			AddButton(go, "Test level", "The gym: every weapon, a room per enemy type.", () => Close(() => Main.GoToTestLevel(GetTree())));
		Choice(right, "New game starts on", "Floor a new game begins on.",
			Enumerable.Range(1, FloorCount).Select(f => "Floor " + f).ToArray(), Math.Clamp(s.StartFloor, 1, FloorCount) - 1,
			i => s.StartFloor = i + 1, () => s.StartFloor != n.StartFloor);

		Section(right, "THIS FLOOR");
		var tools = Flow(right);
		AddButton(tools, "Restart floor", "Start this floor over. Closes the panel.", () => Close(() => GetTree().ReloadCurrentScene()));
		AddButton(tools, "Kill all enemies", "Every enemy on this floor dies. Closes the panel.", () => Close(() =>
		{
			foreach (Enemy e in GetTree().GetNodesInGroup("enemies").OfType<Enemy>().Where(e => !e.IsDead))
				e.Die(Vector2.Right);
		}));

		page.AddChild(new HSeparator());
		var bottom = new HBoxContainer();
		var reset = new Button { Text = "Reset all to normal", TooltipText = "Every switch back to how a normal game plays.", ThemeTypeVariation = "Danger" };
		reset.Pressed += () => { s.Reset(); Flipped(); GetParent().AddChild(new AdminPanel { FloorCount = FloorCount, Changed = Changed }); QueueFree(); };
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

		Vector2 screen = GetViewport().GetVisibleRect().Size;
		box.ResetSize();
		float scale = Math.Min(screen.Y / Math.Max(DisplayServer.WindowGetSize().Y, 1), Math.Min(screen.X * 0.96f / box.Size.X, screen.Y * 0.96f / box.Size.Y));
		box.Scale = new Vector2(scale, scale);
		box.Position = ((screen - box.Size * scale) / 2f).Floor();
		var tip = new StyleBoxFlat { BgColor = Style.Ink, ContentMarginLeft = 8f * scale, ContentMarginRight = 8f * scale, ContentMarginTop = 4f * scale, ContentMarginBottom = 4f * scale };
		box.Theme.SetStylebox("panel", "TooltipPanel", tip);
		box.Theme.SetFontSize("font_size", "TooltipLabel", Mathf.Max(1, Mathf.RoundToInt(18 * scale)));
		left.GetChildren().OfType<Control>().SelectMany(r => r.GetChildren().OfType<CheckButton>()).FirstOrDefault()?.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e.IsActionPressed("admin_panel") || e.IsActionPressed("ui_cancel")) { GetViewport().SetInputAsHandled(); Close(); }
	}

	private void Close(Action then = null) { GetTree().Paused = false; QueueFree(); then?.Invoke(); }
	private void Flipped() { DevSettings.Current.Save(); Changed?.Invoke(); CountChanged(); }
	private void CountChanged()
	{
		string summary = DevSettings.Current.ActiveSummary();
		_changedCount.Text = summary == "" ? "   all normal" : $"   {summary.Split("  ").Length} changed";
	}

	private static Theme PanelTheme()
	{
		static StyleBoxFlat Box(Color fill, Color border, int w = 1, int pad = 6) => new()
		{
			BgColor = fill, BorderColor = border, BorderWidthLeft = w, BorderWidthTop = w, BorderWidthRight = w, BorderWidthBottom = w,
			ContentMarginLeft = pad + 4, ContentMarginRight = pad + 4, ContentMarginTop = pad, ContentMarginBottom = pad,
		};
		var t = new Theme { DefaultFont = Style.OsdFont, DefaultFontSize = FontSize };
		t.SetStylebox("panel", "PanelContainer", Box(new Color(0.05f, 0.01f, 0.13f, 0.97f), Style.Pink, 2, 0));
		StyleBoxFlat normal = Box(new(1f, 1f, 1f, 0.06f), Style.Faint), hover = Box(new(1f, 1f, 1f, 0.14f), Style.Soft),
			pressed = Box(new(Style.Pink, 0.35f), Style.Pink), focus = new() { BorderColor = Style.Cyan, DrawCenter = false, BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2 },
			flat = Box(Colors.Transparent, Colors.Transparent, 0, 2), flatHover = Box(new(1f, 1f, 1f, 0.06f), Colors.Transparent, 0, 2);
		foreach (string k in new[] { "Button", "OptionButton" })
		{
			t.SetStylebox("normal", k, normal); t.SetStylebox("hover", k, hover); t.SetStylebox("pressed", k, pressed);
			t.SetStylebox("hover_pressed", k, pressed); t.SetStylebox("focus", k, focus);
			t.SetColor("font_color", k, Style.Soft); t.SetColor("font_hover_color", k, Colors.White); t.SetColor("font_pressed_color", k, Colors.White);
		}
		t.SetStylebox("normal", "CheckButton", flat); t.SetStylebox("hover", "CheckButton", flatHover);
		t.SetStylebox("pressed", "CheckButton", flat); t.SetStylebox("hover_pressed", "CheckButton", flatHover); t.SetStylebox("focus", "CheckButton", focus);
		foreach (string st in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
			t.SetColor(st, "CheckButton", Style.Soft);
		t.SetTypeVariation("Danger", "Button"); t.SetStylebox("normal", "Danger", Box(Colors.Transparent, Style.Pink));
		t.SetStylebox("hover", "Danger", Box(new(Style.Pink, 0.25f), Style.Pink)); t.SetColor("font_color", "Danger", Style.Pink);
		t.SetColor("font_color", "Label", Style.Soft);
		t.SetTypeVariation("Title", "Label"); t.SetColor("font_color", "Title", Colors.White); t.SetFontSize("font_size", "Title", 28);
		t.SetTypeVariation("Section", "Label"); t.SetColor("font_color", "Section", Style.Pink); t.SetFont("font", "Section", Style.SmallFont); t.SetFontSize("font_size", "Section", SmallSize);
		t.SetTypeVariation("Hint", "Label"); t.SetColor("font_color", "Hint", Style.Dim); t.SetFontSize("font_size", "Hint", 20);
		t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Style.Faint, Thickness = 1 });
		t.SetColor("font_color", "TooltipLabel", Style.Soft);
		t.SetStylebox("panel", "PopupMenu", Box(Style.Ink, Style.Pink));
		return t;
	}

	private static VBoxContainer Column(Container p) { var c = new VBoxContainer { CustomMinimumSize = new(ColumnWidth, 0) }; c.AddThemeConstantOverride("separation", Gap); p.AddChild(c); return c; }
	private static void Section(Container c, string s) { if (c.GetChildCount() > 0) c.AddChild(new Control { CustomMinimumSize = new(0, 8) }); c.AddChild(new Label { Text = s, ThemeTypeVariation = "Section" }); }
	private static ColorRect Dot(Container r, bool on)
	{
		var h = new CenterContainer { CustomMinimumSize = new(14, 0), TooltipText = "Changed from a normal game" };
		var d = new ColorRect { Color = Style.Cyan, CustomMinimumSize = new(6, 6), MouseFilter = MouseFilterEnum.Ignore, Modulate = on ? Colors.White : Colors.Transparent };
		h.AddChild(d); r.AddChild(h); return d;
	}
	private void Choice(Container c, string text, string tip, string[] items, int picked, Action<int> set, Func<bool> changed)
	{
		var row = new HBoxContainer();
		var dot = Dot(row, changed());
		row.AddChild(new Label { Text = text, TooltipText = tip, MouseFilter = MouseFilterEnum.Stop, SizeFlagsHorizontal = SizeFlags.ExpandFill });
		var b = new OptionButton { TooltipText = tip, CustomMinimumSize = new(120, 0) };
		foreach (string it in items) b.AddItem(it);
		b.Selected = picked;
		b.ItemSelected += i => { set((int)i); dot.Modulate = changed() ? Colors.White : Colors.Transparent; Flipped(); };
		row.AddChild(b); c.AddChild(row);
	}
	private static MarginContainer Indent(Container c) { var m = new MarginContainer(); m.AddThemeConstantOverride("margin_left", 18); c.AddChild(m); return m; }
	private static HFlowContainer Flow(Container c) { var f = new HFlowContainer(); f.AddThemeConstantOverride("h_separation", Gap); f.AddThemeConstantOverride("v_separation", Gap); Indent(c).AddChild(f); return f; }
	private static void Hint(Container c, string s) => Indent(c).AddChild(new Label { Text = s, ThemeTypeVariation = "Hint" });
	private static void AddButton(Container r, string s, string tip, Action fn) { var b = new Button { Text = s, TooltipText = tip, CustomMinimumSize = new(44, 32) }; b.Pressed += fn; r.AddChild(b); }
}
