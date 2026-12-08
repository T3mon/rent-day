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
	private AudioStreamPlayer2D _hitSound; // the weapon's hit sound for being thrown into an enemy (knife, bat)
	private float _spin;
	private bool _thrown;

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
	}

	// Sends the gun sliding. thrown = true makes it dangerous to enemies.
	public void Launch(Vector2 velocity, bool thrown)
	{
		Velocity = velocity;
		_thrown = thrown;
		_spin = thrown ? 28f : (float)GD.RandRange(-10.0, 10.0);
	}

	public override void _PhysicsProcess(double delta)
	{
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
					if (Data.KillsWhenThrown)
						enemy.Die(Velocity.Normalized());
					else
						enemy.KnockDown(Velocity.Normalized());
					_hitSound.Stream = Data.ThrownHitSound ?? Data.HitSound;
					if (_hitSound.Stream != null) // guns have none: the enemy's body fall is the sound
						_hitSound.Play();
					ShakeCamera.Shake(1.3f);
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
