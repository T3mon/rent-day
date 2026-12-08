using System;
using Godot;

namespace RentDay;

// A weapon lying on the floor, or flying through the air after being thrown or
// dropped. Stand on it and press "grab" to pick it up. A thrown weapon knocks down
// the first enemy it hits (a knife kills him), then clatters to the floor. Any flying
// gun shatters glass and flies on.
public partial class WeaponPickup : CharacterBody2D
{
	[Export] public WeaponData Data;
	[Export] public int Ammo = -1;              // -1 = a fresh gun, full of ammo
	[Export] public float Friction = 700f;      // how quickly a sliding gun stops

	internal static readonly System.Collections.Generic.List<WeaponPickup> All = new();

	// Moving at least this fast (pixels per second), a thrown gun still hurts.
	private const float DangerousSpeed = 150f;
	private const float Warning = 0.12f; // seconds ahead a dodger sees it coming

	private Sprite2D _look;
	private Sprite2D _shadow;
	private AnimatedSprite2D _planted; // upright first-spawn animation in the floor (e.g. katana with fluttering red ribbon)
	private AnimatedSprite2D _shine;   // or a glint now and then over the lying weapon, until first picked up
	private AudioStreamPlayer2D _hitSound; // the weapon's hit sound for being thrown into an enemy (knife, bat)
	private float _spin;
	private bool _thrown;
	private bool _launched; // true once dropped or thrown, so only a freshly placed floor pickup stands planted upright
	private Enemy _embeddedIn; // when a thrown katana impales an enemy, it sticks out of him and follows his body
	private float _embedAngle; // base angle the buried hilt points along
	private float _embedAge;   // seconds since impact, drives the metallic twang/wobble

	// True while this pickup is buried inside a killed enemy's torso.
	public bool IsEmbedded => _embeddedIn != null;

	// Lying still (or nearly), so it can be picked up.
	public bool IsLying => Velocity.Length() < 60f && !IsQueuedForDeletion();

	public override void _EnterTree() => All.Add(this);
	public override void _ExitTree() => All.Remove(this);

	// The closest gun lying within `range` of `spot` (and that `wanted` agrees to), or null.
	public static WeaponPickup Nearest(SceneTree tree, Vector2 spot, float range, Func<WeaponPickup, bool> wanted = null)
	{
		WeaponPickup nearest = null;
		float bestSq = range * range;
		for (int i = 0; i < All.Count; i++)
		{
			WeaponPickup gun = All[i];
			if (!gun.IsLying)
				continue;
			float distSq = spot.DistanceSquaredTo(gun.GlobalPosition);
			if (distSq <= bestSq && (wanted == null || wanted(gun)))
			{
				bestSq = distSq;
				nearest = gun;
			}
		}
		return nearest;
	}

	public override void _Ready()
	{
		_look = GetNode<Sprite2D>("Look");
		_shadow = GetNode<Sprite2D>("Shadow");
		_hitSound = new AudioStreamPlayer2D();
		AddChild(_hitSound);

		if (Ammo < 0 && Data != null)
			Ammo = Data.Ammo;
		_look.Texture = Data?.FloorLook;
		_shadow.Texture = Data?.FloorLook;
		_look.Rotation = _shadow.Rotation = GD.Randf() * Mathf.Tau;

		// Freshly placed in a level (never dropped or thrown yet): stuck upright in the floor if this weapon has a
		// PlantedLook (the katana and knife), else lying with a faint glint now and then (FloorShine).
		if (_launched || Data == null)
			return;
		if (Data.PlantedLook != null)
		{
			_look.Visible = _shadow.Visible = false;
			_planted = new AnimatedSprite2D
			{
				SpriteFrames = Data.PlantedLook,
				Position = new Vector2(0f, -11f), // base crack sits at the pickup's spot; hilt and ribbon rise above it
				ZIndex = 1,
			};
			AddChild(_planted);
			PlayFromAnywhere(_planted);
		}
		else if (Data.FloorShine != null)
		{
			_shine = new AnimatedSprite2D { SpriteFrames = Data.FloorShine };
			_look.AddChild(_shine); // turns with the lying weapon
			PlayFromAnywhere(_shine);
		}
	}

	// Each pickup starts somewhere else in its loop, so a room's weapons don't glint in step.
	private static void PlayFromAnywhere(AnimatedSprite2D sprite)
	{
		sprite.Play("idle");
		sprite.SetFrameAndProgress(GD.RandRange(0, sprite.SpriteFrames.GetFrameCount("idle") - 1), GD.Randf());
	}

