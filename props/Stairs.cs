using Godot;

namespace RentDay;

// Stairs up open once every enemy on the floor is dead, bobbing a magenta arrow and advancing to Main.NextFloor.
public partial class Stairs : Area2D
{
	[Export] public bool LeadsUp = true;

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
			foreach (Node2D body in GetOverlappingBodies())
				if (body is Player { IsDead: false }) { main.NextFloor(); break; }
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
