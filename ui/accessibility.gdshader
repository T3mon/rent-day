shader_type canvas_item;

// Full-screen post-process pass owned by Settings (CanvasLayer 120, only visible when active):
//   brightness: 0.60 .. 1.40 (1.0 = normal)
//   colorblind: 0 = off, 1 = protanopia, 2 = deuteranopia, 3 = tritanopia (LMS Daltonization)
uniform sampler2D screen : hint_screen_texture, filter_nearest;
uniform float brightness : hint_range(0.5, 1.5) = 1.0;
uniform int colorblind = 0;

vec3 daltonize(vec3 col, int mode) {
	// Convert linear-ish sRGB to LMS cone space.
	float l = 17.8824 * col.r + 43.5161 * col.g + 4.11935 * col.b;
	float m = 3.45565 * col.r + 27.1554 * col.g + 3.86714 * col.b;
	float s = 0.0299566 * col.r + 0.184309 * col.g + 1.46709 * col.b;

	// Simulate the affected cone channel.
	float sim_l = l;
	float sim_m = m;
	float sim_s = s;
	if (mode == 1) {
		sim_l = 2.02344 * m - 2.52581 * s; // protanopia
	} else if (mode == 2) {
		sim_m = 0.494207 * l + 1.24827 * s; // deuteranopia
	} else if (mode == 3) {
		sim_s = -0.395913 * l + 0.801109 * m; // tritanopia
	}

	// Back to RGB to measure what contrast was lost, then shift that error into visible channels.
	vec3 sim = vec3(
		0.0809444479 * sim_l - 0.130504409 * sim_m + 0.116721066 * sim_s,
		-0.0102485335 * sim_l + 0.0540193266 * sim_m - 0.113614708 * sim_s,
		-0.000365296938 * sim_l - 0.00412161469 * sim_m + 0.693511405 * sim_s
	);
	vec3 err = col - sim;
	vec3 shift = mode == 3
		? vec3(err.b * 0.7, err.b * 0.7, 0.0)
		: vec3(0.0, err.r * 0.7 + err.g * 0.7, err.r * 0.7 + err.b);
	return clamp(col + shift, 0.0, 1.0);
}

void fragment() {
	vec3 col = texture(screen, SCREEN_UV).rgb;
	if (colorblind > 0) {
		col = daltonize(col, colorblind);
	}
	// Gentle curve + gain so brightening lifts shadows without clipping bright neon flat.
	float gamma = 1.0 / clamp(brightness, 0.55, 1.45);
	col = clamp(pow(max(col, vec3(0.0)), vec3(gamma)) * mix(1.0, brightness, 0.45), 0.0, 1.0);
	COLOR = vec4(col, 1.0);
}
