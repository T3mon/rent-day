using Godot;

namespace RentDay;

// Native pixel-art holographic effects for the Decoy skill (art/decoy.tres, drawn by tools/anim/decoy.py):
//   spawn    chromatic projection ring snapping out when the clone materializes
//   shatter  dual-ring shockwave, VHS glitch bars, and pixel shards when an enemy shoots the clone
//   fade     horizontal scanline dissolve when the clone expires naturally
//   daze     looping orbiting cyan/pink glitch sparks over a disoriented enemy's head
public partial class DecoyEffect : AnimatedSprite2D
{
	private static readonly SpriteFrames Frames = GD.Load<SpriteFrames>("res://art/decoy.tres");

	public static void Spawn(Node context, Vector2 at, string animation, int zIndex = 6)
	{
		var effect = new DecoyEffect
		{
			SpriteFrames = Frames,
			GlobalPosition = at.Round(),
			ZIndex = zIndex,
			ZAsRelative = false,
		};
		effect.AnimationFinished += effect.QueueFree;
		context.GetTree().CurrentScene.AddChild(effect);
		effect.Play(animation);
	}

	// Looping daze sparks attached to an enemy; caller toggles Visible while the enemy is disoriented.
	public static AnimatedSprite2D CreateDazeOverlay()
	{
		var overlay = new AnimatedSprite2D
		{
			Name = "DazeSparks",
			SpriteFrames = Frames,
			Animation = "daze",
			Visible = false,
			ZIndex = 6,
			ZAsRelative = false,
		};
		overlay.Play("daze");
		return overlay;
	}
}
