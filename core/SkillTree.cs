using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace RentDay;

// The skill tree: every skill, its upgrades and the passives, read left to right. Each row is one skill
// followed by its upgrades, each needing the one before it. Some rows fork: two upgrades for two ways of
// playing (Lane -1 above, +1 below), and only one of the pair can be on. Passives sit on their own tab and
// need nothing. For now each node is simply on or off (the SKILLS page, K or the Esc menu); points and
// earning them come later. Turning a node off turns off the upgrades after it. Saved beside the settings in
// skills.json. Nodes whose effect isn't made yet (Built false) can be switched but do nothing.
// Icons: art/icons/<id>.png, passives in art/icons/passives/, drawn by tools/icons/skill_tree.py.
public static class SkillTree
{
	public enum Kind { Skill, Upgrade, Passive }

	// Row down the page, Col across: where the SKILLS page draws it. A skill's Id is also its input action.
	public record Node(string Id, string Name, string Text, int Row, int Col, Kind Kind, bool Built, params string[] Needs)
	{
		public int Lane { get; init; }      // in a fork: -1 the upper branch, +1 the lower
		public string Style { get; init; }  // in a fork: the way of playing it suits
	}

	public static readonly Node[] Nodes =
	{
		new("dash", "DASH", "A quick burst you can't be hit in.", 0, 0, Kind.Skill, true),
		new("quick_dash", "QUICK DASH", "The dash recharges twice as fast.", 0, 1, Kind.Upgrade, false, "dash"),
		new("ram_dash", "RAM DASH", "Dash into an enemy and he dies.", 0, 2, Kind.Upgrade, false, "quick_dash") { Lane = -1, Style = "ATTACK" },
		new("double_dash", "DOUBLE DASH", "Dash twice in a row before it recharges.", 0, 2, Kind.Upgrade, false, "quick_dash") { Lane = 1, Style = "DODGE" },

		new("blink", "BLINK", "Vanish and reappear at the cursor, through walls.", 1, 0, Kind.Skill, true),
		new("far_blink", "FAR BLINK", "Blink twice as far.", 1, 1, Kind.Upgrade, false, "blink"),
		new("blink_strike", "BLINK STRIKE", "Blink onto an enemy and he dies.", 1, 2, Kind.Upgrade, false, "far_blink"),

		new("decoy", "DECOY", "A copy of you walks off and draws fire.", 2, 0, Kind.Skill, true),
		new("long_decoy", "LONG DECOY", "The decoy lasts twice as long.", 2, 1, Kind.Upgrade, false, "decoy"),
		new("booby_trap", "BOOBY TRAP", "When the decoy breaks, enemies near it fall.", 2, 2, Kind.Upgrade, false, "long_decoy") { Lane = -1, Style = "ATTACK" },
		new("vanish", "VANISH", "While the decoy is up, enemies lose sight of you.", 2, 2, Kind.Upgrade, false, "long_decoy") { Lane = 1, Style = "SNEAK" },

		new("barrier", "BARRIER", "A bubble that takes one hit for you.", 3, 0, Kind.Skill, true),
		new("long_barrier", "LONG BARRIER", "The barrier stays up twice as long.", 3, 1, Kind.Upgrade, false, "barrier"),
		new("reflect", "REFLECT", "The bullet the barrier stops flies back.", 3, 2, Kind.Upgrade, false, "long_barrier"),

		new("slow_motion", "SLOW MOTION", "Hold to slow the whole game down.", 4, 0, Kind.Skill, true),
		new("big_meter", "BIG METER", "Slow motion lasts twice as long.", 4, 1, Kind.Upgrade, false, "slow_motion"),
		new("kill_refill", "KILL REFILL", "Every kill fills the meter a bit.", 4, 2, Kind.Upgrade, false, "big_meter"),

		new("ping", "PING", "Briefly points arrows to every enemy still alive.", 5, 0, Kind.Skill, true),
		new("long_ping", "LONG PING", "Ping arrows stay visible twice as long.", 5, 1, Kind.Upgrade, false, "ping"),
		new("quick_ping", "QUICK PING", "Ping recharges twice as fast.", 5, 2, Kind.Upgrade, false, "long_ping"),

		new("teleport", "TELEPORT", "Pick any spot on the map, sink into the floor and rise out there.", 6, 0, Kind.Skill, true),
		new("quick_teleport", "QUICK TELEPORT", "Teleport recharges twice as fast.", 6, 1, Kind.Upgrade, false, "teleport"),
		new("safe_rise", "SAFE RISE", "Nothing can hit you while you sink and rise.", 6, 2, Kind.Upgrade, false, "quick_teleport"),

		// passives (their own tab): always working, no key.
		new("door_kill", "DOOR SLAM", "Slamming a door into an enemy kills him.", 0, 0, Kind.Passive, true),
		new("lethal_fists", "IRON FISTS", "Bare-handed punches kill instead of knocking down.", 0, 1, Kind.Passive, true),
		new("last_one", "LAST ONE", "Highlights the last enemy alive and points an arrow to him.", 0, 2, Kind.Passive, true),
		new("quick_hands", "QUICK HANDS", "Grab and throw guns twice as fast.", 1, 0, Kind.Passive, false),
	};

