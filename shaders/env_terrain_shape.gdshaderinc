// Where the ground is: a patch of the grid reads its heights from a tiled texture. Shared by the living ground and the map.
uniform sampler2DArray height_tex : filter_nearest, repeat_disable;
uniform float lod_range[6];

varying vec3 v_world;

float height_at(ivec2 i) {
	int q = int(map_dims.y), k = int(map_dims.z), w = int(map_dims.w * 0.25); i = clamp(i, ivec2(-w), ivec2(q * k + w));
	ivec2 t = clamp((i + q) / q - 1, ivec2(w > 0 ? -1 : 0), ivec2(w > 0 ? k : k - 1));
	return texelFetch(height_tex, ivec3(i - t * q + 1, env_layer(t, k)), 0).r;
}

void vertex() {
	float cell = MODEL_MATRIX[0].x;               // quad size of this patch in metres
	vec2 xz = MODEL_MATRIX[3].xz + VERTEX.xz * cell;
	ivec2 i = ivec2(round(xz * 0.25)), q = ivec2(round(VERTEX.xz));
	int s = int(cell * 0.25 + 0.5);
	float h = height_at(i);
	// near the end of its range a patch slides onto the shape of the next coarser one
	int lod = int(log2(float(s)) + 0.5);
	float d = distance(vec3(xz.x, h, xz.y), env_cam);
	float m = clamp((d / lod_range[lod] - 0.74) / 0.22, 0.0, 1.0);
	bvec2 odd = equal(q & ivec2(1), ivec2(1));
	if (m > 0.0 && (odd.x || odd.y)) {
		ivec2 e = odd.x && odd.y ? ivec2(s, -s) : odd.x ? ivec2(s, 0) : ivec2(0, s);
		h = mix(h, 0.5 * (height_at(i + e) + height_at(i - e)), m);
	}
	v_world = vec3(xz.x, h + VERTEX.y * cell, xz.y);
	VERTEX.y = v_world.y;                          // patches are only moved and scaled in x and z
	NORMAL = vec3(0.0, 1.0, 0.0);
	// far away the ground steps back a little in depth, so roads and houses never sink into a coarser patch
	if (PROJECTION_MATRIX[3][3] == 0.0) {
		vec4 v = VIEW_MATRIX * vec4(v_world, 1.0);
		POSITION = PROJECTION_MATRIX * v;
		vec4 b = PROJECTION_MATRIX * vec4(v.xy, v.z - smoothstep(350.0, 1400.0, d) * d * 0.004, 1.0);
		POSITION.z = b.z / b.w * POSITION.w;
	}
}