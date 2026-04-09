shader_type spatial;
render_mode cull_disabled;

uniform sampler2D Color : source_color, filter_linear_mipmap, repeat_enable;
// UV scroll speed (world units/sec). (0,0) = static. Set on water surfaces.
uniform vec2 Scroll = vec2(0.0, 0.0);
uniform float HoverBrightness : hint_range(1.0, 2.0) = 1.0;
uniform float TileBrightness : hint_range(0.0, 50.0) = 4.0;

void fragment() {
	vec2 uv = UV + Scroll * TIME;
	vec4 col = texture(Color, uv);
	if (col.a < 0.1) { discard; }
	ALBEDO = col.rgb * HoverBrightness * TileBrightness;
}
