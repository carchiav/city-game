// Southern California ground: dry grass, coastal sage scrub, red-brown soil, sandstone or granite, pale beaches.
// Included by env_ground.gdshaderinc, which has the textures and g_tex / g_nrm.

// Rounded granite boulders, one per grid cell. They are painted, so they fade where the camera comes close enough to see that. Adds colour, darkens the ground beside them and bends the normal.
void boulders(vec2 p, float size, float amount, float px, inout vec3 col, inout vec3 n) {
	float fade = (1.0 - smoothstep(size * 0.10, size * 0.30, px)) * mix(0.30, 1.0, smoothstep(0.010, 0.055, px));
	if (fade <= 0.0) { return; }
	vec2 q = p / size, c = floor(q), f = q - c;
	ivec2 at = ivec2(c); float h = gc_cell(at + int(size * 37.0)), k = gc_cell(at * 3 + 911); // in whole numbers, see gc_cell
	if (h > amount) { return; }
	vec2 d = f - 0.5 - (vec2(k, gc_cell(at * 5 + 3170)) - 0.5) * 0.34;
	float turn = k * 6.28; d = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * d;
	d.x *= 1.0 + 0.5 * h / amount;
	float ang = atan(d.y, d.x), r = (0.13 + 0.20 * k * k) * (1.0 + 0.15 * sin(ang * 3.0 + h * 40.0) + 0.09 * sin(ang * 5.0 + k * 50.0)), t = length(d) / r;
	col *= mix(1.0, 0.66, fade * smoothstep(1.7, 0.90, t));
	if (t < 1.0) {
		float up = sqrt(1.0 - t * t);
		vec2 e = vec2(cos(turn) * d.x + sin(turn) * d.y, -sin(turn) * d.x + cos(turn) * d.y);   // back to world axes
		vec3 bn = normalize(vec3(e.x / r, 0.35 + up, e.y / r));
		// weathered granite: mottled, with a joint or two, darker towards the ground
		float grain = gc_noise(p * 5.3) * 0.35 + gc_noise(p * 1.7) * 0.40 + gc_noise(p * 14.0) * 0.25, w = fade * smoothstep(1.0, 0.90, t);
		float joint = smoothstep(0.05, 0.0, abs(d.x / r + 0.25 * sin(d.y / r * 3.0) - k + 0.5)) * step(0.5, h / amount);
		col = mix(col, mix(vec3(0.135, 0.118, 0.096), vec3(0.262, 0.233, 0.192), smoothstep(0.25, 0.75, grain)) * (0.42 + 0.63 * up) * (1.0 - 0.55 * joint), w);
		n = normalize(mix(n, bn, w * 0.9));
	}
}

