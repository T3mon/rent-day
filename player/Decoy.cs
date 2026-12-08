using System;
using System.Collections.Generic;
using Godot;

namespace RentDay;

// A walking holographic phantom copy of the player that marches forward, steers around walls and
// furniture, pushes open closed doors, draws enemy sight/fire/melee/dogs onto itself, and shatters
// in a disorienting chromatic burst when hit.
public partial class Decoy : CharacterBody2D
{
	internal static readonly List<Decoy> All = new();

	private static readonly Shader HoloShader = GD.Load<Shader>("res://effects/decoy.gdshader");
	private static readonly AudioStream PopSound = GD.Load<AudioStream>("res://audio/decoy_pop.wav");

	private const float RevealTime = 0.16f;   // bottom-to-top projection wipe duration
	private const float WarnTime = 1.0f;      // last second flickers more visibly before fading
	private const float ShatterHold = 0.12f;  // brief grace so all pellets of a shotgun blast hit the shatter
	private const float TurnCooldown = 0.14f; // prevents rapid oscillation in tight corners
	private const float Stride = 133f;        // matches Player's walk stride

	public event Action Ended;

	public float Speed { get; private set; } = 145f;
	public float Duration { get; private set; } = 5f;
	public float DazeRadius { get; private set; } = 120f;
	public float DazeTime { get; private set; } = 0.85f;
	public Vector2 Heading => _heading;
	public bool IsPopping => _popping;
	public int WallTurns { get; private set; }

	private Vector2 _heading = Vector2.Right;
	private float _age;
	private float _lifeLeft;
	private float _walked;
	private float _glitch = 0.85f;
	private float _turnWait;
	private float _afterimageWait = 0.22f;
	private bool _popping;
	private float _popLeft;
	private bool _endedFired;

	private ShaderMaterial _holoMaterial;
	private AnimatedSprite2D _legs;
	private Node2D _visual;
	private AnimatedSprite2D _body;
	private int _legFrames = 1;

	public static Decoy Spawn(
		Node context,
		Vector2 position,
		Vector2 direction,
		SpriteFrames look,
		WeaponData heldWeapon,
		float speed,
		float duration,
		float dazeRadius,
		float dazeTime)
	{
		Vector2 cleanDir = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector2.Right;
		var decoy = new Decoy
		{
			Name = "Decoy",
			GlobalPosition = position,
			_heading = cleanDir,
			Speed = speed,
			Duration = duration,
			_lifeLeft = duration,
			DazeRadius = dazeRadius,
			DazeTime = dazeTime,
			CollisionLayer = Layers.Player,
			CollisionMask = Layers.World | Layers.Furniture,
			MotionMode = MotionModeEnum.Floating,
			ZIndex = 4,
		};
		decoy.BuildVisuals(look, heldWeapon, cleanDir.Angle());
		context.GetTree().CurrentScene.AddChild(decoy);
		DecoyEffect.Spawn(decoy, position, "spawn", zIndex: 6);
		return decoy;
	}

	public override void _EnterTree() => All.Add(this);

	public override void _ExitTree()
	{
		All.Remove(this);
		NotifyEnded();
	}