	public static readonly string[] RowNames = { "DASH", "BLINK", "DECOY", "BARRIER", "SLOW MO", "PING", "TELEPORT" }; // the active rows

	// Where its icon is: passives have their own folder.
	public static string IconPath(Node node) => node.Kind == Kind.Passive ? $"res://art/icons/passives/{node.Id}.png" : $"res://art/icons/{node.Id}.png";

	// The other half of a fork, or null.
	public static Node Twin(Node node) => node.Lane == 0 ? null
		: Nodes.FirstOrDefault(other => other != node && other.Row == node.Row && other.Col == node.Col);

	private static readonly Dictionary<string, Node> ById = Nodes.ToDictionary(node => node.Id);
	private static HashSet<string> _on;
	private static bool _testing;

	private static HashSet<string> On => _on ??= Load();

	private static string FilePath => Path.Combine(Path.GetDirectoryName(SaveGame.Folder), "skills.json");

	// What a new player has: the five skills of the game so far.
	private static HashSet<string> Defaults() => Nodes.Where(node => node.Kind == Kind.Skill).Select(node => node.Id).ToHashSet();

	public static bool Has(string id) => On.Contains(id);

	// For things that may not be on the tree (a skill added later): those are always allowed.
	public static bool Allows(string id) => !ById.ContainsKey(id) || Has(id);

	public static Node Get(string id) => ById[id];

	// The nodes before `id` that are still off; empty when it can go on.
	public static IEnumerable<Node> Missing(string id) => ById[id].Needs.Where(need => !Has(need)).Select(need => ById[need]);

	// Turns a node on (only if the ones before it are on; its fork twin goes off) or off (and the upgrades after it with it). Returns
	// false when it couldn't go on.
	public static bool Toggle(string id)
	{
		if (Has(id))
			TurnOff(id);
		else if (Missing(id).Any())
			return false;
		else
		{
			if (Twin(ById[id]) is { } twin && Has(twin.Id))
				TurnOff(twin.Id); // a fork: one way of playing or the other
			On.Add(id);
		}
		Save();
		return true;
	}

	private static void TurnOff(string id)
	{
		On.Remove(id);
		foreach (Node after in Nodes.Where(node => node.Needs.Contains(id) && Has(node.Id)))
			TurnOff(after.Id);
	}

	// Automated tests start from the defaults and never touch the player's file.
	internal static void UseDefaultsForTests() => (_on, _testing) = (Defaults(), true);

	// Enables a node in memory only (for preview recording) without writing skills.json.
	internal static void EnableInMemory(string id)
	{
		_testing = true;
		On.Add(id);
	}

	private static HashSet<string> Load()
	{
		try
		{
			string[] saved = JsonSerializer.Deserialize<string[]>(File.ReadAllText(FilePath));
			if (saved != null)
				return saved.Where(ById.ContainsKey).ToHashSet(); // a node that's gone is dropped
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
		{
		}
		return Defaults(); // no file yet (or a broken one)
	}

	private static void Save()
	{
		if (_testing)
			return;
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
			string temp = FilePath + ".tmp";
			File.WriteAllText(temp, JsonSerializer.Serialize(Nodes.Where(node => Has(node.Id)).Select(node => node.Id).ToArray()));
			File.Move(temp, FilePath, true); // whole or not at all
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			GD.PushWarning($"Could not save the skill tree: {e.Message}");
		}
	}
}
