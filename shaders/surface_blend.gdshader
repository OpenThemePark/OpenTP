shader_type spatial;
render_mode cull_disabled, unshaded, blend_mix, depth_prepass_alpha;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;

#include "res://shaders/surface.gdshaderinc"
uniform float AlphaRef = 0.0627;

// Opaque texels write depth in the prepass, so only the soft texels depend on sorting.
void fragment() {
	vec4 col = surface_color(Color, surface_uv(UV, TIME), (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	if (col.a < AlphaRef) {
		discard;
	}
	ALBEDO = col.rgb * COLOR.rgb * HoverBrightness * TileBrightness * park_light(INV_VIEW_MATRIX, VERTEX, CAMERA_VISIBLE_LAYERS);
	ALPHA = col.a * COLOR.a;
}
