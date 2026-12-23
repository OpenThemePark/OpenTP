shader_type sky;

uniform vec3 top_color : source_color = vec3(0.25, 0.45, 0.85);
uniform vec3 horizon_color : source_color = vec3(0.70, 0.80, 0.95);
uniform vec3 ground_color : source_color = vec3(0.25, 0.22, 0.20);
uniform float horizon_curve : hint_range(0.05, 2.0) = 0.5;
uniform vec3 sun_color : source_color = vec3(1.0, 0.95, 0.8);
uniform float sun_size : hint_range(0.005, 0.2) = 0.03;
uniform float sun_glow : hint_range(0.0, 2.0) = 0.5;

// The park's own sky pictures (ParkSky).
uniform bool level_sky = false;
uniform sampler2D dome : source_color, repeat_disable, filter_linear;
uniform sampler2D band : source_color, repeat_enable, filter_linear;
uniform sampler2D clouds : source_color, repeat_enable, filter_linear_mipmap;
uniform vec2 cloud_range = vec2(0.5, 1.0);
uniform float storm = 0.0;

// Moons and planets (SkyObjects); a size of 0 means none.
uniform sampler2D moon0 : source_color, repeat_disable, filter_linear;
uniform sampler2D moon1 : source_color, repeat_disable, filter_linear;
uniform vec3 moon0_at = vec3(0.0, 1.0, 0.0);
uniform vec3 moon1_at = vec3(0.0, 1.0, 0.0);
uniform float moon0_size = 0.0;
uniform float moon1_size = 0.0;
uniform bool moon0_front = false;
uniform bool moon1_front = false;

// A flat picture facing the viewer, half_width wide at distance 1.
vec4 moon(vec3 dir, vec3 at, float half_width, sampler2D picture) {
	float ahead = dot(dir, at);
	if (half_width <= 0.0 || ahead <= 0.0) {
		return vec4(0.0);
	}
	vec3 right = normalize(cross(at, vec3(0.0, 1.0, 0.0)));
	vec3 above = cross(right, at);
	vec3 offset = dir / ahead - at;
	vec2 uv = vec2(dot(offset, right), -dot(offset, above)) / (2.0 * half_width) + 0.5;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) {
		return vec4(0.0);
	}
	return textureLod(picture, uv, 0.0);
}

vec2 mirrored(vec2 uv) {
	return 1.0 - abs(fract(uv * 0.5) * 2.0 - 1.0);
}

vec3 park_sky(vec3 dir) {
	float up = max(dir.y, 0.0);
	// The dome is seen from below: its centre is the zenith, its rim the horizon.
	float tilt = acos(min(up, 1.0)) / 1.5708;
	vec2 heading = normalize(dir.xz + vec2(1e-5, 0.0));
	vec3 colour = texture(dome, 0.5 + heading * tilt * 0.49).rgb;

	float round_the_sky = atan(dir.x, dir.z) / 6.28318;
	// The picture holds the band twice; only the lower copy carries the fade.
	vec4 standing = texture(band, vec2(round_the_sky * 4.0, 0.99 - clamp(up / 0.35, 0.0, 1.0) * 0.48));
	colour = mix(colour, standing.rgb, standing.a * (1.0 - smoothstep(0.25, 0.35, up)));

	vec4 first = moon(dir, moon0_at, moon0_size, moon0);
	vec4 second = moon(dir, moon1_at, moon1_size, moon1);
	// A moon behind the sky still glows through the clouds.
	float hidden = 0.0;
	if (!moon0_front) {
		colour = mix(colour, first.rgb, first.a);
		hidden = first.a;
	}
	if (!moon1_front) {
		colour = mix(colour, second.rgb, second.a);
		hidden = max(hidden, second.a);
	}

	vec2 plane = dir.xz / (up + 0.16);
	// The cloud pictures do not tile: mirroring them hides the seam.
	vec4 far = texture(clouds, mirrored(plane * 0.11 + TIME * vec2(0.0035, 0.0015)));
	vec4 near = texture(clouds, mirrored(plane * 0.27 - TIME * vec2(0.002, 0.006)));
	float body = smoothstep(cloud_range.x, cloud_range.y, far.a * 0.65 + near.a * 0.35 + storm * 0.12);
	// Under a night sky the white picture is only dimly lit.
	float light = mix(0.3, 1.0, smoothstep(0.1, 0.7, dot(colour, vec3(0.299, 0.587, 0.114))));
	vec3 cloud = mix(far.rgb, near.rgb, 0.35) * light * mix(1.0, 0.35, storm);
	colour = mix(colour, cloud, body * (0.9 - 0.45 * hidden) * smoothstep(0.03, 0.17, up));
	if (moon0_front) {
		colour = mix(colour, first.rgb, first.a);
	}
	if (moon1_front) {
		colour = mix(colour, second.rgb, second.a);
	}
	colour *= 1.0 - storm * 0.45;

	// The terrain fades into the fog colour: the horizon has to keep meeting it.
	return mix(horizon_color, colour, smoothstep(0.0, 0.08, dir.y));
}

void sky() {
	if (level_sky) {
		COLOR = park_sky(EYEDIR);
	} else {
	float height = EYEDIR.y;

	// Gradient from horizon to top
	float t = pow(clamp(height, 0.0, 1.0), horizon_curve);
	vec3 color = mix(horizon_color, top_color, t);

	// Ground below the horizon
	color = mix(color, ground_color, smoothstep(0.0, -0.1, height));

	// Sun disk and glow, following the DirectionalLight3D
	if (LIGHT0_ENABLED) {
		float angle = acos(clamp(dot(EYEDIR, LIGHT0_DIRECTION), -1.0, 1.0));
		float disk = 1.0 - smoothstep(sun_size * 0.9, sun_size, angle);
		float glow = exp(-angle * 6.0) * sun_glow;
		color += sun_color * glow;
		color = mix(color, sun_color, disk);
	}

	COLOR = color;
	}
}