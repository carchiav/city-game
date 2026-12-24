// Road surface: asphalt, lane paint, pavements, kerbs, planting, bridge concrete and railings in one material.
// UV = (metres right of the centre line, metres along the road). UV2 = (surface id, data slot).
// CUSTOM0 = (road type, metres from the start of this stretch, metres to its end, flags).
#include "res://shaders/ground_common.gdshaderinc"

global uniform float night;
global uniform float data_view;
global uniform float dry_land;

uniform sampler2D asphalt_col : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D concrete_col : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_col : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_data : filter_nearest, repeat_disable; // 128 x 128: congestion, volume, highlight
uniform float traffic_view = 0.0;
#ifdef GHOST
uniform vec4 ghost_color : source_color = vec4(0.25, 0.65, 1.0, 0.75);
#endif

varying flat vec2 v_surf;
varying vec4 v_c;
varying vec3 v_w;

const float ASPH[7] = float[](4.8, 5.6, 5.6, 11.0, 7.3, 3.3, 1.5);
const float PARK[7] = float[](1.9, 2.2, 2.2, 2.4, 0.0, 0.0, 0.0);
const float LANEW[7] = float[](2.9, 3.4, 3.4, 3.3, 3.6, 3.8, 1.5);

void vertex() {
	v_surf = UV2;
	v_c = CUSTOM0;
	v_w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	TANGENT = vec3(1.0, 0.0, 0.0);
	BINORMAL = vec3(0.0, 0.0, 1.0);
}

// Anti-aliased stripe that thins out rather than shimmering when it gets smaller than a pixel.
float stripe(float x, float c, float hw, float fw) {
	float w = max(fw, 0.0001);
	return clamp((hw - abs(x - c)) / w + 0.5, 0.0, 1.0) * clamp(2.0 * hw / w, 0.0, 1.0);
}
float span(float x, float a, float b, float fw) { return stripe(x, (a + b) * 0.5, (b - a) * 0.5, fw); }
float dashes(float s, float on, float period, float fw) {
	float m = mod(s, period);
	float near = span(m, 0.0, on, fw);
	return mix(near, on / period, clamp(fw / period * 2.0 - 0.3, 0.0, 1.0));
}

// Straight arrow with an optional turn head. p.x across (right positive), p.y along the driving direction, metres.
float arrow(vec2 p, float turn) {
	float a = 0.0;
	if (turn == 0.0) {
		a = step(abs(p.x), 0.08) * step(0.0, p.y) * step(p.y, 2.4);
		a = max(a, step(2.2, p.y) * step(abs(p.x), (3.6 - p.y) * 0.32));
	} else {
		p.x *= turn;
		a = step(abs(p.x), 0.08) * step(0.0, p.y) * step(p.y, 2.0);
		a = max(a, step(-0.08, p.x) * step(p.x, 0.6) * step(abs(p.y - 1.92), 0.08));
		a = max(a, step(0.5, p.x) * step(abs(p.y - 1.92), (1.3 - p.x) * 0.55));
	}
	return a;
}

void paint(int t, float x, float s, float d0, float d1, int fl, out float white, out float yellow) {
	white = 0.0; yellow = 0.0;
	float fx = fwidth(x), fs = fwidth(s);
	float ax = abs(x), as = ASPH[t], pk = PARK[t], lw = LANEW[t];
	float ends = min(d0, d1);
	bool stopA = (fl & 1) != 0, stopB = (fl & 2) != 0;
	if (t == 0) {
		yellow = stripe(x, 0.0, 0.05, fx) * dashes(s, 3.0, 9.0, fs) * 0.8;
	} else if (t == 1) {
		yellow = max(stripe(x, -0.13, 0.05, fx), stripe(x, 0.13, 0.05, fx));
	} else if (t == 2) {
		white = stripe(x, 0.0, 0.055, fx) * (d1 < 22.0 && stopB ? 1.0 : dashes(s, 3.0, 10.0, fs));
	} else if (t == 3) {
		yellow = stripe(ax, 2.28, 0.055, fx);
		float solid = (x > 0.0 ? d1 : d0) < 24.0 ? 1.0 : 0.0;
		white = stripe(ax, 2.0 + lw, 0.055, fx) * max(solid, dashes(s, 3.0, 10.0, fs));
	} else if (t == 4) {
		white = max(stripe(ax, 1.8, 0.065, fx) * dashes(s, 3.5, 12.0, fs), stripe(x, 5.55, 0.08, fx));
		yellow = stripe(x, -5.55, 0.08, fx);
	} else {
		white = stripe(x, 2.05, 0.08, fx); yellow = stripe(x, -2.05, 0.08, fx);
	}
	if (pk > 0.0) {
		// Parking lane with a tick for every bay, kept clear of junctions.
		float keep = smoothstep(9.0, 9.4, ends);
		float ticks = stripe(mod(s + 3.0, 6.2), 3.1, 0.05, fs) * step(as - pk, ax);
		white = max(white, max(stripe(ax, as - pk, 0.045, fx) * 0.8, ticks * 0.75) * keep);
	}
	if (stopB) {
		float lo = t == 2 ? -(as - 0.4) : (t == 3 ? 2.4 : 0.25);
		white = max(white, step(lo, x) * step(x, as - 0.4) * span(d1, 0.5, 0.95, fwidth(d1)));
	}
	if (stopA) {
		float lo = t == 3 ? 2.4 : 0.25;
		white = max(white, step(lo, -x) * step(-x, as - 0.4) * span(d0, 0.5, 0.95, fwidth(d0)));
	}
	if (t == 3 || t == 2) {
		// Turn arrows before the stop line.
		bool fwd = t == 2 || x > 0.0; float d = fwd ? d1 : d0; float lx = fwd ? x : -x;
		if ((fwd ? stopB : stopA) && d > 5.0 && d < 9.4) {
			float inner = t == 2 ? -0.5 * lw : 2.0 + 0.5 * lw;
			float a = max(arrow(vec2(lx - inner, 9.0 - d), -1.0), arrow(vec2(lx - inner - lw, 9.0 - d), 0.0));
			white = max(white, a);
		}
	}
}

