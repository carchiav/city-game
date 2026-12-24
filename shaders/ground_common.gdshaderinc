// Shared by the terrain and by lot lawns so grass matches across the seam.
// Returns a multiplier for the grass albedo at a world position (large soft patches of lighter, darker and drier grass).
float gc_hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float gc_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(gc_hash(i), gc_hash(i + vec2(1, 0)), f.x), mix(gc_hash(i + vec2(0, 1)), gc_hash(i + vec2(1, 1)), f.x), f.y);
}
vec3 grass_macro_tint(vec2 xz) {
	float a = gc_noise(xz * 0.0061) * 0.6 + gc_noise(xz * 0.023) * 0.3 + gc_noise(xz * 0.11) * 0.1;
	return mix(vec3(0.80, 0.92, 0.70), vec3(1.12, 1.06, 0.86), a);
}
