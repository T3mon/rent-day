using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace RentDay;

// Descriptor for any active player skill (Dash, Barrier, Blink, and any future skill).
// Registering a skill on Player.ActiveSkills automatically wires it into the Skill Wheel.
public readonly record struct ActiveSkill(
	string Id,
	string Name,
	string Action,
	string IconPath,
	Func<bool> IsReady,
	Func<float> Wait,
	Func<float> Cooldown,
	Func<bool> Trigger,
	Func<bool> IsActive = null);

// The player, driven by WASD and the mouse.
// Dying, the gun and the alive/corpse looks come from Character.
public partial class Player : Character
{
	// [Export] shows these in the Inspector, so you can tune them without touching code.
	[Export] public float MaxSpeed = 200f;      // pixels per second
	[Export] public float Acceleration = 2600f; // how quickly we reach MaxSpeed
	[Export] public float Friction = 3000f;     // how quickly we stop when no key is held

	// The camera leans toward the mouse, so you see further where you're aiming.
	// 0 = camera stays on you, 1 = it moves as far as the cursor is from the screen center.
	[Export] public float LookAhead = 0.5f;
	[Export] public float ShiftLookAhead = 1f;  // while holding "look" (Shift)

	[Export] public float PickupRange = 20f;    // how close a gun on the floor must be to grab it
	[Export] public float ThrowSpeed = 600f;    // pixels per second

	// Execute: finish off an enemy lying on the floor. Bare fists (or holding a gun, which you drop):
	// a few blows, one click each (an enemy slumped against a wall: kicks to the head). A bat: its own
	// blows, one click each, and you keep it. A knife: one slow cut across the throat, no clicks,
	// and you keep it.
	[Export] public float ExecuteRange = 32f;   // how close a downed enemy must be
	[Export] public float BlowTime = 0.2f;      // seconds per blow; clicks during a blow don't count
	[Export] public AudioStream[] BlowCracks = []; // fists: lightest first, every blow cracks harder, the last one before the kill hardest
	[Export] public float CutTime = 0.78f;      // knife: seconds the whole cut takes
	[Export] public float CutAt = 0.44f;        // knife: when it cuts

	// Sneak kill: the same key on an enemy standing right in front of you takes him out, no clicks.
	[Export] public float SneakKillReach = 28f; // how far in front of you he may stand
	[Export] public float SneakKillTime = 0.7f; // seconds it takes; you're stuck meanwhile

	// Human shield ("shield", E): pick a downed enemy up and hold him in front of you, whatever is in your
	// hand. He takes enemy bullets from the front; guns still fire past him, melee can't swing.
	// E again: a neck snap, or, once he's shot up, you just drop him. Right-click: shove him away (Enemy.Throw).
	[Export] public int ShieldHits = 5;         // bullets he takes before he dies
	[Export] public int ShieldDropAfter = 3;    // hits after which letting go just drops him
	[Export] public float ShieldSpeed = 0.67f;  // your top speed holding him, part of MaxSpeed
	[Export] public float ShieldTurn = 360f;    // degrees per second you can turn holding him
	[Export] public float ShieldFront = 120f;   // the angle he covers, centered on where you face
	[Export] public float SnapTime = 0.3f;      // seconds the neck snap takes; you stand still meanwhile
	[Export] public float LiftTime = 0.25f;     // seconds picking him up off the floor; you stand still meanwhile
	[Export] public float ShieldThrowSpeed = 450f; // shoving him away: how fast he flies, pixels per second (about 7 tiles)

	// Slow motion ("slow_motion", Alt): hold it and the whole game slows down, you included (SlowMotion),
	// while a meter drains; let go and it refills over time. Run dry, it ends until you press again.
	[Export] public float SlowSpeed = 0.3f;     // the game's speed meanwhile, part of normal
	[Export] public float SlowSeconds = 4f;     // real seconds a full meter lasts
	[Export] public float RefillSeconds = 8f;   // real seconds it takes to refill from empty
	[Export] public float RefillDelay = 0.5f;   // real seconds after letting go before it starts refilling
	[Export] public float SlowMinimum = 0.15f;  // the least of the meter it takes to start

	public float SlowMeter { get; private set; } = 1f; // 0..1, full = 1
	public bool SlowReady => SlowMeter >= SlowMinimum;

	// Dash ("dash", Space): a burst the way you're moving, or toward the cursor standing still. Nothing can hurt
	// you meanwhile: bullets fly on through you, swings miss. No attacking or grabbing until it ends.
	[Export] public float DashSpeed = 225f;     // pixels per second
	[Export] public float DashTime = 0.3f;      // seconds it lasts, all of it safe
	[Export] public float DashCooldown = 5f;    // seconds before the next one

	public float DashWait { get; private set; } // seconds until you can dash again; 0 = ready
	public override bool Dodging => _dashLeft > 0f || _blinkLeft > 0f || Teleporting == TeleportStage.Travelling;

	// Blink ("blink", C): vanishes for a split second and reappears in a straight line toward the cursor,
	// phasing through walls and furniture. Lands at the furthest clear spot up to BlinkDistance.
	[Export] public float BlinkDistance = 112f;    // straight-line distance toward the mouse (~7 tiles)
	[Export] public float BlinkTime = 0.14f;       // seconds vanished between departure and arrival
	[Export] public float BlinkCooldown = 6f;      // seconds before you can blink again

	public float BlinkWait { get; private set; }   // seconds until ready again; 0 = ready
	public bool Blinking => _blinkLeft > 0f;
	public bool SkillWheelOpen { get; set; }       // true while the radial skill wheel is held open (blocks gunshots on click)

	// Decoy ("decoy", V): projects a walking holographic copy of you straight toward the cursor.
	// It steers around walls, pushes open closed doors, draws enemy attention/fire onto itself, and
	// shatters in a chromatic burst that briefly disorients nearby enemies when hit.
	[Export] public float DecoySpeed = 145f;      // brisk walk speed, pixels per second
	[Export] public float DecoyDuration = 5f;     // seconds the clone lasts before fading out
	[Export] public float DecoyCooldown = 10f;    // seconds before you can project another clone
	[Export] public float DecoyDazeRadius = 120f; // enemies this close with clear sight flinch when it shatters
	[Export] public float DecoyDazeTime = 0.85f;  // seconds those enemies are disoriented

	public Decoy ActiveDecoy { get; private set; }
	public bool DecoyUp => ActiveDecoy != null && GodotObject.IsInstanceValid(ActiveDecoy) && !ActiveDecoy.IsPopping;
	public float DecoyWait { get; private set; }  // seconds until ready again; 0 = ready

	// Barrier ("barrier", Q): a temporary sphere around you that absorbs one lethal attack (bullet, shotgun
	// blast, melee swing, or dog bite) and shatters visually. Cooldown starts once it breaks or fades out.
	[Export] public float BarrierTime = 2.5f;      // seconds the barrier stays up
	[Export] public float BarrierCooldown = 10f;   // seconds before you can raise it again
	[Export] public float BarrierGrace = 0.15f;    // post-pop grace so multi-pellet shotgun blasts don't kill on pellet #2

