// Shared by the near and far vehicle shaders.
// INSTANCE_CUSTOM: x front wheel angle, y wheel roll angle, z lights + 32 highlight + 64 * random, w paint + 64 * kind.
// COLOR: r material, g ambient occlusion, b view (0 side, 1 top, 2 front, 3 rear), a extra (for the shell: mask range in mm). CUSTOM0: pivot, kind of motion.
uniform sampler2DArray mask_tex : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2DArray shape_tex : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D decal_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 paints[24];     // rgb, metallic share
uniform vec4 livery[14];     // second colour
uniform vec4 lamps[14];      // x: front indicator starts at this |x|, y: rear indicator |x| (inner limit), z: grille style, w: two-tone style
uniform vec4 cabin[14];      // seat row 1 z, seat row 2 z, seat top y, window bottom y
global uniform float data_view;
global uniform float night;

varying flat ivec4 v_id;     // material, view, kind, extra
varying flat int v_lights;
varying flat vec4 v_paint;
varying flat float v_seed;
varying vec3 v_obj;
varying float v_ao;
varying flat vec3 v_x; varying flat vec3 v_y; varying flat vec3 v_z;
varying flat vec3 v_cam; varying vec3 v_world;

// Reflections of the street: a broken skyline between the bright sky and the road. Returns how much of the reflection survives.
float skyline(vec3 wpos, vec3 r) {
	vec3 q = wpos + r * 24.0 / max(0.25, length(r.xz)); vec2 c = floor(q.xz / 9.0); float h = fract(sin(dot(c, vec2(12.9898, 78.233))) * 43758.5453);
	return mix(0.38, 1.0, smoothstep(-0.10, 0.12, r.y - 0.08 - 0.34 * h * h));
}

float hash1(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }

#ifdef FADE
varying flat float v_fade; // 0 solid, 1 gone; comes in steps of 8 on top of the wheel angle
#endif

void vertex() {
#ifdef FADE
	v_fade = floor(INSTANCE_CUSTOM.y / 8.0) / 15.0;
#endif
	vec3 pivot = CUSTOM0.xyz; int spin = int(CUSTOM0.w + 0.5);
	if (spin == 1 || spin == 2) {
		float a = mod(INSTANCE_CUSTOM.y, 8.0), c = cos(a), s = sin(a);
		vec3 p = VERTEX - pivot; p.yz = vec2(p.y * c - p.z * s, p.y * s + p.z * c); NORMAL.yz = vec2(NORMAL.y * c - NORMAL.z * s, NORMAL.y * s + NORMAL.z * c);
		if (spin == 1) { float t = INSTANCE_CUSTOM.x, ct = cos(t), st = sin(t); p.xz = vec2(p.x * ct + p.z * st, p.z * ct - p.x * st); NORMAL.xz = vec2(NORMAL.x * ct + NORMAL.z * st, NORMAL.z * ct - NORMAL.x * st); }
		VERTEX = p + pivot;
	}
	int bits = int(INSTANCE_CUSTOM.z + 0.5), pk = int(INSTANCE_CUSTOM.w + 0.5);
	v_lights = bits & 63; v_seed = float(bits >> 6) / 255.0;
	if (pk >= 1024) VERTEX -= NORMAL * 0.02; // slimmer shadow caster
	v_id = ivec4(int(COLOR.r * 255.0 + 0.5), int(COLOR.b * 255.0 + 0.5), (pk >> 6) & 15, int(COLOR.a * 255.0 + 0.5));
	v_paint = paints[pk & 63]; v_ao = COLOR.g; v_obj = VERTEX;
	mat3 m = mat3(MODEL_MATRIX); v_x = normalize(m[0]); v_y = normalize(m[1]); v_z = normalize(m[2]);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 d = CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz; v_cam = vec3(dot(d, v_x), dot(d, v_y), dot(d, v_z));
}

float cover(float d, float w) { return clamp(0.5 - d / w, 0.0, 1.0); }

#ifdef VEH_NEAR
float round_box(vec2 p, vec2 c, vec2 h, float r) { vec2 q = abs(p - c) - h + r; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r; }

