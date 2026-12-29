// How the ground looks: grass, dirt, rock, sand and the river bed. Used by the map and by the land around it.
#include "env_common.gdshaderinc"
#include "ground_common.gdshaderinc"

uniform sampler2DArray ground_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D meadow_tex : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2DArray ground_normal : repeat_enable, filter_linear_mipmap;

vec4 g_tex(float layer, vec2 uv, vec2 dx, vec2 dy) { return textureGrad(ground_albedo, vec3(uv, layer), dx, dy); }
vec2 g_nrm(float layer, vec2 uv, vec2 dx, vec2 dy) { return textureGrad(ground_normal, vec3(uv, layer), dx, dy).rg * 2.0 - 1.0; }

#include "env_ground_dry.gdshaderinc"
#include "env_real.gdshaderinc"

// Watered lawn and wide beaches over the dry ground of the real San Diego.
void ground_real(vec3 wp, vec3 n, float cover, inout vec3 albedo, inout float rough) {
	if (real_box.w < 0.5) { return; }
	vec2 p = wp.xz, dx = dFdx(p), dy = dFdy(p); float dist = distance(wp, env_cam), slope = length(n.xz) / max(n.y, 0.05);
	vec4 a = texture(meadow_tex, p * 0.00667); vec2 w = real_here(p, (a.r - 0.5) * 0.22);
	w.x *= smoothstep(0.35, 0.8, wp.y) * (1.0 - smoothstep(0.40, 0.65, slope)); w.y *= 1.0 - smoothstep(0.24, 0.46, slope);
	if (w.x > 0.01) {
		vec4 g = g_tex(0.0, p * 0.58, dx * 0.58, dy * 0.58); float b = texture(meadow_tex, vec2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 0.0021).g, blade = mix(0.5, g.a, 1.0 - smoothstep(400.0, 900.0, dist));
		vec3 c = mix(vec3(0.082, 0.132, 0.040), vec3(0.128, 0.166, 0.058), smoothstep(0.3, 0.75, a.g * 0.5 + b * 0.5)) * (0.62 + 0.76 * blade) * (0.84 + 0.32 * a.r);
		c = mix(c, vec3(0.088, 0.067, 0.040) * (0.5 + blade), cover * 0.35); albedo = mix(albedo, mix(c, vec3(0.62), 0.85 * data_view), w.x);
	}
	if (w.y > 0.01) {
		float g = mix(0.5, g_tex(4.0, p * 0.31, dx * 0.31, dy * 0.31).a, 1.0 - smoothstep(500.0, 1200.0, dist)); vec3 c = vec3(0.430, 0.352, 0.240) * (0.50 + 1.0 * g) * (0.86 + 0.22 * a.r);
		c = mix(c, vec3(0.150, 0.142, 0.095) * (0.7 + 0.6 * a.r), smoothstep(-1.5, -6.0, wp.y)); c *= mix(vec3(0.48, 0.47, 0.48), vec3(1.0), smoothstep(0.10, 0.75, wp.y + (a.r - 0.5) * 0.30));
		albedo = mix(albedo, mix(c, vec3(0.62), 0.85 * data_view), w.y); rough = mix(rough, mix(0.38, 0.95, smoothstep(0.05, 0.70, wp.y)), w.y);
	}
}

