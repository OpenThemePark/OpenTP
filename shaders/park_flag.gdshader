shader_type spatial;
render_mode unshaded, cull_disabled;

uniform sampler2D logo_atlas : source_color, filter_linear, repeat_disable;
uniform float wind_time = 0.0;
instance uniform float logo_row = 0.0;

void vertex() {
	// Visual approximation of 0x688b30. Keep the stitched edge fixed.
	float x = UV.x * 9.0;
	float radius = length(vec2(x, UV.y * 6.0));
	float phase = wind_time * 5.0 + MODEL_MATRIX[3].x * 0.1;
	float ripple = 0.3 * sin(TAU * radius / 3.0 - phase)
		+ 0.6 * sin(TAU * radius / 4.0 - 0.7 * phase);
	VERTEX.z += UV.x * (ripple + 1.5 * sin(phase * 0.4));
	VERTEX.y += UV.x * 0.25 * ripple - 0.02 * x * x;
}

void fragment() {
	float inset = 1.0 / float(textureSize(logo_atlas, 0).y);
	vec2 uv = vec2(UV.x, (logo_row + clamp(UV.y, inset, 1.0 - inset)) * 0.5);
	ALBEDO = texture(logo_atlas, uv).rgb;
}