void ground_dry(vec3 wp, inout vec3 n, float cavity, float cover, out vec3 albedo, out float rough) {
	vec2 p = wp.xz, dx = dFdx(p), dy = dFdy(p);
	float dist = distance(wp, env_cam);
	float close = 1.0 - smoothstep(70.0, 190.0, dist);
	float detail = 1.0 - smoothstep(500.0, 900.0, dist);        // beyond this the fine textures have blurred to their average
	float slope = length(n.xz) / max(n.y, 0.05);
	float north = smoothstep(0.25, 0.85, 0.5 - 0.9 * n.z);      // slopes that face north (-z) stay moister
	float real = step(0.5, real_box.w);     // the real San Diego: chaparral covers the sides of its canyons, only cliffs are bare

	vec4 a = texture(meadow_tex, p * 0.00667);
	vec4 b = texture(meadow_tex, vec2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 0.00091 + 0.37);
	vec2 c = texture(meadow_tex, vec2(p.x * 0.3 - p.y * 0.954, p.x * 0.954 + p.y * 0.3) * 0.000163 + 0.11).ga;
	float far = smoothstep(400.0, 2500.0, dist);
	float patchy = dot(vec3(a.g, b.g, c.x), mix(vec3(0.34, 0.36, 0.30), vec3(0.12, 0.33, 0.55), far));
	float clump = mix(a.r * 0.60 + b.r * 0.40, b.r * 0.6 + 0.2, smoothstep(700.0, 2200.0, dist));

	float farther = smoothstep(2500.0, 7000.0, dist);           // hide the repeat of the masks towards the horizon
	patchy = mix(patchy, c.x * 0.5 + 0.25, farther * 0.7);
	clump = mix(clump, 0.5, farther * 0.8);

	// annual grass, gone to straw since spring: gold, bleached and olive patches
	float blade = 0.5, gm = 0.5, stones = 0.5;
	vec2 bump = vec2(0.0);
	mat2 rot = mat2(vec2(0.819, 0.574), vec2(-0.574, 0.819));
	vec2 pr = rot * p * 0.43, rx = rot * dx * 0.43, ry = rot * dy * 0.43;
	if (detail > 0.01) {
		float da = g_tex(0.0, p * 0.58, dx * 0.58, dy * 0.58).a, db = g_tex(1.0, pr, rx, ry).a;
		gm = smoothstep(0.32, 0.68, a.g + (db - da) * 0.3);
		blade = mix(0.5, mix(da, db, gm), detail);
		stones = mix(0.5, g_tex(2.0, p * 0.23, dx * 0.23, dy * 0.23).a, detail);
	}
	float pale = mix(a.g * 0.5 + b.r * 0.5, b.r * 0.35 + b.g * 0.30 + c.x * 0.35, smoothstep(500.0, 1800.0, dist));
	vec3 col = mix(vec3(0.205, 0.153, 0.074), vec3(0.268, 0.214, 0.122), smoothstep(0.35, 0.80, pale));
	col = mix(col, vec3(0.112, 0.114, 0.050), smoothstep(0.34, 0.72, patchy) * 0.85);
	col *= (0.44 + 1.12 * blade) * (0.72 + 0.56 * clump);
	// knee-high tufts: half a metre close by, 2 to 4 m patches of older growth from farther away
	float close_up = 1.0 - smoothstep(60.0, 260.0, dist), tuft = a.b;
	if (close_up > 0.01) {
		vec4 fine = texture(meadow_tex, vec2(p.x * 0.7 + p.y * 0.714, p.y * 0.7 - p.x * 0.714) * 0.0310);
		tuft = mix(a.b, fine.r * 0.75 + fine.b * 0.25, close_up);
	}
	col *= 1.0 - mix(0.26, 0.36, close_up) * smoothstep(0.45, 1.0, tuft * 0.75 + blade * 0.35) * mix(0.3, 1.0, detail);
	rough = 0.94;
	if (close > 0.01) { bump = mix(g_nrm(0.0, p * 0.58, dx * 0.58, dy * 0.58), g_nrm(1.0, pr, rx, ry), gm) * 0.8; }

	// thin, stony soil between the tufts and on worn spots; redder where the slope has been cut
	float k = slope + (a.a - 0.5) * 0.22 + (b.a - 0.5) * 0.12;
	vec3 soil = mix(vec3(0.255, 0.180, 0.108), vec3(0.215, 0.118, 0.067), smoothstep(0.45, 0.85, b.a * 0.5 + a.g * 0.25 + slope * 0.35)) * (0.50 + 1.0 * stones);
	float bare = max(smoothstep(0.28, 0.66, k) * 0.72, smoothstep(0.62, 0.95, a.a * 0.55 + b.g * 0.45) * 0.45) * mix(1.0, 0.50, north) * (1.0 - 0.60 * real);
	float w = smoothstep(0.0, 1.0, clamp(bare * 1.4 - 0.25 + (stones - 0.5) * 0.7 + (clump - 0.5) * 0.3, 0.0, 1.0));
	col = mix(col, soil, w);
	if (close > 0.01 && w > 0.01) { bump = mix(bump, g_nrm(2.0, p * 0.23, dx * 0.23, dy * 0.23), w); }

	// canyon floors and the banks of rivers stay green
	float low = 1.0 - smoothstep(2.6, 5.5, wp.y);
	float creek = max(smoothstep(0.66, 0.90, cavity) * (1.0 - smoothstep(0.12, 0.30, slope)), low * 0.55 * smoothstep(0.3, 0.6, a.g + 0.2) * (1.0 - smoothstep(0.10, 0.25, slope))) * (0.45 + 0.55 * a.r);
	col = mix(col, vec3(0.088, 0.096, 0.036) * (0.45 + 1.1 * blade) * (0.7 + 0.6 * clump), creek * 0.80);

	// sage scrub: real shrubs stand here too, this fills the gaps between them. The masks are ranked, so "scrub" is the share covered.
	float scrub = smoothstep(0.08, 0.26, slope) * (0.42 + 0.46 * north + 0.30 * real * (1.0 - north)) * smoothstep(0.00, 0.50, b.g * 0.45 + a.g * 0.55 + north * 0.15);
	scrub = max(min(scrub, 0.74 + 0.06 * real), 0.34 * smoothstep(0.58, 0.90, b.g * 0.6 + a.g * 0.4)) * (1.0 - smoothstep(0.66 + 0.40 * real, 0.95 + 0.45 * real, slope)) * smoothstep(2.4, 4.0, wp.y);
	if (scrub > 0.01) {
		// bushes of 2 to 4 m seen from the air, knee-high tufts of half a metre seen from close by
		float cut = 1.0 - scrub;
		float big = max(texture(meadow_tex, vec2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) * 0.0033).b, a.b * 0.94);
		float m = mix(big, tuft * 0.55 + big * 0.22 + blade * 0.26, close_up);
		float soft = mix(mix(0.26, 0.22, close_up), 0.5, smoothstep(180.0, 900.0, dist));   // soft rims, or the masks show as blots from the air
		float s = mix(smoothstep(cut - soft, cut + soft, m), scrub, smoothstep(500.0, 1500.0, dist));
		vec3 leaf = mix(vec3(0.112, 0.113, 0.071), vec3(0.052, 0.061, 0.029), smoothstep(0.35, 0.65, b.r * 0.5 + a.r * 0.3 + north * 0.25));
		leaf *= (0.60 + 0.70 * smoothstep(cut - 0.05, 1.0, m)) * (0.50 + 1.0 * blade);
		col = mix(col * (1.0 - 0.30 * s), leaf, s * mix(0.92, 0.45 + 0.30 * smoothstep(0.08, 0.25, slope), close_up));
	}
	col = mix(col, vec3(0.088, 0.067, 0.040) * (0.40 + 0.6 * clump + 0.5 * blade), cover * 0.55);      // leaf litter

	// steep faces: banded sandstone near the coast, granite inland
	float rock = smoothstep(0.70 + 0.30 * real, 1.02 + 0.36 * real, k + (0.5 - north) * 0.10);
	if (rock > 0.01) {
		vec3 t = pow(abs(n), vec3(4.0)); t /= t.x + t.y + t.z;
		float s = mix(0.021, 0.085, 1.0 - smoothstep(150.0, 600.0, dist)), grain = 0.5;
		vec3 q = wp * s, qx = dFdx(wp) * s, qy = dFdy(wp) * s;
		if (dist < 2500.0) { grain = g_tex(3.0, q.zy, qx.zy, qy.zy).a * t.x + g_tex(3.0, q.xy, qx.xy, qy.xy).a * t.z + g_tex(3.0, q.xz, qx.xz, qy.xz).a * t.y; }
		float band = gc_noise(vec2(wp.y * 0.42 + a.g * 1.2, b.g * 7.0)) * 0.6 + gc_noise(vec2(wp.y * 1.7 + a.r, 3.0)) * 0.4;
		band = mix(band, gc_noise(vec2(p.y * 0.09 + b.g * 5.0, wp.y * 0.02)), 0.35 * env_region.z);     // rain has streaked the sea cliffs
		vec3 stone = mix(vec3(0.255, 0.188, 0.118), vec3(0.385, 0.322, 0.226), band);
		stone = mix(stone, vec3(0.235, 0.142, 0.086), smoothstep(0.62, 0.80, b.a) * 0.5);
		stone = mix(stone, vec3(0.300, 0.262, 0.210), env_region.y) * (0.40 + 1.20 * grain) * (0.75 + 0.5 * clump);
		float edge = smoothstep(0.0, 1.0, clamp(rock * 1.7 - 0.35 + (grain - 0.5) * 0.9, 0.0, 1.0));
		col = mix(col, stone, edge);
		rough = mix(rough, 0.86, edge);
		if (close > 0.01) { bump = mix(bump, g_nrm(3.0, q.xz + q.yy, qx.xz + qx.yy, qy.xz + qy.yy) * 1.3, edge); }
	}
	if (env_region.y > 0.5 && slope > 0.10 && dist < 3500.0) {
		float px = max(length(dx), length(dy)), amount = smoothstep(0.12, 0.34, slope) * smoothstep(0.38, 0.66, b.r * 0.55 + a.g * 0.45);
		boulders(p, 2.7, 0.55 * amount, px, col, n);
		boulders(p + 71.0, 6.1, 0.55 * amount, px, col, n);
		boulders(p + 13.0, 13.7, 0.42 * amount, px, col, n);
	}

	// beach and river sand, pale when dry
	float h = wp.y + (a.a - 0.5) * 0.45 + (a.r - 0.5) * 0.20, top = env_region.z > 0.5 ? 2.05 : env_region.y > 0.5 ? 1.30 : 0.55;   // beach, wash, river bank
	float sand = (1.0 - smoothstep(top, top + 0.45, h)) * (1.0 - smoothstep(0.15, 0.27, slope) * smoothstep(-0.2, 0.3, wp.y));
	if (sand > 0.01) {
		float g = g_tex(4.0, p * 0.31, dx * 0.31, dy * 0.31).a;
		vec3 s = mix(vec3(0.285, 0.238, 0.166), vec3(0.430, 0.352, 0.240), env_region.z) * (0.50 + 1.0 * g) * (0.80 + 0.34 * clump);
		s = mix(s, vec3(0.150, 0.142, 0.095) * (0.7 + 0.6 * a.r), smoothstep(-1.5, -6.0, wp.y));
		s *= mix(vec3(0.48, 0.47, 0.48), vec3(1.0), smoothstep(0.10, 0.75, wp.y + (a.r - 0.5) * 0.30));   // wet strip
		float e = smoothstep(0.0, 1.0, clamp(sand * 1.8 - 0.4 + (g - 0.5) * 0.6, 0.0, 1.0));
		col = mix(col, s, e);
		bump *= 1.0 - 0.6 * e;
		rough = mix(rough, mix(0.38, 0.95, smoothstep(0.05, 0.70, wp.y)), e);
	}
	col *= mix(1.12, 0.78, cavity);
	n = normalize(n + vec3(bump.x, 0.0, -bump.y) * close);
	albedo = mix(col, vec3(0.62), 0.85 * data_view);
}