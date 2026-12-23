shader_type spatial;
render_mode cull_disabled, unshaded;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;

#include "res://shaders/surface.gdshaderinc"

// No ALPHA write: the surface stays in Godot's opaque pass.
void fragment() {
	vec4 col = texture(Color, surface_uv(UV, TIME));
	ALBEDO = col.rgb * COLOR.rgb * HoverBrightness * TileBrightness;
}
