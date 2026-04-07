// Transparent variant of terrain.gdshader — used only for water surfaces.
// blend_mix + depth_draw_never keeps opaque geometry visible through the water.
shader_type spatial;
render_mode cull_disabled, blend_mix, depth_draw_never;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;
uniform vec2  Scroll = vec2(0.0, 0.0);
uniform float HoverBrightness : hint_range(1.0, 2.0) = 1.0;

void fragment() {
	vec2 uv  = UV + Scroll * TIME;
	vec4 col = texture(Color, uv);
	ALBEDO = col.rgb * HoverBrightness;   // slight blue tint for water
	ALPHA  = 0.92;
}
