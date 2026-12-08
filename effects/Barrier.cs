using Godot;

namespace RentDay;

// The barrier skill's bubble around the player (Player raises it with Q), played from the pixel-art strips in
// art/barrier (drawn by tools/anim/barrier.py, so it has the game's pixel size and outline):
//   raise when it goes up, then the hold loop; the warn loop for its last WarningWindow seconds;
//   fade when it runs out; pop where a hit broke it.
// The pop stays where the hit landed while you move on, so it's its own sprite, placed in the world.
public partial class Barrier : Node2D
{
	private const float WarningWindow = 0.6f; // seconds before it runs out when it starts cracking and flickering dim

	private static readonly SpriteFrames Frames = GD.Load<SpriteFrames>("res://art/barrier.tres");

	private AnimatedSprite2D _bubble; // follows the player
	private AnimatedSprite2D _pop;    // left behind where the hit landed
	private bool _up;

	public override void _Ready()
	{
		_bubble = new AnimatedSprite2D { SpriteFrames = Frames, Visible = false };
		_pop = new AnimatedSprite2D { SpriteFrames = Frames, Visible = false, TopLevel = true };
		AddChild(_bubble);
		AddChild(_pop);
		_bubble.AnimationFinished += () =>
		{
			if (_bubble.Animation == "raise")
				_bubble.Play(_up ? "hold" : "fade"); // ran out mid-raise (it never does at 2.5 s, but be safe)
			else if (_bubble.Animation == "fade")
				_bubble.Visible = false;
		};
		_pop.AnimationFinished += () => _pop.Visible = false;
		Visible = true;
	}

	// Called every tick while the barrier counts down, with the seconds it has left (0: it ran out).
	public void SetActive(float secondsLeft)
	{
		if (secondsLeft > 0f && !_up)
		{
			_up = true;
			Play(_bubble, "raise");
		}
		else if (secondsLeft > 0f && secondsLeft <= WarningWindow && _bubble.Animation == "hold" && Settings.Flashes)
			_bubble.Play("warn");
		else if (secondsLeft <= 0f && _up)
		{
			_up = false;
			if (_bubble.Animation != "raise")
				Play(_bubble, "fade");
		}
	}

	// A hit broke it: the bubble goes at once and the pop plays at `worldPos`.
	public void Shatter(Vector2 worldPos)
	{
		_up = false;
		_bubble.Visible = false;
		_pop.GlobalPosition = worldPos;
		Play(_pop, "pop");
	}

	private static void Play(AnimatedSprite2D sprite, string animation)
	{
		sprite.Visible = true;
		sprite.Play(animation);
		sprite.Frame = 0;
	}
}
