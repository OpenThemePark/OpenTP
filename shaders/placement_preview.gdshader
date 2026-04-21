shader_type spatial;
render_mode cull_disabled, unshaded, blend_mix, depth_draw_never;

uniform sampler2D Color : source_color, filter_linear, repeat_disable;

uniform bool RotateTexture180 = false;
uniform bool FlipTextureHorizontal = false;
uniform int RotateQuarterTurns = 0;

uniform float TileBrightness : hint_range(0.0, 8.0) = 1.0;
uniform bool PreviewOpaque = false;

uniform float WaveAmplitude  = 1.1;
uniform float WaveSpatialFrequency : hint_range(0.0, 10.0) = 3;
uniform float WaveSpeed = 7.0;
uniform vec2 WaveDirection = vec2(1.0, 1.0);

void vertex() {
	vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 wave_dir = normalize(WaveDirection);
	float phase = dot(world_pos.xz, wave_dir) * WaveSpatialFrequency;
	VERTEX.y += sin(phase - TIME * WaveSpeed) * WaveAmplitude;
}

vec2 rotate_uv(vec2 uv, int quarter_turns) {
	int turns = quarter_turns % 4;
	if (turns < 0) {
		turns += 4;
	}

	if (turns == 1) return vec2(uv.y, 1.0 - uv.x);
	if (turns == 2) return vec2(1.0 - uv.x, 1.0 - uv.y);
	if (turns == 3) return vec2(1.0 - uv.y, uv.x);
	return uv;
}

void fragment() {
	vec2 uv = UV;

	if (RotateTexture180) {
		uv = vec2(1.0 - uv.x, 1.0 - uv.y);
	}

	if (FlipTextureHorizontal) {
		uv.x = 1.0 - uv.x;
	}

	uv = rotate_uv(uv, RotateQuarterTurns);

	vec4 col = texture(Color, uv);

	if (col.a < 0.1) {
		discard;
	}
	
	ALBEDO = col.rgb * TileBrightness;
	ALPHA = PreviewOpaque ? 1.0 : col.a * 0.8;
}