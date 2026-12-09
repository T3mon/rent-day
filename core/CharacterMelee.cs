using System.Collections.Generic;
using Godot;

namespace RentDay;

// Melee, for the player and the enemies: swinging a bat or knife, or punching with bare fists.
// Here is when a swing may start and whom it hits; the swing itself is an animation of the
// body (see CharacterMotion).
public partial class Character
{
	[Export] public WeaponData Fists;            // swung with empty hands; empty = can't punch

	private WeaponData _swung;                   // the weapon (or fists) of the swing that's out
	private float _swingLeft;
	private float _swingWait;
	private int _comboStep;                      // which swing of a multi-hit combo comes next (0, 1, 2...)
	private float _comboResetLeft;               // seconds until the combo drops back to the first swing
	private float _lungeLeft;                    // seconds of forward attack momentum still running
	private float _lungeDuration;                // how long this lunge started at, for easing down
	private float _lungeSpeed;                   // peak speed of this attack's forward burst, pixels per second
	private Vector2 _lungeDirection;             // aim direction when the swing started
	private bool _lungeDash;                     // Hit 2 dash-slash: leaves afterimages along the burst
	private bool _lungeCircle;                   // Hit 3 circular lunge: hits in a full circle around the attacker
	private readonly HashSet<Character> _struck = new(); // hit by this swing already
	private readonly RectangleShape2D _reach = new();
	private readonly CircleShape2D _circleReach = new();
	private AudioStreamPlayer2D _swingSound;
	private AudioStreamPlayer2D _strikeSound;

	// Bare fists, or a bat, knife or katana, in hand.
	private WeaponData HeldMelee => Gun.Data is { Melee: true } ? Gun.Data : Gun.Data == null ? Fists : null;

	// True while a melee attack is propelling the character forward in the attack direction.
	protected bool AttackLunging => _lungeLeft > 0f;

	// Current forward lunge velocity, easing smoothly from full burst down to a stop.
	protected Vector2 AttackLungeVelocity
	{
		get
		{
			if (_lungeLeft <= 0f || _lungeDuration <= 0f)
				return Vector2.Zero;
			float remaining = _lungeLeft / _lungeDuration;
			return _lungeDirection * _lungeSpeed * Mathf.SmoothStep(0f, 1f, remaining);
		}
	}

	private void ReadyMelee()
	{
		_swingSound = new AudioStreamPlayer2D { VolumeDb = -6f };
		_strikeSound = new AudioStreamPlayer2D();
		AddChild(_swingSound);
		AddChild(_strikeSound);
	}

	// Something else in hand: a swing, combo or lunge that's out ends.
	protected void ResetSwing()
	{
		_swingLeft = 0f;
		_comboStep = 0;
		_comboResetLeft = 0f;
		_lungeLeft = 0f;
		_lungeDash = false;
		_lungeCircle = false;
	}

	// Swings what's in hand for hitting (or bare fists) if ready. Returns true if a swing started.
	public bool TrySwing()
	{
		WeaponData weapon = HeldMelee;
		if (weapon == null || _swingWait > 0f || IsDown || IsDead)
			return false;

		// Enemies only use the first swing so they never play a 360-degree spin without a circular hitbox.
		int steps = Gun.HeldByEnemy ? 1 : Mathf.Max(weapon.ComboSteps, 1);
		int step = _comboResetLeft > 0f ? _comboStep : 0;
		_swung = weapon;
		_swingLeft = weapon.SwingTime;
		_swingWait = Gun.HeldByEnemy ? weapon.EnemyCooldown : weapon.Cooldown;
		_struck.Clear();
		_swingSound.Stream = weapon.ShotSound;
		// Slightly different pitch on each step of a combo so the three swings feel distinct.
		float pitchBase = step == 1 ? 1.08f : step == 2 ? 0.92f : 1f;
		_swingSound.PitchScale = pitchBase * (float)GD.RandRange(0.95, 1.05);
		_swingSound.Play();

		string swingName = Kind == "" ? "punch" : step == 0 ? Kind + "swing" : $"{Kind}swing_{step + 1}";
		if (!_bodySprite.SpriteFrames.HasAnimation(swingName))
			swingName = Kind == "" ? "punch" : Kind + "swing";
		Act(swingName);

		// Forward attack momentum: Hit 1 steps into the cleave, Hit 2 dashes forward, Hit 3 lunges in a circle.
		if (!Gun.HeldByEnemy && weapon.LungeTime > 0f)
		{
			_lungeDirection = Vector2.Right.Rotated(Visual.GlobalRotation);
			_lungeSpeed = step == 1 && weapon.DashSwingSpeed > 0f
				? weapon.DashSwingSpeed
				: step == 2 && weapon.SpinLungeSpeed > 0f
					? weapon.SpinLungeSpeed
					: weapon.LungeSpeed;
			_lungeDuration = weapon.LungeTime;
			_lungeLeft = _lungeSpeed > 0f ? weapon.LungeTime : 0f;
			_lungeDash = step == 1 && weapon.DashSwingSpeed > 0f;
			_lungeCircle = step == 2 && steps >= 3;
		}
		else
		{
			_lungeLeft = 0f;
			_lungeDash = false;
			_lungeCircle = false;
		}

		_comboStep = (step + 1) % steps;
		_comboResetLeft = steps > 1 ? _swingWait + weapon.ComboWindow : 0f;
		return true;
	}

