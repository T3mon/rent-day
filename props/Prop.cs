using Godot;

namespace RentDay;

// A piece of furniture. Its shadow falls down-right on screen however the piece is turned, and the
// further the taller it stands, so a wardrobe, a sofa and a rug on the floor read as different heights.
//
// A prop that moves (the aquarium, the TV, the jukebox...) has a frame strip (its Sprite's hframes) that
// loops every FrameTime (0 = holds the first frame), and may have a "Glow" light whose colour follows the frames (FrameLight, one
// colour for every LightStep frames; alpha = how bright). A Flicker prop is a dying bulb instead:
// frame 0 on, 1 dim, 2 off, steady for a few seconds, then a stutter (none with Flashes off).
public partial class Prop : StaticBody2D
{
	[Export] public float Height = 3f; // pixels its shadow falls
	[Export] public float FrameTime = 0.15f;
	[Export] public Color[] FrameLight = { };
	[Export] public int LightStep = 1;
	[Export] public bool Flicker;

	private Sprite2D _sprite, _shadow;
	private PointLight2D _glow;
	private float _energy, _clock, _hold;
	private int _frame = -1;
	private System.Collections.Generic.Queue<(int frame, float level, float time)> _stutter = new();
	private bool _sputtering;

	public override void _Ready()
	{
		_shadow = GetNode<Sprite2D>("Shadow");
		_shadow.Position = new Vector2(Height, Height).Rotated(-GlobalRotation);
		_sprite = GetNode<Sprite2D>("Sprite");
		_glow = GetNodeOrNull<PointLight2D>("Glow");
		_energy = _glow?.Energy ?? 0f;
		if (_glow != null)
			_sprite.LightMask = 0; // it gives off light: drawn as it is, not lit by its own glow into a white blob
		_shadow.Hframes = _sprite.Hframes;
		_clock = (float)GD.RandRange(0.0, 30.0); // two of the same prop never move in step
		_hold = (float)GD.RandRange(1.0, 5.0);
		bool moves = _sprite.Hframes > 1 && (Flicker || FrameTime > 0);
		SetProcess(moves);
		if (moves)
			_Process(0);
	}

	public override void _Process(double delta)
	{
		int frame = Flicker ? FlickerFrame((float)delta) : (int)((_clock += (float)delta) / FrameTime) % _sprite.Hframes;
		if (frame == _frame)
			return;
		_frame = frame;
		_sprite.Frame = _shadow.Frame = frame;
		if (_glow == null)
			return;
		if (Flicker)
			return; // FlickerFrame set the light
		if (FrameLight.Length > 0)
		{
			Color c = FrameLight[frame / Mathf.Max(LightStep, 1) % FrameLight.Length];
			_glow.Color = new Color(c.R, c.G, c.B);
			_glow.Energy = _energy * c.A;
		}
	}

	// A dying bulb: it burns with a faint hum, and every few seconds it sputters (dips, drops out, catches
	// again) for a moment; now and then it goes out a little while before it comes back.
	private float _level = 1f;

	private int FlickerFrame(float delta)
	{
		if (!Settings.Flashes)
			return 0;
		_hold -= delta;
		if (_hold <= 0f)
		{
			if (_stutter.Count > 0)
				_stutter.Dequeue();
			if (_stutter.Count == 0 && _sputtering)
			{
				_sputtering = false;
				_hold = (float)GD.RandRange(2.5, 9.0); // steady again
			}
			else if (_stutter.Count == 0)
			{
				_sputtering = true;
				float length = (float)GD.RandRange(0.3, 1.4);
				for (float t = 0f; t < length;)
				{
					float step = (float)GD.RandRange(0.03, 0.09);
					float level = GD.Randf() switch { < 0.35f => 1f, < 0.6f => 0.7f, < 0.8f => 0.3f, _ => 0f };
					_stutter.Enqueue((0, level, step));
					t += step;
				}
				if (GD.Randf() < 0.25f)
					_stutter.Enqueue((0, 0f, (float)GD.RandRange(0.4, 1.5))); // out for a moment
				_stutter.Enqueue((0, 0.5f, 0.06f));                       // catching again
			}
			if (_stutter.Count > 0)
				_hold = _stutter.Peek().time;
		}
		_level = _stutter.Count > 0 ? _stutter.Peek().level : 1f - 0.04f * GD.Randf(); // the hum
		if (_glow != null)
			_glow.Energy = _energy * _level;
		return _level > 0.6f ? 0 : _level > 0.15f ? 1 : 2;
	}
}
