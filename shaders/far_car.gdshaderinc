// Traffic far from the camera: every car knows its road and its lane, and the graphics card moves it along. Written by src/Life/FarCars.cs.
// The instance matrix holds no matrix: row 0 start x, start z, direction, bend per metre; row 1 height at 0, 1/3, 2/3 and 3/3 of the road;
// row 2 length, metres to the right, speed, place at time 0. INSTANCE_CUSTOM: standing queue at the end, place in that queue (-1 drives), width, vehicle length.
uniform float clock = 0.0;
uniform vec3 near_at = vec3(0.0); // x, z and radius of the part of town where real cars are drawn
uniform vec3 near_fast = vec3(0.0); // the same for freeways and ramps
global uniform float data_view;

// street: 1 on a street, 0 on a freeway or a ramp (the alpha of the instance color).
bool far_car(mat4 m, vec4 q, float street, out vec3 p, out vec3 dir) {
	vec3 near = street > 0.5 ? near_at : near_fast;
	vec4 a = vec4(m[0].x, m[1].x, m[2].x, m[3].x), h = vec4(m[0].y, m[1].y, m[2].y, m[3].y), c = vec4(m[0].z, m[1].z, m[2].z, m[3].z);
	float s = q.y < 0.0 ? fract(c.w + clock * c.z / c.x) * c.x : c.x - 5.0 - (q.y - fract(clock * 0.11 + c.w)) * 7.2;
	float half_turn = a.w * s * 0.5, chord = abs(half_turn) < 1e-4 ? s : s * sin(half_turn) / half_turn;
	vec2 g = a.xy + vec2(cos(a.z + half_turn), sin(a.z + half_turn)) * chord, d = vec2(cos(a.z + a.w * s), sin(a.z + a.w * s)); g += vec2(-d.y, d.x) * c.y;
	float u = clamp(s / c.x, 0.0, 1.0) * 3.0, y = u < 1.0 ? mix(h.x, h.y, u) : u < 2.0 ? mix(h.y, h.z, u - 1.0) : mix(h.z, h.w, u - 2.0);
	p = vec3(g.x, y, g.y); dir = vec3(d.x, 0.0, d.y);
	return s > 0.0 && (q.y >= 0.0 || s < c.x - q.x) && distance(g, near.xy) > near.z && data_view < 0.5;
}