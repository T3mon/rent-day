using Godot;

namespace RentDay;

// The blink skill's pixel-art effects (art/blink.tres, drawn by tools/anim/blink.py):
//   out   where the player vanishes into a cyan/white phase tear
//   in    where the player materializes at the landing spot
//   trail small phase wisps left along the straight blink line
// Spawned into the level so each stays put in the world and removes itself when its frames end.
public partial class Blink : AnimatedSprite2D
{
	private static readonly SpriteFrames Frames = GD.Load<SpriteFrames>("res://art/blink.tres");

	public static void Spawn(Node context, Vector2 at, float rotation, string animation)
	{
		var effect = new Blink
		{
			SpriteFrames = Frames,
			GlobalPosition = at,
			Rotation = rotation,
			ZIndex = 6, // above walls (5) so phase wisps read cleanly across a wall you blinked through
			ZAsRelative = false,
		};
		effect.AnimationFinished += effect.QueueFree;
		context.GetTree().CurrentScene.AddChild(effect);
		effect.Play(animation);
	}
}