vec3 heat(float v) {
	vec3 a = vec3(0.13, 0.72, 0.33), b = vec3(0.98, 0.80, 0.15), c = vec3(0.93, 0.18, 0.12), d = vec3(0.45, 0.02, 0.08);
	return v < 0.6 ? mix(a, b, v / 0.6) : v < 1.0 ? mix(b, c, (v - 0.6) / 0.4) : mix(c, d, clamp(v - 1.0, 0.0, 1.0));
}

void fragment() {
	int surf = int(v_surf.x + 0.5);
	int type = clamp(int(v_c.x + 0.5), 0, 6);
	int fl = int(v_c.w + 0.5);
	bool junction = (fl & 4) != 0;
	float x = UV.x, s = UV.y;
	vec2 w = v_w.xz;
	vec3 alb; float rough = 0.85, spec = 0.4; vec3 nrm = vec3(0.5, 0.5, 1.0); float nd = 0.0;
	float macro = gc_noise(w * 0.05) * 0.6 + gc_noise(w * 0.31) * 0.4;

	if (surf == 0 || surf == 1 || surf == 7) {
		vec3 tex = texture(asphalt_col, w * 0.21).rgb;
		float g = dot(tex, vec3(0.333));
		float age = type == 0 ? 1.18 : (type >= 4 ? 0.86 : 1.0);
		alb = mix(vec3(g), tex, 0.4) * vec3(0.98, 0.97, 0.96) * age * mix(0.82, 1.12, macro);
		nrm = texture(asphalt_nrm, w * 0.21).rgb; nd = 0.7;
		rough = 0.88;
		// Tar seams and patches.
		float seam = smoothstep(0.035, 0.0, abs(gc_noise(w * 0.17) - 0.5) * 0.35) * step(0.62, gc_noise(w * 0.031 + 7.0));
		alb *= 1.0 - seam * 0.35;
		if (surf == 0) {
			// Darker, smoother wheel tracks and an oil line in each lane.
			float lw = LANEW[type]; float inner = type == 3 ? 2.0 : (type == 4 || type == 2 ? 0.0 : 0.0);
			float lx = type == 4 || type == 5 ? mod(x + lw * 0.5, lw) - lw * 0.5 : mod(abs(x) - inner, lw) - lw * 0.5;
			float lanes = abs(x) < ASPH[type] - PARK[type] ? 1.0 : 0.0;
			float track = exp(-pow((abs(lx) - 0.78) / 0.28, 2.0)) * lanes;
			float oil = exp(-pow(lx / 0.3, 2.0)) * lanes;
			alb *= 1.0 - track * 0.13 - oil * 0.10 * (0.5 + 0.5 * macro);
			rough -= track * 0.12;
			float white, yellow; paint(type, x, s, v_c.y, v_c.z, fl, white, yellow);
			float wear = mix(0.72, 1.0, smoothstep(0.25, 0.6, gc_noise(w * 2.3) + 0.25 - track * 0.2));
			alb = mix(alb, vec3(0.66, 0.66, 0.64), white * wear * 0.92);
			alb = mix(alb, vec3(0.80, 0.55, 0.10), yellow * wear * 0.92);
			rough = mix(rough, 0.6, max(white, yellow) * wear);
		} else if (surf == 7) {
			float ww = v_c.x; float n = max(1.0, floor(ww / 1.05)); float p = fract(x / ww * n);
			float fw = fwidth(x / ww * n);
			float bar = mix(span(p, 0.22, 0.78, fw), 0.5, clamp(fw * 1.5 - 0.4, 0.0, 1.0));
			float wear = mix(0.7, 1.0, smoothstep(0.2, 0.6, gc_noise(w * 2.3) + 0.2));
			alb = mix(alb, vec3(0.66), bar * wear * 0.88); rough = 0.7;
		}
	} else if (surf == 2 || surf == 3 || surf == 5) {
		vec3 tex = texture(concrete_col, w * (surf == 5 ? 0.12 : 0.3) + vec2(v_w.y * 0.3, 0.0)).rgb;
		alb = tex * (surf == 2 ? vec3(0.60, 0.585, 0.555) : surf == 3 ? vec3(0.66, 0.655, 0.64) : vec3(0.62, 0.61, 0.59)) * mix(0.86, 1.06, macro);
		if (surf == 2) {
			float a = junction ? min(abs(mod(x, 1.6) - 0.8), abs(mod(s, 1.6) - 0.8)) : min(abs(mod(s, 1.6) - 0.8), 1.0);
			float fw = fwidth(junction ? x + s : s);
			float joint = smoothstep(0.025 + fw, 0.0, a) * clamp(0.05 / fw, 0.0, 1.0);
			alb *= 1.0 - joint * 0.45;
			float slab = junction ? gc_hash(floor(vec2(x, s) / 1.6 + 0.5)) : gc_hash(vec2(floor(s / 1.6 + 0.5), sign(x)));
			alb *= mix(0.93, 1.05, slab);
			alb *= 1.0 - 0.25 * smoothstep(0.62, 0.8, gc_noise(w * 1.7)) * smoothstep(0.5, 0.7, gc_noise(w * 0.4));
		} else if (surf == 5) {
			alb *= mix(0.72, 1.0, smoothstep(0.25, 0.7, gc_noise(vec2(s * 0.8 + x, v_w.y * 0.5))));
		}
		rough = 0.9;
	} else if (surf == 8) {
		// Foot paths: pale compacted gravel, trodden smoother down the middle.
		vec3 tex = texture(asphalt_col, w * 0.33).rgb; float g = dot(tex, vec3(0.333));
		float tread = junction ? 0.6 : exp(-x * x * 1.1);
		alb = (vec3(0.30, 0.262, 0.205) + (g - 0.12) * 0.9) * mix(0.84, 1.10, macro) * mix(0.90, 1.05, tread);
		nrm = texture(asphalt_nrm, w * 0.33).rgb; nd = 0.5; rough = 0.95; spec = 0.2;
	} else {
		alb = texture(grass_col, w * 0.35).rgb * grass_macro_tint(w) * 0.95 * mix(vec3(1.0), vec3(1.26, 0.90, 0.84), dry_land); rough = 0.95; spec = 0.15;
	}

	vec3 emit = vec3(0.0);
	if (surf != 5) {
		float pool;
		if (junction) pool = exp(-dot(vec2(x, s), vec2(x, s)) / 210.0) * 0.8;
		else if (type == 6) {
			vec2 r = vec2(x - 1.7, mod(s, 28.0) - 14.0); pool = exp(-dot(r, r) / 22.0);
		} else {
			float side = ASPH[type] - 1.2;
			vec2 r = vec2(x - side, abs(mod(s - 9.0 + 18.0, 36.0) - 18.0)), l = vec2(x + side, abs(mod(s - 27.0 + 18.0, 36.0) - 18.0));
			pool = exp(-dot(r, r) / 60.0) + exp(-dot(l, l) / 60.0);
		}
		emit = alb * vec3(1.0, 0.80, 0.55) * pool * night * 1.5;
	}

	if (v_surf.y >= 0.0) {
		int slot = int(v_surf.y + 0.5);
		vec4 rd = texelFetch(road_data, ivec2(slot % 128, slot / 128), 0);
		if (traffic_view > 0.0 && surf == 0) { vec3 c = heat(rd.r * 1.5); alb = mix(alb, c, 0.85 * traffic_view); emit = mix(emit, c * 0.35, traffic_view); }
		float hi = rd.b;
		alb = mix(alb, vec3(0.35, 0.75, 1.0), hi * 0.45); emit += vec3(0.08, 0.22, 0.35) * hi;
	}
	float dv = data_view * (1.0 - ((surf == 0) ? traffic_view : 0.0));
	alb = mix(alb, vec3(dot(alb, vec3(0.4)) * 0.4 + 0.5), 0.85 * dv); emit *= 1.0 - dv;

	ALBEDO = alb; ROUGHNESS = rough; SPECULAR = spec; EMISSION = emit;
	NORMAL_MAP = nrm; NORMAL_MAP_DEPTH = nd;
#ifdef GHOST
	float l = dot(alb, vec3(0.333));
	ALBEDO = mix(ghost_color.rgb * 0.5, vec3(1.0), smoothstep(0.42, 0.6, l) * 0.8);
	EMISSION = ghost_color.rgb * (0.35 + 0.6 * l);
	ALPHA = ghost_color.a;
#endif
}
