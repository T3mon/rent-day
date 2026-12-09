using System;
using System.Linq;
using Godot;

namespace RentDay;

// The top of a run. Plays the floors in order: kill every enemy on a floor and its stairs
// up open; walk onto them and you're on the next floor, holding the gun you came with.
// Holds the on-screen messages and ammo counter, puts up the death screen (DeathScreen), and handles restarting
// (the fresh floor plays the try back: Rewind). Every floor start saves the playthrough (SaveGame); Esc (or
// switching to another window) opens the Esc menu (Menu).
// A run starts from the main menu: NewGame, or Continue a saved playthrough.
public partial class Main : Node2D
{
	[Export] public PackedScene[] Floors = [];

	// Testing only: rooms with every kind of enemy, weapon, door and glass, reached from the admin panel.
	// It lives in tests/, so exports leave it out.
	public const string TestLevelPath = "res://tests/test_level.tscn";

	// These outlive the scene reload between floors and on restart.
	private static int _floor = -1;
	private static WeaponData _carried;  // the gun you came up the stairs with, and its rounds
	private static int _carriedAmmo;
	private static bool _arriving;
	private static bool _testing; // on the test level instead of a floor: nothing is saved, and R restarts it
	private static bool _inNewRoom; // ...starting in its NEW room (the menu's TEST ROOM), R included
	private static bool _openPanel; // the admin panel opens on arrival (TEST ROOM), once
	private static string _save, _name; // the playthrough: its save's file (null in a test run of main.tscn) and name
	private static readonly PackedScene MenuScene = GD.Load<PackedScene>(Menu.ScenePath);

	public static ulong FloorStarted { get; private set; } // engine ticks when this floor began
	public static string CurrentSave => _save;

	// Every enemy on this floor is dead (the stairs up open).
	public bool Cleared { get; private set; }

	private FloorClearBanner _banner;
	private Label _ammo;
	private ColorRect _fade;
	private Label _note;
	private Control _battery;
	private float _shownMeter = 1f;
	private Control _dash;
	private float _dashGlow; // seconds the dash tile stays up, fully lit, after it recharges
	private static readonly Texture2D DashIcon = GD.Load<Texture2D>("res://art/icons/dash.png"); // 14 px
	private Control _barrier;
	private float _barrierGlow; // seconds the barrier tile stays up, fully lit, after it recharges
	private static readonly Texture2D BarrierIcon = GD.Load<Texture2D>("res://art/icons/barrier.png"); // 14 px
	private Control _blink;
	private float _blinkGlow; // seconds the blink tile stays up, fully lit, after it recharges
	private static readonly Texture2D BlinkIcon = GD.Load<Texture2D>("res://art/icons/blink.png"); // 14 px
	private Control _decoy;
	private float _decoyGlow; // seconds the decoy tile stays up, fully lit, after it recharges
	private static readonly Texture2D DecoyIcon = GD.Load<Texture2D>("res://art/icons/decoy.png"); // 14 px
	private Control _ping;
	private float _pingGlow; // seconds the ping tile stays up, fully lit, after it recharges
	private static readonly Texture2D PingIcon = GD.Load<Texture2D>("res://art/icons/ping.png"); // 14 px
	private Control _teleport;
	private float _teleportGlow; // seconds the teleport tile stays up, fully lit, after it recharges
	private static readonly Texture2D TeleportIcon = GD.Load<Texture2D>("res://art/icons/teleport.png"); // 14 px
	private ColorRect _mapLook; // the violet wash over the floor while you pick a teleport spot
	private EnemyTracker _enemyTracker;
	private SkillWheel _skillWheel;
	private Control _soundAlert;
	private Vector2 _barkWorldPos;
	private float _barkAlertLeft;
	private ColorRect _slowLook;
	private ShaderMaterial _slowShader;
	private float _slowFade; // 0..1, how far slow motion's look is in
	private int _songShown;
	private Player _player;
	private int _shownAmmo = int.MinValue;
	private bool _leaving;
	private bool _won;