	// No swings for this many seconds.
	protected void HoldSwings(float seconds) => _swingWait = Mathf.Max(_swingWait, seconds);

	// Call every physics tick: while a swing is out, everyone in reach in front of us (or all around
	// during the 360-degree finisher) is hit, once per swing, unless a wall or door is in between.
	protected void UpdateSwing(float dt)
	{
		_swingWait -= dt;
		if (_comboResetLeft > 0f)
		{
			_comboResetLeft -= dt;
			if (_comboResetLeft <= 0f)
				_comboStep = 0;
		}
		if (_lungeLeft > 0f)
		{
			_lungeLeft -= dt;
			if (_lungeDash && Engine.GetPhysicsFrames() % 2 == 0)
				Afterimage.Leave(this);
		}
		if (_swingLeft <= 0f)
			return;
		_swingLeft -= dt;

		// During a forward lunge, keep the hitbox aimed along the lunge so passing the cursor mid-swing never flips it backward.
		Vector2 facing = AttackLunging ? _lungeDirection : Vector2.Right.Rotated(Visual.GlobalRotation);
		PhysicsShapeQueryParameters2D query;
		if (_lungeCircle)
		{
			// The circular cyclone finisher sweeps all the way around the attacker.
			_circleReach.Radius = _swung.Reach * 0.72f;
			query = new PhysicsShapeQueryParameters2D
			{
				Shape = _circleReach,
				Transform = new Transform2D(0f, GlobalPosition),
				CollisionMask = Gun.HeldByEnemy ? Layers.Player : Layers.Enemies,
			};
		}
		else
		{
			// Long blades sweep a wider arc in front than a short knife.
			float width = _swung.Reach > 50f ? 32f : 22f;
			_reach.Size = new Vector2(_swung.Reach, width);
			query = new PhysicsShapeQueryParameters2D
			{
				Shape = _reach,
				Transform = new Transform2D(facing.Angle(), GlobalPosition + facing * (_swung.Reach / 2f + 1f)),
				CollisionMask = Gun.HeldByEnemy ? Layers.Player : Layers.Enemies,
			};
		}
		PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
		foreach (var hit in space.IntersectShape(query, 8))
		{
			if (hit["collider"].As<GodotObject>() is Decoy decoy)
			{
				var decoyRay = PhysicsRayQueryParameters2D.Create(GlobalPosition, decoy.GlobalPosition, Layers.World | Layers.Doors);
				if (space.IntersectRay(decoyRay).Count == 0)
					decoy.Hit(facing);
				continue;
			}
			bool lethal = _swung.Lethal || (!Gun.HeldByEnemy && SkillTree.Has("lethal_fists"));
			if (hit["collider"].As<GodotObject>() is not Character target || target.IsDead || (target.IsDown && !lethal) || !_struck.Add(target))
				continue;
			var between = PhysicsRayQueryParameters2D.Create(GlobalPosition, target.GlobalPosition, Layers.World | Layers.Doors);
			if (space.IntersectRay(between).Count > 0)
				continue;

			Vector2 direction = (target.GlobalPosition - GlobalPosition).Normalized();
			if (target is Enemy guard && guard.Blocks(direction))
			{
				guard.Fend(direction, lethal ? 160f : 0f); // a bat or knife on the shield shoves him back a little
				continue;
			}
			if (target is Enemy { MeleeProof: true } || (!_swung.Lethal && target is Enemy { KnockProof: true }))
			{
				((Enemy)target).Shrug(); // it does nothing to him: the dog stays silent, the heavy enemy's vest clangs
				continue;
			}
			_strikeSound.Stream = _swung.HitSound;
			_strikeSound.Play();
			if (!Gun.HeldByEnemy)
				ShakeCamera.Shake(_swung.Shake);
			if (lethal)
				target.Die(direction);
			else
				target.KnockDown(direction);
		}
	}
}
