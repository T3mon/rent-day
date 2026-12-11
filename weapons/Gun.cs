using Godot;

namespace RentDay;

// The gun in someone's hand. Which gun it is (or none, for empty hands) comes
// from a WeaponData resource; this node does the shooting. It sits at the hand
// and is drawn under the body, so the hand covers the grip.
public partial class Gun : Node2D
{
	[Export] public PackedScene BulletScene;
	[Export] public PackedScene SmokeScene;      // puff of smoke at the muzzle on every shot

	public WeaponData Data { get; private set; } // null = empty hands
	public int Ammo { get; private set; }

	// An enemy's gun never runs dry, fires at the enemy pace, only hurts the player and makes no noise.
	public bool HeldByEnemy;

	private float _cooldownLeft;
	private float _flashLeft;
	private float _lightLeft;
	private const float LightTime = 0.12f; // the light outlasts the muzzle flash a little, fading
	private Sprite2D _look;
	private Node2D _muzzle;
	private Sprite2D _flash;
	private PointLight2D _light;
	private static ImageTexture _lightTexture;
	private AudioStreamPlayer2D _shotSound;
	private AudioStreamPlayer2D _emptySound;
	private AudioStreamPlayer2D _pickupSound;

	public override void _Ready()
	{
		_look = GetNode<Sprite2D>("Look");
		_muzzle = GetNode<Node2D>("Muzzle");
		_flash = GetNode<Sprite2D>("Muzzle/Flash");
		_shotSound = GetNode<AudioStreamPlayer2D>("ShotSound");
		_emptySound = GetNode<AudioStreamPlayer2D>("EmptySound");
		_pickupSound = GetNode<AudioStreamPlayer2D>("PickupSound");

		// Every shot throws a faint light forward from the muzzle: a soft cone that fades out about
		// 40 px ahead, plus a little glow on the hand. Drawn once, shared by every gun.
		if (_lightTexture == null)
		{
			const int w = 48, h = 32;
			var image = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
			for (int x = 0; x < w; x++)
			for (int y = 0; y < h; y++)
			{
				var d = new Vector2(x + 0.5f - 6f, y + 0.5f - h / 2f); // the muzzle sits 6 px in from the left
				float reach = Mathf.Clamp(1f - d.Length() / (w - 6f), 0f, 1f);
				float cone = Mathf.Clamp(1f - Mathf.Abs(d.Angle()) / 0.6f, 0f, 1f); // about 35 degrees each side
				float glow = Mathf.Clamp(1f - d.Length() / 6f, 0f, 1f) * 0.6f;
				float v = Mathf.Max(reach * reach * cone, glow);
				image.SetPixel(x, y, new Color(v, v, v, 1f));
			}
			_lightTexture = ImageTexture.CreateFromImage(image);
		}
		_light = new PointLight2D { Texture = _lightTexture, Offset = new Vector2(24f - 6f, 0f), Color = new Color(1f, 0.85f, 0.6f), Enabled = false, ShadowEnabled = true };
		_muzzle.AddChild(_light);
	}

	// Puts a gun in the hand (or empties the hand, with null).
	public void Equip(WeaponData data, int ammo, bool playSound = false)
	{
		Data = data;
		Ammo = ammo;
		Visible = data != null;
		_cooldownLeft = 0;
		if (data == null)
			return;

		_look.Texture = data.Look;
		_look.Position = data.HoldOffset;
		_muzzle.Position = data.Muzzle;
		_flash.Scale = Vector2.One * data.FlashSize;
		_flash.Position = new Vector2(_flash.Texture.GetWidth() / 2f * data.FlashSize, 0f); // its near edge stays at the muzzle
		_light.TextureScale = data.FlashSize * (1f + 0.2f * data.Shake); // the shotgun reaches a little further
		_shotSound.Stream = data.ShotSound;
		if (playSound)
		{
			_pickupSound.Stream = data.PickupSound;
			_pickupSound.Play();
		}
	}

	public override void _Process(double delta)
	{
		_cooldownLeft -= (float)delta;

		// The muzzle flash only shows for a split second after each shot.
		_flashLeft -= (float)delta;
		_flash.Visible = _flashLeft > 0 && Settings.Flashes;
		_lightLeft -= (float)delta;
		float glow = Mathf.Clamp(_lightLeft / LightTime, 0f, 1f);
		_light.Enabled = glow > 0 && Settings.Flashes;
		_light.Energy = 4f * glow * glow; // bright for a moment, then dies away
	}

	// How many times it has fired (the shield enemy lowers his shield for each shot).
	public int Shots { get; private set; }

	// Fires if the gun is ready. Returns true if bullets came out.
	public bool TryFire()
	{
		if (Data == null || Data.Melee || _cooldownLeft > 0)
			return false;

		if (Ammo <= 0 && !HeldByEnemy)
		{
			// Out of ammo: just a dry click. Time to throw it.
			_cooldownLeft = 0.25f;
			_emptySound.Play();
			return false;
		}

		_cooldownLeft = HeldByEnemy ? Data.EnemyCooldown : Data.Cooldown;
		Shots++;
		if (!HeldByEnemy && !DevSettings.Current.InfiniteAmmo)
			Ammo--;

		// What the bullets can hit. Enemies never shoot each other.
		uint mask = Layers.World | Layers.Doors | Layers.Glass | (HeldByEnemy ? Layers.Player : Layers.Enemies);

		// The barrel can poke through a wall the shooter is touching. Check the stretch from the
		// shooter's center (Owner, never inside a wall) to the muzzle: whatever is in the way takes the shot.
		var blocked = GetWorld2D().DirectSpaceState.IntersectRay(
			PhysicsRayQueryParameters2D.Create(((Node2D)Owner).GlobalPosition, _muzzle.GlobalPosition, mask));

		// A shot fired right against a door shoves it at full swing.
		if (blocked.Count > 0 && ((Node)blocked["collider"]).GetParent() is Door door)
			door.Shove(GlobalTransform.X, door.SwingSpeed, !HeldByEnemy);

		for (int i = 0; i < Data.Pellets; i++)
		{
			var bullet = BulletScene.Instantiate<Bullet>();
			bullet.CollisionMask = mask;
			bullet.Blast = Data.Pellets > 1;
			bullet.Speed = Data.BulletSpeed * (1f + (float)GD.RandRange(-Data.SpeedVariation, Data.SpeedVariation));
			bullet.Lifetime = Data.Range / bullet.Speed;

			// Add it to the level, not to the shooter, or it would move with them.
			GetTree().CurrentScene.AddChild(bullet);
			bullet.GlobalPosition = _muzzle.GlobalPosition;
			bullet.GlobalRotation = GlobalRotation + Mathf.DegToRad((float)GD.RandRange(-Data.Spread, Data.Spread));
			if (blocked.Count > 0)
			{
				bullet.GlobalPosition = (Vector2)blocked["position"];
				bullet.Hit((Node2D)blocked["collider"]);
			}
		}

		_flashLeft = 0.05f;
		_lightLeft = LightTime;
		_shotSound.PitchScale = Data.ShotPitch * (float)GD.RandRange(0.95, 1.05); // never the exact same bang twice
		_shotSound.Play();
		Effects.Spawn(SmokeScene, this, _muzzle.GlobalPosition, GlobalRotation);
		Shell.Eject(this, GlobalPosition, GlobalRotation, Data.ShellColor);

		if (!HeldByEnemy)
		{
			ShakeCamera.Shake(Data.Shake);
			Noise.Make(this, GlobalPosition, Data.Noise);
		}
		return true;
	}
}
