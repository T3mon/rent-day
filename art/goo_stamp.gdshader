shader_type canvas_item;

// Paints one splat into the goo canvas: red = brightness, green/blue = colour seeds, alpha = coverage.
// `walls` is the level's 8 px wall/glass grid (1 = blocked); a ray from the splat's centre stops goo at walls.
uniform sampler2D walls : filter_nearest;
uniform vec2 area_pos;
uniform vec2 area_size;

varying vec2 world;
varying vec2 center;
varying vec4 tint;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	tint = COLOR;
}

void fragment() {
	vec4 t = texture(TEXTURE, UV);
	float keep = 1.0;
	if (area_size.x > 0.0) {
		for (int i = 1; i <= 16; i++) {
			vec2 uv = (mix(center, world, float(i) / 16.0) - area_pos) / area_size;
			if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0 || texture(walls, uv).r > 0.5) {
				keep = 0.0;
				break;
			}
		}
	}
	COLOR = vec4(t.r, tint.g, tint.b, t.a * tint.a * keep);
}
