// Where the ground is: a patch of the grid reads its heights from a tiled texture. Shared by the living ground and the map.
#include "env_heights.gdshaderinc"

varying vec3 v_world;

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
	if (PROJECTION_MATRIX[3][3] == 0.0) { POSITION = ground_position(VIEW_MATRIX, PROJECTION_MATRIX, v_world, d); }
}