// n: smooth world normal (updated with small-scale bumps). cavity: 0 crest .. 1 hollow. cover: 0..1 shade under trees.
void ground_surface(vec3 wp, inout vec3 n, float cavity, float cover, out vec3 albedo, out float rough) {
	if (env_region.x > 0.5) { ground_dry(wp, n, cavity, cover, albedo, rough); ground_real(wp, n, cover, albedo, rough); return; }
	vec2 p = wp.xz, dx = dFdx(p), dy = dFdy(p);
	float dist = distance(wp, env_cam);
	float close = 1.0 - smoothstep(70.0, 190.0, dist);
	float slope = length(n.xz) / max(n.y, 0.05);

	// masks at three scales (repeats of 150 m, 1.1 km and 6 km), turned so the repeats never line up
	vec4 a = texture(meadow_tex, p * 0.00667);
	vec4 b = texture(meadow_tex, vec2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 0.00091 + 0.37);
	vec2 c = texture(meadow_tex, vec2(p.x * 0.3 - p.y * 0.954, p.x * 0.954 + p.y * 0.3) * 0.000163 + 0.11).ga;
	vec3 pw = mix(vec3(0.34, 0.36, 0.30), vec3(0.10, 0.30, 0.60), smoothstep(400.0, 2500.0, dist));
	// hollows stay moist and green, crests dry out
	float patchy = dot(vec3(a.g, b.g, c.x), pw) - (cavity - 0.5) * 0.6;
	float clump = mix(a.r * 0.60 + b.r * 0.40, b.r * 0.6 + 0.2, smoothstep(700.0, 2200.0, dist));

	// grass: two textures at different scales and angles, mixed in ragged patches
	mat2 rot = mat2(vec2(0.819, 0.574), vec2(-0.574, 0.819));
	vec4 ga = g_tex(0.0, p * 0.58, dx * 0.58, dy * 0.58);
	vec2 pr = rot * p * 0.43, rx = rot * dx * 0.43, ry = rot * dy * 0.43;
	vec4 gb = g_tex(1.0, pr, rx, ry);
	float gm = smoothstep(0.32, 0.68, patchy + (gb.a - ga.a) * 0.3);
	vec3 col = mix(ga.rgb * 1.10, gb.rgb, gm) * grass_macro_tint(p);
	col *= 0.70 + 0.60 * clump;                                                  // taller and shorter growth
	col *= 1.0 - 0.30 * smoothstep(0.72, 0.98, a.b) * (1.0 - gm * 0.4);          // dark tufts
	col = mix(col, col * vec3(1.34, 1.13, 0.92), smoothstep(0.54, 0.86, patchy) * mix(0.24, 0.38, smoothstep(200.0, 1800.0, dist)));   // dry, straw-coloured growth
	col = mix(col, col * vec3(0.72, 0.84, 0.74), smoothstep(0.55, 0.15, b.a * 0.5 + c.y * 0.5 - (cavity - 0.5) * 0.9) * 0.75);       // lush hollows
	rough = 0.93;
	vec2 bump = vec2(0.0);
	if (close > 0.01) { bump = mix(g_nrm(0.0, p * 0.58, dx * 0.58, dy * 0.58), g_nrm(1.0, pr, rx, ry), gm) * 0.75; }

	// forest floor
	col = mix(col, vec3(0.070, 0.060, 0.030) * (0.55 + 0.9 * clump), cover * 0.55);

	// bare earth on moderate slopes and in a few worn patches
	float k = slope + (a.a - 0.5) * 0.20 + (b.a - 0.5) * 0.10 + (cavity - 0.5) * 0.12;
	float dirt = smoothstep(0.26, 0.56, k) * 0.85;
	dirt = max(dirt, smoothstep(0.90, 1.0, a.a * 0.55 + b.g * 0.45) * 0.5 * (1.0 - cover));
	float rock = smoothstep(0.46, 0.74, k + smoothstep(170.0, 300.0, wp.y) * 0.16);
	if (dirt > 0.01 && rock < 0.99) {
		vec4 d = g_tex(2.0, p * 0.23, dx * 0.23, dy * 0.23);
		float w = smoothstep(0.0, 1.0, clamp(dirt * 1.35 - 0.2 + (d.a - 0.5) * 0.5 + (clump - 0.5) * 0.3, 0.0, 1.0)) * min(dirt * 2.0, 1.0);
		col = mix(col, d.rgb * mix(vec3(0.50, 0.50, 0.45), vec3(0.74, 0.70, 0.62), b.r), w * 0.9);
		if (close > 0.01) { bump = mix(bump, g_nrm(2.0, p * 0.23, dx * 0.23, dy * 0.23), w); }
	}
	if (rock > 0.01) {
		// triplanar: two upright planes and the top, fine near the camera and broad far away
		vec3 w = pow(abs(n), vec3(4.0)); w /= w.x + w.y + w.z;
		float s = mix(0.021, 0.085, 1.0 - smoothstep(150.0, 600.0, dist));
		vec3 q = wp * s, qx = dFdx(wp) * s, qy = dFdy(wp) * s;
		vec3 r = g_tex(3.0, q.zy, qx.zy, qy.zy).rgb * w.x + g_tex(3.0, q.xy, qx.xy, qy.xy).rgb * w.z;
		if (w.y > 0.02) { r += g_tex(3.0, q.xz, qx.xz, qy.xz).rgb * w.y; }
		float strata = gc_noise(vec2(wp.y * 0.16 + a.g * 3.0, b.g * 9.0));
		r *= mix(vec3(0.95, 0.90, 0.82), vec3(1.42, 1.32, 1.18), strata) * (0.65 + 0.7 * clump);
		float edge = smoothstep(0.0, 1.0, clamp(rock * 1.7 - 0.35 + (r.g - 0.18) * 1.2, 0.0, 1.0));
		col = mix(col, r, edge);
		rough = mix(rough, 0.82, edge);
		if (close > 0.01) { bump = mix(bump, g_nrm(3.0, q.xz + q.yy, qx.xz + qx.yy, qy.xz + qy.yy) * 1.3, edge); }
	}

	// shore: beaches in some places, grass down to the water in others
	float beach = mix(0.30, 1.45, smoothstep(0.30, 0.72, b.a));
	float h = wp.y + (a.a - 0.5) * 0.55 + (a.r - 0.5) * 0.25;
	float sand = (1.0 - smoothstep(beach * 0.62, beach, h)) * (1.0 - smoothstep(0.35, 0.6, slope));
	col *= mix(vec3(1.0), vec3(0.66, 0.78, 0.62), (1.0 - smoothstep(0.4, 2.4, h)) * 0.8);          // damp, lush edge
	if (sand > 0.01) {
		vec4 d = g_tex(4.0, p * 0.31, dx * 0.31, dy * 0.31);
		vec3 s = d.rgb * (0.72 + 0.46 * clump);
		s = mix(s, vec3(0.085, 0.090, 0.055) * (0.6 + 0.8 * a.r), smoothstep(-0.1, -2.2, wp.y));   // silt on the bed
		s *= mix(0.52, 1.0, smoothstep(0.03, 0.34, wp.y + (a.r - 0.5) * 0.25));                     // wet strip
		float w = smoothstep(0.0, 1.0, clamp(sand * 1.8 - 0.4 + (d.a - 0.5) * 0.5, 0.0, 1.0));
		col = mix(col, s, w);
		bump *= 1.0 - 0.6 * w;
		rough = mix(rough, mix(0.42, 0.95, smoothstep(0.03, 0.34, wp.y)), w);
	}
	col *= mix(1.16, 0.74, cavity);
	n = normalize(n + vec3(bump.x, 0.0, -bump.y) * close);
	albedo = mix(col, vec3(0.62), 0.85 * data_view);
}