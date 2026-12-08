shader_type canvas_item;

// Holographic phantom look for the Decoy clone: crisp 1 px cyan/pink VCR chromatic fringe,
// scrolling pixel scanlines, electric cyan tint so the player never mistakes the clone for
// their real body, horizontal glitch slices on wall-turns/flicker, and a clean reveal wipe.
uniform float time = 0.0;
uniform float glitch = 0.0; // 0 = steady holo, 1 = violent horizontal glitch burst
uniform float reveal = 1.0; // 0 -> 1 bottom-to-top projection wipe
uniform float alpha_scale = 1.0;

void fragment() {
	vec2 px = TEXTURE_PIXEL_SIZE;
	float row = floor(UV.y / px.y);

	// Horizontal glitch slice displacement (quantized to integer sprite pixels).
	float band = floor(row / 3.0);
	float seed = fract(sin(band * 91.7 + floor(time * 24.0) * 17.3) * 43758.5453);
	float shift_px = 0.0;
	if (glitch > 0.05 && seed > (1.0 - glitch * 0.65)) {
		shift_px = (seed > 0.72 ? 2.0 : -2.0) * step(0.15, glitch);
	}
	vec2 uv = UV + vec2(shift_px * px.x, 0.0);

	// Sample core silhouette plus 1 px left/right chromatic ghost fringes.
	vec4 base = texture(TEXTURE, uv);
	float left_a = texture(TEXTURE, uv + vec2(px.x, 0.0)).a;
	float right_a = texture(TEXTURE, uv - vec2(px.x, 0.0)).a;
	float fringe = max(left_a, right_a);

	// Bottom-to-top scanline reveal wipe (discard pixels above the current scan front).
	if (UV.y < (1.0 - reveal)) {
		discard;
	}
	float scan_front = smoothstep(0.0, px.y * 2.5, UV.y - (1.0 - reveal));

	// Scrolling 2-pixel hologram scanlines.
	float line_phase = mod(row + floor(time * 18.0), 3.0);
	float scanline = line_phase < 1.0 ? 0.64 : 1.0;

	// Luminance-preserving neon cyan holo tint, flashing ice-white/pink during glitch bursts.
	float luma = dot(base.rgb, vec3(0.299, 0.587, 0.114));
	vec3 cyan = vec3(0.18, 0.89, 0.90);
	vec3 pink = vec3(1.0, 0.16, 0.43);
	vec3 ice = vec3(0.96, 1.0, 1.0);

	vec3 holo = mix(base.rgb * 0.35 + cyan * (0.45 + luma * 0.65), ice, smoothstep(0.68, 1.0, luma) * 0.55);
	// Subtle magenta highlight on one edge and cyan on the other, plus glitch spike tint.
	vec3 edge_col = left_a > base.a ? cyan : pink;
	vec3 col = base.a > 0.1 ? holo : edge_col;
	col = mix(col, mix(pink, ice, step(0.5, seed)), glitch * 0.55);
	col = mix(ice, col, scan_front);

	float alpha = base.a > 0.1
		? base.a * (0.78 * scanline + glitch * 0.18)
		: fringe * (0.58 + glitch * 0.25);

	COLOR = vec4(col, clamp(alpha * alpha_scale, 0.0, 1.0));
}
