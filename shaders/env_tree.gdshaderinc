// Shared by the tree meshes and the far impostors: per-tree colour, LOD fades, leaf lighting.
#include "env_common.gdshaderinc"
#include "dis_scar.gdshaderinc"

uniform float fade_in = 0.0;     // this LOD appears between fade_in * 0.86 and fade_in
uniform float fade_out = 1e6;    // and leaves between fade_out * 0.86 and fade_out

// r: random per tree. Mostly fresh greens, now and then a yellower or bluer one.
vec3 tree_tint(float r, float kind) {
	float a = fract(r * 7.13), b = fract(r * 13.7);
	if (kind > 7.5) {                                  // chaparral: grey sage, dark chamise, green toyon, rusty buckwheat
		vec3 s = r < 0.40 ? vec3(1.22, 1.20, 1.22) : r < 0.70 ? vec3(0.78, 0.80, 0.66) : r < 0.88 ? vec3(0.68, 0.90, 0.58) : vec3(1.42, 0.98, 0.72);
		return s * mix(0.80, 1.20, b);
	}
	if (kind > 6.5) { return mix(vec3(0.80, 0.86, 0.86), vec3(0.98, 0.92, 0.74), a) * mix(0.86, 1.16, b); }     // live oak
	if (kind > 5.5) { return mix(vec3(0.84, 0.97, 1.10), vec3(1.06, 1.02, 0.94), a) * mix(0.84, 1.18, b); }     // eucalyptus
	if (kind > 4.5) { return mix(vec3(0.92, 0.98, 0.98), vec3(1.12, 1.04, 0.84), a) * mix(0.88, 1.14, b); }     // palm
	vec3 t = mix(vec3(0.88, 0.97, 0.98), vec3(1.26, 1.10, 0.76), a * a) * mix(0.78, 1.22, b);
	return kind > 2.5 && kind < 3.5 ? mix(vec3(1.0), t, 0.55) : t;
}

// Streets of one part of town were planted together: deep green here, olive or fresh there.
vec3 grove_tint(vec2 xz) {
	vec2 p = xz * 0.0021, i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f); vec4 h = fract(sin(vec4(dot(i, vec2(12.9898, 78.233)), dot(i + vec2(1.0, 0.0), vec2(12.9898, 78.233)), dot(i + vec2(0.0, 1.0), vec2(12.9898, 78.233)), dot(i + vec2(1.0), vec2(12.9898, 78.233)))) * 4375.85);
	float a = mix(mix(h.x, h.y, f.x), mix(h.z, h.w, f.x), f.y); vec2 sc = scar_here(xz); return mix(mix(vec3(0.80, 0.93, 0.92), vec3(1.20, 1.07, 0.86), smoothstep(0.2, 0.8, a)), vec3(0.24, 0.15, 0.11), 0.95 * smoothstep(0.12, 0.7, sc.x));
}

// x: 0..1 share of pixels still to fill while appearing, y: 0..1 share already gone. Below zero = drop the tree.
vec2 lod_fade(float d) {
	float i = clamp((d - fade_in * 0.86) / max(fade_in * 0.14, 0.01), 0.0, 1.0);
	float o = clamp((d - fade_out * 0.86) / (fade_out * 0.14), 0.0, 1.0);
	return vec2(fade_in <= 0.0 ? 1.0 : i, o);
}

// Texture layers with bark: solid, not tinted, no light through them.
bool is_bark(float layer) { return (layer > 7.5 && layer < 9.5) || layer > 13.5; }

bool shadow_pass(mat4 proj) { return proj[3][3] > 0.5; }

// Light on foliage: soft wrap on the lit side and a glow when the sun shines through.
vec3 leaf_light(vec3 n, vec3 l, vec3 v, float att, vec3 col, float thin) {
	float nl = dot(n, l);
	float wrap = clamp((nl + 0.32) / 1.32, 0.0, 1.0); wrap *= mix(wrap, 1.0, 0.45);
	float through = pow(max(dot(v, -l), 0.0), 4.0) * 0.8 + 0.22 * clamp(0.6 - nl, 0.0, 1.0);
	float a = mix(0.20, 1.0, att);
	return (vec3(wrap) * a + vec3(1.05, 1.15, 0.45) * through * thin * mix(0.35, 1.0, att)) * col / PI;
}