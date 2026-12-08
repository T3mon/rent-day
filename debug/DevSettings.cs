using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;

namespace RentDay;

// Switches for testing. Flip them in the admin panel (F1 in a run, AdminPanel), or click
// debug/dev_settings.tres in the FileSystem dock and change them in the Inspector before pressing F5.
// Runs from the editor (debug builds) read them from that file. Any other run starts normal, and only a
// demo build's admin panel can change them, until it quits.
// Game code reads them through DevSettings.Current, e.g. DevSettings.Current.EnemiesShoot.
[GlobalClass]
public partial class DevSettings : Resource
{
	[ExportGroup("Enemies")]
	[Export] public bool EnemiesSeeYou = true;      // off: enemies are blind to you (they still patrol, wander, hear shots)
	[Export] public bool EnemiesHearShots = true;   // off: your gunshots alert nobody
	[Export] public bool EnemiesShoot = true;       // off: enemies still spot you and aim, but never pull the trigger

	[ExportGroup("You")]
	[Export] public WeaponData StartWeapon;       // start the floor holding this gun (empty = empty-handed, as normal)
	[Export] public bool InfiniteAmmo;            // your guns never run dry
	[Export] public bool GodMode;                 // you can't die
	[Export] public bool InfiniteSlowMotion;      // the slow-motion meter never runs dry
	[Export] public bool NoCooldowns;             // abilities (so far the dash) are ready again as soon as they end
	[Export] public int StartFloor = 1;           // start on this floor (1 = the first, as normal)

	[ExportGroup("Show")]
	[Export] public bool ShowEnemyInfo;            // draw what each enemy sees and where he's headed, and how far your shots carry
	[Export] public bool RedGoo;                  // plain red blood instead of the mixed-colour goo

	internal record SwitchDef(string Group, string Label, string Tag, string Tip, Func<DevSettings, bool> Get, Action<DevSettings, bool> Set);

	// One table drives both ActiveSummary() and AdminPanel so adding a boolean switch only needs one line here.
	internal static readonly SwitchDef[] Switches =
	{
		new("ENEMIES", "See you", "BLIND ENEMIES", "Off: enemies are blind to you. They still patrol and hear shots.", settings => settings.EnemiesSeeYou, (settings, value) => settings.EnemiesSeeYou = value),
		new("ENEMIES", "Hear your shots", "DEAF ENEMIES", "Off: your gunshots alert nobody.", settings => settings.EnemiesHearShots, (settings, value) => settings.EnemiesHearShots = value),
		new("ENEMIES", "Attack", "NO ENEMY FIRE", "Off: enemies still spot you and aim, but never shoot or swing.", settings => settings.EnemiesShoot, (settings, value) => settings.EnemiesShoot = value),
		new("YOU", "God mode", "GOD MODE", "You can't die.", settings => settings.GodMode, (settings, value) => settings.GodMode = value),
		new("YOU", "Infinite ammo", "INF AMMO", "Your guns never run dry.", settings => settings.InfiniteAmmo, (settings, value) => settings.InfiniteAmmo = value),
		new("YOU", "Infinite slow motion", "INF SLOWMO", "The slow-motion meter never runs dry.", settings => settings.InfiniteSlowMotion, (settings, value) => settings.InfiniteSlowMotion = value),
		new("YOU", "No cooldowns", "NO COOLDOWNS", "Abilities are ready again as soon as they end. So far: the dash.", settings => settings.NoCooldowns, (settings, value) => settings.NoCooldowns = value),
		new("SHOW", "Enemy info", "ENEMY INFO", "What each enemy sees and where he's headed, and how far your shots carry.", settings => settings.ShowEnemyInfo, (settings, value) => settings.ShowEnemyInfo = value),
		new("SHOW", "Red goo", "RED GOO", "Plain red blood instead of the mixed-colour goo.", settings => settings.RedGoo, (settings, value) => settings.RedGoo = value),
	};

	internal static readonly DevSettings Normal = new(); // what a normal game has, for Reset and "changed" dots
	private const string FilePath = "res://debug/dev_settings.tres";
	private static DevSettings _current;

	// The settings for this run: the file in debug runs, plain defaults (a normal game) otherwise.
	public static DevSettings Current =>
		_current ??= (OS.IsDebugBuild() ? GD.Load<DevSettings>(FilePath) : null) ?? new DevSettings();

	// Short list of what differs from a normal game, for the corner of the screen.
	public string ActiveSummary()
	{
		var active = new List<string>();
		foreach (SwitchDef entry in Switches)
		{
			if (entry.Get(this) != entry.Get(Normal))
				active.Add(entry.Tag);
		}
		if (StartWeapon != null)
			active.Add("START " + StartWeapon.Name.ToUpper());
		if (StartFloor > 1)
			active.Add("FLOOR " + StartFloor);
		return active.Count > 0 ? "DEV: " + string.Join("  ", active) : "";
	}

	// Every switch back to normal (the admin panel's Reset): each exported field as a new one has it.
	public void Reset()
	{
		foreach (FieldInfo field in typeof(DevSettings).GetFields())
		{
			if (field.IsDefined(typeof(ExportAttribute), false))
				field.SetValue(this, field.GetValue(Normal));
		}
	}

	// Keeps the admin panel's changes for the next run too (the file stays local: git ignores it).
	public void Save()
	{
		if (ResourcePath == FilePath)
			ResourceSaver.Save(this);
	}
}