// What is seen through dark glass: seat backs, the driver, and daylight from the windows opposite.
vec3 inside_cabin(vec3 p, vec3 dir, vec4 cab, float bus) {
	vec3 col = vec3(0.016); float far_t = 1e3, flat_on = smoothstep(0.10, 0.30, abs(dir.z)); // seats are flat, so they fade when seen edge-on
	vec3 lim = vec3(0.70 + 0.4 * bus, 0.0, 0.0);
	float tx = ((dir.x > 0.0 ? lim.x : -lim.x) - p.x) / (abs(dir.x) < 1e-3 ? 1e-3 : dir.x);
	vec3 q = p + dir * tx;
	if (tx > 0.0 && q.y > cab.w + 0.04 && q.y < cab.z + 0.36) { col = vec3(0.075, 0.085, 0.095) * smoothstep(cab.w + 0.04, cab.w + 0.09, q.y) * smoothstep(cab.z + 0.36, cab.z + 0.28, q.y); far_t = tx; }
	for (int i = 0; i < 2; i++) {
		float zs = i == 0 ? cab.x : cab.y; if (zs < -90.0) continue;
		float t = (zs - p.z) / (abs(dir.z) < 1e-3 ? 1e-3 : dir.z); if (t < 0.0 || t > far_t) continue;
		vec3 s = p + dir * t; float sx = abs(s.x) - 0.37;
		float seat = min(round_box(vec2(sx, s.y), vec2(0.0, cab.z - 0.42), vec2(0.235, 0.36), 0.09), round_box(vec2(sx, s.y), vec2(0.0, cab.z + 0.045), vec2(0.125, 0.075), 0.04));
		float aa = fwidth(s.y) + 0.002;
		col = mix(col, vec3(0.045, 0.043, 0.042), cover(seat, aa * 2.0) * flat_on); if (seat < 0.0) far_t = min(far_t, t);
		if (i == 0) { // the driver, a little in front of the seat
			t = (zs + 0.13 - p.z) / (abs(dir.z) < 1e-3 ? 1e-3 : dir.z); s = p + dir * t; float dx = s.x - 0.37;
			float head = length(vec2(dx, (s.y - cab.z - 0.07) * 0.78)) - 0.082, body = round_box(vec2(dx, s.y), vec2(0.0, cab.z - 0.42), vec2(0.21, 0.36), 0.13);
			if (t > 0.0) { col = mix(col, vec3(0.10, 0.10, 0.13) * (0.5 + v_seed), cover(body, 0.02) * flat_on); col = mix(col, mix(vec3(0.20, 0.12, 0.085), vec3(0.03, 0.025, 0.02), smoothstep(0.02, 0.06, s.y - cab.z - 0.07)), cover(head, 0.015) * flat_on); }
		}
	}
	return col;
}
#endif

void fragment() {
#ifdef FADE
	if (fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) < v_fade) discard;
