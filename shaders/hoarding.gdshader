shader_type spatial;
render_mode cull_disabled, unshaded;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_disable;

// The wall darkens with the closed land it stands on.
#include "res://shaders/park_shade.gdshaderinc"

void fragment() {
	ALBEDO = texture(Color, UV).rgb * park_light(INV_VIEW_MATRIX, VERTEX, CAMERA_VISIBLE_LAYERS);
}
