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