	public float BarrierLeft { get; private set; } // seconds left active; > 0 = barrier is up
	public float BarrierWait { get; private set; } // seconds until ready again; 0 = ready
	public bool BarrierUp => BarrierLeft > 0f;

	// Ping ("ping", X): sends out a brief pulse that points arrows toward every living enemy on the floor.
	[Export] public float PingTime = 1.15f;        // very short window the arrows stay visible
	[Export] public float PingCooldown = 8f;       // seconds before you can ping again

	public float PingLeft { get; private set; }    // seconds left active; > 0 = arrows are showing
	public float PingWait { get; private set; }    // seconds until ready again; 0 = ready
	public bool PingUp => PingLeft > 0f;

	// Teleport ("teleport", T): the camera pulls out over the whole floor while a shadow pool gathers under you; click
	// any open spot to sink into the pool and rise out there. You stand still, and can be shot, the whole time you
	// pick, sink and rise: only the moment between the two pools is safe. Right-click or T again while picking
	// cancels, for free. Effects: Teleport (art/teleport.tres, tools/anim/teleport.py).
	[Export] public float TeleportCooldown = 20f;   // seconds before you can teleport again
	[Export] public float TeleportPickTime = 6f;    // seconds to pick a spot before it gives up (no cooldown then)
	[Export] public float TeleportSinkTime = 0.45f; // seconds sinking into the pool, still hittable
	[Export] public float TeleportTravelTime = 0.3f; // seconds gone, untouchable, while the camera flies over
	[Export] public float TeleportRiseTime = 1f;    // seconds coming up out of the new pool, hittable, no acting: the enemies' window
	[Export] public float TeleportBurstTime = 0.3f; // the last of those: the burst as you come out whole
	[Export] public float TeleportNoise = 200f;     // the new pool is loud: enemies this near come to look (Noise)
	[Export] public float MapZoom = 0.5f;           // the map view: half size, so every art pixel stays whole on screen

	public enum TeleportStage { None, Picking, Sinking, Travelling, Rising }
	public TeleportStage Teleporting { get; private set; }
	public bool TeleportBusy => Teleporting != TeleportStage.None;
	public float TeleportWait { get; private set; } // seconds until ready again; 0 = ready
	public Vector2? TeleportSpot { get; private set; } // while picking: the spot under the cursor, null if you can't go there

	private List<ActiveSkill> _activeSkills;

	// Single source of truth for every active skill the player currently has.
	// Adding a skill here (or calling RegisterSkill at runtime) automatically adds it to the Skill Wheel.
	public IReadOnlyList<ActiveSkill> ActiveSkills => _activeSkills ??= CreateDefaultSkills();

	public void RegisterSkill(ActiveSkill skill)
	{
		_activeSkills ??= CreateDefaultSkills();
		int existing = _activeSkills.FindIndex(entry => entry.Id == skill.Id);
		if (existing >= 0)
			_activeSkills[existing] = skill;
		else
			_activeSkills.Add(skill);
	}

	private List<ActiveSkill> CreateDefaultSkills() =>
	[
		new("dash", "DASH", "dash", "res://art/icons/dash.png",
			IsReady: () => DashWait <= 0f && !Dodging,
			Wait: () => DashWait,
			Cooldown: () => DashCooldown,
			Trigger: () => TryDash(),
			IsActive: () => _dashLeft > 0f),
		new("barrier", "BARRIER", "barrier", "res://art/icons/barrier.png",
			IsReady: () => BarrierWait <= 0f && !BarrierUp && !Dodging,
			Wait: () => BarrierWait,
			Cooldown: () => BarrierCooldown,
			Trigger: () => TryBarrier(),
			IsActive: () => BarrierUp),
		new("blink", "BLINK", "blink", "res://art/icons/blink.png",
			IsReady: () => BlinkWait <= 0f && !Dodging,
			Wait: () => BlinkWait,
			Cooldown: () => BlinkCooldown,
			Trigger: () => TryBlink(),
			IsActive: () => Blinking),
		new("decoy", "DECOY", "decoy", "res://art/icons/decoy.png",
			IsReady: () => DecoyWait <= 0f && !DecoyUp && !Dodging && _shield == null,
			Wait: () => DecoyWait,
			Cooldown: () => DecoyCooldown,
			Trigger: () => TryDecoy(),
			IsActive: () => DecoyUp),
		new("ping", "PING", "ping", "res://art/icons/ping.png",
			IsReady: () => PingWait <= 0f && !PingUp,
			Wait: () => PingWait,
			Cooldown: () => PingCooldown,
			Trigger: () => TryPing(),
			IsActive: () => PingUp),
		new("teleport", "TELEPORT", "teleport", "res://art/icons/teleport.png",
			IsReady: () => TeleportWait <= 0f && !TeleportBusy && !Dodging && _shield == null,
			Wait: () => TeleportWait,
			Cooldown: () => TeleportCooldown,
			Trigger: () => TryTeleport(),
			IsActive: () => TeleportBusy),
	];

	private const float ShieldAhead = 12f;     // how far in front of you he's held
	private static readonly Vector2 ShieldGunHand = new(15f, 11f); // the gun out past his right shoulder, not over his head
	private static readonly AudioStream NeckSnap = GD.Load<AudioStream>("res://audio/neck_snap.wav");
	private static readonly AudioStream Whoosh = GD.Load<AudioStream>("res://audio/melee/swoosh.tres");
	private static readonly AudioStream DashWhoosh = GD.Load<AudioStream>("res://audio/dash.tres"); // one of six, at random
	private static readonly AudioStream BarrierUpSound = GD.Load<AudioStream>("res://audio/barrier_up.wav");   // armour snapping on
	private static readonly AudioStream BarrierPopSound = GD.Load<AudioStream>("res://audio/barrier_pop.wav"); // a sci-fi impact
	private static readonly AudioStream BlinkSound = GD.Load<AudioStream>("res://audio/blink.wav");            // phase blink sweep
	private static readonly AudioStream DecoyCastSound = GD.Load<AudioStream>("res://audio/decoy_cast.wav");   // holo projection sweep
	private static readonly AudioStream PingSound = GD.Load<AudioStream>("res://audio/ping.wav");              // brief enemy sonar pulse
	private static readonly AudioStream TeleportOpenSound = GD.Load<AudioStream>("res://audio/teleport_open.wav"); // a portal swelling open
	private static readonly AudioStream TeleportRiseSound = GD.Load<AudioStream>("res://audio/teleport_rise.wav"); // the same portal, swelling into the burst
	private const float RiseSoundPeak = 0.33f; // seconds into teleport_rise.wav where it peaks: lands on the burst
	private static readonly Shader FormShader = GD.Load<Shader>("res://effects/teleport.gdshader"); // forming pixel by pixel

