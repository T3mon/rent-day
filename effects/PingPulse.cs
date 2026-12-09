using Godot;

namespace RentDay;

// The ping skill's pixel-art sonar pulse ring (art/ping.tres, drawn by tools/anim/ping.py).
// Spawned in world space at the player's position so it expands visibly across walls and removes
// itself when its frames end.
public partial class PingPulse : AnimatedSprite2D
{
	private static readonly SpriteFrames Frames = GD.Load<SpriteFrames>("res://art/ping.tres");

	public static void Spawn(Node context, Vector2 at)
	{
		var effect = new PingPulse
		{
			SpriteFrames = Frames,
			GlobalPosition = at,
			ZIndex = 6, // above walls (5) so the sonar wave visibly sweeps through rooms
			ZAsRelative = false,
		};
		effect.AnimationFinished += effect.QueueFree;
		Node parent = context.GetTree().CurrentScene ?? context.GetParent();
		if (parent == null)
		{
			effect.Free();
			return;
		}
		parent.AddChild(effect);
		effect.Play("pulse");
	}
}
