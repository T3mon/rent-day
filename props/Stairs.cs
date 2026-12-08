using Godot;

namespace RentDay;

// Stairs; the way up is the scene's up. Stairs that lead up are the floor's exit: shut while
// any enemy on the floor is alive (knocked-down ones too), then an arrow bobs over them, and
// walking onto them takes you to the next floor (Main.NextFloor).
public partial class Stairs : Area2D
{
	[Export] public bool LeadsUp = true; // false: the stairs you came up by, just for show

	private static readonly Vector2[] Arrow = [new(0, -10), new(7, -3), new(3, -3), new(3, 6), new(-3, 6), new(-3, -3), new(-7, -3)];
	private static readonly Vector2[] ArrowOutline = [.. Arrow, Arrow[0]];

	private bool _open;
	private float _time;

	public override void _PhysicsProcess(double delta)
	{
		if (!LeadsUp)
			return;
		_open = GetTree().CurrentScene is Main { Cleared: true };
		if (!_open)
			return;
		_time += (float)delta;
		QueueRedraw();
		if (GetTree().CurrentScene is Main main)
		{
			foreach (Node2D body in GetOverlappingBodies())
			{
				if (body is Player { IsDead: false })
				{
					main.NextFloor();
					break;
				}
			}
		}
	}

	public override void _Draw()
	{
		if (!_open)
			return;
		DrawSetTransform(new Vector2(0f, -3f * Mathf.Sin(_time * 8f)));
		DrawColoredPolygon(Arrow, Style.Magenta);
		DrawPolyline(ArrowOutline, Style.Ink, 1f);
	}
}
