using Godot;

namespace RentDay;

// A window's light: the city's faint glow falling through it both ways (into the room and out onto the
// street), flaring bright blue-white when lightning strikes (Rain.Flash; none on floors without rain).
public partial class WindowGlow : PointLight2D
{
	[Export] public float Strike = 2.4f; // extra energy at the brightest moment of a bolt

	private float _energy;

	public override void _Ready() => _energy = Energy;

	public override void _Process(double delta)
	{
		float flash = Rain.Flash;
		Energy = _energy + Strike * flash;
		Color = new Color(0.55f, 0.55f, 1f).Lerp(new Color(0.85f, 0.92f, 1f), flash);
	}
}
