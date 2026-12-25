// The ground as it is drawn: heights out of a tiled texture, coarser with the distance. For the patches themselves and for whatever lies flat on them. Needs env_common.
uniform sampler2DArray height_tex : filter_nearest, repeat_disable;
uniform float lod_range[6];

float height_at(ivec2 i) {
	int q = int(map_dims.y), k = int(map_dims.z), w = int(map_dims.w * 0.25); i = clamp(i, ivec2(-w), ivec2(q * k + w));
	ivec2 t = clamp((i + q) / q - 1, ivec2(w > 0 ? -1 : 0), ivec2(w > 0 ? k : k - 1));
	return texelFetch(height_tex, ivec3(i - t * q + 1, env_layer(t, k)), 0).r;
}

// The ground with a point every s * 4 m, split into the same triangles as a patch.
float height_on(vec2 xz, int s) {
	vec2 p = xz * 0.25 / float(s), f = fract(p); ivec2 i = ivec2(floor(p)) * s;
	float b = height_at(i + ivec2(s, 0)), c = height_at(i + ivec2(0, s));
	if (f.x + f.y > 1.0) { float e = height_at(i + ivec2(s)); return e + (c - e) * (1.0 - f.x) + (b - e) * (1.0 - f.y); }
	float a = height_at(i); return a + (b - a) * f.x + (c - a) * f.y;
}

// How much higher the ground is drawn at this distance than it is.
float height_off(vec2 xz, float d) {
	if (d < lod_range[0] * 0.74) { return 0.0; }
	int l = 0; while (l < 5 && d > lod_range[l] * 0.96) { l++; }
	float m = clamp((d / lod_range[l] - 0.74) / 0.22, 0.0, 1.0), h = height_on(xz, 1 << l);
	if (m > 0.0 && l < 5) { h = mix(h, height_on(xz, 2 << l), m); }
	return h - height_on(xz, 1);
}

// Far away the ground steps back a little in depth, so roads and houses never sink into a coarser patch.
vec4 ground_position(mat4 view, mat4 proj, vec3 world, float d) {
	vec4 v = view * vec4(world, 1.0), at = proj * v;
	vec4 b = proj * vec4(v.xy, v.z - smoothstep(350.0, 1400.0, d) * d * 0.004, 1.0);
	at.z = b.z / b.w * at.w;
	return at;
}
