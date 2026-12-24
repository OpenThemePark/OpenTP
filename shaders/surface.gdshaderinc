// Shared parameters of the three surface materials (surface_opaque, surface_cutout,
// surface_blend). The texture's alpha picks one: see SurfaceMaterials.cs.
uniform bool RotateTexture180 = false;
uniform bool FlipTextureHorizontal = false;
uniform int RotateQuarterTurns = 0;
uniform float HoverBrightness : hint_range(1.0, 2.0) = 1.0;
uniform float TileBrightness : hint_range(0.0, 50.0) = 1.0;
// 1 on the hovered object: rim light, lit shaders only.
uniform float HoverRim : hint_range(0.0, 1.0) = 0.0;
uniform vec2 Scroll = vec2(0.0, 0.0);

vec2 surface_uv(vec2 uv, float time) {
	if (RotateTexture180) {
		uv = vec2(1.0) - uv;
	}
	if (FlipTextureHorizontal) {
		uv.x = 1.0 - uv.x;
	}
	int turns = RotateQuarterTurns % 4;
	if (turns < 0) {
		turns += 4;
	}
	if (turns == 1) {
		uv = vec2(uv.y, 1.0 - uv.x);
	} else if (turns == 2) {
		uv = vec2(1.0) - uv;
	} else if (turns == 3) {
		uv = vec2(1.0 - uv.y, uv.x);
	}
	return uv + Scroll * time;
}

// Park ground only (Untile): breaks the pattern a repeated tile draws. The texture is
// read at world positions, shifted by an amount that changes slowly across the park,
// then shaded in wide soft patches. park_untile is the player's switch.
uniform bool Untile = false;
global uniform float park_untile;

float surface_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i + vec2(1.0, 0.0), vec2(127.1, 311.7)),
		dot(i + vec2(0.0, 1.0), vec2(127.1, 311.7)), dot(i + vec2(1.0), vec2(127.1, 311.7)))) * 43758.5453);
	return mix(mix(h.x, h.y, f.x), mix(h.z, h.w, f.x), f.y);
}

// Every other reading is turned a quarter, so the texture's own stripes do not line up.
vec4 surface_shifted(sampler2D tex, vec2 ground, vec2 dx, vec2 dy, float index) {
	bool turned = mod(index, 2.0) > 0.5;
	return textureGrad(tex, (turned ? ground.yx : ground) + sin(vec2(3.0, 7.0) * index),
		turned ? dx.yx : dx, turned ? dy.yx : dy);
}

vec4 surface_color(sampler2D tex, vec2 uv, vec3 world) {
	if (!Untile || park_untile < 0.5) {
		return texture(tex, uv);
	}
	// One tile is 10 world units.
	vec2 ground = vec2(world.x, -world.z) / 10.0;
	vec2 dx = dFdx(ground);
	vec2 dy = dFdy(ground);
	float level = surface_noise(ground * 0.45) * 8.0;
	float step_index = floor(level);
	vec4 a = surface_shifted(tex, ground, dx, dy, step_index);
	vec4 b = surface_shifted(tex, ground, dx, dy, step_index + 1.0);
	vec4 col = mix(a, b, smoothstep(0.2, 0.8, fract(level) - 0.1 * dot(a.rgb - b.rgb, vec3(1.0))));
	col.rgb *= mix(0.86, 1.14, surface_noise(ground * 0.13 + vec2(17.0)));
	return col;
}
