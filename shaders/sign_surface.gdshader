shader_type spatial;
render_mode cull_disabled, unshaded, blend_mix, depth_prepass_alpha;

uniform sampler2D Color : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

uniform bool RotateTexture180 = false;
uniform bool FlipTextureHorizontal = false;
uniform int RotateQuarterTurns = 0;

#include "res://shaders/park_shade.gdshaderinc"

uniform float HoverBrightness : hint_range(1.0, 2.0) = 1.0;
uniform float TileBrightness : hint_range(0.0, 50.0) = 4.0;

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

	vec4 col = texture(Color, baseUv);

	if (col.a < 0.003) {
		discard;
	}

	ALBEDO = col.rgb * COLOR.rgb * HoverBrightness * TileBrightness * park_light(INV_VIEW_MATRIX, VERTEX, CAMERA_VISIBLE_LAYERS);
	ALPHA = col.a * COLOR.a;
}