	private Camera2D _camera;
	private AudioStreamPlayer2D _blowSound, _finalBlowSound, _grabSound, _struggleSound, _bodyFallSound;
	private Enemy _victim; // the enemy we're finishing off, if any
	private WeaponData _finisher; // the bat or knife finishing him; null = fists
	private float _cutAge;
	private int _blowsLeft;
	private float _blowLeft;
	private float _sneakKillLeft;
	private float _nextStruggle;
	private Enemy _shield;        // the enemy held up in front, if any
	private int _shieldHits;
	private float _snapLeft, _liftLeft;
	private Vector2 _liftFrom;
	private Vector2 _gunRest;      // the gun hand's usual spot
	private ulong _shieldGoneFrame; // the physics frame a blast killed him in: the rest of that blast is his too
	private float _refillWait;
	private bool _lookToggled;
	private Node2D _legsPicture;
	private int _ticksSlowed;
	private float _dashLeft;
	private Vector2 _dashDirection;
	private bool _dashSideways; // to his side of where he aims: the smush turns across
	// The dash's smush (x along where he aims, y across) through it, 0 to 1, eased between; it follows the
	// dash animation's stages (anims.py dash): squashed loading up, stretched in flight, squashed braking.
	private static readonly (float At, Vector2 Size)[] DashSmush = { (0f, Vector2.One), (0.1f, new(0.75f, 1.25f)),
		(0.28f, new(1.35f, 0.8f)), (0.62f, new(1.3f, 0.82f)), (0.8f, new(0.8f, 1.2f)), (0.93f, new(1.05f, 0.95f)), (1f, Vector2.One) };
	private AudioStreamPlayer2D _dashSound;
	private Barrier _barrierVisual;
	private AudioStreamPlayer2D _barrierSound;
	private float _barrierGraceLeft;
	private AudioStreamPlayer2D _blinkSound;
	private AudioStreamPlayer2D _decoySound;
	private AudioStreamPlayer2D _pingSound;
	private float _blinkLeft;
	private Vector2 _blinkTarget;
	private float _blinkAngle;
	private Rect2 _floorBounds; // level bounds set by SetCameraLimits, so Blink never leaves the map
	private float _teleportLeft; // seconds left in the current teleport stage
	private Vector2 _teleportTo;
	private Teleport _pool, _wisps, _marker;
	private AudioStreamPlayer2D _teleportSound;
	private ShaderMaterial _form;   // on his body and gun while he sinks and forms
	private bool _burst;            // the rise's burst has happened
	private Tween _zoom;
	private const float CameraGlide = 8f; // the camera's usual smoothing (player.tscn)
	private Vector2I _spotCell = new(int.MinValue, 0); // the cursor's 4 px square last checked, and the answer
	private bool _spotOpen;

	public override void _Ready()
	{
		StartWeapon = DevSettings.Current.StartWeapon ?? StartWeapon; // testing: start holding a gun
		base._Ready();
		_camera = GetNode<Camera2D>("Camera");
		_blowSound = GetNode<AudioStreamPlayer2D>("BlowSound");
		_finalBlowSound = GetNode<AudioStreamPlayer2D>("FinalBlowSound");
		_grabSound = GetNode<AudioStreamPlayer2D>("GrabSound");
		_struggleSound = GetNode<AudioStreamPlayer2D>("StruggleSound");
		_bodyFallSound = GetNode<AudioStreamPlayer2D>("BodyFallSound");
		_gunRest = Gun.Position;
		_legsPicture = GetNode<Node2D>("Legs");
		_dashSound = new AudioStreamPlayer2D { Stream = DashWhoosh, VolumeDb = 6f }; // the recordings are quiet
		AddChild(_dashSound);
		_barrierVisual = new Barrier { ZIndex = 1, Visible = false }; // drawn just over the player sprite
		AddChild(_barrierVisual);
		_barrierSound = new AudioStreamPlayer2D { Stream = BarrierUpSound };
		AddChild(_barrierSound);
		_blinkSound = new AudioStreamPlayer2D { Stream = BlinkSound };
		AddChild(_blinkSound);
		_decoySound = new AudioStreamPlayer2D { Stream = DecoyCastSound };
		AddChild(_decoySound);
		_pingSound = new AudioStreamPlayer2D { Stream = PingSound };
		AddChild(_pingSound);
		_teleportSound = new AudioStreamPlayer2D();
		AddChild(_teleportSound);
		Died += () => DropShield(Visual.Transform.X); // shot from behind: he goes down with you
		Died += () =>
		{
			BarrierLeft = 0f;
			_barrierGraceLeft = 0f;
			PingLeft = 0f;
			_lookToggled = false;
			_barrierVisual.SetActive(0f);
			EndSlowMotion();
			LiftOverSlowLook(); // back down: your body lies with the others
			EndTeleport(closePool: true);
			_zoom?.Kill();
			_camera.Zoom = Vector2.One; // the death screen closes in on you at the usual size
		};
	}

	// Slowed, you're drawn over slow motion's look (Main: z 7, over the walls), so you keep your colours.
	private void LiftOverSlowLook()
	{
		int lift = SlowMotion.On ? 5 : 0; // 4 + 5
		if (Visual.ZIndex != lift)
			Visual.ZIndex = _legsPicture.ZIndex = lift;
		_barrierVisual.ZIndex = lift + 1; // stays over the player both normally and in slow motion
	}

	// A restart, the stairs or a load: the next floor starts at normal speed.
	public override void _ExitTree() => EndSlowMotion();

	private static void EndSlowMotion()
	{
		if (SlowMotion.On)
			SlowMotion.Set(1f);
	}

	// Keep the camera inside the level, so you never see past its edges.
	public void SetCameraLimits(Rect2I area)
	{
		_floorBounds = new Rect2(area.Position, area.Size).Grow(-12f); // keep a body-radius margin inside the map fence
		_camera.LimitLeft = area.Position.X;
		_camera.LimitTop = area.Position.Y;
		_camera.LimitRight = area.End.X;
		_camera.LimitBottom = area.End.Y;
	}

