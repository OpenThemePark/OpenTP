shader_type spatial;
render_mode cull_disabled, unshaded, blend_mix, depth_prepass_alpha;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;

#include "res://shaders/park_shade.gdshaderinc"

uniform float HoverBrightness : hint_range(0.0, 8.0) = 1.0;
uniform float TileBrightness : hint_range(0.0, 8.0) = 1.0;

uniform float WaveAmplitude = 1.1;
uniform float WaveSpatialFrequency : hint_range(0.0, 10.0) = 3.0;
uniform float WaveSpeed = 7.0;
uniform vec2 WaveDirection = vec2(1.0, 1.0);

void vertex() {
	vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec2 wave_dir = normalize(WaveDirection);
	float phase = dot(world_pos.xz, wave_dir) * WaveSpatialFrequency;
	VERTEX.y += sin(phase - TIME * WaveSpeed) * WaveAmplitude;
}

void fragment() {
	vec4 col = texture(Color, UV);
	if (col.a < 0.1) {
		discard;
	}
	ALBEDO = col.rgb * HoverBrightness * TileBrightness * park_light(INV_VIEW_MATRIX, VERTEX, CAMERA_VISIBLE_LAYERS);
	ALPHA = col.a;
}
