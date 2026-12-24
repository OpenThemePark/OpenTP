// Locked land (LevelLoader.ParkShade.cs): one texel per map tile, 10 world units each.
global uniform sampler2D park_shade : filter_linear, repeat_disable;
global uniform vec2 park_shade_origin;

// Only for the park's own cameras, which leave render layer 20 out.
float park_light(mat4 inv_view, vec3 vertex, uint layers) {
	if ((layers & 524288u) != 0u) {
		return 1.0;
	}
	vec3 world = (inv_view * vec4(vertex, 1.0)).xyz;
	// Tile (row, column) as a continuous place; a texel's centre is its tile's centre.
	vec2 tile = vec2(-world.z, world.x) / 10.0 + park_shade_origin;
	vec2 size = vec2(textureSize(park_shade, 0));
	if (any(lessThan(tile, vec2(0.0))) || any(greaterThanEqual(tile, size))) {
		return 1.0;
	}
	// Four filtered reads half a tile apart: the edge fades over two tiles, as in the original.
	float light = 0.25 * (
		textureLod(park_shade, (tile + vec2(-0.5, -0.5)) / size, 0.0).r +
		textureLod(park_shade, (tile + vec2(0.5, -0.5)) / size, 0.0).r +
		textureLod(park_shade, (tile + vec2(-0.5, 0.5)) / size, 0.0).r +
		textureLod(park_shade, (tile + vec2(0.5, 0.5)) / size, 0.0).r);
	// The light is a factor of what is seen, and ALBEDO is linear.
	return pow(light, 2.2);
}