#endif
	int mat = v_id.x, view = v_id.y, kind = v_id.z;
	bool on_head = (v_lights & 1) != 0, on_brake = (v_lights & 2) != 0;
	bool blink = fract(TIME * 1.45 + v_seed) < 0.55;
	bool left = v_obj.x > 0.0; bool on_ind = blink && ((v_lights & 4) != 0 && left || (v_lights & 8) != 0 && !left);
	vec3 n = vec3(dot(NORMAL, (VIEW_MATRIX * vec4(v_x, 0.0)).xyz), dot(NORMAL, (VIEW_MATRIX * vec4(v_y, 0.0)).xyz), dot(NORMAL, (VIEW_MATRIX * vec4(v_z, 0.0)).xyz));
	vec3 to_cam = normalize(v_cam - v_obj);
	vec3 col, glow = vec3(0.0); float rough = 0.5, metal = 0.0, spec = 0.5, ao = v_ao;
	vec4 paint = v_paint; vec3 ax = vec3(abs(v_obj.x), v_obj.yz);
	float px = length(fwidth(v_obj)) * 0.75 + 1e-5;
	vec4 lc = lamps[kind];
	float lamp_gain = mix(1.0, 0.55, night);

	// two-tone and striped liveries, in body space
	if (mat <= 1) {
		if (lc.w == 1.0) { float doors = max(abs(v_obj.z + 0.06) - 0.98, v_obj.y - 0.93); paint.rgb = mix(paint.rgb, livery[kind].rgb, cover(doors, px)); } // police: white doors
		else if (lc.w == 2.0) { // taxi: checker band
			float band = abs(v_obj.y - 0.665) - 0.038; vec2 ck = floor(vec2(v_obj.z, v_obj.y - 0.665) / 0.038); float dark = mod(ck.x + ck.y, 2.0);
			if (view == 0 && abs(v_obj.z + 0.05) < 0.95) paint.rgb = mix(paint.rgb, livery[kind].rgb, cover(band, px) * mix(dark, 0.5, clamp(px / 0.038 - 0.5, 0.0, 1.0)));
		}
		else if (lc.w == 3.0 && (mat == 1 || view == 0)) { float band = abs(v_obj.y - 1.12) - 0.10; paint.rgb = mix(paint.rgb, livery[kind].rgb, cover(band, px)); }  // ambulance stripe
		else if (lc.w == 4.0) { float band = min(abs(v_obj.y - 1.22) - 0.075, abs(v_obj.y - 1.34) - 0.012); if (view != 1) paint.rgb = mix(paint.rgb, livery[kind].rgb, cover(band, px)); }  // fire engine stripe
		else if (lc.w == 5.0) { float low = v_obj.y - 0.98 - 0.16 * smoothstep(-1.0, 4.5, v_obj.z); paint.rgb = mix(paint.rgb, livery[kind].rgb, view == 1 ? 0.0 : cover(low, px)); } // bus skirt
	}

	if (mat == 0) {
		vec4 m = texture(mask_tex, vec3(UV, float(kind))); vec2 t = texture(shape_tex, vec3(UV, float(kind))).rg * 2.0 - 1.0;
		float c = sqrt(max(0.02, 1.0 - dot(t, t))), sx = v_obj.x < 0.0 ? -1.0 : 1.0;
		n = view == 0 ? vec3(c * sx, t.y, t.x) : view == 1 ? vec3(t.y * sx, c, t.x) : vec3((0.743 * t.x + 0.669 * c) * sx, t.y, (view == 2 ? 1.0 : -1.0) * (0.743 * c - 0.669 * t.x));
		n = normalize(n);
		float range = float(v_id.w) * 0.001;
		float line = m.r * range, glass = (m.g - 0.5) * 2.0 * range, trim = (m.b - 0.5) * 2.0 * range, lamp = (m.a - 0.5) * 2.0 * range;
		float ndv = clamp(dot(n, to_cam), 0.0, 1.0);
		// paint: clear lacquer over colour; metallic paints brighten where they face you
		col = paint.rgb * mix(1.0, 0.62 + 0.62 * ndv * ndv, paint.a); rough = 0.13; spec = 0.55;
#ifdef VEH_NEAR
		float fl = hash1(floor(v_obj * 900.0)); col *= 1.0 + paint.a * 0.22 * (fl - 0.5) * clamp(1.0 - px * 900.0, 0.0, 1.0);
#endif
		float cw = min(px, 2.0 * range); // distances stop at the range, so far away the averaged texture itself is the coverage
		float cl = clamp((0.0032 + 0.5 * px - line) / px, 0.0, min(1.0, 0.0064 / px)); col *= 1.0 - 0.88 * cl; rough = mix(rough, 0.7, cl);
		float ct = cover(trim, cw); vec3 tc = vec3(0.014); float tr = 0.42;
		if (ct > 0.0) {
			if (view == 2 && v_obj.y < 1.0 && n.z > 0.55) { // grille bars
				float step_y = lc.z > 1.5 ? 0.045 : 0.021, bar = abs(fract(v_obj.y / step_y) - 0.5) * step_y, far = clamp(px / step_y * 1.5, 0.0, 1.0);
				float mesh = lc.z == 1.0 ? min(bar, abs(fract((v_obj.x + floor(v_obj.y / step_y) * 0.018) / 0.036) - 0.5) * 0.036) : bar;
				float solid = mix(1.0 - smoothstep(0.003, 0.003 + px, mesh), 0.35, far); tc = mix(vec3(0.003), lc.z > 1.5 ? vec3(0.35) : vec3(0.035), solid); tr = 0.35; ao *= mix(0.5, 1.0, solid);
			}
			col = mix(col, tc, ct); rough = mix(rough, view == 0 && v_obj.y > cabin[kind].w - 0.1 ? 0.16 : tr, ct);
		}
		float cg = cover(glass, cw);
		if (cg > 0.0) {
			vec3 gc = vec3(0.018, 0.021, 0.022);
#ifdef VEH_NEAR
			gc = inside_cabin(v_obj, -to_cam, cabin[kind], lc.w == 5.0 ? 1.0 : 0.0) * 0.8;
#endif
			col = mix(col, gc, cg); rough = mix(rough, 0.03, cg); spec = mix(spec, 0.62, cg);
			if (lc.w == 5.0 && view != 2) glow += cg * night * vec3(1.0, 0.88, 0.66) * (0.045 + 2.6 * gc.g); // lit bus interior
		}
		float ch = cover(lamp, cw);
		if (ch > 0.0) {
			float deep = -lamp, band = smoothstep(0.005, 0.008, deep) * (1.0 - smoothstep(0.014, 0.018, deep)), core = smoothstep(0.016, 0.022, deep); bool front = view == 2 || (view != 3 && v_obj.z > 0.0);
			vec3 hc, hg = vec3(0.0);
			if (front) {
				vec2 cell = vec2(fract((ax.x + (view == 0 ? v_obj.z : 0.0)) / 0.062) - 0.5, 0.0); float lens = 1.0 - smoothstep(0.30, 0.36, abs(cell.x)); float facet = 0.5 + 0.5 * sin(cell.x * 40.0);
				hc = mix(vec3(0.03), vec3(0.42, 0.44, 0.47) * (0.45 + 0.55 * facet), core * lens); hc = mix(hc, vec3(0.5), band);
				float ind = step(lc.x, ax.x);
				hg = vec3(0.92, 0.96, 1.0) * band * (on_head ? 5.0 : 0.25) * (on_ind ? 0.0 : 1.0);
				if (on_head) hg += vec3(1.0, 0.95, 0.86) * core * lens * mix(3.0, 14.0, night);
				if (on_ind) hg += vec3(1.0, 0.36, 0.02) * (band + 0.4 * ind) * 6.0 * lamp_gain;
				metal = 0.35 * core;
			} else {
				bool amber = ax.x < lc.y && ax.x > lc.y - 0.26 && view == 3; float cell = ax.x * (view == 0 ? 0.0 : 1.0) + v_obj.z * (view == 0 ? 1.0 : 0.0), rib = mix(0.45 + 0.55 * smoothstep(0.1, 0.9, abs(fract(cell / 0.034) - 0.5) * 2.0), 0.72, clamp(px / 0.017, 0.0, 1.0));
				hc = (amber ? vec3(0.42, 0.37, 0.35) : vec3(0.36, 0.006, 0.008)) * rib; hc = mix(hc, vec3(0.5, 0.02, 0.02), band);
				hg = vec3(1.0, 0.02, 0.008) * ((on_head ? band * 1.1 + 0.08 : 0.04) + (on_brake && !amber ? (0.25 + 1.0 * core) * rib * rib : 0.0)) * lamp_gain;
				if (on_ind && amber) hg = vec3(1.0, 0.36, 0.02) * 5.0 * lamp_gain;
			}
			col = mix(col, hc, ch); glow += hg * ch; rough = mix(rough, 0.05, ch); spec = mix(spec, 0.6, ch);
		}
	}
	else if (mat == 1) { col = paint.rgb; rough = 0.16; spec = 0.55; }
	else if (mat == 2) { col = vec3(0.022); rough = 0.55; spec = 0.35; }
	else if (mat == 3) { col = vec3(0.024, 0.024, 0.025); rough = 0.85; spec = 0.25;
#ifdef VEH_NEAR
		float tread = abs(fract(UV.y * 84.0 + abs(UV.x - 0.45) * 6.0) - 0.5); if (UV.x > 0.28 && UV.x < 0.62) col *= 0.7 + 0.4 * smoothstep(0.08, 0.2, tread);
#endif
	}
	else if (mat == 4) { col = vec3(0.60, 0.61, 0.63); metal = 0.85; rough = 0.27; }
	else if (mat == 5) { col = vec3(0.80); metal = 1.0; rough = 0.09; }
	else if (mat == 6) { col = vec3(0.016, 0.019, 0.02); rough = 0.03; spec = 0.62; if (night > 0.3 && v_id.w == 1) glow = vec3(1.0, 0.88, 0.66) * 0.16 * night; }
	else if (mat == 7) { col = vec3(0.62, 0.64, 0.66); metal = 0.3; rough = 0.1; if (on_head) glow = vec3(1.0, 0.95, 0.86) * mix(3.0, 14.0, night); }
	else if (mat == 8) { col = vec3(0.32, 0.008, 0.010); rough = 0.1; glow = vec3(1.0, 0.03, 0.015) * ((on_head ? 0.9 : 0.04) + (on_brake ? 4.0 : 0.0)) * lamp_gain; }
	else if (mat == 9) { col = vec3(0.50, 0.20, 0.03); rough = 0.12; if (on_ind) glow = vec3(1.0, 0.36, 0.02) * 5.0 * lamp_gain; }
	else if (mat == 10) { col = vec3(0.6); rough = 0.12; if (on_head) glow = vec3(1.0, 0.9, 0.75) * 0.8; }
	else if (mat == 11 || mat == 12) { // flashing beacons, double pulse, alternating
		float t = fract(TIME * 1.35 + v_seed + (mat == 12 ? 0.5 : 0.0)); float pulse = step(t, 0.10) + step(0.17, t) * step(t, 0.27); vec3 bc = livery[kind].a < 0.5 ? vec3(1.0, 0.42, 0.02) : (mat == 11 ? vec3(1.0, 0.02, 0.02) : vec3(0.03, 0.14, 1.0));
		col = bc * 0.45 + 0.02; rough = 0.08; if ((v_lights & 16) != 0) glow = bc * pulse * mix(9.0, 7.0, night);
	}
	else if (mat == 13) { col = vec3(0.74, 0.745, 0.74); rough = 0.35; }
	else if (mat == 14) { col = vec3(0.010); rough = 0.9; spec = 0.2; }
	else if (mat == 15) {
		vec4 t = texture(decal_tex, UV); rough = v_id.w == 2 || v_id.w == 0 ? 0.35 : 0.16; spec = 0.55;
		if (v_id.w == 3) { col = vec3(0.004); glow = t.rgb * t.a * mix(1.6, 2.2, night); rough = 0.1; }
		else col = mix(v_id.w == 1 ? paint.rgb : v_id.w == 2 ? vec3(0.74, 0.745, 0.74) : v_id.w == 4 ? livery[kind].rgb : t.rgb, t.rgb, v_id.w == 0 ? 1.0 : t.a);
	}
	else if (mat == 16) { col = vec3(0.30, 0.29, 0.28); metal = 0.7; rough = 0.42; }
	else if (mat == 17) { col = vec3(0.70); metal = 1.0; rough = 0.02; }
	else if (mat == 18) { col = vec3(0.045); rough = 0.8; }
	else if (mat == 19) { col = vec3(0.58, 0.59, 0.60); metal = 0.7; rough = 0.38; }
	else if (mat == 20) { col = livery[kind].rgb; rough = 0.25; }
	else if (mat == 21) { col = vec3(0.045, 0.047, 0.05); metal = 0.4; rough = 0.45; }
	else if (mat == 22) { col = vec3(0.10, 0.11, 0.12); rough = 0.75; }
	else { col = vec3(0.80, 0.22, 0.02); rough = 0.4; }

	if (mat == 0) NORMAL = normalize((VIEW_MATRIX * vec4(v_x * n.x + v_y * n.y + v_z * n.z, 0.0)).xyz);
	if (mat == 0 || mat == 1 || mat == 6 || mat == 4 || mat == 5 || mat == 15) {
		vec3 wn = normalize(v_x * n.x + v_y * n.y + v_z * n.z), wc = v_x * to_cam.x + v_y * to_cam.y + v_z * to_cam.z; float sk = skyline(v_world, reflect(-wc, wn));
		if (metal > 0.5) ao *= mix(1.0, sk, 0.6); else spec *= sk;
	}
	// road grime near the ground
	float dirt = (1.0 - smoothstep(0.18, 0.62, v_obj.y)) * 0.22; if (mat <= 1) { col = mix(col, vec3(0.10, 0.092, 0.082), dirt * (0.4 + v_seed)); rough = mix(rough, 0.6, dirt); }
	ALBEDO = mix(col, vec3(0.72), 0.85 * data_view); METALLIC = metal * (1.0 - data_view); ROUGHNESS = rough; SPECULAR = spec;
	AO = ao; AO_LIGHT_AFFECT = 0.35;
	EMISSION = glow * (1.0 - data_view);
	if ((v_lights & 32) != 0) EMISSION += vec3(0.25, 0.75, 1.0) * (pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * 0.8 + 0.012);
}