	// Godot calls this 60 times per second, in step with the physics engine.
	public override void _PhysicsProcess(double delta)
	{
		if (IsDead)
			return;

		float dt = (float)delta;
		UpdateSlowMotion(1f / Engine.PhysicsTicksPerSecond); // ticks keep coming 60 times a real second, at any game speed
		UpdateSwing(dt);
		UpdateBarrier(dt);
		UpdatePing(dt);
		DashWait = Mathf.Max(DashWait - dt, 0f);
		DecoyWait = Mathf.Max(DecoyWait - dt, 0f);
		UpdateBlink(dt);
		bool teleporting = TeleportBusy; // ended this tick (cancelled with T): not reopened by the same press below
		UpdateTeleport(dt);
		if (teleporting || TeleportBusy)
		{
			Velocity = Vector2.Zero;
			return; // standing in the pool (or gone): no moving, shooting or grabbing
		}
		if (Blinking)
		{
			Velocity = Vector2.Zero;
			return; // vanished mid-blink: untouchable, no movement, shooting, or grabbing until arrival
		}
		_dashLeft -= dt;
		Vector2 smush = _dashLeft > 0f ? SmushAt(DashSmush, 1f - _dashLeft / DashTime) : Vector2.One;
		Smush = _dashSideways ? Vector2.One + (new Vector2(smush.Y, smush.X) - Vector2.One) * 0.6f : smush; // wide shoulders read worse than a long body
		if (_victim != null)
		{
			Execute(dt);
			return;
		}
		if (_snapLeft > 0f)
		{
			Snap(dt);
			return;
		}
		if (_liftLeft > 0f)
		{
			Lift(dt);
			return;
		}

		// WASD -> a direction. Right = (1, 0), up-left = (-0.7, -0.7), nothing held = (0, 0).
		Vector2 direction = Input.GetVector("move_left", "move_right", "move_up", "move_down");

		if (Input.IsActionJustPressed("decoy"))
			TryDecoy();

		if (Input.IsActionJustPressed("ping"))
			TryPing();

		if (Input.IsActionJustPressed("blink"))
			TryBlink();

		if (Input.IsActionJustPressed("barrier"))
			TryBarrier();

		if (Input.IsActionJustPressed("teleport") && TryTeleport())
			return;

		if (Input.IsActionJustPressed("dash"))
			TryDash(direction);

		// Dashing: straight on at full burst. Lunging with a melee combo: propelled toward where you swung.
		// Otherwise ease toward full speed in the movement direction, or ease to a stop.
		Vector2 target = direction * MaxSpeed * (_shield != null ? ShieldSpeed : 1f);
		float rate = direction == Vector2.Zero ? Friction : Acceleration;
		Velocity = Dodging
			? _dashDirection * DashSpeed
			: AttackLunging
				? AttackLungeVelocity
				: Velocity.MoveToward(target, rate * dt);

		// Move by Velocity, sliding along walls instead of sticking to them.
		MoveAndSlide();

		// Only the visuals turn toward the mouse; the physics body never spins. Holding a shield, slowly.
		float toMouse = (GetGlobalMousePosition() - GlobalPosition).Angle();
		Visual.Rotation = _shield != null ? Mathf.RotateToward(Visual.Rotation, toMouse, Mathf.DegToRad(ShieldTurn) * dt) : toMouse;
		Vector2 aim = Vector2.Right.Rotated(Visual.Rotation);
		_shield?.Carry(GlobalPosition + aim * ShieldAhead, Visual.Rotation, Velocity);

		// Lean by the cursor's spot on the screen, not in the world: the world spot moves with
		// the camera, so the lean would feed on itself.
		Vector2 screen = GetViewportRect().Size;
		Vector2 fromCenter = GetViewport().GetMousePosition() - screen / 2;
		if (Settings.LookToggle)
		{
			if (Input.IsActionJustPressed("look"))
				_lookToggled = !_lookToggled;
		}
		else
		{
			_lookToggled = false;
		}
		bool lookingAhead = Settings.LookToggle ? _lookToggled : Input.IsActionPressed("look");
		float lean = lookingAhead ? ShiftLookAhead : LookAhead;
		Vector2 limit = screen / 2 - new Vector2(24, 24); // you stay at least 24 px inside the screen
		_camera.Position = (fromCenter * lean).Clamp(-limit, limit);

		if (Dodging)
		{
			if (Engine.GetPhysicsFrames() % 2 == 0)
				Afterimage.Leave(this);
			return; // no shooting, swinging, grabbing or finishing off mid-dash
		}

		// Guns shoot, bats and knives swing, empty hands punch. Single-shot guns fire once per
		// click; automatic guns and swings keep going while the button is held. Holding a shield,
		// guns still fire, melee can't swing.
		bool hands = _shield == null;
		bool swings = Gun.Data is null or { Melee: true };
		bool trigger = Gun.Data is { Automatic: true } || swings
			? Input.IsActionPressed("shoot")
			: Input.IsActionJustPressed("shoot");
		if (!SkillWheelOpen && trigger && swings && hands)
			TrySwing();
		else if (!SkillWheelOpen && trigger && !swings && Gun.TryFire())
			Velocity -= aim * Gun.Data.Kickback;

		if (Input.IsActionJustPressed("shield"))
		{
			if (hands)
				GrabShield();
			else
				LetGoOfShield();
		}
		if (!hands)
		{
			if (Input.IsActionJustPressed("grab"))
				ThrowShield();
			return; // no picking up or executing with him in your arms
		}

		// Grab: throw yours toward the mouse, and pick up the gun at your feet if there is one.
		if (Input.IsActionJustPressed("grab"))
		{
			WeaponPickup gunAtFeet = WeaponPickup.Nearest(GetTree(), GlobalPosition, PickupRange);
			if (HasWeapon)
				DropWeapon(aim * ThrowSpeed + Velocity, thrown: true);
			if (gunAtFeet != null)
				PickUp(gunAtFeet);
		}

		if (Input.IsActionJustPressed("execute"))
			StartExecution();
	}

	// Projects a walking holographic decoy toward `aimDirection` (or the mouse cursor). Used by V and the skill wheel.
	public bool TryDecoy(Vector2? aimDirection = null)
	{
		if (!SkillTree.Has("decoy"))
			return false;
		if (IsDead || DecoyWait > 0f || DecoyUp || Dodging || _shield != null)
			return false;
		Vector2 aim;
		if (aimDirection is Vector2 forced && forced.LengthSquared() > 0.0001f)
		{
			aim = forced.Normalized();
		}
		else
		{
			Vector2 toMouse = GetGlobalMousePosition() - GlobalPosition;
			aim = toMouse.LengthSquared() < 4f ? Vector2.Right.Rotated(Visual.Rotation) : toMouse.Normalized();
		}

		Decoy decoy = Decoy.Spawn(this, GlobalPosition, aim, Look, Gun.Data, DecoySpeed, DecoyDuration, DecoyDazeRadius, DecoyDazeTime);
		ActiveDecoy = decoy;
		decoy.Ended += () =>
		{
			if (ActiveDecoy == decoy)
				ActiveDecoy = null;
			DecoyWait = DevSettings.Current.NoCooldowns ? 0f : DecoyCooldown;
		};
		_decoySound.PitchScale = (float)GD.RandRange(0.96, 1.04);
		_decoySound.Play();
		Act(BarrierPose); // crisp cast gesture matching whatever weapon is in hand
		ShakeCamera.Shake(0.6f);
		return true;
	}

	// Raises the 1-hit barrier sphere if ready. Used by both the Q hotkey and the skill wheel.
	public bool TryBarrier()
	{
		if (!SkillTree.Has("barrier"))
			return false;
		if (IsDead || BarrierWait > 0f || BarrierUp || Dodging)
			return false;
		BarrierLeft = BarrierTime;
		_barrierVisual.SetActive(BarrierLeft);
		_barrierSound.Stream = BarrierUpSound;
		_barrierSound.Play();
		Act(BarrierPose); // the hands fling out as the bubble pops up
		return true;
	}

