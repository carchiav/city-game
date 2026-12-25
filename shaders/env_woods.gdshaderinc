// Woods where no real trees are drawn, painted on the ground: beyond the last trees outside the city's land. Included after env_ground.gdshaderinc.
uniform sampler2D wood_tex : filter_linear, repeat_disable;   // R share of 8 m spots with a tree, G metres to the city's land / 1024, B share of firs (FarLand.Woods)
uniform vec4 wood_box;                                        // its corner and size in metres
uniform float wood_from = 0.0;                                // metres outside where the last real tree stands. 0: nothing is painted

vec3 wood_hash(ivec2 c) {
	uvec2 q = uvec2(c + 65536); uint h = q.x * 0x85EBCA77u ^ q.y * 0xC2B2AE3Du; h ^= h >> 15u; h *= 0x2C1B3C6Du; h ^= h >> 12u; h *= 0x297A2D39u; h ^= h >> 15u;
	return vec3(float(h & 1023u), float((h >> 10u) & 1023u), float((h >> 20u) & 1023u)) / 1023.0;
}

// The share of the spots here with a painted tree, and the share of firs. Real trees thin out over the same metres (TreeView.Thin).
vec2 wood_here(vec2 xz) {
	if (wood_from <= 0.0) { return vec2(0.0); }
	vec3 m = textureLod(wood_tex, (xz - wood_box.xy) / wood_box.zw, 0.0).rgb;
	return vec2(m.r * smoothstep(wood_from * 0.55, wood_from, m.g * 1024.0), m.b);
}

// Paints them. One crown on every 8 m spot that has a tree while they are big enough to see, else their mean colour.
// The crowns are looked up at several heights along the view, more of them from low down, so they stand up and hide what is behind them.
void wood_paint(vec3 wp, vec2 wood, inout vec3 n, inout vec3 col, inout float rough, inout float ao) {
	if (wood.x < 0.004) { return; }
	float dry = env_region.x; vec2 p = wp.xz * 0.125; float px = sqrt(length(dFdx(p)) * length(dFdy(p)));
	float grain = texture(meadow_tex, wp.xz * 0.0047 + 0.2).g * 0.55 + texture(meadow_tex, vec2(wp.z, -wp.x) * 0.0131).r * 0.45 - 0.5;      // thicker and thinner spots
	p += 0.32 * sin(p.yx * vec2(0.83, 0.71) + vec2(0.0, 2.0));                                          // no rows
	vec3 v = normalize(env_cam - wp); float flat_on = length(v.xz), low = flat_on / max(v.y, 0.06);     // from low down trees hide more of the ground
	float part = clamp(wood.x * (1.0 + 3.0 * grain), 0.0, 0.95), share = 1.0 - pow(1.0 - part, 1.0 + 1.1 * min(low, 4.0));
	vec3 fir = vec3(0.034, 0.058, 0.026), leaf = vec3(0.048, 0.088, 0.020), oak = vec3(0.048, 0.062, 0.026);
	float fine = 1.0 - smoothstep(0.30, 0.80, px), all = clamp(share * mix(mix(1.35, 0.85, wood.y), 1.30, dry), 0.0, 0.97); vec3 mean = mix(mix(leaf, fir, wood.y), oak, dry) * (1.0 + 1.6 * grain); float hit = all;
	vec3 c = mean, dome = n;
	if (fine > 0.0) {
		float up = 0.0; vec3 cc = mean; vec2 rise = v.xz / max(flat_on, 0.001) * min(low, 5.0) * mix(1.5, 1.1, dry); int most = clamp(int(length(rise) * 1.3) + 2, 3, 7);
		for (int l = 0; l < most && up == 0.0; l++) {
			float at = 0.92 - 0.72 * float(l) / float(most - 1); vec2 s = p + rise * at, o = floor(s - 0.5);
			for (int j = 0; j < 2; j++) { for (int i = 0; i < 2; i++) {
				vec2 q = o + vec2(float(i), float(j)); vec3 h = wood_hash(ivec2(q)); if (h.z >= part) { continue; }
				float k = fract(h.x * 17.0 + h.y * 5.0), pine = (1.0 - dry) * step(fract(h.z * 91.0 + h.x), wood.y), high = at / mix(0.72, 1.0, fract(k * 7.0)), b = (high - 0.56) / 0.44; if (high >= 1.0) { continue; }
				float r = max(mix(0.62 * sqrt(max(1.0 - b * b, 0.0)), 0.50 * (1.08 - high), pine) * mix(0.80, 1.04, k), 0.02);
				vec2 d = (s - q - 0.5 - (h.xy - 0.5) * 0.7) / r; float e = 1.0 - dot(d, d); if (e <= up) { continue; }
				up = e; dome = normalize(vec3(d.x, 0.35 + at, d.y)); cc = mix(mix(leaf, fir, pine), oak, dry) * mix(0.75, 1.30, fract(h.y * 13.0 + h.x * 7.0)) * mix(0.50, 1.25, high) * mix(0.80, 1.05, e);
			} }
		}
		float one = smoothstep(0.0, 0.15, up); c = mix(mean, cc, fine); hit = mix(all, one, fine); dome = normalize(mix(n, dome, fine));
	}
	col *= 1.0 - 0.35 * share; col = mix(col, mix(c, vec3(0.60), 0.85 * data_view), hit); n = normalize(mix(n, dome, hit * 0.85)); rough = mix(rough, 0.93, hit); ao *= mix(1.0, 0.80, max(hit, share * 0.6));
}
