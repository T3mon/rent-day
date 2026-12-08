using Godot;

namespace RentDay;

// Slow motion and global game speed: the whole game runs at Speed, you included, and so do its sounds;
// the music keeps its own speed (Music.SlowDown). BaseSpeed comes from the accessibility Game Speed
// setting (0.7..1.0); holding/toggling Alt slow motion drops below BaseSpeed while keeping On = true
// only for the slow-motion skill itself. HitStop leaves SlowMotion alone and restores Speed afterward.
public static class SlowMotion
{
	public static float BaseSpeed { get; private set; } = 1f;
	public static float Speed { get; private set; } = 1f;
	public static bool On { get; private set; }

	public static void SetBase(float baseSpeed)
	{
		BaseSpeed = Mathf.Clamp(baseSpeed, 0.5f, 1f);
		if (!On)
			Apply(BaseSpeed);
	}

	public static void Set(float speed)
	{
		On = speed < 1f;
		Apply(On ? Mathf.Min(speed, BaseSpeed) : BaseSpeed);
	}

	private static void Apply(float scale)
	{
		Speed = scale;
		Engine.TimeScale = scale;
		AudioServer.PlaybackSpeedScale = scale;
		Music.SlowDown(scale);
	}
}
