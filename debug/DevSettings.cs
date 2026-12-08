using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;

namespace RentDay;

[GlobalClass]
public partial class DevSettings : Resource
{
	[ExportGroup("Enemies")]
	[Export] public bool EnemiesSeeYou = true;
	[Export] public bool EnemiesHearShots = true;
	[Export] public bool EnemiesShoot = true;

	[ExportGroup("You")]
	[Export] public WeaponData StartWeapon;
	[Export] public bool InfiniteAmmo;
	[Export] public bool GodMode;
	[Export] public bool InfiniteSlowMotion;
	[Export] public bool NoCooldowns;
	[Export] public int StartFloor = 1;

	[ExportGroup("Show")]
	[Export] public bool ShowEnemyInfo;
	[Export] public bool RedGoo;

	internal record SwitchDef(string Group, string Label, string Tag, string Tip, Func<DevSettings, bool> Get, Action<DevSettings, bool> Set);

	internal static readonly SwitchDef[] Switches =
	{
		new("ENEMIES", "See you", "BLIND ENEMIES", "Off: enemies are blind to you. They still patrol and hear shots.", s => s.EnemiesSeeYou, (s, v) => s.EnemiesSeeYou = v),
		new("ENEMIES", "Hear your shots", "DEAF ENEMIES", "Off: your gunshots alert nobody.", s => s.EnemiesHearShots, (s, v) => s.EnemiesHearShots = v),
		new("ENEMIES", "Attack", "NO ENEMY FIRE", "Off: enemies still spot you and aim, but never shoot or swing.", s => s.EnemiesShoot, (s, v) => s.EnemiesShoot = v),
		new("YOU", "God mode", "GOD MODE", "You can't die.", s => s.GodMode, (s, v) => s.GodMode = v),
		new("YOU", "Infinite ammo", "INF AMMO", "Your guns never run dry.", s => s.InfiniteAmmo, (s, v) => s.InfiniteAmmo = v),
		new("YOU", "Infinite slow motion", "INF SLOWMO", "The slow-motion meter never runs dry.", s => s.InfiniteSlowMotion, (s, v) => s.InfiniteSlowMotion = v),
		new("YOU", "No cooldowns", "NO COOLDOWNS", "Abilities are ready again as soon as they end. So far: the dash.", s => s.NoCooldowns, (s, v) => s.NoCooldowns = v),
		new("SHOW", "Enemy info", "ENEMY INFO", "What each enemy sees and where he's headed, and how far your shots carry.", s => s.ShowEnemyInfo, (s, v) => s.ShowEnemyInfo = v),
		new("SHOW", "Red goo", "RED GOO", "Plain red blood instead of the mixed-colour goo.", s => s.RedGoo, (s, v) => s.RedGoo = v),
	};

	internal static readonly DevSettings Normal = new();
	private const string FilePath = "res://debug/dev_settings.tres";
	private static DevSettings _current;

	public static DevSettings Current =>
		_current ??= (OS.IsDebugBuild() ? GD.Load<DevSettings>(FilePath) : null) ?? new DevSettings();

	public string ActiveSummary()
	{
		var on = new List<string>();
		foreach (SwitchDef sw in Switches)
			if (sw.Get(this) != sw.Get(Normal))
				on.Add(sw.Tag);
		if (StartWeapon != null) on.Add("START " + StartWeapon.Name.ToUpper());
		if (StartFloor > 1) on.Add("FLOOR " + StartFloor);
		return on.Count > 0 ? "DEV: " + string.Join("  ", on) : "";
	}

	public void Reset()
	{
		foreach (FieldInfo field in typeof(DevSettings).GetFields())
			if (field.IsDefined(typeof(ExportAttribute), false))
				field.SetValue(this, field.GetValue(Normal));
	}

	public void Save()
	{
		if (ResourcePath == FilePath)
			ResourceSaver.Save(this);
	}
}