	private void BuildVisuals(SpriteFrames look, WeaponData heldWeapon, float angle)
	{
		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 8f } });

		_holoMaterial = new ShaderMaterial { Shader = HoloShader };
		_holoMaterial.SetShaderParameter("reveal", 0.05f);
		_holoMaterial.SetShaderParameter("glitch", _glitch);

		_legs = new AnimatedSprite2D
		{
			Name = "Legs",
			SpriteFrames = look,
			Animation = "legs",
			Rotation = angle,
			Material = _holoMaterial,
		};
		_legFrames = Mathf.Max(look.GetFrameCount("legs"), 1);
		AddChild(_legs);

		_visual = new Node2D { Name = "Visual", Rotation = angle };
		AddChild(_visual);

		if (heldWeapon is { Melee: false, Look: not null })
		{
			var gunSprite = new Sprite2D
			{
				Name = "Gun",
				Texture = heldWeapon.Look,
				Position = new Vector2(16f, 1.5f) + heldWeapon.HoldOffset,
				Material = _holoMaterial,
			};
			_visual.AddChild(gunSprite);
		}

		string kind = heldWeapon == null ? "" : heldWeapon.Melee ? heldWeapon.Name.ToLowerInvariant() + "_" : "gun_";
		string walkAnim = look.HasAnimation(kind + "walk") ? kind + "walk" : "walk";
		_body = new AnimatedSprite2D
		{
			Name = "Body",
			SpriteFrames = look,
			Animation = walkAnim,
			Material = _holoMaterial,
		};
		_body.Pause();
		_visual.AddChild(_body);
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		if (_popping)
		{
			Velocity = Vector2.Zero;
			_popLeft -= dt;
			if (_popLeft <= 0f)
				QueueFree();
			return;
		}

		_lifeLeft -= dt;
		if (_lifeLeft <= 0f)
		{
			Expire();
			return;
		}

		if (_turnWait > 0f)
			_turnWait -= dt;

		Velocity = _heading * Speed;
		MoveAndSlide();

		if (GetSlideCollisionCount() > 0 && _turnWait <= 0f)
			RedirectOffWall(GetSlideCollision(0).GetNormal());
		else if (_turnWait <= 0f && GetRealVelocity().Length() < Speed * 0.2f)
			RedirectFromStall();
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_age += dt;
		ZIndex = SlowMotion.On ? 9 : 4; // lifts over the slow-motion tint just like the player

		// Walk cycle animation matching Player's Stride and smooth facing toward _heading.
		float speed = _popping ? 0f : Velocity.Length();
		float targetAngle = _heading.Angle();
		_visual.Rotation = Mathf.LerpAngle(_visual.Rotation, targetAngle, Mathf.Min(1f, dt * 16f));
		if (speed >= 10f)
		{
			_legs.Rotation = targetAngle;
			_walked += speed * dt;
			_legs.Frame = (int)(_walked * _legFrames / Stride) % _legFrames;
			_body.Frame = _legs.Frame; // arms swing in step with the feet, matching CharacterMotion
		}
		else
		{
			_legs.Frame = 0;
			_body.Frame = 0;
		}

		// Subtle holographic echo trail every few steps while walking.
		if (!_popping && speed >= 10f)
		{
			_afterimageWait -= dt;
			if (_afterimageWait <= 0f)
			{
				_afterimageWait = 0.24f;
				LeaveHoloEcho();
			}
		}

		// Drive hologram shader uniforms: fast projection reveal, subtle idle glitch ticks, wall-turn bursts, and final-second flicker.
		// When Settings.Flashes is off, suppress rapid strobing/glitches and use a smooth steady fade instead.
		float reveal = _popping ? 1f : Mathf.Clamp(_age / RevealTime, 0f, 1f);
		_glitch = Mathf.MoveToward(_glitch, 0f, dt * 3.4f);
		float activeGlitch = 0f;
		float alphaScale;
		if (Settings.Flashes)
		{
			float idlePulse = (!_popping && (_age % 1.15f) < 0.09f) ? 0.35f : 0f;
			float warnGlitch = !_popping && _lifeLeft < WarnTime
				? (1f - _lifeLeft / WarnTime) * (0.45f + 0.35f * Mathf.Abs(Mathf.Sin(_age * 28f)))
				: 0f;
			activeGlitch = _popping ? 1f : Mathf.Max(_glitch, Mathf.Max(idlePulse, warnGlitch));
			alphaScale = _popping
				? Mathf.Clamp(_popLeft / ShatterHold, 0f, 1f)
				: _lifeLeft < WarnTime
					? 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(_age * 24f))
					: 1f;
		}
		else
		{
			alphaScale = _popping
				? Mathf.Clamp(_popLeft / ShatterHold, 0f, 1f)
				: _lifeLeft < WarnTime
					? 0.35f + 0.65f * Mathf.Clamp(_lifeLeft / WarnTime, 0f, 1f)
					: 1f;
		}

		_holoMaterial.SetShaderParameter("time", _age);
		_holoMaterial.SetShaderParameter("reveal", reveal);
		_holoMaterial.SetShaderParameter("glitch", activeGlitch);
		_holoMaterial.SetShaderParameter("alpha_scale", alphaScale);
	}

	// Called when an enemy bullet, melee swing, or dog bite strikes the decoy.
	public void Hit(Vector2 hitDirection)
	{
		if (_popping)
			return;
		_popping = true;
		_popLeft = ShatterHold;
		Velocity = Vector2.Zero;
		NotifyEnded();

		DecoyEffect.Spawn(this, GlobalPosition, "shatter", zIndex: 6);
		PlayDetachedSound(PopSound, 0f);
		ShakeCamera.Shake(1.8f);
		DisorientNearbyEnemies();
	}

	private void Expire()
	{
		if (_popping)
			return;
		_popping = true;
		NotifyEnded();
		DecoyEffect.Spawn(this, GlobalPosition, "fade", zIndex: 6);
		QueueFree();
	}

	private void NotifyEnded()
	{
		if (_endedFired)
			return;
		_endedFired = true;
		Ended?.Invoke();
	}

	// Steers cleanly along walls or turns into the more open hallway/room instead of stalling or bouncing straight back.
	private void RedirectOffWall(Vector2 wallNormal)
	{
		Vector2 normal = wallNormal.Normalized();
		Vector2 tangentLeft = normal.Orthogonal();
		Vector2 tangentRight = -tangentLeft;

		// Score both directions along the wall by how much open runway they have plus momentum alignment.
		float leftScore = OpenRunway(tangentLeft) + Mathf.Max(0f, _heading.Dot(tangentLeft)) * 26f;
		float rightScore = OpenRunway(tangentRight) + Mathf.Max(0f, _heading.Dot(tangentRight)) * 26f;

		Vector2 nextHeading;
		if (leftScore <= 8f && rightScore <= 8f)
		{
			// Boxed into a tight dead-end: reflect cleanly back out into open space.
			nextHeading = normal;
		}
		else
		{
			nextHeading = leftScore >= rightScore ? tangentLeft : tangentRight;
		}

		ApplyTurn(nextHeading);
	}

	private void RedirectFromStall()
	{
		Vector2 bestDir = -_heading;
		float bestRunway = -1f;
		for (int step = 0; step < 8; step++)
		{
			Vector2 candidate = _heading.Rotated(Mathf.Tau * step / 8f);
			float runway = OpenRunway(candidate);
			if (runway > bestRunway)
			{
				bestRunway = runway;
				bestDir = candidate;
			}
		}
		ApplyTurn(bestDir);
	}

	private void ApplyTurn(Vector2 nextHeading)
	{
		_heading = nextHeading.Normalized();
		_turnWait = TurnCooldown;
		_glitch = 0.75f;
		WallTurns++;
	}

	// Measures how far (up to 64 px) the decoy can travel in `direction` before hitting a wall or furniture.
	private float OpenRunway(Vector2 direction)
	{
		const float Step = 16f;
		const float MaxCheck = 64f;
		for (float dist = Step; dist <= MaxCheck; dist += Step)
		{
			if (TestMove(GlobalTransform, direction * dist))
				return dist - Step;
		}
		return MaxCheck;
	}

	// Nearby enemies with clear line of sight to the shattering clone flinch and glitch-stagger briefly.
	private void DisorientNearbyEnemies()
	{
		PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
		float radiusSq = DazeRadius * DazeRadius;
		for (int index = 0; index < Enemy.All.Count; index++)
		{
			Enemy enemy = Enemy.All[index];
			if (enemy.IsDead || enemy.IsDown || enemy.Pinned)
				continue;
			if (enemy.GlobalPosition.DistanceSquaredTo(GlobalPosition) > radiusSq)
				continue;
			var ray = PhysicsRayQueryParameters2D.Create(GlobalPosition, enemy.GlobalPosition, Layers.World | Layers.Doors);
			if (space.IntersectRay(ray).Count > 0)
				continue;
			enemy.Daze(DazeTime, GlobalPosition);
		}
	}

	private void LeaveHoloEcho()
	{
		Node2D ghost = Afterimage.Silhouette(_visual);
		ghost.ZIndex = SlowMotion.On ? 8 : 3;
		ghost.ZAsRelative = false;
		ghost.Modulate = Style.Cyan with { A = 0.34f };
		GetTree().CurrentScene.AddChild(ghost);
		Tween fade = ghost.CreateTween().SetIgnoreTimeScale();
		fade.TweenProperty(ghost, "modulate", Style.Pink with { A = 0f }, 0.2f);
		fade.TweenCallback(Callable.From(ghost.QueueFree));
	}

	private void PlayDetachedSound(AudioStream stream, float volumeDb)
	{
		var sound = new AudioStreamPlayer2D
		{
			Stream = stream,
			GlobalPosition = GlobalPosition,
			VolumeDb = volumeDb,
			PitchScale = (float)GD.RandRange(0.95, 1.06),
		};
		sound.Finished += sound.QueueFree;
		GetTree().CurrentScene.AddChild(sound);
		sound.Play();
	}
}