	// Emits a short enemy-tracking pulse if ready. Used by both the X hotkey and the skill wheel.
	public bool TryPing()
	{
		if (!SkillTree.Has("ping"))
			return false;
		if (IsDead || PingWait > 0f || PingUp)
			return false;
		PingLeft = PingTime;
		PingPulse.Spawn(this, GlobalPosition);
		_pingSound.PitchScale = (float)GD.RandRange(0.98, 1.03);
		_pingSound.Play();
		return true;
	}

	// Starts a dash in `direction` (or current WASD / aim direction if omitted). Used by Space and the skill wheel.
	public bool TryDash(Vector2? direction = null)
	{
		if (!SkillTree.Has("dash"))
			return false;
		if (IsDead || DashWait > 0f || _shield != null || Dodging)
			return false;
		Vector2 move = direction ?? Input.GetVector("move_left", "move_right", "move_up", "move_down");
		_dashDirection = move != Vector2.Zero ? move.Normalized() : Vector2.Right.Rotated(Visual.Rotation);
		_dashLeft = DashTime;
		DashWait = DevSettings.Current.NoCooldowns ? DashTime : DashCooldown; // ready again once it ends
		_dashSound.Play();
		Vector2 way = _dashDirection.Rotated(-Visual.Rotation); // from where he aims, which he keeps facing
		float off = Mathf.Abs(way.Angle());
		_dashSideways = off > Mathf.Pi / 4f && off < Mathf.Pi * 3f / 4f;
		Act(DashPose(off <= Mathf.Pi / 4f ? "f" : off >= Mathf.Pi * 3f / 4f ? "b" : way.Y > 0f ? "r" : "l"));
		return true;
	}

	// Starts a straight-line blink toward the mouse cursor, phasing through interior walls and furniture.
	// Lands at the cursor (up to BlinkDistance), walking back in 4 px steps if the exact spot is blocked.
	public bool TryBlink()
	{
		if (!SkillTree.Has("blink"))
			return false;
		if (IsDead || BlinkWait > 0f || Dodging || _shield != null)
			return false;
		Vector2 toMouse = GetGlobalMousePosition() - GlobalPosition;
		float wantedDistance = Mathf.Min(toMouse.Length(), BlinkDistance);
		if (wantedDistance < 16f)
			return false;
		Vector2 aim = toMouse.Normalized();
		Vector2? landing = FindBlinkLanding(aim, wantedDistance);
		if (!landing.HasValue)
			return false; // blocked or outside the building: don't waste the cooldown

		Vector2 start = GlobalPosition;
		_blinkTarget = landing.Value;
		_blinkAngle = aim.Angle();
		_blinkLeft = BlinkTime;
		Velocity = Vector2.Zero;
		ResetSwing();

		// Departure pixel-art phase tear + 3 straight-line trail wisps across the blink segment.
		Blink.Spawn(this, start, _blinkAngle, "out");
		for (int step = 1; step <= 3; step++)
			Blink.Spawn(this, start.Lerp(_blinkTarget, step / 4f), _blinkAngle, "trail");

		Visual.Visible = false;
		_legsPicture.Visible = false;
		_blinkSound.Play();
		return true;
	}

	// Counts down the vanish beat and materializes the player at _blinkTarget when it ends.
	private void UpdateBlink(float dt)
	{
		if (_blinkLeft > 0f)
		{
			_blinkLeft = Mathf.Max(_blinkLeft - dt, 0f);
			if (_blinkLeft > 0f)
				return;

			GlobalPosition = _blinkTarget;
			Visual.Visible = true;
			_legsPicture.Visible = true;
			Blink.Spawn(this, GlobalPosition, _blinkAngle, "in");
			Act(BlinkPose);
			ShakeCamera.Shake(1.2f);
			BlinkWait = DevSettings.Current.NoCooldowns ? 0f : BlinkCooldown;
		}
		else
			BlinkWait = Mathf.Max(BlinkWait - dt, 0f);
	}

	// Furthest clear floor spot along `aim` up to `maxDistance`, inside the building's connected rooms
	// (never inside a wall, furniture, or outside an exterior wall).
	private Vector2? FindBlinkLanding(Vector2 aim, float maxDistance)
	{
		const float MinDistance = 16f;
		const float Step = 4f;
		bool hasBounds = _floorBounds.Size != Vector2.Zero;
		for (float dist = maxDistance; dist >= MinDistance; dist -= Step)
		{
			Vector2 candidate = GlobalPosition + aim * dist;
			if (hasBounds && !_floorBounds.HasPoint(candidate))
				continue;
			if (!LevelGrid.Wedged(candidate, Layers.World | Layers.Furniture)
				&& LevelGrid.Reachable(GlobalPosition, candidate))
				return candidate;
		}
		return null;
	}

	// Opens the map and starts the pool under you. Used by T and the skill wheel; from the wheel while picking, cancels.
	public bool TryTeleport()
	{
		if (!SkillTree.Has("teleport"))
			return false;
		if (Teleporting == TeleportStage.Picking)
		{
			EndTeleport(closePool: true);
			return false;
		}
		if (IsDead || TeleportBusy || TeleportWait > 0f || Dodging || _shield != null || _victim != null)
			return false;
		Teleporting = TeleportStage.Picking;
		_teleportLeft = TeleportPickTime;
		_spotCell = new Vector2I(int.MinValue, 0);
		Velocity = Vector2.Zero;
		ResetSwing();
		_pool = Teleport.Spawn(this, GlobalPosition, "pool_open", Teleport.Under, then: "pool");
		_wisps = Teleport.Spawn(this, GlobalPosition, "wisps", Teleport.Over);
		_marker = Teleport.Spawn(this, GetGlobalMousePosition(), "marker", Teleport.Top);
		ZoomTo(MapZoom, 0.3f);
		PlayTeleportSound(TeleportOpenSound);
		Act(BarrierPose);
		ShakeCamera.Shake(0.3f);
		return true;
	}

