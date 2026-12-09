using Godot;

namespace RentDay;

// The teleport skill's pixel-art effects (art/teleport.tres, drawn by tools/anim/teleport.py): the shadow pool under
// you (pool_open, pool, pool_close), the smoke circling you while you pick (wisps), going down (sink), coming up
// (rise), puffs along the way (puff) and the map view's spot under the cursor (marker, marker_bad).
// Spawned into the level so each stays put in the world; a one-off frees itself when its frames end.
public partial class Teleport : AnimatedSprite2D
{
	public const int Under = 2, Over = 6, Top = 8; // under the living (3), over the walls (5), over slow motion's look (7)

	private static readonly SpriteFrames Frames = GD.Load<SpriteFrames>("res://art/teleport.tres");
	private string _then; // the loop to go on with once this one ends; null = free

	public static Teleport Spawn(Node context, Vector2 at, string animation, int z, string then = null)
	{
		var effect = new Teleport
		{
			SpriteFrames = Frames,
			GlobalPosition = at.Round(),
			ZIndex = z,
			ZAsRelative = false,
			_then = then,
		};
		effect.AnimationFinished += effect.OnFinished;
		context.GetTree().CurrentScene.AddChild(effect);
		effect.Play(animation);
		return effect;
	}

	// Switches to another loop, unless it's already playing it.
	public void Loop(string animation)
	{
		if (Animation != animation)
			Play(animation);
	}

	// Plays `animation` once more, then goes.
	public void Finish(string animation)
	{
		_then = null;
		Play(animation);
	}

	private void OnFinished()
	{
		if (_then == null)
			QueueFree();
		else
		{
			Play(_then);
			_then = null;
		}
	}
}
