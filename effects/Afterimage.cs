using Godot;

namespace RentDay;

// Afterimages (slow motion, a dash): flat neon silhouettes fading from cyan to magenta over 0.3 real seconds.
public static class Afterimage
{
	private const float Life = 0.3f;
	private static readonly Color Fresh = Style.Cyan with { A = 0.5f }, Gone = new(0.97f, 0.02f, 0.81f, 0f);
	private static readonly Material Flat = new ShaderMaterial { Shader = GD.Load<Shader>("res://effects/afterimage.gdshader") };

	public static void Leave(Node2D who)
	{
		Node2D ghost = Silhouette(who);
		ghost.ZIndex = SlowMotion.On ? 8 : 3;
		ghost.ZAsRelative = false;
		ghost.Modulate = Fresh;
		who.GetTree().CurrentScene.AddChild(ghost);
		Tween fade = ghost.CreateTween().SetIgnoreTimeScale();
		fade.TweenProperty(ghost, "modulate", Gone, Life);
		fade.TweenCallback(Callable.From(ghost.QueueFree));
	}

	public static Node2D Silhouette(Node2D who)
	{
		var ghost = new Node2D { Material = Flat };
		AddSprites(who, ghost);
		return ghost;
	}

	private static void AddSprites(Node parent, Node2D ghost)
	{
		int count = parent.GetChildCount();
		for (int i = 0; i < count; i++)
		{
			if (parent.GetChild(i) is not CanvasItem { Visible: true } ci) continue;
			Sprite2D copy = ci switch
			{
				AnimatedSprite2D a when a.SpriteFrames != null => new Sprite2D { Texture = a.SpriteFrames.GetFrameTexture(a.Animation, a.Frame), Centered = a.Centered, Offset = a.Offset, FlipH = a.FlipH, FlipV = a.FlipV },
				Sprite2D s when s.Texture != null => new Sprite2D { Texture = s.Texture, Centered = s.Centered, Offset = s.Offset, FlipH = s.FlipH, FlipV = s.FlipV, RegionEnabled = s.RegionEnabled, RegionRect = s.RegionRect, Hframes = s.Hframes, Vframes = s.Vframes, Frame = s.Frame },
				_ => null,
			};
			if (copy != null) { copy.Transform = ((Node2D)ci).GlobalTransform; copy.UseParentMaterial = true; ghost.AddChild(copy); }
			if (ci.GetChildCount() > 0) AddSprites(ci, ghost);
		}
	}
}
