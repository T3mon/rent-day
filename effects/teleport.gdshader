shader_type canvas_item;

// The player forming out of the teleport pool (and, run backwards, going down into it), one art pixel at a time:
// pixels near his middle come first, in a scattered order. Each pixel goes nothing -> violet shade (a pink
// rim where the shade is still spreading) -> his own colours (a pale rim where they're coming through).
// Player.cs steps `formed` in whole steps, like frames.

uniform float formed : hint_range(0.0, 1.0) = 1.0;
uniform vec4 shade : source_color = vec4(0.408, 0.157, 0.62, 1.0);  // #68289E, violet: reads over the dark pool
uniform vec4 rim : source_color = vec4(1.0, 0.165, 0.427, 1.0);     // #FF2A6D, the game's pink
uniform vec4 glow : source_color = vec4(1.0, 0.698, 0.839, 1.0);    // #FFB2D6, pale pink
uniform float reach = 14.0; // art pixels from the middle that count as his outer edge

varying vec2 local;

void vertex() {
	local = VERTEX; // the sprite's own pixels, centred on him
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	vec2 pixel = floor(local);
	// When this pixel turns up: mostly how far out it is, partly at random, so it spreads like smoke and not a circle.
	float order = clamp(length(pixel + 0.5) / reach, 0.0, 1.0) * 0.6 + hash(pixel) * 0.4;
	float shaded = formed * 1.7;        // the shade spreads first...
	float coloured = formed * 1.7 - 0.7; // ...and his colours follow it
	if (order > shaded) {
		c.a = 0.0;
	} else if (order > coloured) {
		c.rgb = order > shaded - 0.09 ? rim.rgb : shade.rgb;
	} else if (order > coloured - 0.07) {
		c.rgb = glow.rgb;
	}
	COLOR = c;
}