	// Picking, sinking, gone, rising: one stage after the other, and the cooldown once it's over.
	private void UpdateTeleport(float dt)
	{
		if (!TeleportBusy)
		{
			TeleportWait = Mathf.Max(TeleportWait - dt, 0f);
			return;
		}
		_teleportLeft -= dt;
		switch (Teleporting)
		{
			case TeleportStage.Picking:
				FrameMap();
				Vector2 cursor = GetGlobalMousePosition().Round();
				TeleportSpot = OpenSpot(cursor);
				_marker.GlobalPosition = cursor;
				_marker.Loop(TeleportSpot.HasValue ? "marker" : "marker_bad");
				if (_teleportLeft <= 0f || Input.IsActionJustPressed("grab") || Input.IsActionJustPressed("teleport"))
					EndTeleport(closePool: true);
				else if (Input.IsActionJustPressed("shoot"))
					PickTeleportSpot(cursor);
				break;
			case TeleportStage.Sinking:
				Form(1f - Mathf.Clamp(1f - _teleportLeft / TeleportSinkTime, 0f, 1f)); // the forming, backwards
				if (_teleportLeft <= 0f)
					Travel();
				break;
			case TeleportStage.Travelling:
				if (_teleportLeft <= 0f)
					Rise();
				break;
			case TeleportStage.Rising:
				if (_teleportSound.Stream != TeleportRiseSound && _teleportLeft <= TeleportBurstTime + RiseSoundPeak)
					PlayTeleportSound(TeleportRiseSound); // swells up into the burst
				if (_teleportLeft > TeleportBurstTime)
				{
					Form(1f - (_teleportLeft - TeleportBurstTime) / (TeleportRiseTime - TeleportBurstTime));
					break;
				}
				if (!_burst)
					Burst();
				if (_teleportLeft <= 0f)
				{
					EndTeleport(closePool: true);
					TeleportWait = DevSettings.Current.NoCooldowns ? 0f : TeleportCooldown;
				}
				break;
		}
	}

	// The click while picking (and the tests): sinks toward `spot` if you can go there.
	internal bool PickTeleportSpot(Vector2 spot)
	{
		if (Teleporting != TeleportStage.Picking || OpenSpot(spot) is not Vector2 open)
			return false;
		Sink(open);
		return true;
	}

	private void Sink(Vector2 spot)
	{
		Teleporting = TeleportStage.Sinking;
		_teleportLeft = TeleportSinkTime;
		_teleportTo = spot;
		TeleportSpot = null;
		_marker.QueueFree();
		_marker = null;
		_wisps.QueueFree();
		_wisps = null;
		Teleport.Spawn(this, GlobalPosition, "sink", Teleport.Over);
		_legsPicture.Visible = false;
		_camera.Position = Vector2.Zero; // dive back in on yourself to watch it
		ZoomTo(1f, 0.25f);
	}

	private void Travel()
	{
		Teleporting = TeleportStage.Travelling;
		_teleportLeft = TeleportTravelTime;
		_pool.Finish("pool_close");
		_pool = null;
		for (int step = 1; step <= 4; step++)
			Teleport.Spawn(this, GlobalPosition.Lerp(_teleportTo, step / 5f), "puff", Teleport.Over);
		Visual.Visible = false;
		GlobalPosition = _teleportTo;
		_camera.PositionSmoothingSpeed = CameraGlide * 2.5f; // its smoothing flies it over to the spot, quicker than usual
	}

	private void Rise()
	{
		Teleporting = TeleportStage.Rising;
		_teleportLeft = TeleportRiseTime;
		_pool = Teleport.Spawn(this, GlobalPosition, "pool_open", Teleport.Under, then: "pool");
		Teleport.Spawn(this, GlobalPosition, "gather", Teleport.Over);
		_burst = false;
		Form(0f);
		Visual.Visible = true;
		Noise.Make(this, GlobalPosition, TeleportNoise);
		ShakeCamera.Shake(0.4f);
	}

	// Out whole: the column bursts, the ring rolls out.
	private void Burst()
	{
		_burst = true;
		Form(null);
		Teleport.Spawn(this, GlobalPosition, "burst", Teleport.Over);
		Act(BlinkPose);
		ShakeCamera.Shake(1f);
		HitStop.Freeze(this, 0.04f);
	}

	// Back to normal: cancelled, done, or dead.
	private void EndTeleport(bool closePool)
	{
		if (!TeleportBusy)
			return;
		if (Teleporting == TeleportStage.Picking)
			ZoomTo(1f, 0.25f);
		_camera.PositionSmoothingSpeed = CameraGlide;
		Teleporting = TeleportStage.None;
		TeleportSpot = null;
		_marker?.QueueFree();
		_wisps?.QueueFree();
		if (closePool)
			_pool?.Finish("pool_close");
		_marker = _wisps = _pool = null;
		Form(null);
		Visual.Visible = true;
		_legsPicture.Visible = true;
	}

	// How far he's formed out of the pool, 0 nothing to 1 whole, in 12 steps like frames (effects/teleport.gdshader);
	// null takes the look off.
	private void Form(float? formed)
	{
		CanvasItem body = GetNode<CanvasItem>("Visual/Alive/Sprite"), gun = Gun.GetNode<CanvasItem>("Look");
		if (formed is not float amount)
		{
			body.Material = gun.Material = null;
			return;
		}
		_form ??= new ShaderMaterial { Shader = FormShader };
		_form.SetShaderParameter("formed", Mathf.Floor(Mathf.Clamp(amount, 0f, 1f) * 12f) / 12f);
		body.Material = gun.Material = _form;
	}

	private void PlayTeleportSound(AudioStream sound)
	{
		_teleportSound.Stream = sound;
		_teleportSound.PitchScale = (float)GD.RandRange(0.97, 1.03);
		_teleportSound.Play();
	}

