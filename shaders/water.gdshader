shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_always;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	const float UV_SCALE        = 0.05;
	const float WAVE_SCALE      = 2.0 * UV_SCALE;
	const float WAVE_FREQUENCY  = 0.25;
	const float WAVE_AMPLITUDE  = 0.025;
	const float OFFSET_SPEED    = 0.25;

	vec2 sinTime = (world_pos.zx * WAVE_SCALE + TIME * WAVE_FREQUENCY) * 3.14159265;
	vec2 uv = (world_pos.xz * UV_SCALE)
	        + vec2(sin(sinTime.x), sin(sinTime.y)) * WAVE_AMPLITUDE
	        + vec2(0.0, TIME * OFFSET_SPEED);

	vec4 col = texture(Color, uv);
	ALBEDO = col.rgb * 0.4;
	ALPHA  = col.a;
}