	// Sends the gun sliding. thrown = true makes it dangerous to enemies.
	public void Launch(Vector2 velocity, bool thrown)
	{
		_launched = true;
		if (_look != null) // a dropped gun is launched before it's in the tree
			_look.Visible = _shadow.Visible = true;
		_planted?.QueueFree();
		_planted = null;
		_shine?.QueueFree();
		_shine = null;
		Velocity = velocity;
		_thrown = thrown;
		_spin = thrown ? 28f : (float)GD.RandRange(-10.0, 10.0);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_embeddedIn != null)
		{
			// Stay pinned to the impaled enemy's torso as he drops to his knees, collapses and skids,
			// with a brief metallic twang wobble right after impact.
			if (IsInstanceValid(_embeddedIn))
			{
				GlobalPosition = _embeddedIn.CorpseCenter;
				_embedAge += (float)delta;
				float decay = Mathf.Max(0f, 1f - _embedAge / 0.45f);
				float wobble = Mathf.Sin(_embedAge * 58f) * 0.22f * decay * decay;
				_look.Rotation = _shadow.Rotation = _embedAngle + wobble;
			}
			else
				_embeddedIn = null;
			return;
		}
		if (Velocity == Vector2.Zero)
			return;

		float dt = (float)delta;
		// A dodger sees it coming and spins aside: it flies on past him.
		if (_thrown && MoveAndCollide(Velocity * Warning, testOnly: true) is { } ahead && ahead.GetCollider() is Character dodger
			&& dodger.Dodges(Velocity.Normalized()))
			AddCollisionExceptionWith(dodger);
		KinematicCollision2D hit = MoveAndCollide(Velocity * dt);
		if (hit != null)
		{
			if (hit.GetCollider() is Enemy enemy && _thrown && !enemy.IsDown)
			{
				// A thrown gun to the head: he goes down, the gun bounces off him. Off a dog it just bounces.
				if (enemy.Blocks(Velocity.Normalized()))
					enemy.Fend(Velocity.Normalized(), lower: true); // off a shield: knocked aside for a moment
				else if (!enemy.KnockProof)
				{
					Vector2 hitDirection = Velocity.Normalized();
					bool embeds = Data.KillsWhenThrown && !string.IsNullOrEmpty(Data.ThrowKillAnimation);
					if (Data.KillsWhenThrown)
						enemy.Die(hitDirection, deathAnimation: Data.ThrowKillAnimation);
					else
						enemy.KnockDown(hitDirection);
					_hitSound.Stream = Data.ThrownHitSound ?? Data.HitSound;
					if (_hitSound.Stream != null) // guns have none: the enemy's body fall is the sound
						_hitSound.Play();
					ShakeCamera.Shake(embeds ? 2.0f : 1.3f);
					if (embeds && enemy.IsDead)
					{
						// Bury the blade into the enemy's chest: swap to the hilt-only StuckLook with a raised
						// shadow and an initial twang wobble so it reads as plunged in, not laid flat on top.
						_embeddedIn = enemy;
						_thrown = false;
						Velocity = Vector2.Zero;
						_spin = 0f;
						_embedAngle = hitDirection.Angle();
						_embedAge = 0f;
						if (Data.StuckLook != null)
						{
							_look.Texture = Data.StuckLook;
							_shadow.Texture = Data.StuckLook;
							// Offset so the entry wound sits on his chest while the hilt sticks out into the air.
							_look.Offset = new Vector2(-4f, 0f);
							_shadow.Offset = new Vector2(-4f, 0f);
							_shadow.Position = new Vector2(2.5f, 3.5f);
						}
						_look.Rotation = _shadow.Rotation = _embedAngle;
						ZIndex = 3; // drawn above the lying corpse (z 2) so the buried hilt is clearly visible
						GlobalPosition = enemy.CorpseCenter;
						return;
					}
				}
				else
					enemy.Shrug();
				_thrown = false;
				Velocity = -Velocity * 0.2f;
			}
			else if (hit.GetCollider() is Character someone)
			{
				AddCollisionExceptionWith(someone); // a slow gun just slides past people
			}
			else if (hit.GetCollider() is Glass glass)
			{
				glass.Shatter(Velocity);
			}
			else
			{
				Velocity = Velocity.Bounce(hit.GetNormal()) * 0.4f; // off walls and doors
			}
		}

		_look.Rotation = _shadow.Rotation = _look.Rotation + _spin * dt;
		_spin = Mathf.MoveToward(_spin, 0f, 40f * dt);
		Velocity = Velocity.MoveToward(Vector2.Zero, Friction * dt);
		if (Velocity.Length() < DangerousSpeed)
			_thrown = false;
	}
}
