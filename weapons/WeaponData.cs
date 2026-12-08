using Godot;

namespace RentDay;

// Everything that makes one kind of weapon different from another, kept in a
// resource file (pistol.tres, bat.tres, fists.tres...) so it can be tuned in the
// Inspector without touching code. Guns shoot; melee weapons (Melee ticked) swing. [GlobalClass] makes "WeaponData" show up in
// Godot's "New Resource" list, so making a new gun is: new resource, fill it in.
[GlobalClass]
public partial class WeaponData : Resource
{
	[ExportGroup("Looks")]
	[Export] public string Name = "Pistol";      // a melee weapon's animations are named after it (bat_swing...), see tools/anim
	[Export] public Texture2D Look;              // drawn in the hand
	[Export] public Texture2D FloorLook;         // drawn on the floor, seen from the side, the same size as in hand
	[Export] public Texture2D StuckLook;         // drawn when impaled in an enemy: only the hilt and wound show, so it looks buried, not laid on top
	[Export] public SpriteFrames PlantedLook;    // optional looping animation when first placed upright in the floor before being picked up
	[Export] public SpriteFrames FloorShine;     // optional looping glint drawn over FloorLook until first picked up (tools/anim/weapon_floor.py)
	[Export] public Vector2 HoldOffset;          // where the picture's centre sits, measured from the hand
	[Export] public Vector2 Muzzle;              // where bullets come out, measured from the hand

	[ExportGroup("Shooting")]
	[Export] public int Ammo = 6;                // rounds in a fresh gun; there is no reloading
	[Export] public bool Automatic;              // hold the button to keep firing
	[Export] public float Cooldown = 0.18f;      // seconds between your shots
	[Export] public float EnemyCooldown = 0.17f;  // seconds between shots (or swings) when an enemy holds it
	[Export] public int Pellets = 1;             // bullets per shot (a shotgun fires several)
	[Export] public float Spread = 1.5f;         // random wobble either side of the aim, in degrees
	[Export] public float BulletSpeed = 750f;    // pixels per second
	[Export] public float SpeedVariation;        // 0.2 = each bullet up to 20% faster or slower
	[Export] public float Range = 600f;          // pixels a bullet flies before vanishing

	[ExportGroup("Melee")]
	[Export] public bool Melee;                  // swung, not fired: no ammo, no bullets, no noise (Cooldown is the wait between swings)
	[Export] public bool Lethal = true;          // off: a hit knocks down instead of killing (fists)
	[Export] public float SwingTime = 0.2f;      // seconds a swing hits whatever comes in reach
	[Export] public float Reach = 35f;           // a swing hits up to this far in front of you, 22 px wide
	[Export] public bool KillsWhenThrown;        // thrown, it kills instead of knocking down (knife)
	[Export] public AudioStream ThrownHitSound;  // thrown into an enemy (knife); empty = its HitSound (bat), or none (guns)
	[Export] public AudioStream HitSound;        // when a swing connects
	[Export] public int FinishBlows;             // finishing a downed enemy with it: clicks, one blow each (bat 3); 0 = one slow cut on its own (knife, katana)
	[Export] public int ComboSteps = 1;          // swings that chain together (katana 3: cleave -> dash-slash -> 360 cyclone); 1 = single swing
	[Export] public float ComboWindow = 0f;      // seconds after cooldown before the combo resets back to the first swing
	[Export] public float LungeSpeed = 0f;       // Hit 1: forward burst in the attack direction, pixels per second
	[Export] public float DashSwingSpeed = 0f;   // Hit 2: fast dash-slash burst in the attack direction, pixels per second
	[Export] public float SpinLungeSpeed = 0f;   // Hit 3: forward burst during the 360-degree circular swing, pixels per second
	[Export] public float LungeTime = 0f;        // seconds each attack's forward momentum lasts
	[Export] public string ThrowKillAnimation = ""; // lying animation played on an enemy killed by throwing this weapon; empty = normal fall

	[ExportGroup("Feel")]
	[Export] public float Shake = 1f;            // screen shake per shot or melee hit, in pixels (yours only)
	[Export] public float Kickback;              // pushes you backwards per shot, pixels per second
	[Export] public float FlashSize = 1f;        // the muzzle flash, 0.5 = half as big
	[Export] public float Noise = 240f;          // patrolling and wandering enemies this close hear your shot, through walls
	[Export] public AudioStream ShotSound;       // the bang, or the whoosh of a swing
	[Export] public float ShotPitch = 1f;        // the same sound pitched down sounds bigger, up sounds smaller
	[Export] public AudioStream PickupSound;     // played when you grab it (slide rack, pump...)
	[Export] public Color ShellColor = new(0.85f, 0.68f, 0.3f); // the spent casing each shot throws out (brass; a shotgun's are red)
}
