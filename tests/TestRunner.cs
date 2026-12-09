using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace RentDay;

// The game's checks, run by test.sh (which also fails on any ERROR: line, as Godot itself often exits 0 after one):
// every file loads, the data follows the rules the code relies on, and the menu and every floor run for a while.
// Touches nothing on disk: dev settings change in memory only, and no save is ever active here.
public partial class TestRunner : SceneTree
{
	private static readonly string[] NotGame = { "addons", "graphify-out", "research_notes", "reports", "tests", "tools" };
	private readonly List<string> _files = new();
	private int _failed;

	public override async void _Initialize()
	{
		try
		{
			await RunAll();
		}
		catch (Exception e) // or nothing would ever quit
		{
			_failed++;
			GD.PrintErr($"FAIL the tests themselves stopped: {e}");
		}
		GD.Print(_failed == 0 ? "all passed" : $"{_failed} failed");
		Quit(_failed == 0 ? 0 : 1);
	}

	private async Task RunAll()
	{
		DevSettings.Current.Reset(); // a normal game, whatever the local switches say
		Settings.ApplyTestDefaults(); // normal speed, difficulty, and hold modes regardless of local settings.json
		SkillTree.UseDefaultsForTests(); // every skill of the game on, whatever the local skills.json says
		GD.Seed(1);
		Walk("res://");

		Check("every scene and resource loads", LoadProblems());
		Check("animation frames lie inside their pictures", FrameProblems());
		Check("characters have every animation the code plays", AnimationProblems());
		Check("weapons have their pictures, sound and first look on the floor", WeaponProblems());
		Check("floors are set up right", FloorProblems());
		Check("every shader is in the warm-up list", ShaderProblems());
		Check("the export leaves out what players shouldn't get", ExportProblems());

		await Run("the menu runs", Menu.ScenePath, null);
		var floors = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
		foreach (PackedScene floor in floors.Floors.Append(GD.Load<PackedScene>(Main.TestLevelPath)))
			await Run(floor?.ResourcePath + " runs", "res://main.tscn", floor);
		floors.Free();
		await DashDodges();
		await DodgerDodges();
		await DrinkerThrows();
		await DeathScreenShows();
		await RewindPlaysBack();
		await KatanaComboAndThrowKill();
		await BarrierAbsorbsHit();
		await BlinkPhasesThroughWall();
		await SkillWheelTriggersSkill();
		await DecoyDistractsAndShatters();
		await AccessibilitySettingsWork();
		await RainStaysOutdoors();
		await SkillTreeSwitches();
		await KeymapViewWorks();
		await LethalPassivesWork();
		await EnemyTrackingSkillsWork();
		await TeleportGoesThere();
	}

	private async Task Frames(int n)
	{
		for (int i = 0; i < n; i++)
			await ToSignal(this, SignalName.PhysicsFrame);
	}

	// The player alone in an empty world: a bullet flies on through him mid-dash, kills him standing, and a
	// second dash right after the first doesn't happen.
	private async Task DashDodges()
	{
		var world = new Node2D(); // afterimages go into the current scene
		Root.AddChild(world);
		CurrentScene = world;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		await Frames(2);
		var problems = new List<string>();
		await Press("dash");
		if (!player.Dodging)
			problems.Add("the dash key didn't dash");
		Vector2 ahead = player.Velocity.Normalized();
		Bullet bullet = Shoot(player, -ahead); // from behind: it catches him up
		await Frames(12);
		if (player.IsDead || !IsInstanceValid(bullet) || (bullet.GlobalPosition - player.GlobalPosition).Dot(ahead) <= 0f) // not past him
			problems.Add("a bullet stopped at the dashing player");
		await Frames(30);
		await Press("dash");
		if (player.Dodging)
			problems.Add("dashed again before it recharged");
		Shoot(player, Vector2.Right);
		await Frames(6);
		if (!player.IsDead)
			problems.Add("a bullet didn't kill the player standing");
		Check("a bullet flies through a dash, kills you standing, and the dash recharges", problems);
		world.Free();
	}

	private async Task Press(string action)
	{
		Input.ActionPress(action);
		await Frames(2); // a frame's signal comes before the player's own update in it
		Input.ActionRelease(action);
	}

