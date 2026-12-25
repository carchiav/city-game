shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_lambert, specular_schlick_ggx, ambient_light_disabled, shadows_disabled;
#include "env_common.gdshaderinc"
#include "ground_common.gdshaderinc"

uniform sampler2DArray height_tex : filter_nearest, repeat_disable;
uniform sampler2D ripple_tex : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 shallow_col : source_color = vec3(0.23, 0.40, 0.36);
uniform vec3 deep_col : source_color = vec3(0.050, 0.170, 0.205);
uniform sampler2D far_tex : filter_linear, repeat_disable;   // the bed beyond the map: far_box holds its corner and its size
uniform vec4 far_box;
uniform float detail = 1.0;         // 0 on Low: fewer ripple layers

varying vec3 v_world;

// Bed height with bilinear filtering by hand (R32F textures cannot be filtered on every GPU).
float bed_at(vec2 xz) {
	vec3 t = env_tile_uv(xz);
	vec2 p = t.xy * (map_dims.y + 3.0) - 0.5, i = floor(p), f = p - i;
	ivec3 c = ivec3(ivec2(i), int(t.z + 0.5));
	float a = texelFetch(height_tex, c, 0).r, b = texelFetch(height_tex, c + ivec3(1, 0, 0), 0).r;
	float d = texelFetch(height_tex, c + ivec3(0, 1, 0), 0).r, e = texelFetch(height_tex, c + ivec3(1, 1, 0), 0).r;
	return mix(mix(a, b, f.x), mix(d, e, f.x), f.y);
}

void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = v_world.xz;
	float depth = -bed_at(p);
	vec2 o = max(max(-p, p - map_dims.x), vec2(0.0));
	float out_by = max(o.x, o.y);
	if (depth <= 0.0 && out_by < map_dims.w) { discard; }      // before the bed is only guessed: distant ground steps back in depth and would let the water show
	if (out_by > 0.0) { vec2 u = (p - far_box.xy) / far_box.zw; float bed = u == clamp(u, vec2(0.0), vec2(1.0)) ? (1.0 - texture(far_tex, u).r) * 40.0 - 1.0 : 14.0; depth = mix(depth, max(bed, 0.5), smoothstep(map_dims.w * 0.6, map_dims.w * 0.95, out_by)); }   // out there the land itself hides the water
	if (depth <= 0.0) { discard; }

	vec3 to_cam = env_cam - v_world;
	float dist = length(to_cam);
	vec3 v = to_cam / dist;

	// ripples: broad and fine layers drifting in different directions, calmer lanes from slow noise
	float t = env_time;
	vec2 r1 = texture(ripple_tex, vec2(p.x * 0.94 + p.y * 0.34, p.y * 0.94 - p.x * 0.34) * 0.0293 + vec2(t * 0.011, t * 0.006)).rg * 2.0 - 1.0;
	vec2 r2 = texture(ripple_tex, vec2(p.x * 0.56 - p.y * 0.83, p.x * 0.83 + p.y * 0.56) * 0.0117 + vec2(-t * 0.0042, t * 0.0030)).rg * 2.0 - 1.0;
	vec2 rip = r1 * 0.75 + r2 * 0.55;
	if (detail > 0.5 && dist < 260.0) {
		vec2 r3 = texture(ripple_tex, vec2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 0.143 + vec2(-t * 0.035, t * 0.028)).rg * 2.0 - 1.0;
		rip += r3 * 0.5 * (1.0 - smoothstep(60.0, 260.0, dist));
	}
	float lanes = gc_noise(p * 0.0052 + t * 0.004) * 0.65 + gc_noise(p * 0.019 - t * 0.006) * 0.35;
	float calm = smoothstep(0.25, 0.7, lanes);
	float sheltered = smoothstep(0.1, 3.5, depth);
	rip *= mix(0.05, 0.15, calm) * mix(0.45, 1.0, sheltered) * mix(1.0, 0.55, smoothstep(250.0, 1800.0, dist)) * clamp(0.30 + v.y * 1.7, 0.30, 1.0);
	vec3 n = normalize(vec3(rip.x, 1.0, rip.y));

	float nv = max(dot(n, v), 0.0);
	float fres = 0.02 + 0.98 * pow(1.0 - max(nv, 0.06), 5.0);
	vec3 rd = reflect(-v, n); rd.y = abs(rd.y) + 0.03;
	vec3 refl = env_sky(normalize(rd));

	// light absorbed on the way to the bed and back
	float path = depth * (1.0 + 0.6 / max(v.y, 0.25));
	float body = 1.0 - exp(-path * 0.42);
	vec3 water = mix(shallow_col, deep_col, 1.0 - exp(-depth * 0.38));
	water *= 0.92 + 0.16 * lanes;

	// thin broken foam that breathes with the swell
	float foam = 0.0;
	if (depth < 1.1) {
		float lace = gc_noise(p * 0.9 + r2 * 2.0) * 0.6 + gc_noise(p * 2.7 - t * 0.12) * 0.4;
		float lap = 0.5 + 0.5 * sin(t * 0.7 + gc_noise(p * 0.05) * 9.0 - depth * 5.0);
		foam = smoothstep(0.30 + 0.25 * lap, 0.0, depth) * smoothstep(0.30, 0.62, lace) * 0.75;
		foam += smoothstep(0.16, 0.0, abs(depth - 0.45 - 0.2 * lap)) * smoothstep(0.52, 0.75, lace) * 0.35;
	}

	// breakers on an open coast: lines that follow the depth and roll in, broken up along the shore
	if (env_region.z > 0.5 && depth < 3.4) {
		float open = smoothstep(5.3, 6.4, -bed_at(p - vec2(400.0, 0.0)));      // deeper than any bay
		if (open > 0.0) {
			float ph = depth * 1.15 + t * 0.13 + gc_noise(p * 0.0045) * 1.6, id = floor(ph), w = ph - id;
			float part = smoothstep(0.30, 0.55, gc_noise(vec2(p.y * 0.010 + id * 17.3, id * 3.1)));
			float lace = gc_noise(p * 0.55 + r2 * 2.0) * 0.55 + gc_noise(p * 1.9 - vec2(t * 0.3, 0.0)) * 0.45;
			float roll = smoothstep(0.0, 0.035, w) * exp(-w * 9.0) * (0.75 + 0.35 * lace);
			float wash = exp(-w * 2.6) * smoothstep(0.42 + 0.3 * w, 0.72 + 0.3 * w, lace) * 0.8;
			foam = max(foam, clamp((roll * 1.25 + wash) * part, 0.0, 1.0) * open * smoothstep(3.3, 2.0, depth));
		}
	}

	float a = mix(body, 1.0, fres);
	float edge = smoothstep(0.0, 0.10, depth);
	vec3 light = env_sun_col * max(env_sun_dir.y, 0.0) * 0.75 + env_zenith * 0.65 + env_horizon * 0.18;
	vec3 c = water * light * (1.0 - fres) * body + refl * fres;
	c = c / max(a, 0.001);
	c = mix(c, vec3(0.86, 0.90, 0.90) * light, foam);
	a = max(a * edge, foam);
	ALBEDO = vec3(0.0);
	EMISSION = mix(c, vec3(0.42, 0.50, 0.56) * mix(1.0, 0.25, night), 0.7 * data_view);
	ALPHA = a;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	ROUGHNESS = mix(0.10, 0.26, smoothstep(100.0, 2500.0, dist));
	SPECULAR = 0.35 * edge * (1.0 - data_view);
}