// Burned ground: x how black it is (fades as it grows green again), y how much it burns right now. scar_box: corner, size in metres, 1 while there is any.
global uniform sampler2D scar_tex : repeat_disable, filter_linear;
global uniform vec4 scar_box;
vec2 scar_here(vec2 xz) {
	if (scar_box.w < 0.5) { return vec2(0.0); }
	vec2 u = (xz - scar_box.xy) / scar_box.z; if (u.x < 0.0 || u.y < 0.0 || u.x > 1.0 || u.y > 1.0) { return vec2(0.0); }
	return textureLod(scar_tex, u, 0.0).rg;
}
// Whole numbers, so that two neighbors always agree on the corner they share: the usual sine did not, far from the corner of the map.
float scar_dot(ivec2 i) { uint h = uint(i.x) * 374761393u + uint(i.y) * 668265263u; h = (h ^ (h >> 13u)) * 1274126177u; return float((h ^ (h >> 16u)) & 65535u) / 65535.0; }
float scar_noise(vec2 p) { ivec2 i = ivec2(floor(p)); vec2 f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(scar_dot(i), scar_dot(i + ivec2(1, 0)), f.x), mix(scar_dot(i + ivec2(0, 1)), scar_dot(i + ivec2(1, 1)), f.x), f.y); }