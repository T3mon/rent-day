using Godot;

namespace RentDay;

// Afterimages (slow motion, a dash): how someone looks this moment (legs, body, gun), left where he stands as a flat
// neon silhouette that turns from cyan to magenta as it fades, over a moment of real time.
public static class Afterimage
{
	private const float Life = 0.3f; // real seconds
	private static readonly Color Fresh = Style.Cyan with { A = 0.5f };
	private static readonly Color Gone = new(0.97f, 0.02f, 0.81f, 0f);
	private static readonly Material Flat = new ShaderMaterial { Shader = GD.Load<Shader>("res://effects/afterimage.gdshader") };

	public static void Leave(Node2D who)
	{
		Node2D ghost = Silhouette(who);
		ghost.ZIndex = SlowMotion.On ? 8 : 3; // slowed: above slow motion's look (z 7), under you (lifted to 9 meanwhile). Otherwise just under you (z 4).
		ghost.ZAsRelative = false;
		ghost.Modulate = Fresh;
		who.GetTree().CurrentScene.AddChild(ghost);
		Tween fade = ghost.CreateTween().SetIgnoreTimeScale();
		fade.TweenProperty(ghost, "modulate", Gone, Life);
		fade.TweenCallback(Callable.From(ghost.QueueFree));
	}

	// How someone looks this moment, where they stand, as one flat silhouette in its modulate colour (not added to
	// anything yet). The rewind's ghosts (Rewind) are made of these too.
	public static Node2D Silhouette(Node2D who)
	{
		var ghost = new Node2D { Material = Flat };
		AddSprites(who, ghost);
		return ghost;
	}

	// Walk visible children directly instead of FindChildren("*", ...) so spawning afterimages avoids marshalling a scene-tree search.
	private static void AddSprites(Node parent, Node2D ghost)
	{
		int count = parent.GetChildCount();
		for (int i = 0; i < count; i++)
		{
			if (parent.GetChild(i) is not CanvasItem { Visible: true } part)
				continue;
			Sprite2D copy = part switch
			{
				AnimatedSprite2D animated when animated.SpriteFrames != null => new Sprite2D
				{
					Texture = animated.SpriteFrames.GetFrameTexture(animated.Animation, animated.Frame),
					Centered = animated.Centered,
					Offset = animated.Offset,
					FlipH = animated.FlipH,
					FlipV = animated.FlipV,
				},
				Sprite2D sprite when sprite.Texture != null => new Sprite2D
				{
					Texture = sprite.Texture,
					Centered = sprite.Centered,
					Offset = sprite.Offset,
					FlipH = sprite.FlipH,
					FlipV = sprite.FlipV,
					RegionEnabled = sprite.RegionEnabled,
					RegionRect = sprite.RegionRect,
					Hframes = sprite.Hframes,
					Vframes = sprite.Vframes,
					Frame = sprite.Frame,
				},
				_ => null,
			};
			if (copy != null)
			{
				copy.Transform = ((Node2D)part).GlobalTransform; // the level's root sits at (0, 0)
				copy.UseParentMaterial = true;
				ghost.AddChild(copy);
			}
			if (part.GetChildCount() > 0)
				AddSprites(part, ghost);
		}
	}
}
