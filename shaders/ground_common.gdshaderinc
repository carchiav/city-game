// Shared by the terrain and by lot lawns so grass matches across the seam.
// Returns a multiplier for the grass albedo at a world position (large soft patches of lighter, darker and drier grass).
float gc_hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
// A random number for a whole square. In whole numbers: gc_hash runs out of digits a few thousand metres from the corner of the map, and its squares came out in rows and blocks.
float gc_cell(ivec2 c) { uvec2 q = uvec2(c) * uvec2(1597334673u, 3812015801u); uint n = (q.x ^ q.y) * 1597334673u; n ^= n >> 15u; return float((n * 2654435761u) >> 8u) / 16777216.0; }
float gc_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	ivec2 k = ivec2(i); return mix(mix(gc_cell(k), gc_cell(k + ivec2(1, 0)), f.x), mix(gc_cell(k + ivec2(0, 1)), gc_cell(k + ivec2(1, 1)), f.x), f.y);
}
vec3 grass_macro_tint(vec2 xz) {
	float a = gc_noise(xz * 0.0061) * 0.6 + gc_noise(xz * 0.023) * 0.3 + gc_noise(xz * 0.11) * 0.1;
	return mix(vec3(0.80, 0.92, 0.70), vec3(1.12, 1.06, 0.86), a);
}
// Grass that people keep: thicker and thinner growth, lush spots and thirsty ones. g: the grass texture there. care: 1 watered and mown, 0 left to itself. px: metres in one pixel, small patches fade out before they could shimmer.
vec3 turf(vec3 g, vec2 p, float care, float dry, float px) {
	vec2 q = vec2(p.x * 0.788 + p.y * 0.616, p.y * 0.788 - p.x * 0.616); // every layer lies turned, so no squares show
	float a = gc_noise(p * 0.052 + 3.1), b = mix(gc_noise(q * 0.31 + 17.3), 0.5, smoothstep(0.6, 2.4, px)), c = 0.5;
	if (px < 0.6) c = mix(gc_noise(p * 0.93 + 5.7) * 0.6 + gc_noise(q * 2.3 + 1.9) * 0.4, 0.5, smoothstep(0.15, 0.6, px));
	g *= 0.72 + 0.56 * c;
	g *= mix(vec3(1.0), vec3(0.82, 0.82, 0.76), smoothstep(0.56, 0.22, b * 0.65 + c * 0.35)); g = mix(g, vec3(dot(g, vec3(0.3, 0.6, 0.1))), 0.10);
	float part = gc_noise(p * 0.0019 + 41.0); // parts of town with sprinklers, and parts that let it dry
	g *= mix(vec3(0.90, 1.02, 0.86), vec3(1.10, 0.98, 0.92), part);
	float thirst = smoothstep(mix(0.44, 0.60, care), mix(0.72, 0.95, care), a * 0.38 + b * 0.34 + c * 0.28 + (part - 0.45) * 0.35);
	return mix(g, dot(g, vec3(0.35, 0.60, 0.05)) * vec3(1.90, 1.55, 0.72), thirst * mix(0.35, 0.85, dry));
}