	private void ZoomTo(float zoom, float seconds)
	{
		_zoom?.Kill();
		_zoom = CreateTween();
		_zoom.TweenProperty(_camera, "zoom", Vector2.One * zoom, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
	}

	// The map view: the floor in the middle, and if it doesn't fit, the camera leans toward the cursor's side of the screen.
	private void FrameMap()
	{
		Vector2 screen = GetViewportRect().Size;
		Rect2 floor = _floorBounds.Size != Vector2.Zero ? _floorBounds : new Rect2(GlobalPosition, Vector2.Zero);
		Vector2 toEdge = ((GetViewport().GetMousePosition() - screen / 2) / (screen / 2)).Clamp(-Vector2.One, Vector2.One);
		Vector2 slack = ((floor.Size - screen / _camera.Zoom) / 2).Max(Vector2.Zero);
		_camera.Position = floor.GetCenter() + toEdge * slack - GlobalPosition;
	}

	// `at` if you can stand there and walk there from here (same building, not in a wall or furniture), else null.
	// The answer is kept per 4 px square, so the path check runs only when the cursor moves on.
	private Vector2? OpenSpot(Vector2 at)
	{
		var cell = (Vector2I)(at / 4f).Floor();
		if (cell != _spotCell)
		{
			_spotCell = cell;
			_spotOpen = (_floorBounds.Size == Vector2.Zero || _floorBounds.HasPoint(at))
				&& !LevelGrid.Wedged(at, Layers.World | Layers.Furniture)
				&& LevelGrid.Reachable(GlobalPosition, at);
		}
		return _spotOpen ? at : null;
	}

	// Counts down the active barrier window, its post-pop grace, and its recharge cooldown.
	private void UpdateBarrier(float dt)
	{
		_barrierGraceLeft = Mathf.Max(_barrierGraceLeft - dt, 0f);
		if (BarrierLeft > 0f)
		{
			BarrierLeft = Mathf.Max(BarrierLeft - dt, 0f);
			_barrierVisual.SetActive(BarrierLeft);
			if (BarrierLeft <= 0f)
				BarrierWait = DevSettings.Current.NoCooldowns ? 0f : BarrierCooldown;
		}
		else
			BarrierWait = Mathf.Max(BarrierWait - dt, 0f);
	}

	// Counts down the brief Ping arrow window and its recharge cooldown.
	private void UpdatePing(float dt)
	{
		if (PingLeft > 0f)
		{
			PingLeft = Mathf.Max(PingLeft - dt, 0f);
			if (PingLeft <= 0f)
				PingWait = DevSettings.Current.NoCooldowns ? 0f : PingCooldown;
		}
		else
			PingWait = Mathf.Max(PingWait - dt, 0f);
	}

	// Absorbs one lethal attack while the barrier is up (plus a short grace window for multi-pellet blasts).
	public bool TryAbsorbHit(Vector2 hitDirection)
	{
		if (_barrierGraceLeft > 0f)
			return true;
		if (BarrierLeft <= 0f)
			return false;
		BarrierLeft = 0f;
		_barrierGraceLeft = BarrierGrace;
		BarrierWait = DevSettings.Current.NoCooldowns ? 0f : BarrierCooldown;
		_barrierVisual.Shatter(GlobalPosition);
		_barrierSound.Stream = BarrierPopSound;
		_barrierSound.Play();
		ShakeCamera.Shake(2.2f);
		HitStop.Freeze(this, 0.04f);
		return true;
	}

	// Alt held (or toggled, if Settings.SlowToggle is on): slow motion while the meter lasts.
	// Ending it or running dry starts the refill delay. Counted in real seconds, whatever the game's speed.
	private void UpdateSlowMotion(float realDt)
	{
		bool justPressed = Input.IsActionJustPressed("slow_motion");
		bool keepSlow = Settings.SlowToggle ? !justPressed : Input.IsActionPressed("slow_motion");
		if (SlowMotion.On && (!keepSlow || SlowMeter <= 0f))
		{
			SlowMotion.Set(1f);
			_refillWait = RefillDelay;
		}
		else if (!SlowMotion.On && justPressed && SlowReady && SkillTree.Has("slow_motion"))
			SlowMotion.Set(SlowSpeed);

		if (SlowMotion.On)
		{
			if (!DevSettings.Current.InfiniteSlowMotion) // testing: it never runs dry
				SlowMeter = Mathf.Max(SlowMeter - realDt / SlowSeconds, 0f);
		}
		else if ((_refillWait -= realDt) <= 0f)
			SlowMeter = Mathf.Min(SlowMeter + realDt / RefillSeconds, 1f);

		// Slowed and moving, you leave an afterimage every third tick (20 a second).
		LiftOverSlowLook();
		_ticksSlowed = SlowMotion.On ? _ticksSlowed + 1 : 0;
		if (_ticksSlowed % 3 == 1 && Velocity.Length() > 10f)
			Afterimage.Leave(this);
	}

	// Grab an enemy standing right in front of you, or else kneel on the nearest downed enemy in reach.
	// A bat or knife finishes a downed enemy itself; anything else in your hand is dropped beside you.
	private void StartExecution()
	{
		_victim = null;
		Enemy downed = null;
		float bestDistSq = ExecuteRange * ExecuteRange;
		for (int i = 0; i < Enemy.All.Count; i++)
		{
			Enemy enemy = Enemy.All[i];
			if (enemy.IsDead)
				continue;
			if (!enemy.IsDown && !enemy.KnockProof && !enemy.Blocks((enemy.GlobalPosition - GlobalPosition).Normalized()) && InSneakKillReach(enemy))
			{
				_victim = enemy;
				break;
			}
			float distSq = enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition);
			if (enemy.IsDown && distSq <= bestDistSq)
			{
				bestDistSq = distSq;
				downed = enemy;
			}
		}
		_victim ??= downed;
		if (_victim == null)
			return;

		if (_victim.GlobalPosition != GlobalPosition)
			Visual.Rotation = (_victim.GlobalPosition - GlobalPosition).Angle();
		Vector2 facing = Visual.GlobalTransform.X;
		Vector2 aside = facing.Rotated(Mathf.Pi / 2f);
		_finisher = _victim.IsDown && Gun.Data is { Melee: true } ? Gun.Data : null;
		if (_finisher == null)
			DropWeapon(aside * 120f);
		_victim.Pinned = true;
		_victim.Velocity = Vector2.Zero;
		Velocity = Vector2.Zero;
		_blowLeft = 0f;

		if (_victim.Slumped)
		{
			// Step up to him where he sits against the wall.
			Vector2 front = _victim.GlobalPosition - facing * 14f;
			CreateTween().TweenProperty(this, "global_position", front, 0.08);
			_blowsLeft = _finisher?.FinishBlows ?? GD.RandRange(2, 5);
			_cutAge = 0f;
			_sneakKillLeft = 0f;
		}
		else if (_victim.IsDown)
		{
			// Hop onto him and crouch over him.
			CreateTween().TweenProperty(this, "global_position", _victim.GlobalPosition, 0.08);
			Visual.Scale = Vector2.One * 0.9f;
			_bodyFallSound.Play();
			ShakeCamera.Shake(1f);
			_blowsLeft = _finisher?.FinishBlows ?? GD.RandRange(2, 5);
			_cutAge = 0f;
			_sneakKillLeft = 0f;
		}
		else
		{
			// Grab him and pull him in tight; his gun flies out of his hands.
			_victim.DropWeapon(-aside * 150f);
			CreateTween().TweenProperty(_victim, "global_position", GlobalPosition + facing * 12f, 0.08);
			_grabSound.Play();
			ShakeCamera.Shake(1f);
			HitStop.Freeze(this, 0.04f);
			_sneakKillLeft = SneakKillTime;
			_nextStruggle = 0.08f;
			Act("choke");
		}
		if (_finisher is { FinishBlows: 0 })
		{
			string finisherName = "fin_" + _finisher.Name.ToLowerInvariant();
			Act(Look != null && Look.HasAnimation(finisherName) ? finisherName : "fin_knife"); // timed to CutAt and CutTime
		}
	}

