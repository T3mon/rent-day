shader_type canvas_item;

// Paints one splat into the goo canvas. The canvas stores what the goo is, not its colour:
// red = brightness, green and blue = the splat's two colour seeds, alpha = how much goo.
// `walls` has one texel per 8 px floor cell (1 = wall or glass pane), so a splat never spills through
// a wall into the next room.
uniform sampler2D walls : filter_nearest;
uniform vec2 area_pos;        // world position of the wall texture's top-left corner
uniform vec2 area_size;       // the wall texture's size in world pixels; zero = no clipping

varying vec2 world;
varying vec2 center;          // the splat's centre in world pixels
varying vec4 tint;            // the stamp's modulate: green and blue carry the seeds, alpha the strength

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	tint = COLOR;
}

void fragment() {
	vec4 texel = texture(TEXTURE, UV);
	float keep = 1.0;
	// Clip the splat with a 16-step straight line from its centre through the wall texture,
	// so goo flows through open doorways but stops at walls and glass panes.
	if (area_size.x > 0.0) {
		for (int i = 1; i <= 16; i++) {
			vec2 uv = (mix(center, world, float(i) / 16.0) - area_pos) / area_size;
			if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0 || texture(walls, uv).r > 0.5) {
				keep = 0.0;
				break;
			}
		}
	}
	COLOR = vec4(texel.r, tint.g, tint.b, texel.a * tint.a * keep);
}