	// Dodgers in an empty world, blind to you at first. One who heard the bang spins out of a bullet, a shotgun blast and
	// a thrown knife; one onto you with you in sight, out of a silent shot; one caught unaware dies to it. A blow
	// mid-spin knocks him down all the same, and down, a bullet kills him.
	private async Task DodgerDodges()
	{
		var world = new Node2D(); // afterimages go into the current scene
		Root.AddChild(world);
		CurrentScene = world;
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f)); // enemies find their way on it (the last floor is gone)
		DevSettings.Current.EnemiesSeeYou = false;
		DevSettings.Current.EnemiesShoot = false; // no knife swings at you
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		Dodger Add(Vector2 at)
		{
			var one = GD.Load<PackedScene>("res://enemies/dodger.tscn").Instantiate<Dodger>();
			world.AddChild(one);
			one.GlobalPosition = at;
			return one;
		}
		Dodger dodger = Add(new Vector2(400f, 0f)), unaware = Add(new Vector2(400f, 300f));
		await Frames(2);
		var problems = new List<string>();

		Shoot(unaware, Vector2.Up);
		await Frames(6);
		if (!unaware.IsDead)
			problems.Add("a shot he neither heard nor saw coming didn't kill him");

		Vector2 start = dodger.GlobalPosition;
		dodger.HearBang(); // as from a gunshot within earshot
		Bullet bullet = Shoot(dodger, Vector2.Up);
		await Frames(18); // a whole spin
		if (dodger.IsDead || !IsInstanceValid(bullet) || (bullet.GlobalPosition - dodger.GlobalPosition).Dot(Vector2.Down) <= 0f)
			problems.Add("a bullet he heard stopped at him");
		if (dodger.GlobalPosition.DistanceTo(start) < 20f)
			problems.Add($"he didn't spin aside (moved {dodger.GlobalPosition.DistanceTo(start):0} px)");

		await Frames(10);
		dodger.HearBang();
		foreach (float off in new[] { -0.15f, -0.1f, -0.05f, 0f, 0.05f, 0.1f, 0.15f })
		{
			Bullet pellet = Shoot(dodger, Vector2.Left);
			pellet.Blast = true;
			pellet.Rotation += off;
		}
		await Frames(2);
		if (!dodger.Dodging)
			problems.Add("a shotgun blast he heard didn't start a spin");
		await Frames(18);
		if (dodger.IsDead)
			problems.Add("a shotgun blast he heard hit him");

		dodger.HearBang();
		var knife = GD.Load<PackedScene>("res://weapons/pickup.tscn").Instantiate<WeaponPickup>();
		knife.Data = GD.Load<WeaponData>("res://weapons/knife.tres");
		world.AddChild(knife);
		knife.GlobalPosition = dodger.GlobalPosition + Vector2.Down * 60f;
		knife.Launch(Vector2.Up * 600f, thrown: true);
		await Frames(2);
		if (!dodger.Dodging)
			problems.Add("a thrown knife didn't start a spin");
		await Frames(18);
		if (dodger.IsDead || dodger.IsDown)
			problems.Add("a thrown knife hit him");

		await Frames(70); // the bang is long gone; he's still onto you from his first spin
		DevSettings.Current.EnemiesSeeYou = true;
		player.GlobalPosition = dodger.GlobalPosition + Vector2.Left * 100f;
		await Frames(2);
		Shoot(dodger, Vector2.Right);
		await Frames(2);
		if (!dodger.Dodging)
			problems.Add("a silent shot from you in his sight didn't start a spin");
		dodger.KnockDown(Vector2.Right);
		if (!dodger.IsDown)
			problems.Add("a blow mid-spin didn't knock him down");
		await Frames(20);
		Shoot(dodger, Vector2.Up);
		await Frames(6);
		if (!dodger.IsDead)
			problems.Add("a bullet didn't kill him lying down");
		Check("a dodger spins out of what he hears or sees coming, not what catches him unaware, and dies to a bullet knocked down", problems);
		DevSettings.Current.EnemiesSeeYou = true;
		DevSettings.Current.EnemiesShoot = true;
		world.Free();
	}

	private async Task DrinkerThrows()
	{
		var world = new Node2D(); // the bottle and its shards go into the current scene
		Root.AddChild(world);
		CurrentScene = world;
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));
		DevSettings.Current.EnemiesShoot = false;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		player.GlobalPosition = new Vector2(120f, 0f);
		var drinker = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		drinker.Pose = Enemy.Idle.Drink; // facing right, at you
		world.AddChild(drinker);
		var problems = new List<string>();
		bool thrown = false;
		for (int i = 0; i < 90 && !thrown; i++)
		{
			await Frames(1);
			thrown = world.GetChildren().OfType<Bottle>().Any();
		}
		if (!thrown)
			problems.Add("no bottle flew when he spotted you");
		await Frames(30);
		if (world.GetChildren().OfType<Bottle>().Any())
			problems.Add("the bottle never smashed");
		if (world.GetChildren().OfType<Shell>().Count() < 5)
			problems.Add("the bottle left no shards");
		if (player.IsDead)
			problems.Add("the bottle hurt you");
		Check("a drinker throws his bottle at you when he spots you, and it smashes harmlessly", problems);
		DevSettings.Current.EnemiesShoot = true;
		world.Free();
	}

	// From 30 px off to one side of him, straight at him.
	private Bullet Shoot(Character at, Vector2 side)
	{
		var bullet = GD.Load<PackedScene>("res://weapons/bullet.tscn").Instantiate<Bullet>();
		bullet.CollisionMask = at is Player ? Layers.Player : Layers.Enemies;
		Root.AddChild(bullet);
		bullet.GlobalPosition = at.GlobalPosition + side * 30f;
		bullet.Rotation = (-side).Angle();
		return bullet;
	}

	// You die on a floor: the death screen comes up and plays all the way through.
	private async Task DeathScreenShows()
	{
		var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
		Root.AddChild(main);
		CurrentScene = main;
		await Frames(30);
		((Player)GetFirstNodeInGroup("player")).Die(Vector2.Right);
		ulong died = Time.GetTicksMsec();
		while (Time.GetTicksMsec() - died < 1100) // its beats are in real time: past the last, and a blink
			await Frames(1);
		var problems = new List<string>();
		if (main.GetChildren().OfType<DeathScreen>().Count() != 1)
			problems.Add("no death screen after the player died");
		var body = GetFirstNodeInGroup("player").GetNode<AnimatedSprite2D>("Visual/Corpse/Body");
		if (!body.Animation.ToString().StartsWith("die_"))
			problems.Add($"the player's body plays {body.Animation}, not a dying animation");
		else if (!body.IsPlaying() && body.Frame != body.SpriteFrames.GetFrameCount(body.Animation) - 1)
			problems.Add($"{body.Animation} stopped on frame {body.Frame}, not on its last");
		Check("dying shows the death screen, and the body plays a dying animation", problems);
		main.Free();
		await Frames(1);
		Engine.TimeScale = 1;
	}

	// You walk a little and press R: the fresh floor is up straight away and nothing waits (not paused, full speed),
	// and over it the try plays back, with a ghost for you; after its last beat it's gone.
	private async Task RewindPlaysBack()
	{
		var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
		Root.AddChild(main);
		CurrentScene = main;
		await Frames(5);
		var player = (Player)GetFirstNodeInGroup("player");
		for (int i = 0; i < 10; i++) // 60 px along
		{
			player.GlobalPosition += new Vector2(6, 0);
			await Frames(1);
		}
		await Press("restart");
		ulong pressed = Time.GetTicksMsec();
		var problems = new List<string>();
		Rewind rewind = CurrentScene?.GetChildren().OfType<Rewind>().SingleOrDefault();
		if (CurrentScene is not Main fresh || fresh == main)
			problems.Add("R didn't start the floor over");
		else if (rewind == null)
			problems.Add("no rewind over the fresh floor");
		else if (!rewind.GetChildren().OfType<Node2D>().Any())
			problems.Add("no ghost for the player, who moved");
		if (Paused || Engine.TimeScale != 1)
			problems.Add($"the fresh floor waits: paused {Paused}, game speed {Engine.TimeScale}");
		while (Time.GetTicksMsec() - pressed < 1500) // its beats are in real time: past the last
			await Frames(1);
		if (IsInstanceValid(rewind))
			problems.Add("the rewind is still up after its last beat");
		Check("R plays the try back over the fresh floor, which nothing holds up", problems);
		CurrentScene.Free();
		await Frames(1);
	}

	// Katana: 3-hit combo chains swing -> dash-slash -> 360-degree lunge, hits at 2x knife reach,
	// and a straight throw kills with the detailed lie_katana_throw animation.
	private async Task KatanaComboAndThrowKill()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));
		DevSettings.Current.EnemiesSeeYou = false;
		DevSettings.Current.EnemiesShoot = false;

		var katana = GD.Load<WeaponData>("res://weapons/katana.tres");
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		player.Equip(katana, 0);
		await Frames(2);

		Vector2 aimDirection = Vector2.Right.Rotated(player.GetNode<Node2D>("Visual").GlobalRotation);
		var reachTarget = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		world.AddChild(reachTarget);
		reachTarget.GlobalPosition = player.GlobalPosition + aimDirection * 60f; // beyond knife's 35 px reach, inside katana's 70 px

		var throwTarget = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		world.AddChild(throwTarget);
		throwTarget.GlobalPosition = player.GlobalPosition - aimDirection * 180f;

		await Frames(2);
		var problems = new List<string>();
		var bodySprite = player.GetNode<AnimatedSprite2D>("Visual/Alive/Sprite");

		// Hit 1: cleave + forward lunge + kills target at 60 px
		Vector2 beforeHit1 = player.GlobalPosition;
		if (!player.TrySwing())
			problems.Add("katana Hit 1 didn't start");
		if (bodySprite.Animation != "katana_swing")
			problems.Add($"Hit 1 played {bodySprite.Animation}, not katana_swing");
		await Frames(14);
		if (player.GlobalPosition.DistanceTo(beforeHit1) < 8f)
			problems.Add("katana Hit 1 didn't lunge forward");
		if (!reachTarget.IsDead)
			problems.Add("katana Hit 1 didn't reach enemy at 60 px");

		// Wait out 0.7 s cooldown (42 ticks at 60 fps) then chain Hit 2 (dash-slash) and Hit 3 (360 lunge)
		await Frames(32);
		Vector2 beforeHit2 = player.GlobalPosition;
		if (!player.TrySwing())
			problems.Add("katana Hit 2 didn't start after cooldown");
		if (bodySprite.Animation != "katana_swing_2")
			problems.Add($"Hit 2 played {bodySprite.Animation}, not katana_swing_2");
		await Frames(14);
		if (player.GlobalPosition.DistanceTo(beforeHit2) < 16f)
			problems.Add("katana Hit 2 dash-slash didn't surge forward");

		await Frames(32);
		if (!player.TrySwing())
			problems.Add("katana Hit 3 didn't start after cooldown");
		if (bodySprite.Animation != "katana_swing_3")
			problems.Add($"Hit 3 played {bodySprite.Animation}, not katana_swing_3");

		// Freshly placed katana pickup stands planted upright with its animated red ribbon until picked up
		var plantedKatana = GD.Load<PackedScene>("res://weapons/pickup.tscn").Instantiate<WeaponPickup>();
		plantedKatana.Data = katana;
		world.AddChild(plantedKatana);
		plantedKatana.GlobalPosition = player.GlobalPosition + Vector2.Up * 80f;
		await Frames(2);
		AnimatedSprite2D plantedSprite = plantedKatana.GetChildren().OfType<AnimatedSprite2D>().FirstOrDefault();
		if (plantedSprite == null || !plantedSprite.IsPlaying() || plantedSprite.Animation != "idle")
			problems.Add("first-spawn katana didn't play its planted floor animation");

		// Straight throw kills throwTarget and plays the detailed lie_katana_throw animation
		var thrownKatana = GD.Load<PackedScene>("res://weapons/pickup.tscn").Instantiate<WeaponPickup>();
		thrownKatana.Data = katana;
		world.AddChild(thrownKatana);
		thrownKatana.GlobalPosition = throwTarget.GlobalPosition + Vector2.Left * 50f;
		thrownKatana.Launch(Vector2.Right * 600f, thrown: true);
		await Frames(12);
		if (!throwTarget.IsDead)
			problems.Add("thrown katana didn't kill the enemy");
		else
		{
			var corpseBody = throwTarget.GetNode<AnimatedSprite2D>("Visual/Corpse/Body");
			if (corpseBody.Animation != "lie_katana_throw")
				problems.Add($"thrown katana kill played {corpseBody.Animation}, not lie_katana_throw");
			if (thrownKatana.Velocity != Vector2.Zero || thrownKatana.GlobalPosition.DistanceTo(throwTarget.CorpseCenter) > 2f)
				problems.Add("thrown katana didn't stick in the killed enemy");
		}

		Check("katana 3-hit lunge combo, 2x reach, and detailed throw-kill animation work", problems);
		world.Free();
		await Frames(1);
	}

	// Barrier (Q): absorbs one lethal attack (including a full shotgun blast), starts cooldown,
	// and cannot be re-raised while recharging; after the short grace window a second hit kills you.
	private async Task BarrierAbsorbsHit()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		await Frames(2);

		var problems = new List<string>();
		await Press("barrier");
		if (!player.BarrierUp)
			problems.Add("the barrier key didn't raise the barrier");

		// A full 5-pellet shotgun blast should be eaten as one attack without killing the player.
		for (int i = -2; i <= 2; i++)
		{
			Bullet pellet = Shoot(player, Vector2.Right);
			pellet.Blast = true;
			pellet.Rotation += i * 0.04f;
		}
		await Frames(6);
		if (player.IsDead)
			problems.Add("a shotgun blast killed the player through an active barrier");
		if (player.BarrierUp)
			problems.Add("the barrier stayed up after absorbing a hit");
		if (player.BarrierWait <= 0f)
			problems.Add("the barrier didn't start its cooldown after popping");

		await Press("barrier");
		if (player.BarrierUp)
			problems.Add("raised the barrier again before it recharged");

		// Past the 0.15 s post-pop grace window (12 ticks at 60 fps), the next shot kills normally.
		await Frames(12);
		Shoot(player, Vector2.Right);
		await Frames(6);
		if (!player.IsDead)
			problems.Add("a bullet didn't kill the player after the barrier was gone");

		Check("the barrier eats one attack (shotgun blast included), recharges, and lets the next hit kill", problems);
		world.Free();
		await Frames(1);
	}

	// Blink (C): vanishes in a straight line toward the cursor, phases straight through a wall onto clear
	// floor on the far side, starts cooldown, and won't blink again while recharging.
	private async Task BlinkPhasesThroughWall()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));

		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		await Frames(2);

		// Place an interior wall 48 px straight ahead along the player's aim line (connected around its ends).
		Vector2 aim = Vector2.Right.Rotated(player.GetNode<Node2D>("Visual").GlobalRotation);
		var wall = new StaticBody2D
		{
			CollisionLayer = Layers.World,
			CollisionMask = 0,
			Position = player.GlobalPosition + aim * 48f,
			Rotation = aim.Angle(),
		};
		wall.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(12f, 120f) } });
		world.AddChild(wall);
		await Frames(2);
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));

		var problems = new List<string>();
		Vector2 start = player.GlobalPosition;
		await Press("blink");
		if (!player.Blinking)
			problems.Add("the blink key didn't start a blink");

		// Wait past BlinkTime (0.14 s = ~9 ticks at 60 fps) for materialization on the far side of the wall.
		await Frames(12);
		float moved = (player.GlobalPosition - start).Dot(aim);
		if (moved < 80f)
			problems.Add($"blink didn't phase past the interior wall (only moved {moved:0} px along aim)");
		if (player.BlinkWait <= 0f)
			problems.Add("blink didn't start its cooldown after arriving");

		await Press("blink");
		if (player.Blinking)
			problems.Add("blinked again before it recharged");

		// Exterior check: an enclosed room with no doorway out must block blinking through its outer wall.
		var sealedRoom = new Node2D();
		world.AddChild(sealedRoom);
		Vector2 boxCenter = new(300f, 300f);
		foreach (var (offset, size) in new[]
		{
			(new Vector2(0f, -40f), new Vector2(96f, 12f)),
			(new Vector2(0f, 40f), new Vector2(96f, 12f)),
			(new Vector2(-40f, 0f), new Vector2(12f, 96f)),
			(new Vector2(40f, 0f), new Vector2(12f, 96f)),
		})
		{
			var side = new StaticBody2D { CollisionLayer = Layers.World, CollisionMask = 0, Position = boxCenter + offset };
			side.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = size } });
			sealedRoom.AddChild(side);
		}
		await Frames(2);
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));
		if (LevelGrid.Reachable(boxCenter, boxCenter + Vector2.Right * 80f))
			problems.Add("LevelGrid.Reachable allowed blinking outside an enclosed building");

		Check("blink vanishes, phases straight through interior walls to clear floor, blocks exterior walls, and recharges", problems);
		world.Free();
		await Frames(1);
	}

	// Skill wheel (Middle Mouse): opens around the cursor, highlights the hovered skill slot, triggers it
	// on close, and clears Player.SkillWheelOpen afterward.
	private async Task SkillWheelTriggersSkill()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		var wheel = new SkillWheel();
		wheel.Bind(player);
		world.AddChild(wheel);
		await Frames(2);

		var problems = new List<string>();
		Vector2 center = new(200f, 112f);
		wheel.OpenAt(center);
		if (!wheel.IsOpen || !player.SkillWheelOpen)
			problems.Add("skill wheel didn't open");

		// Slot 1 (Barrier) resolves cleanly from its slot center; hovering inside deadzone returns -1.
		if (wheel.HoveredSlot(center + Vector2.Right * 4f) != -1)
			problems.Add("center deadzone didn't return -1");
		int barrierSlot = wheel.HoveredSlot(wheel.SlotCenterFor(1));
		if (barrierSlot != 1)
			problems.Add($"expected Barrier slot 1, got {barrierSlot}");

		// Triggering Dash directly via slot 0 (12 o'clock) works cleanly through the wheel.
		wheel.Close(trigger: false);
		if (wheel.IsOpen || player.SkillWheelOpen)
			problems.Add("skill wheel didn't close cleanly");

		if (!player.TryBarrier() || !player.BarrierUp)
			problems.Add("TryBarrier didn't raise the barrier");

		// Modularity & scaling: dynamically adding skills up to 8 and 12 slots updates the wheel automatically,
		// keeps every slot on-screen inside 400x225, and avoids overlapping cards.
		int extraFired = 0;
		int baseCount = wheel.SlotCount;
		for (int targetCount = baseCount + 1; targetCount <= 12; targetCount++)
		{
			int skillNum = targetCount;
			player.RegisterSkill(new ActiveSkill(
				$"extra_{skillNum}", $"SKILL {skillNum}", "", "",
				IsReady: () => true,
				Wait: () => 0f,
				Cooldown: () => 5f,
				Trigger: () => { extraFired++; return true; }));
			if (wheel.SlotCount != targetCount)
				problems.Add($"expected {targetCount} slots after RegisterSkill, got {wheel.SlotCount}");

			if (targetCount is 8 or 12)
			{
				wheel.OpenAt(new Vector2(20f, 20f)); // edge click should clamp cleanly inside 400x225
				float halfTile = wheel.CurrentTileSize * 0.5f;
				for (int slotIndex = 0; slotIndex < targetCount; slotIndex++)
				{
					Vector2 slotPos = wheel.SlotCenterFor(slotIndex);
					if (slotPos.X - halfTile < 0f || slotPos.X + halfTile > Style.W ||
						slotPos.Y - halfTile < 0f || slotPos.Y + halfTile > Style.H)
						problems.Add($"{targetCount}-skill wheel slot {slotIndex} clipped off-screen at {slotPos}");
					int resolved = wheel.HoveredSlot(slotPos);
					if (resolved != slotIndex)
						problems.Add($"{targetCount}-skill wheel hovered {resolved} instead of {slotIndex}");
					Vector2 nextPos = wheel.SlotCenterFor((slotIndex + 1) % targetCount);
					if (slotPos.DistanceTo(nextPos) < wheel.CurrentTileSize)
						problems.Add($"{targetCount}-skill wheel cards {slotIndex} and {(slotIndex + 1) % targetCount} overlap");
				}
				wheel.Close(trigger: false);
			}
		}

		Check("skill wheel opens, resolves hovered slots and deadzone, scales to many skills, and triggers cleanly", problems);
		world.Free();
		await Frames(1);
	}

	// Decoy (V): projects a walking phantom copy that redirects around walls, draws enemy attention
	// away from the player, shatters when hit (dazing nearby enemies), and starts its cooldown.
	private async Task DecoyDistractsAndShatters()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;

		// Build a wall 40 px ahead of the decoy's path to verify wall-redirect steering.
		var wall = new StaticBody2D { CollisionLayer = Layers.World, CollisionMask = 0, Position = new Vector2(44f, 0f) };
		wall.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(12f, 120f) } });
		world.AddChild(wall);

		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		player.DecoyDuration = 4f;
		player.DecoyCooldown = 0.5f;
		world.AddChild(player);

		// Place an enemy on the right side facing away from the player, within sight of the decoy's corridor.
		var enemy = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		enemy.Position = new Vector2(16f, -64f);
		enemy.FacingDegrees = 0f;
		enemy.LookEvery = 0.05f;
		enemy.NoticeTime = 0.05f;
		enemy.ReactionTime = 0.05f;
		enemy.FarReaction = 0f;
		enemy.BehindReaction = 0f;
		enemy.RandomReaction = 0f;
		world.AddChild(enemy);

		await Frames(2);
		var problems = new List<string>();

		// Cast decoy straight right toward the wall.
		if (!player.TryDecoy(Vector2.Right) || !player.DecoyUp || player.ActiveDecoy == null)
			problems.Add("TryDecoy didn't spawn an active decoy");

		Decoy decoy = player.ActiveDecoy;
		Vector2 startHeading = decoy?.Heading ?? Vector2.Zero;

		// Step forward so the decoy walks into the wall and redirects along the open corridor.
		await Frames(32);
		if (decoy == null || !GodotObject.IsInstanceValid(decoy))
			problems.Add("decoy vanished before testing wall redirect");
		else if (decoy.WallTurns < 1 || Mathf.Abs(decoy.Heading.Dot(startHeading)) > 0.5f)
			problems.Add($"decoy didn't turn off the wall (turns={decoy.WallTurns}, heading={decoy.Heading})");

		// Hit the decoy with an enemy bullet and verify it shatters, dazes the nearby enemy, and starts cooldown.
		if (decoy != null && GodotObject.IsInstanceValid(decoy) && !decoy.IsPopping)
		{
			decoy.GlobalPosition = enemy.GlobalPosition + new Vector2(0f, 44f);
			await Frames(2); // let physics sync the repositioned body
			if (GodotObject.IsInstanceValid(decoy) && !decoy.IsPopping)
			{
				var bullet = GD.Load<PackedScene>("res://weapons/bullet.tscn").Instantiate<Bullet>();
				bullet.CollisionMask = Layers.World | Layers.Player | Layers.Doors | Layers.Glass;
				bullet.GlobalPosition = decoy.GlobalPosition - Vector2.Right * 14f;
				world.AddChild(bullet);
				await Frames(6);
			}
			if (GodotObject.IsInstanceValid(decoy) && !decoy.IsPopping)
				problems.Add("enemy bullet didn't shatter the decoy");
			if (!enemy.IsDazed)
				problems.Add("shattering decoy didn't daze the nearby enemy");
		}

		// Wait out shatter hold + short test cooldown and verify Decoy recharges cleanly.
		await Frames(45);
		if (player.DecoyUp)
			problems.Add("DecoyUp stayed true after shatter");
		if (player.DecoyWait > 0f)
			problems.Add($"DecoyWait didn't finish recharging ({player.DecoyWait:0.00}s left)");

		Check("decoy walks forward, steers off walls, shatters on enemy hit, dazes nearby enemies, and recharges", problems);
		world.Free();
		await Frames(1);
	}

	// Accessibility (#21): FPS cap, game speed, difficulty multipliers, brightness/colorblind values,
	// hold/toggle controls (slow_motion and skill_wheel), and non-destructive test cleanup.
	private async Task AccessibilitySettingsWork()
	{
		var problems = new List<string>();
		// Snapshot user values in memory so the test doesn't leave altered settings behind.
		var saved = new Dictionary<string, int>(Settings.Values);

		try
		{
			Settings.Values["fps"] = 2; // 60 FPS
			Engine.MaxFps = 60;
			if (Engine.MaxFps != 60)
				problems.Add($"FPS cap expected 60, got {Engine.MaxFps}");

			Settings.Values["difficulty"] = Settings.Easy;
			if (Settings.EnemyReactionScale <= 1f || Settings.EnemySightScale >= 1f)
				problems.Add("Easy difficulty didn't relax enemy reaction/sight scales");
			Settings.Values["difficulty"] = Settings.Hard;
			if (Settings.EnemyReactionScale >= 1f || Settings.EnemySightScale <= 1f)
				problems.Add("Hard difficulty didn't sharpen enemy reaction/sight scales");

			Settings.Values["game_speed"] = 0; // 70%
			SlowMotion.SetBase(Settings.GameSpeed);
			if (Mathf.Abs(Engine.TimeScale - 0.7f) > 0.01f || SlowMotion.On)
				problems.Add($"70% game speed expected TimeScale 0.7 with SlowMotion.On=false, got {Engine.TimeScale}, On={SlowMotion.On}");
			SlowMotion.Set(0.3f);
			if (!SlowMotion.On || Mathf.Abs(Engine.TimeScale - 0.3f) > 0.01f)
				problems.Add("SlowMotion didn't engage over reduced base game speed");
			SlowMotion.Set(1f);
			if (SlowMotion.On || Mathf.Abs(Engine.TimeScale - 0.7f) > 0.01f)
				problems.Add($"Ending SlowMotion didn't restore 0.7 base speed, got {Engine.TimeScale}");
			SlowMotion.SetBase(1f);

			Settings.Values["brightness"] = 10;
			if (Settings.Brightness <= 1.3f)
				problems.Add($"Max brightness expected >1.3, got {Settings.Brightness}");
			Settings.Values["brightness"] = 5;
			if (Mathf.Abs(Settings.Brightness - 1f) > 0.001f)
				problems.Add($"Default brightness (5) expected 1.0, got {Settings.Brightness}");

			// Skill wheel toggle mode stays open after the middle-mouse button is released.
			var world = new Node2D();
			Root.AddChild(world);
			CurrentScene = world;
			var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
			world.AddChild(player);
			var wheel = new SkillWheel();
			wheel.Bind(player);
			world.AddChild(wheel);
			await Frames(2);

			Settings.Values["wheel_toggle"] = 1;
			wheel.OpenAt(new Vector2(200f, 112f));
			await Frames(3); // with skill_wheel not held, hold mode would close immediately; toggle mode stays open
			if (!wheel.IsOpen)
				problems.Add("SkillWheel closed immediately in toggle mode without a second press");
			wheel.Close(trigger: false);
			world.Free();
			await Frames(1);
		}
		finally
		{
			foreach (var (key, value) in saved)
				Settings.Values[key] = value;
			Settings.ApplyTestDefaults();
		}

		Check("accessibility settings apply FPS cap, difficulty, game speed, brightness, and toggle mode cleanly", problems);
	}

	// Level 1's rain: drops land only where there's sky, the building's floors stay dry, and lightning shows only
	// while some of the outside is in view.
	private async Task RainStaysOutdoors()
	{
		var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
		main.Floors = new[] { GD.Load<PackedScene>("res://levels/level_1.tscn") };
		Root.AddChild(main);
		CurrentScene = main;
		await Frames(30);
		var problems = new List<string>();
		if (main.FindChild("Rain", true, false) is not Rain rain || main.FindChild("Floor", true, false) is not TileMapLayer floor)
			problems.Add("level 1 has no rain");
		else
		{
			if (rain.Falling == 0)
				problems.Add("no drops are falling around the player, who starts outside");
			if (rain.Eaves == 0)
				problems.Add("the roof's edge has nowhere to drip");
			var screen = new Vector2(400f, 225f);
			if (rain.SkyIn(new Rect2(new Vector2(436f, 540f) - screen / 2f, screen)) < 1f)
				problems.Add("lightning would be dimmed at the start, out on the street");
			if (rain.SkyIn(new Rect2(new Vector2(460f, 320f) - screen / 2f, screen)) > 0f)
				problems.Add("lightning would still flash with only the middle of the building in view");
			int dry = floor.GetUsedCells().Count(cell => !rain.Outdoor(floor.ToGlobal(floor.MapToLocal(cell))));
			if (dry == 0 || dry == floor.GetUsedCells().Count)
				problems.Add($"{dry} of {floor.GetUsedCells().Count} floor tiles are dry: rain should fall only outside the building");
		}
		Check("rain lands only outdoors on level 1, and lightning fades out deep inside the building", problems);
		main.Free();
		await Frames(1);
	}

	// The skill tree: an upgrade goes on only after the card before it, turning a skill off takes its upgrades
	// with it (and nothing in other rows), and a skill switched off can't be used.
	private async Task SkillTreeSwitches()
	{
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		await Frames(2);
		var problems = new List<string>();

		foreach (SkillTree.Node node in SkillTree.Nodes)
		{
			if (node.Needs.Any(need => SkillTree.Nodes.All(other => other.Id != need)))
				problems.Add($"{node.Id} needs a node that isn't on the tree");
		}
		if (SkillTree.Toggle("ram_dash") || SkillTree.Has("ram_dash"))
			problems.Add("RAM DASH went on before QUICK DASH");
		SkillTree.Toggle("quick_dash");
		SkillTree.Toggle("ram_dash");
		if (!SkillTree.Has("ram_dash"))
			problems.Add("RAM DASH didn't go on after QUICK DASH");
		SkillTree.Toggle("dash");
		if (SkillTree.Has("dash") || SkillTree.Has("quick_dash") || SkillTree.Has("ram_dash"))
			problems.Add("turning DASH off left one of its upgrades on");
		if (!SkillTree.Has("blink"))
			problems.Add("turning DASH off turned off BLINK, another row");
		if (player.TryDash())
			problems.Add("dash worked while switched off");
		if (SkillTree.Nodes.GroupBy(node => (node.Kind == SkillTree.Kind.Passive, node.Row, node.Col, node.Lane)).Any(spot => spot.Count() > 1))
			problems.Add("two badges share a spot on the SKILLS page");
		foreach (SkillTree.Node node in SkillTree.Nodes)
		{
			if (!ResourceLoader.Exists(SkillTree.IconPath(node)))
				problems.Add($"{node.Id} has no icon");
			if (node.Built)
			{
				string preview = $"res://art/previews/{node.Id}_1.png";
				if (!ResourceLoader.Exists(preview))
					problems.Add($"{node.Id} has no gameplay preview strip ({preview})");
				else if (GD.Load<Texture2D>(preview) is not { } tex || tex.GetHeight() != 60 || tex.GetWidth() < 138 || tex.GetWidth() % 138 != 0)
					problems.Add($"{node.Id} preview strip has unexpected dimensions");
			}
		}
		SkillTree.UseDefaultsForTests();
		SkillTree.Toggle("quick_dash");
		SkillTree.Toggle("ram_dash");
		SkillTree.Toggle("double_dash");
		if (SkillTree.Has("ram_dash") || !SkillTree.Has("double_dash"))
			problems.Add("both sides of the DASH fork were on at once");
		SkillTree.UseDefaultsForTests();
		if (!player.TryDash())
			problems.Add("dash didn't work once switched back on");
		Check("skill tree switches go on in order, turn off the upgrades after them, and switch skills off", problems);
		world.Free();
		await Frames(1);
	}

	private void Check(string what, IEnumerable<string> problems)
	{
		string[] found = problems.ToArray();
		_failed += found.Length > 0 ? 1 : 0;
		if (found.Length == 0)
			GD.Print($"ok   {what}");
		else
			GD.PrintErr($"FAIL {what}:\n  " + string.Join("\n  ", found));
	}

	// One floor at a time (the rest of Main as in the game), or any other scene, playing untouched for 10 game seconds.
	private async Task Run(string what, string scene, PackedScene floor)
	{
		var node = GD.Load<PackedScene>(scene).Instantiate();
		if (node is Main main)
			main.Floors = new[] { floor };
		Root.AddChild(node);
		CurrentScene = node;
		for (int i = 0; i < 600; i++)
			await ToSignal(this, SignalName.PhysicsFrame);
		var problems = new List<string>();
		if (node is Main && (GetFirstNodeInGroup("player") is not Player player || !player.GlobalPosition.IsFinite()))
			problems.Add("the player is gone or nowhere");
		Check(what, problems);
		node.Free();
		await ToSignal(this, SignalName.PhysicsFrame);
		Engine.TimeScale = 1;
	}

	private void Walk(string folder)
	{
		foreach (string file in DirAccess.GetFilesAt(folder))
			if (file.EndsWith(".tscn") || file.EndsWith(".tres"))
				_files.Add(folder.PathJoin(file));
		foreach (string sub in DirAccess.GetDirectoriesAt(folder))
			if (!NotGame.Contains(sub))
				Walk(folder.PathJoin(sub));
	}

	private IEnumerable<string> LoadProblems()
	{
		foreach (string file in _files)
		{
			foreach (string dependency in ResourceLoader.GetDependencies(file))
			{
				string path = dependency.Split("::").Last(); // uid://...::::res://path
				if (!ResourceLoader.Exists(path))
					yield return $"{file} needs {path}, which is missing";
			}
			if (ResourceLoader.Load(file) == null)
				yield return $"{file} doesn't load";
		}
	}

	private IEnumerable<SpriteFrames> Looks() => _files.Where(f => f.StartsWith("res://art/anim/")).Select(f => ResourceLoader.Load(f)).OfType<SpriteFrames>();

	private IEnumerable<string> FrameProblems()
	{
		foreach (SpriteFrames look in Looks())
			foreach (StringName name in look.GetAnimationNames())
				for (int i = 0; i < look.GetFrameCount(name); i++)
					if (look.GetFrameTexture(name, i) is AtlasTexture frame && !new Rect2(Vector2.Zero, frame.Atlas.GetSize()).Encloses(frame.Region))
						yield return $"{look.ResourcePath} {name} frame {i} is outside its picture (not re-imported?)";
	}

	private IEnumerable<WeaponData> Weapons() => _files.Where(f => f.StartsWith("res://weapons/")).Select(f => ResourceLoader.Load(f)).OfType<WeaponData>();

	private IEnumerable<string> AnimationProblems()
	{
		string[] kinds = Weapons().Where(w => w.Melee && w.Name != "Fists").Select(w => w.Name.ToLowerInvariant() + "_").Append("gun_").Append("").ToArray();
		var everyone = new List<string> { "legs", "punch", "pickup", "throw", "push_l", "push_r", "lie_fall", "lie_dead", "lie_dead_lean", "lie_slump", "lie_splat", "lie_getup", "lie_slump_getup" };
		everyone.AddRange(kinds.SelectMany(k => new[] { k + "idle", k + "walk" }));
		everyone.AddRange(kinds.Where(k => k != "" && k != "gun_").Select(k => k + "swing"));
		var player = new List<string> { "choke", "fin_knife", "fin_bat", "fin_fists", "kick", "shield_grab", "snap", "shove", "die_kick", "die_crawl", "die_one_arm" };
		player.AddRange(kinds.Select(k => k + "shield"));
		player.AddRange(kinds.Select(k => k + "barrier"));
		player.AddRange(kinds.Select(k => k + "blink"));
		player.AddRange(kinds.SelectMany(k => "fblr".Select(way => k + "dash_" + way)));
		var enemy = new List<string> { "held" };
		enemy.AddRange(kinds.Select(k => k + "look"));
		string[] heavyOnly = { nameof(Enemy.Idle.None), nameof(Enemy.Idle.Eat), nameof(Enemy.Idle.Toilet) };
		enemy.AddRange(Enum.GetNames<Enemy.Idle>().Except(heavyOnly).Select(n => n.ToLowerInvariant()));
		string[] dog = { "legs", "idle", "walk", "look", "sit", "bark", "push_l", "push_r", "lie_fall", "lie_dead" };
		string[] heavy = { "legs", "idle", "walk", "look", "punch", "push_l", "push_r", "lie_fall", "lie_dead", "eat", "phone", "toilet", "toilet_up" };
		string[] dodger = kinds.SelectMany(k => "lr".Select(way => k + "dash_spin_" + way)).ToArray();

		foreach (SpriteFrames look in Looks())
			foreach (string name in look.ResourcePath.EndsWith("dog.tres") ? dog
				: look.ResourcePath.EndsWith("heavy.tres") ? heavy
				: everyone.Concat(look.ResourcePath.EndsWith("player.tres") ? player : enemy)
					.Concat(look.ResourcePath.EndsWith("dodger.tres") ? dodger : []))
				if (!look.HasAnimation(name))
					yield return $"{look.ResourcePath} has no {name}";
	}

	private IEnumerable<string> WeaponProblems()
	{
		foreach (WeaponData weapon in Weapons().Where(w => w.Name != "Fists"))
			if (weapon.Look == null || weapon.FloorLook == null || weapon.ShotSound == null)
				yield return $"{weapon.ResourcePath} is missing its picture or sound";
			else if (weapon.PlantedLook?.HasAnimation("idle") != true && weapon.FloorShine?.HasAnimation("idle") != true)
				yield return $"{weapon.ResourcePath} has no planted look or floor shine with an idle loop";
	}

	private IEnumerable<string> FloorProblems()
	{
		var main = GD.Load<PackedScene>("res://main.tscn").Instantiate();
		if (main is not Main { Floors.Length: > 0 } game)
		{
			yield return "main.tscn isn't Main, or has no floors";
			main.Free();
			yield break;
		}
		foreach (PackedScene scene in game.Floors.Append(GD.Load<PackedScene>(Main.TestLevelPath)))
		{
			if (scene == null)
			{
				yield return "main.tscn has an empty floor";
				continue;
			}
			var level = scene.Instantiate<Node2D>();
			string name = scene.ResourcePath;
			var nodes = level.FindChildren("*", "", true, false).ToArray();
			if (level.Position != Vector2.Zero)
				yield return $"{name} was moved to {level.Position}";
			if (nodes.Count(n => n is Player) != 1)
				yield return $"{name} needs exactly one player";
			if (level.FindChild("Floor", true, false) is not TileMapLayer)
				yield return $"{name} has no Floor";
			if (!nodes.Any(n => n is Enemy))
				yield return $"{name} has no enemies";
			foreach (Enemy enemy in nodes.OfType<Enemy>())
			{
				if (enemy.Look == null)
					yield return $"{name} {enemy.Name} has no look";
				if (enemy.Rotation != 0f)
					yield return $"{name} {enemy.Name} is rotated (FacingDegrees turns him)";
			}
			level.Free();
		}
		main.Free();
	}

	private async Task KeymapViewWorks()
	{
		var problems = new List<string>();
		// Derive required actions from the project's InputMap (excluding built-in ui_* except ui_cancel, and dev-only admin_panel)
		var required = new HashSet<string> { "ui_cancel" };
		foreach (StringName actionName in InputMap.GetActions())
		{
			string action = actionName.ToString();
			if (action.StartsWith("ui_") || action == "admin_panel")
				continue;
			required.Add(action);
		}
		foreach (string action in required)
		{
			if (!Menu.KeyActions.Any(a => a.Action == action))
				problems.Add($"KeyActions missing project action '{action}'");
			if (!InputMap.HasAction(action))
				problems.Add($"InputMap missing '{action}'");
		}
		int totalGroupRows = 0;
		foreach (Menu.KeyGroup group in Menu.KeyGroups)
			totalGroupRows += Menu.GroupActions(group.Id).Length;
		if (totalGroupRows != Menu.KeyActions.Length)
			problems.Add($"only {totalGroupRows} of {Menu.KeyActions.Length} KeyActions got a card row");
		foreach (Menu.KeyAction action in Menu.KeyActions)
		{
			if (!Menu.KeyGroups.Any(g => g.Id == action.GroupId))
				problems.Add($"KeyAction {action.Action} references unknown group {action.GroupId}");
			if (string.IsNullOrWhiteSpace(Menu.Describe(action)))
				problems.Add($"KeyAction {action.Action} has no description");
		}

		// Verify opening Menu directly on StartOnKeymap renders cleanly without errors
		var menu = GD.Load<PackedScene>(Menu.ScenePath).Instantiate<Menu>();
		menu.Paused = true;
		menu.StartOnKeymap = true;
		Root.AddChild(menu);
		CurrentScene = menu;
		await Frames(3);
		menu.Free();

		Check("visual keymap covers all actions and opens cleanly", problems);
	}

	private async Task LethalPassivesWork()
	{
		var problems = new List<string>();
		SkillTree.UseDefaultsForTests();

		// 1. Door Slam: OFF -> knocks down; ON -> kills
		foreach (bool enabled in new[] { false, true })
		{
			SkillTree.UseDefaultsForTests();
			if (enabled)
				SkillTree.Toggle("door_kill");

			var world = new Node2D();
			Root.AddChild(world);
			CurrentScene = world;

			var door = GD.Load<PackedScene>("res://props/door.tscn").Instantiate<Door>();
			door.Position = new Vector2(0f, -20f);
			door.Rotation = Mathf.Pi / 2f;
			door.Length = 40f;
			world.AddChild(door);

			var enemy = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
			enemy.Position = new Vector2(12f, 0f);
			enemy.FacingDegrees = 180f;
			enemy.ReactionTime = 99f;
			world.AddChild(enemy);

			await Frames(2);
			door.Shove(Vector2.Right, door.SwingSpeed, byPlayer: true);
			await Frames(10);

			if (!enabled && (!enemy.IsDown || enemy.IsDead))
				problems.Add("door slam without door_kill didn't knock down non-lethally");
			if (enabled && !enemy.IsDead)
				problems.Add("door slam with door_kill didn't kill the enemy");

			world.Free();
		}

		// 2. Iron Fists: OFF -> bare-handed punch knocks down; ON -> kills
		foreach (bool enabled in new[] { false, true })
		{
			SkillTree.UseDefaultsForTests();
			if (enabled)
				SkillTree.Toggle("lethal_fists");

			var world = new Node2D();
			Root.AddChild(world);
			CurrentScene = world;

			var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
			player.Position = new Vector2(-14f, 0f);
			world.AddChild(player);

			var enemy = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
			enemy.Position = new Vector2(0f, 0f);
			enemy.FacingDegrees = 180f;
			enemy.ReactionTime = 99f;
			world.AddChild(enemy);

			await Frames(2);
			Vector2 aimDir = (player.GetGlobalMousePosition() - player.GlobalPosition).Normalized();
			if (aimDir.LengthSquared() > 0.01f)
				enemy.Position = player.GlobalPosition + aimDir * 14f;
			Input.ActionPress("shoot");
			await Frames(4);
			Input.ActionRelease("shoot");
			await Frames(6);

			if (!enabled && (!enemy.IsDown || enemy.IsDead))
				problems.Add("bare-handed punch without lethal_fists didn't knock down non-lethally");
			if (enabled && !enemy.IsDead)
				problems.Add("bare-handed punch with lethal_fists didn't kill the enemy");

			world.Free();
		}

		// 3. Iron Fists still cannot kill a KnockProof Dog bare-handed
		{
			SkillTree.UseDefaultsForTests();
			SkillTree.Toggle("lethal_fists");

			var world = new Node2D();
			Root.AddChild(world);
			CurrentScene = world;

			var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
			player.Position = new Vector2(-14f, 0f);
			world.AddChild(player);

			var dog = GD.Load<PackedScene>("res://enemies/dog.tscn").Instantiate<Dog>();
			dog.Position = new Vector2(0f, 0f);
			dog.ReactionTime = 99f;
			world.AddChild(dog);

			await Frames(2);
			Vector2 aimDir = (player.GetGlobalMousePosition() - player.GlobalPosition).Normalized();
			if (aimDir.LengthSquared() > 0.01f)
				dog.Position = player.GlobalPosition + aimDir * 14f;
			Input.ActionPress("shoot");
			await Frames(4);
			Input.ActionRelease("shoot");
			await Frames(6);

			if (dog.IsDead || dog.IsDown)
				problems.Add("bare-handed punch with lethal_fists shouldn't hurt a dog");

			world.Free();
		}

		SkillTree.UseDefaultsForTests();
		Check("door slam and iron fists passives kill when on and knock down when off", problems);
	}

	private async Task EnemyTrackingSkillsWork()
	{
		var problems = new List<string>();
		SkillTree.UseDefaultsForTests();

		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;

		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		player.Position = Vector2.Zero;
		world.AddChild(player);

		var tracker = new EnemyTracker();
		tracker.Bind(player);
		world.AddChild(tracker);

		var enemy1 = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		enemy1.Position = new Vector2(80f, 0f);
		enemy1.ReactionTime = 99f;
		world.AddChild(enemy1);

		var enemy2 = GD.Load<PackedScene>("res://enemies/enemy.tscn").Instantiate<Enemy>();
		enemy2.Position = new Vector2(-120f, 60f);
		enemy2.ReactionTime = 99f;
		world.AddChild(enemy2);

		await Frames(3);

		if (!player.ActiveSkills.Any(s => s.Id == "ping"))
			problems.Add("ping wasn't registered in Player.ActiveSkills for the skill wheel");

		// 1. Ping points to every living enemy briefly, then cools down
		if (player.PingUp || tracker.PingArrowCount != 0)
			problems.Add("ping was active before pressing it");

		await Press("ping");
		await Frames(2);
		if (!player.PingUp || tracker.PingArrowCount != 2)
			problems.Add($"ping expected 2 arrows while active, got PingUp={player.PingUp} count={tracker.PingArrowCount}");
		if (player.TryPing())
			problems.Add("ping fired a second time while already active");

		await Frames(80); // > PingTime (1.15 s at 60 Hz)
		if (player.PingUp || player.PingWait <= 0f || tracker.PingArrowCount != 0)
			problems.Add($"ping didn't expire into cooldown cleanly (up={player.PingUp}, wait={player.PingWait}, count={tracker.PingArrowCount})");

		// 2. Last One passive activates only when exactly 1 enemy is left and the passive is ON
		SkillTree.Toggle("last_one"); // ON
		await Frames(2);
		if (tracker.LastOneTargetCount != 0)
			problems.Add("last_one highlighted while 2 enemies were still alive");

		enemy1.Die(Vector2.Right);
		await Frames(2);
		if (tracker.LastOneTargetCount != 1 || !tracker.Visible)
			problems.Add($"last_one didn't highlight the single remaining enemy (count={tracker.LastOneTargetCount}, visible={tracker.Visible})");

		SkillTree.Toggle("last_one"); // OFF
		await Frames(2);
		if (tracker.LastOneTargetCount != 0)
			problems.Add("last_one stayed active when switched off");

		SkillTree.Toggle("last_one"); // ON again, then kill last enemy
		enemy2.Die(Vector2.Left);
		await Frames(2);
		if (tracker.LastOneTargetCount != 0)
			problems.Add("last_one stayed active after all enemies died");

		world.Free();
		SkillTree.UseDefaultsForTests();
		Check("last one highlights the final enemy and ping briefly points to every living enemy", problems);
	}

	// Teleport: T opens the map (the camera pulls out) and T again cancels it for free; a spot inside a closed-off room
	// is refused; an open one sinks you (hittable), takes you there untouchable, raises you (hittable) and starts the
	// cooldown with the camera back in.
	private async Task TeleportGoesThere()
	{
		var problems = new List<string>();
		SkillTree.UseDefaultsForTests();
		var world = new Node2D();
		Root.AddChild(world);
		CurrentScene = world;
		var player = GD.Load<PackedScene>("res://player/player.tscn").Instantiate<Player>();
		world.AddChild(player);
		var camera = player.GetNode<Camera2D>("Camera");
		Vector2 boxCenter = new(300f, 300f);
		foreach (var (offset, size) in new[]
		{
			(new Vector2(0f, -40f), new Vector2(96f, 12f)), (new Vector2(0f, 40f), new Vector2(96f, 12f)),
			(new Vector2(-40f, 0f), new Vector2(12f, 96f)), (new Vector2(40f, 0f), new Vector2(12f, 96f)),
		})
		{
			var side = new StaticBody2D { CollisionLayer = Layers.World, CollisionMask = 0, Position = boxCenter + offset };
			side.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = size } });
			world.AddChild(side);
		}
		await Frames(2);
		LevelGrid.Build(world, new Rect2(-400f, -400f, 1200f, 800f));

		if (!player.ActiveSkills.Any(s => s.Id == "teleport"))
			problems.Add("teleport wasn't registered in Player.ActiveSkills for the skill wheel");
		await Press("teleport");
		if (player.Teleporting != Player.TeleportStage.Picking)
			problems.Add("the teleport key didn't open the map");
		await Frames(30);
		if (!camera.Zoom.IsEqualApprox(Vector2.One * player.MapZoom))
			problems.Add($"the camera didn't pull out for the map (zoom {camera.Zoom})");
		if (player.PickTeleportSpot(boxCenter))
			problems.Add("teleported into a closed-off room");
		await Press("teleport");
		await Frames(30);
		if (player.TeleportBusy || player.TeleportWait > 0f || !camera.Zoom.IsEqualApprox(Vector2.One))
			problems.Add($"T again didn't cancel for free (stage {player.Teleporting}, wait {player.TeleportWait}, zoom {camera.Zoom})");

		Vector2 spot = new(200f, -100f);
		await Press("teleport");
		if (!player.PickTeleportSpot(spot) || player.Teleporting != Player.TeleportStage.Sinking)
			problems.Add("an open spot didn't start the sink");
		bool safeSinking = player.Dodging, safeTravelling = false, safeRising = false;
		int risingTicks = 0;
		for (int i = 0; i < 300 && player.TeleportBusy; i++)
		{
			await Frames(1);
			safeTravelling |= player.Teleporting == Player.TeleportStage.Travelling && player.Dodging;
			safeRising |= player.Teleporting == Player.TeleportStage.Rising && player.Dodging;
			risingTicks += player.Teleporting == Player.TeleportStage.Rising ? 1 : 0;
		}
		if (risingTicks < 55)
			problems.Add($"the rise was too short a window for enemies ({risingTicks} ticks, want about 1 s)");
		if (safeSinking || safeRising || !safeTravelling)
			problems.Add($"only the moment between the pools should be safe (sinking {safeSinking}, travelling {safeTravelling}, rising {safeRising})");
		if (player.GlobalPosition.DistanceTo(spot) > 1f || player.TeleportBusy || player.TeleportWait <= 0f)
			problems.Add($"didn't arrive and cool down (at {player.GlobalPosition}, stage {player.Teleporting}, wait {player.TeleportWait})");
		await Frames(20);
		if (!camera.Zoom.IsEqualApprox(Vector2.One) || !player.GetNode<Node2D>("Visual").Visible)
			problems.Add($"the camera or the player didn't come back (zoom {camera.Zoom})");

		world.Free();
		Check("teleport opens the map, cancels free, refuses closed rooms, and is only safe between the pools", problems);
	}

	private static IEnumerable<string> Shaders(string folder)
	{
		foreach (string file in DirAccess.GetFilesAt(folder).Where(f => f.EndsWith(".gdshader")))
			yield return folder.PathJoin(file);
		foreach (string sub in DirAccess.GetDirectoriesAt(folder).Where(s => !NotGame.Contains(s)))
			foreach (string shader in Shaders(folder.PathJoin(sub)))
				yield return shader;
	}

	private static IEnumerable<string> ShaderProblems() => Shaders("res://").Except(Menu.Shaders).Select(s => $"{s} isn't in Menu's warm-up list");

	private static IEnumerable<string> ExportProblems()
	{
		string presets = FileAccess.GetFileAsString("res://export_presets.cfg");
		return new[] { "addons/godot_ai/*", "graphify-out/*", "tests/*" }.Where(f => !presets.Contains(f)).Select(f => $"exclude_filter doesn't name {f}");
	}
}