	public override void _Ready()
	{
		if (_floor < 0)
			_floor = DevSettings.Current.StartFloor - 1;
		_floor = Mathf.Clamp(_floor, 0, Floors.Length - 1); // a save may name a floor that's gone
		var level = (_testing ? GD.Load<PackedScene>(TestLevelPath) : Floors[_floor]).Instantiate<Node2D>();
		AddChild(level);
		MoveChild(level, 0);

		_banner = new FloorClearBanner { Name = "FloorClearBanner" };
		GetNode("HUD").AddChild(_banner);
		_ammo = GetNode<Label>("HUD/Ammo");
		_fade = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
		_fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_arriving &= !_openPanel; // no fade under the panel: pausing would hold it black
		_fade.Modulate = _arriving ? Colors.White : Colors.Transparent;
		GetNode("HUD").AddChild(_fade);
		if (_arriving)
			CreateTween().TweenProperty(_fade, "modulate:a", 0f, 0.3);
		_arriving = false;
		if (_openPanel)
			CallDeferred(MethodName.OpenAdminPanel);
		_openPanel = false;

		// Short notes in the top left corner, in the menu's lettering: "NOW PLAYING  ...".
		_note = new Label { Position = new Vector2(16, 6), Visible = false };
		_note.AddThemeFontOverride("font", Style.OsdFont);
		_note.AddThemeFontSizeOverride("font_size", 16);
		GetNode("HUD").AddChild(_note);

		// Above them, while they recharge: the dash (DrawDash), and the slow-motion meter, a battery (DrawBattery).
		_dash = new Control { Name = "Dash", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_dash.Draw += DrawDash;
		GetNode("HUD").AddChild(_dash);
		_barrier = new Control { Name = "Barrier", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_barrier.Draw += DrawBarrier;
		GetNode("HUD").AddChild(_barrier);
		_blink = new Control { Name = "Blink", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_blink.Draw += DrawBlink;
		GetNode("HUD").AddChild(_blink);
		_decoy = new Control { Name = "Decoy", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_decoy.Draw += DrawDecoy;
		GetNode("HUD").AddChild(_decoy);
		_ping = new Control { Name = "Ping", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_ping.Draw += DrawPing;
		GetNode("HUD").AddChild(_ping);
		_teleport = new Control { Name = "Teleport", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_teleport.Draw += DrawTeleport;
		GetNode("HUD").AddChild(_teleport);
		_mapLook = new ColorRect { Name = "MapLook", Color = new Color(0.16f, 0.04f, 0.26f, 0.42f), Modulate = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore };
		_mapLook.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		GetNode("HUD").AddChild(_mapLook);
		GetNode("HUD").MoveChild(_mapLook, 0); // under everything else on the HUD
		_battery = new Control { Name = "SlowMeter", Position = new Vector2(8, 8), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_battery.Draw += DrawBattery;
		GetNode("HUD").AddChild(_battery);
		_soundAlert = new Control { Name = "SoundAlert", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
		_soundAlert.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_soundAlert.Draw += DrawSoundAlert;
		GetNode("HUD").AddChild(_soundAlert);
		Dog.Barked += OnDogBarked;

		ShowDevInfo();

		// Groups are tags set in the scenes: everyone tagged "player" / "enemies".
		_player = (Player)GetTree().GetFirstNodeInGroup("player");
		_enemyTracker = new EnemyTracker { Name = "EnemyTracker" };
		_enemyTracker.Bind(_player);
		GetNode("HUD").AddChild(_enemyTracker);
		GetNode("HUD").MoveChild(_enemyTracker, 0); // under ability tiles, banner, and skill wheel
		_skillWheel = new SkillWheel { Name = "SkillWheel" };
		_skillWheel.Bind(_player);
		GetNode("HUD").AddChild(_skillWheel);
		_player.Died += () =>
		{
			_banner.Dismiss(); // FLOOR CLEAR, if it's still up
			_note.Visible = false;    // and NOW PLAYING: the rest of the HUD clears itself when you die
			AddChild(new DeathScreen { Body = _player });
		};
		if (_testing && _inNewRoom && level.FindChild("NewRoomStart", false, false) is Node2D start)
		{
			_player.GlobalPosition = start.GlobalPosition;
			_player.GetNode<Camera2D>("Camera").ResetSmoothing(); // there at once, even under the paused panel
		}
		if (_carried != null)
			_player.Equip(_carried, _carriedAmmo);
		for (int i = 0; i < Enemy.All.Count; i++)
			Enemy.All[i].Died += OnEnemyDied;

		// The level's floor covers the whole map, so its size is the camera's limit,
		// and (minus walls and furniture) the area enemies can walk.
		if (level.FindChild("Floor", true, false) is TileMapLayer floor)
		{
			Rect2I cells = floor.GetUsedRect();
			Vector2I tile = floor.TileSet.TileSize;
			var area = new Rect2I(cells.Position * tile, cells.Size * tile);
			var map = new Rect2(floor.Position + area.Position, area.Size);
			_player.SetCameraLimits(new Rect2I((Vector2I)floor.GlobalPosition + area.Position, area.Size));
			LevelGrid.Build(level, map);
			GooCanvas.Build(level, map);
			level.AddChild(Fence(map));
		}

		// Slow motion's look over the level (effects/slow_motion.gdshader), faded in and out in _Process. At z 7
		// it covers the walls and the stairs; you (lifted to 9 while slowed), bullets and afterimages (8) draw over it.
		_slowShader = new ShaderMaterial { Shader = GD.Load<Shader>("res://effects/slow_motion.gdshader") };
		_slowLook = new ColorRect { Material = _slowShader, ZIndex = 7, ZAsRelative = false, Visible = false,
			MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(-4096, -4096), Size = new Vector2(8192, 8192) };
		AddChild(_slowLook);

		FloorStarted = Time.GetTicksMsec();
		if (_save != null && !_testing)
			SaveGame.Write(_save, Checkpoint());
		_songShown = Music.Started;
		Music.Floor(this, _floor); // keeps playing through a death or a restart
		Rewind.Start(this);        // this floor's tape; after R, the try before played back over it
	}

	public override void _ExitTree() => Dog.Barked -= OnDogBarked;

	private void OnDogBarked(Vector2 worldPos)
	{
		if (!Settings.SoundAlerts || _player == null || _player.IsDead)
			return;
		_barkWorldPos = worldPos;
		_barkAlertLeft = 1.15f;
	}

	// The edge of the map stops everyone, you and anyone thrown: four thick sides just outside it, on the
	// furniture layer, so bullets and eyesight still pass.
	private static StaticBody2D Fence(Rect2 map)
	{
		const float Thick = 64f;
		var fence = new StaticBody2D { Name = "MapEdge", CollisionLayer = Layers.Furniture, CollisionMask = 0 };
		foreach (Rect2 side in new[]
		{
			new Rect2(map.Position.X - Thick, map.Position.Y - Thick, Thick, map.Size.Y + 2 * Thick), // left
			new Rect2(map.End.X, map.Position.Y - Thick, Thick, map.Size.Y + 2 * Thick),                // right
			new Rect2(map.Position.X, map.Position.Y - Thick, map.Size.X, Thick),                       // top
			new Rect2(map.Position.X, map.End.Y, map.Size.X, Thick),                                    // bottom
		})
			fence.AddChild(new CollisionShape2D { Position = side.GetCenter(), Shape = new RectangleShape2D { Size = side.Size } });
		return fence;
	}

	// A new playthrough: the first floor (or the testing start floor), empty-handed.
	public static void NewGame(SceneTree tree, string name)
	{
		(_save, _name) = (SaveGame.NewId(), name);
		Begin(tree, null);
	}

	// A saved playthrough, from the floor it was saved on, holding the gun it was saved with.
	public static void Continue(SceneTree tree, SaveGame.Entry entry)
	{
		(_save, _name) = (entry.Id, entry.Name);
		Begin(tree, entry.Data);
	}

	// Testing (the admin panel): another floor of this playthrough, empty-handed.
	public static void GoTo(SceneTree tree, int floor) => Begin(tree, new SaveGame.Data(SaveGame.Version, floor, null, 0, DateTime.Now, _name));

	// Testing (the admin panel): the test level, empty-handed. Going to a floor leaves it.
	public static void GoToTestLevel(SceneTree tree) => Begin(tree, new SaveGame.Data(SaveGame.Version, _floor + 1, null, 0, DateTime.Now, _name), testing: true);

	// The main menu's TEST ROOM shortcut: the test level's NEW room, with the admin panel open.
	public static void GoToTestRoom(SceneTree tree)
	{
		GoToTestLevel(tree);
		_inNewRoom = _openPanel = true;
	}

	private static void Begin(SceneTree tree, SaveGame.Data save, bool testing = false)
	{
		_testing = testing;
		_inNewRoom = false;
		_floor = save != null ? save.Floor - 1 : -1;
		_carried = save != null ? SaveGame.WeaponOf(save) : null;
		_carriedAmmo = _carried != null ? save.Ammo : 0;
		_arriving = true;
		Menu.LoadScene(tree, "res://main.tscn");
	}

	// What a save holds: this floor, and the gun you came onto it with (loading starts the floor over).
	private static SaveGame.Data Checkpoint() =>
		new(SaveGame.Version, _floor + 1, _carried?.ResourcePath, _carried != null ? _carriedAmmo : 0, DateTime.Now, _name);

	private void OpenAdminPanel()
	{
		GetNode("HUD").AddChild(new AdminPanel { FloorCount = Floors.Length, Changed = ShowDevInfo });
		GetTree().Paused = true;
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			OpenMenu();
		}
		else if (e.IsActionPressed("admin_panel") && (OS.IsDebugBuild() || OS.HasFeature("demo"))) // demo builds keep it
		{
			GetViewport().SetInputAsHandled();
			OpenAdminPanel();
		}
		else if (e.IsActionPressed("skill_tree"))
		{
			GetViewport().SetInputAsHandled();
			OpenMenu(skills: true);
		}
		else if (e.IsActionPressed("keymap"))
		{
			GetViewport().SetInputAsHandled();
			OpenMenu(keymap: true);
		}
		else if (e.IsActionPressed("next_song"))
			Music.Skip(1);
	}

	// Switching to another window (alt-tab) pauses the game the way Esc does.
	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusOut && !GetTree().Paused)
			OpenMenu();
	}

	private void OpenMenu(bool skills = false, bool keymap = false)
	{
		if (SlowMotion.On)
			SlowMotion.Set(1f); // the menu runs at full speed
		var menu = MenuScene.Instantiate<Menu>();
		menu.Paused = true;
		menu.StartOnSkills = skills;
		menu.StartOnKeymap = keymap;
		GetNode("HUD").AddChild(menu);
		GetTree().Paused = true;
	}

	// Testing switches that are on (debug/dev_settings.tres, the admin panel), so they're never mistaken for bugs.
	private void ShowDevInfo() => GetNode<Label>("HUD/DevInfo").Text = DevSettings.Current.ActiveSummary();

	private void Note(string text)
	{
		_note.Text = text;
		_note.Visible = true;
		GetTree().CreateTimer(1.5).Timeout += () =>
		{
			if (IsInstanceValid(_note) && _note.Text == text) // a newer note stays up
				_note.Visible = false;
		};
	}

	public override void _Process(double delta)
	{
		// R restarts the floor instantly, with the gun you came up with (after the last floor: the whole building).
		if (Input.IsActionJustPressed("restart"))
		{
			if (_won)
			{
				_floor = 0;
				_carried = null;
			}
			else if (!_leaving) // on the stairs, R only hurries the next floor in
				Rewind.Take(Time.GetTicksMsec() - FloorStarted); // the fresh floor plays this try back over itself
			GetTree().ReloadCurrentScene();
			return; // this scene has just left the tree: nothing more to update
		}
		Rewind.Record();

		UpdateAmmo();
		UpdateBattery();
		UpdateAbilities(delta);
		UpdateSlowLook(delta);
		if (Music.Started != _songShown) // a new floor song: say what's playing
		{
			_songShown = Music.Started;
			Note("NOW PLAYING  " + Music.Title);
		}
	}

	// Up the stairs: fade out and load the next floor.
	public void NextFloor()
	{
		if (_leaving)
			return;
		_leaving = true;
		_carried = _player.Gun.Data;
		_carriedAmmo = _player.Gun.Ammo;
		_floor++;
		_arriving = true;
		Tween fade = CreateTween();
		fade.TweenProperty(_fade, "modulate:a", 1f, 0.3);
		fade.TweenCallback(Callable.From(() => GetTree().ReloadCurrentScene()));
	}

	// Bottom-left corner: rounds left in the gun you hold. The label is only
	// touched when the number changes, not every frame.
	private void UpdateAmmo()
	{
		int ammo = _player.Gun.Data is null or { Melee: true } || _player.IsDead ? -1 : _player.Gun.Ammo;
		if (ammo == _shownAmmo)
			return;
		_shownAmmo = ammo;
		_ammo.Text = ammo < 0 ? "" : ammo > 0 ? ammo.ToString() : "empty";
		_ammo.Modulate = ammo == 0 ? new Color(1f, 0.35f, 0.35f) : Colors.White;
	}

	// Top-left corner: the slow-motion meter, only while it isn't full (and you're alive). Redrawn
	// only when it changes.
	private void UpdateBattery()
	{
		float meter = _player.IsDead ? 1f : _player.SlowMeter;
		if (meter == _shownMeter)
			return;
		_shownMeter = meter;
		_battery.Visible = meter < 1f;
		_battery.QueueRedraw();
	}

	// Top-left corner, while active or recharging (and you're alive): the dash and barrier tiles, lit for
	// a moment more once ready. Visible tiles pack left-to-right, the battery sits beside them, notes below.
	private void UpdateAbilities(double delta)
	{
		float dt = (float)delta;
		bool dashWaiting = !_player.IsDead && _player.DashWait > 0f;
		_dashGlow = dashWaiting ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_dashGlow - dt, 0f);
		_dash.Visible = dashWaiting || _dashGlow > 0f;
		if (_dash.Visible)
			_dash.QueueRedraw();

		bool barrierBusy = !_player.IsDead && (_player.BarrierUp || _player.BarrierWait > 0f);
		_barrierGlow = barrierBusy ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_barrierGlow - dt, 0f);
		_barrier.Visible = barrierBusy || _barrierGlow > 0f;
		if (_barrier.Visible)
			_barrier.QueueRedraw();

		bool blinkBusy = !_player.IsDead && (_player.Blinking || _player.BlinkWait > 0f);
		_blinkGlow = blinkBusy ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_blinkGlow - dt, 0f);
		_blink.Visible = blinkBusy || _blinkGlow > 0f;
		if (_blink.Visible)
			_blink.QueueRedraw();

		bool decoyBusy = !_player.IsDead && (_player.DecoyUp || _player.DecoyWait > 0f);
		_decoyGlow = decoyBusy ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_decoyGlow - dt, 0f);
		_decoy.Visible = decoyBusy || _decoyGlow > 0f;
		if (_decoy.Visible)
			_decoy.QueueRedraw();

		bool pingBusy = !_player.IsDead && (_player.PingUp || _player.PingWait > 0f);
		_pingGlow = pingBusy ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_pingGlow - dt, 0f);
		_ping.Visible = pingBusy || _pingGlow > 0f;
		if (_ping.Visible)
			_ping.QueueRedraw();

		bool teleportBusy = !_player.IsDead && (_player.TeleportBusy || _player.TeleportWait > 0f);
		_teleportGlow = teleportBusy ? 0.3f : _player.IsDead ? 0f : Mathf.Max(_teleportGlow - dt, 0f);
		_teleport.Visible = teleportBusy || _teleportGlow > 0f;
		if (_teleport.Visible)
			_teleport.QueueRedraw();
		bool picking = !_player.IsDead && _player.Teleporting == Player.TeleportStage.Picking;
		_mapLook.Modulate = new Color(1, 1, 1, Mathf.MoveToward(_mapLook.Modulate.A, picking ? 1f : 0f, dt / 0.25f));

		float nextX = 8f;
		if (_dash.Visible)
		{
			_dash.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		if (_barrier.Visible)
		{
			_barrier.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		if (_blink.Visible)
		{
			_blink.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		if (_decoy.Visible)
		{
			_decoy.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		if (_ping.Visible)
		{
			_ping.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		if (_teleport.Visible)
		{
			_teleport.Position = new Vector2(nextX, 8f);
			nextX += Tile + 6f;
		}
		bool anyTile = _dash.Visible || _barrier.Visible || _blink.Visible || _decoy.Visible || _ping.Visible || _teleport.Visible;
		_battery.Position = anyTile ? new Vector2(nextX, 11f) : new Vector2(8f, 8f);
		_note.Position = new Vector2(16f, anyTile ? 8f + Tile + 18f : _battery.Visible ? 20f : 6f);

		if (_barkAlertLeft > 0f && !_player.IsDead && Settings.SoundAlerts)
		{
			_barkAlertLeft = Mathf.Max(_barkAlertLeft - dt, 0f);
			_soundAlert.Visible = _barkAlertLeft > 0f;
			if (_soundAlert.Visible)
				_soundAlert.QueueRedraw();
		}
		else if (_soundAlert.Visible)
		{
			_soundAlert.Visible = false;
		}
	}

	// The look every ability's recharge will share: a square with its shadow, like the battery, the icon under a
	// dark wedge that sweeps away clockwise as it recharges, the seconds left over it, and below it the key it's on,
	// a keycap as in the controls menu, never wider than the square.
	private const int Tile = 16;

	private void DrawDash() => DrawAbilityTile(_dash, DashIcon, _player.DashWait, _player.DashCooldown, "dash", active: false);

	private void DrawBarrier() => DrawAbilityTile(_barrier, BarrierIcon, _player.BarrierWait, _player.BarrierCooldown, "barrier", active: _player.BarrierUp);

	private void DrawBlink() => DrawAbilityTile(_blink, BlinkIcon, _player.BlinkWait, _player.BlinkCooldown, "blink", active: _player.Blinking);

	private void DrawDecoy() => DrawAbilityTile(_decoy, DecoyIcon, _player.DecoyWait, _player.DecoyCooldown, "decoy", active: _player.DecoyUp);

	private void DrawPing() => DrawAbilityTile(_ping, PingIcon, _player.PingWait, _player.PingCooldown, "ping", active: _player.PingUp);

	private void DrawTeleport() => DrawAbilityTile(_teleport, TeleportIcon, _player.TeleportWait, _player.TeleportCooldown, "teleport", active: _player.TeleportBusy);

	private void DrawAbilityTile(Control tile, Texture2D icon, float wait, float cooldown, string action, bool active)
	{
		tile.DrawRect(new Rect2(2, 2, Tile, Tile), Style.Ink);
		tile.DrawRect(new Rect2(0, 0, Tile, Tile), active ? new Color(0.992f, 0.933f, 0.510f) : Style.Soft);
		tile.DrawRect(new Rect2(1, 1, Tile - 2, Tile - 2), Style.Ink);
		tile.DrawTextureRect(icon, new Rect2(1, 1, Tile - 2, Tile - 2), false);
		if (wait > 0f)
			tile.DrawColoredPolygon(Wedge(wait / cooldown), Style.Ink with { A = 0.7f });
		DrawKeycap(tile, FitKey(Menu.KeyName(action, 0)));
		if (wait <= 0f)
			return;
		string seconds = Mathf.CeilToInt(wait).ToString();
		tile.DrawStringOutline(Style.OsdFont, new Vector2(0, 13), seconds, HorizontalAlignment.Center, Tile, 16, 3, Style.Ink);
		tile.DrawString(Style.OsdFont, new Vector2(0, 13), seconds, HorizontalAlignment.Center, Tile, 16, Style.Soft);
	}

	// The share still to recharge (1 down to 0) as a pie over the icon, from 12 o'clock round to where the sweep
	// has got to, its edge running along the square's border.
	private const int WedgeSteps = 64;
	private static readonly Vector2[] WedgePoints = new Vector2[WedgeSteps + 2];

	private static Vector2[] Wedge(float left)
	{
		Vector2 centre = new(Tile / 2f, Tile / 2f);
		float half = Tile / 2f - 1f;
		WedgePoints[0] = centre;
		for (int i = 0; i <= WedgeSteps; i++)
		{
			Vector2 way = Vector2.FromAngle(-Mathf.Pi / 2f + Mathf.Tau * (1f - left * (1f - (float)i / WedgeSteps)));
			WedgePoints[i + 1] = centre + way * (half / Mathf.Max(Mathf.Abs(way.X), Mathf.Abs(way.Y)));
		}
		return WedgePoints;
	}

	// Under the square: a white keycap with its shadow. Space shows as the space bar's bracket, since no word fits.
	private void DrawKeycap(Control tile, string key)
	{
		if (key == "")
			return;
		float w = key == "SPACE" ? 12 : KeyWidth(key), x = Mathf.Round((Tile - w) / 2);
		tile.DrawRect(new Rect2(x + 1, Tile + 3, w, 10), Style.Ink);
		tile.DrawRect(new Rect2(x, Tile + 2, w, 10), Colors.White);
		if (key != "SPACE")
		{
			tile.DrawString(Style.SmallFont, new Vector2(x, Tile + 10), key, HorizontalAlignment.Center, w, 8, Style.Ink);
			return;
		}
		tile.DrawRect(new Rect2(x + 3, Tile + 5, 1, 4), Style.Ink);
		tile.DrawRect(new Rect2(x + 3, Tile + 8, 6, 1), Style.Ink);
		tile.DrawRect(new Rect2(x + 8, Tile + 5, 1, 4), Style.Ink);
	}

	private static float KeyWidth(string key) => Mathf.Round(Style.SmallFont.GetStringSize(key, HorizontalAlignment.Left, -1, 8).X) + 2;

	// A key's name short enough for its keycap to fit under the square: long names shortened, then cut.
	private static string FitKey(string key)
	{
		if (key == "SPACE")
			return key; // drawn as a symbol
		key = key switch
		{
			"BACKSPACE" => "BKSP", "CAPSLOCK" => "CAPS", "PAGEUP" => "PGUP", "PAGEDOWN" => "PGDN",
			"DELETE" => "DEL", "INSERT" => "INS", "ESCAPE" => "ESC", _ => key.Replace("MOUSE ", "M"),
		};
		while (key.Length > 1 && KeyWidth(key) > Tile)
			key = key[..^1];
		return key;
	}

	// Slow motion's look comes in and goes out over a quarter of a second of real time.
	private void UpdateSlowLook(double delta)
	{
		_slowFade = Mathf.MoveToward(_slowFade, SlowMotion.On ? 1f : 0f, (float)(delta / Engine.TimeScale) / 0.25f);
		_slowLook.Visible = _slowFade > 0f;
		if (!_slowLook.Visible)
			return;
		_slowShader.SetShaderParameter("amount", _slowFade);
		_slowShader.SetShaderParameter("game_pixel", Vector2.One / GetViewport().GetVisibleRect().Size);
	}

	// Ten cells in a battery with a nub on the right, and its shadow. Lit cyan when ready, red with
	// a notched threshold line and split cells when below SlowMinimum so readiness never relies on colour alone.
	private void DrawBattery()
	{
		const int Cells = 10;
		bool ready = _player.SlowReady;
		Color lit = ready ? Style.Cyan : new Color(1f, 0.19f, 0.28f);
		foreach (var (at, colour) in new[] { (new Vector2(2, 2), Style.Ink), (Vector2.Zero, Style.Soft) })
		{
			_battery.DrawRect(new Rect2(at, new Vector2(33, 9)), colour);
			_battery.DrawRect(new Rect2(at + new Vector2(33, 3), new Vector2(2, 3)), colour);
		}
		_battery.DrawRect(new Rect2(1, 1, 31, 7), Style.Ink);
		float cells = _shownMeter * Cells;
		for (int i = 0; i < cells; i++)
		{
			Color cellCol = i + 1 <= cells ? lit : lit.Darkened(0.55f);
			if (ready)
			{
				_battery.DrawRect(new Rect2(2 + i * 3, 2, 2, 5), cellCol);
			}
			else
			{
				// Split hollow cells while below minimum charge so the locked state reads by shape as well as colour.
				_battery.DrawRect(new Rect2(2 + i * 3, 2, 2, 2), cellCol);
				_battery.DrawRect(new Rect2(2 + i * 3, 5, 2, 2), cellCol);
			}
		}
		if (!ready)
		{
			float minX = Mathf.Round(2f + _player.SlowMinimum * Cells * 3f);
			_battery.DrawRect(new Rect2(minX, 0, 1, 9), Colors.White);
		}
	}

	// Visual directional cue for dog barks (for deaf/muted players, toggled by Settings.SoundAlerts).
	private void DrawSoundAlert()
	{
		Camera2D cam = _player.GetNodeOrNull<Camera2D>("Camera");
		Vector2 viewCenter = cam != null ? cam.GetScreenCenterPosition() : _player.GlobalPosition;
		Vector2 offset = _barkWorldPos - viewCenter;
		Vector2 screenPos = new Vector2(Style.W * 0.5f, Style.H * 0.5f) + offset;
		Vector2 clamped = new(
			Mathf.Clamp(Mathf.Round(screenPos.X), 30f, Style.W - 30f),
			Mathf.Clamp(Mathf.Round(screenPos.Y), 16f, Style.H - 16f));

		float alpha = Mathf.Clamp(_barkAlertLeft / 0.35f, 0f, 1f);
		bool pulse = !Settings.Flashes || ((int)(_barkAlertLeft * 12f) % 2 == 0);
		string arrow = Mathf.Abs(offset.X) > Mathf.Abs(offset.Y)
			? (offset.X < 0f ? "< ! BARK" : "BARK ! >")
			: (offset.Y < 0f ? "^ ! BARK" : "v ! BARK");
		float width = Style.Width(arrow, Style.SmallFont, 8) + 8f;
		float left = Mathf.Round(clamped.X - width * 0.5f);
		float top = Mathf.Round(clamped.Y - 6f);
		Color frame = (pulse ? Colors.White : Style.Pink) with { A = alpha };
		_soundAlert.R(left + 1, top + 1, width, 11, Style.Ink with { A = alpha * 0.9f });
		_soundAlert.R(left, top, width, 11, frame);
		_soundAlert.R(left + 1, top + 1, width - 2, 9, Style.Ink with { A = alpha * 0.92f });
		_soundAlert.Text(arrow, clamped.X, top + 8f, Style.SmallFont, 8, frame, HorizontalAlignment.Center);
	}

	private void OnEnemyDied()
	{
		if (_player.IsDead)
			return;
		for (int i = 0; i < Enemy.All.Count; i++)
			if (!Enemy.All[i].IsDead)
				return;
		Cleared = true;
		Music.Clear();
		if (_floor == Floors.Length - 1 && !_testing)
		{
			_won = true;
			string key = Menu.KeyName("restart", 0);
			string sub = key != "" ? $"PRESS {key} TO RESTART" : "RESTART";
			_banner.ShowBanner("RENT COLLECTED", sub, "DONE", holdEndMs: 2600f);
			return;
		}
		_banner.ShowBanner("FLOOR CLEAR", _testing ? "TEST FLOOR" : "STAIRS OPEN", "CLEAR");
	}
}
