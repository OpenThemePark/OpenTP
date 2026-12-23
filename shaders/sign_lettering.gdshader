shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D ramp : filter_linear, repeat_disable;
uniform vec4 ink_rect;
uniform float edge;
float ink(sampler2D mask,vec2 p) {
	if (any(lessThan(p,vec2(0.0))) || any(greaterThan(p,vec2(1.0)))) return 0.0;
	return texture(mask, ink_rect.xy + p * ink_rect.zw).a;
}
void fragment() {
	vec2 p = UV * 1.12 - 0.06;
	vec2 d = vec2(edge,edge * ink_rect.z / ink_rect.w);
	float a = ink(TEXTURE,p);
	float nw = ink(TEXTURE,p-d*0.65);
	float se = ink(TEXTURE,p+d*0.65);
	float light = se-nw;
	float rim = max(max(ink(TEXTURE,p+vec2(d.x,0.0)), ink(TEXTURE,p-vec2(d.x,0.0))),
	                max(ink(TEXTURE,p+vec2(0.0,d.y)), ink(TEXTURE,p-vec2(0.0,d.y))));
	float shadow = 0.40*ink(TEXTURE,p-1.6*d)+0.26*ink(TEXTURE,p-2.2*d)+0.18*nw;
	vec3 base = texture(ramp,vec2(0.5,p.y)).rgb;
	vec3 fill = mix(base,vec3(1.0),max(0.0,light)*0.7)*(1.0+min(0.0,light)*0.45);
	float alpha = a+(1.0-a)*max(0.72*rim,shadow);
	COLOR = vec4(fill*a/max(alpha,0.0001),alpha);
}