	// Pick the nearest downed enemy in reach up off the floor and hold him in front of you.
	private void GrabShield()
	{
		_shield = null;
		float bestDistSq = ExecuteRange * ExecuteRange;
		for (int i = 0; i < Enemy.All.Count; i++)
		{
			Enemy enemy = Enemy.All[i];
			float distSq = enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition);
			if (enemy.IsDown && !enemy.IsDead && distSq <= bestDistSq)
			{
				bestDistSq = distSq;
				_shield = enemy;
			}
		}
		if (_shield == null)
			return;
		_shield.Pinned = true;
		_shield.Velocity = Vector2.Zero;
		_shieldHits = 0;
		_liftLeft = LiftTime;
		_liftFrom = _shield.GlobalPosition;
		_shield.LiftUp(LiftTime, Visual.Rotation);
		Act("shield_grab");
		_grabSound.Play();
	}

	// Reach down, grip, pull: he comes up off the floor into your arms.
	private void Lift(float dt)
	{
		Velocity = Vector2.Zero;
		_liftLeft = Mathf.Max(_liftLeft - dt, 0f);
		Vector2 held = GlobalPosition + Visual.Transform.X * ShieldAhead;
		_shield.Carry(_liftFrom.Lerp(held, 1f - _liftLeft / LiftTime), Visual.Rotation, Vector2.Zero);
		if (_liftLeft > 0f)
			return;
		_shield.HoldUp();
		HoldPose = ShieldPose;
		Gun.Position = ShieldGunHand;
		ShakeCamera.Shake(1f);
	}

	// E again: snap his neck, or, once he's shot up, just let the body drop.
	private void LetGoOfShield()
	{
		if (_shieldHits >= ShieldDropAfter)
		{
			DropShield(Visual.Transform.X);
			return;
		}
		_snapLeft = SnapTime;
		HoldPose = null;
		Gun.Position = _gunRest;
		Act("snap");
		_shield.Flinch(Visual.Transform.Y, 1.5f, bleed: false);
		_blowSound.Stream = NeckSnap; // its cracks run through the twist
		_blowSound.PitchScale = 1f;
		_blowSound.Play();
	}

	// Right-click holding him: shove him the way you face.
	private void ThrowShield()
	{
		Release().Throw(Visual.Transform.X * ShieldThrowSpeed);
		Act("shove");
		_blowSound.Stream = Whoosh;
		_blowSound.PitchScale = 1f;
		_blowSound.Play();
		ShakeCamera.Shake(1f);
	}

	// Standing still for the snap; he drops at the end.
	private void Snap(float dt)
	{
		Velocity = Vector2.Zero;
		_snapLeft -= dt;
		if (_snapLeft > 0f)
			return;
		Act(null);
		ShakeCamera.Shake(1f);
		DropShield(Visual.Transform.X);
	}

	// He's dead either way: falls the way you face, face down, no goo.
	private void DropShield(Vector2 facing)
	{
		if (_shield != null)
			Release().Die(facing, lethal: false);
	}

	// You're no longer holding him, whatever happens to him next.
	private Enemy Release()
	{
		Enemy body = _shield;
		_shield = null;
		_snapLeft = _liftLeft = 0f;
		HoldPose = null;
		Gun.Position = _gunRest;
		return body;
	}

	// An enemy's bullet reached you. From the front, the enemy you hold takes it: he jolts and bleeds, and
	// dies after ShieldHits (a shotgun blast at once, and he takes all of it). Returns whether he took it.
	public bool ShieldTakes(Vector2 bulletDirection, bool blast)
	{
		bool front = Mathf.Abs(Mathf.AngleDifference(Visual.Rotation, (-bulletDirection).Angle())) <= Mathf.DegToRad(ShieldFront / 2f);
		if (_shield == null || IsDead)
			return front && blast && Engine.GetPhysicsFrames() == _shieldGoneFrame;
		if (!front)
			return false;
		if (blast || ++_shieldHits >= ShieldHits)
		{
			Act(null);
			_shieldGoneFrame = Engine.GetPhysicsFrames();
			Release().Die(bulletDirection);
		}
		else
			_shield.Flinch(bulletDirection, 2f, bleed: true);
		return true;
	}

	// Measured along where you aim, like a reach in front of your chest.
	private bool InSneakKillReach(Enemy enemy)
	{
		Vector2 ahead = (enemy.GlobalPosition - GlobalPosition).Rotated(-Visual.Rotation);
		return ahead.X > 0f && ahead.X <= SneakKillReach && Mathf.Abs(ahead.Y) <= 16f;
	}

	// Stuck on him until he's done, and enemies can still shoot you meanwhile.
	private void Execute(float dt)
	{
		_blowLeft = Mathf.Max(_blowLeft - dt, 0f);
		Vector2 facing = Visual.Transform.X;

		if (_sneakKillLeft > 0f)
		{
			// Choking him out, no clicks needed: he struggles, weaker and weaker, then goes limp. No blood.
			Visual.Position = facing * 3f;
			_sneakKillLeft -= dt;
			_nextStruggle -= dt;
			if (_nextStruggle <= 0f && _sneakKillLeft > 0f)
			{
				_nextStruggle = 0.1f;
				_victim.Flinch(Vector2.Right.Rotated(GD.Randf() * Mathf.Tau), 0.5f + 2.5f * _sneakKillLeft / SneakKillTime, bleed: false);
				if (!_struggleSound.Playing)
					_struggleSound.Play();
			}
			if (_sneakKillLeft > 0f)
				return;
			_victim.Die(facing, lethal: false);
			Act(null);
			_bodyFallSound.Play();
			ShakeCamera.Shake(1f);
		}
		else if (_finisher is { FinishBlows: 0 })
		{
			// A knife, no clicks: a moment on him, then one cut across the throat, blood squirting
			// out to the side.
			bool cuts = _cutAge < CutAt && _cutAge + dt >= CutAt;
			_cutAge += dt;
			if (cuts)
			{
				_blowSound.Stream = _finisher.HitSound;
				_blowSound.PitchScale = 1f;
				_blowSound.Play();
				ShakeCamera.Shake(1f);
				_victim.Flinch(facing.Rotated(-Mathf.Pi / 2f), 2f, bleed: true);
			}
			if (_cutAge < CutTime)
				return;
			_victim.Die(facing);
			HoldSwings(0.5f);
		}
		else
		{
			// Each click lands a blow, harder every time: a punch, a kick to the head of an enemy
			// slumped against a wall, or the bat swung down on him.
			if (_blowLeft > 0f || !Input.IsActionJustPressed("shoot"))
				return;
			_blowLeft = BlowTime;
			Act(_finisher != null ? "fin_bat" : _victim.Slumped ? "kick" : "fin_fists");
			if (--_blowsLeft > 0)
			{
				if (_finisher != null)
					_blowSound.Stream = _finisher.HitSound;
				else if (BlowCracks.Length > 0)
					_blowSound.Stream = BlowCracks[Mathf.Max(BlowCracks.Length - _blowsLeft, 0)]; // climbs to the hardest right before the kill
				_blowSound.PitchScale = (float)GD.RandRange(0.93, 1.07);
				_blowSound.Play();
				ShakeCamera.Shake(_finisher != null ? 1.5f : 1f + 0.3f * (5 - _blowsLeft));
				HitStop.Freeze(this, 0.04f);
				_victim.Flinch(facing, 2f, bleed: true);
				return;
			}
			if (_finisher != null)
			{
				_blowSound.Stream = _finisher.HitSound;
				_blowSound.Play();
				HoldSwings(0.17f);
			}
			else
				_finalBlowSound.Play();
			_victim.Die(facing); // the big splat, shake and freeze
		}
		Visual.Position = Vector2.Zero;
		Visual.Scale = Vector2.One;
		_victim = null;
	}
}
