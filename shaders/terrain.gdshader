shader_type spatial;
render_mode cull_disabled, unshaded;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;
// UV scroll speed (world units/sec). (0,0) = static. Set on water surfaces.
uniform vec2 Scroll = vec2(0.0, 0.0);
uniform bool RotateTexture180 = false;
uniform bool FlipTextureHorizontal = false;
uniform int RotateQuarterTurns = 0;
uniform float HoverBrightness : hint_range(1.0, 2.0) = 1.0;
uniform float TileBrightness : hint_range(0.0, 50.0) = 4.0;
// Wave wobble effect parameters
uniform float WaveAmplitude : hint_range(0.0, 1.0) = 0.0;
uniform float WaveFrequency : hint_range(0.0, 20.0) = 4.0;
uniform bool WaveUseWorldSpace = false;
uniform vec2 WaveDirection = vec2(1.0, 1.0);

void vertex() {
	// Apply wave effect to Y position for wobble animation
	if (WaveAmplitude > 0.0) {
		vec3 wavePos = WaveUseWorldSpace ? (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz : VERTEX;
		vec2 waveDir = normalize(WaveDirection);
		float phase = dot(wavePos.xz, waveDir);
		VERTEX.y += sin(TIME * WaveFrequency + phase) * WaveAmplitude;
	}
}

void fragment() {
	vec2 baseUv = RotateTexture180 ? vec2(1.0 - UV.x, 1.0 - UV.y) : UV;
	if (FlipTextureHorizontal) {
		baseUv.x = 1.0 - baseUv.x;
	}
	int quarterTurns = RotateQuarterTurns % 4;
	if (quarterTurns < 0) {
		quarterTurns += 4;
	}
	if (quarterTurns == 1) {
		baseUv = vec2(baseUv.y, 1.0 - baseUv.x);
	} else if (quarterTurns == 2) {
		baseUv = vec2(1.0 - baseUv.x, 1.0 - baseUv.y);
	} else if (quarterTurns == 3) {
		baseUv = vec2(1.0 - baseUv.y, baseUv.x);
	}
	vec2 uv = baseUv + Scroll * TIME;
	vec4 col = texture(Color, uv);
	if (col.a < 0.1) { discard; }
	ALBEDO = col.rgb * COLOR.rgb * HoverBrightness * TileBrightness;
}
