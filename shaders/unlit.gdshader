// Used for the sky box — no lighting, cull front faces (inverted cube).
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never;

uniform sampler2D Color : source_color, filter_linear_mipmap;

void fragment() {
	ALBEDO = texture(Color, UV).rgb;
}
