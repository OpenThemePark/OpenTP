shader_type canvas_item;

uniform float grain_size : hint_range(1.0, 16.0, 1.0) = 6.0;
uniform float frames_per_second : hint_range(1.0, 60.0) = 60.0;
uniform float contrast : hint_range(0.5, 6.0) = 2.5;
uniform float opacity : hint_range(0.0, 1.0) = 1.0;

float random(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

void fragment() {
	// Group pixels into small squares
	vec2 cell = floor(FRAGCOORD.xy / grain_size);

	// Change the pattern on every noise frame
	float frame = mod(floor(TIME * frames_per_second), 256.0);

	float noise = random(cell + frame * vec2(17.0, 43.0));

	// Higher contrast gives more black
	noise = pow(noise, contrast);

	// Slight brightness flicker
	noise *= 0.9 + 0.1 * random(vec2(frame, 7.0));

	COLOR = vec4(vec3(noise), opacity);
}