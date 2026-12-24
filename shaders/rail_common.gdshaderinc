// Shared by the near and far shaders of trains, subways and streetcars. Meshes: src/Rail/RailMeshes.cs, instance data: RailRenderer.cs.
// INSTANCE_CUSTOM: x open doors on the +x side in 1/63 + 64 * the same for -x, y share of seats taken, z paint + 16 * kind, w 1 head lamps, 2 tail lamps + 4 * random 0..255 (+ 1024: shadow caster).
// COLOR: r material, g ambient occlusion, b side of a sliding step.
uniform vec4 spec[9];     // z of the back end, start of the nose (99 none), length of the nose, family: 0 train, 1 subway, 2 streetcar
uniform vec4 doors_at[9]; // door centres along the car, 99 = none
uniform vec4 lamp_at[9];  // head lamp x, y
uniform vec4 paints[8];   // line colours
global uniform float data_view;
global uniform float night;

const vec4 BAND[3] = vec4[3](vec4(1.42, 2.56, 0.60, 2.66), vec4(1.72, 2.72, 1.02, 2.90), vec4(1.04, 2.40, 0.34, 2.50)); // window band from, to; doors from, to
const vec4 BITS[3] = vec4[3](vec4(0.72, 1.90, 0.86, 0.60), vec4(0.66, 1.55, 0.80, 1.00), vec4(0.66, 1.50, 0.80, 0.34)); // half door width, pane pitch, seat pitch, floor
const vec4 ROOM[3] = vec4[3](vec4(1.36, 2.92, 1.70, 3.08), vec4(1.26, 3.05, 1.70, 2.98), vec4(1.14, 2.66, 1.07, 2.86)); // half room width, ceiling; windscreen from, to

varying flat ivec4 v_id;    // material, kind, lamps, sliding step
varying flat vec4 v_state;  // doors +x, doors -x, seats taken, random
varying flat vec3 v_paint; varying flat int v_number;
varying vec3 v_obj; varying vec3 v_nrm; varying float v_ao; varying vec3 v_world;
varying flat vec3 v_x; varying flat vec3 v_y; varying flat vec3 v_z; varying flat vec3 v_cam;

float hash1(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
float cover(float d, float w) { return clamp(0.5 - d / w, 0.0, 1.0); }
float round_box(vec2 p, vec2 h, float r) { vec2 q = abs(p) - h + r; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r; }
// Reflections of a street: a broken skyline between the bright sky and the ground. Returns how much of the reflection survives.
float skyline(vec3 wpos, vec3 r) {
	vec3 q = wpos + r * 24.0 / max(0.25, length(r.xz)); vec2 c = floor(q.xz / 9.0); float h = fract(sin(dot(c, vec2(12.9898, 78.233))) * 43758.5453);
	return mix(0.38, 1.0, smoothstep(-0.10, 0.12, r.y - 0.08 - 0.34 * h * h));
}

void vertex() {
	int doors = int(INSTANCE_CUSTOM.x + 0.5), pk = int(INSTANCE_CUSTOM.z + 0.5), bits = int(INSTANCE_CUSTOM.w + 0.5); int side = int(COLOR.b * 255.0 + 0.5);
	v_state = vec4(float(doors & 63) / 63.0, float(doors >> 6) / 63.0, INSTANCE_CUSTOM.y, float((bits >> 2) & 255) / 255.0);
	float reach = (pk >> 4) < 3 ? 0.98 : 0.22; if (side == 1) VERTEX.x += reach * v_state.x; else if (side == 2) VERTEX.x -= reach * v_state.y; // trains bridge a wide gap, streetcars a narrow one
	if (bits >= 1024) VERTEX -= NORMAL * 0.03; // slimmer shadow caster
	v_id = ivec4(int(COLOR.r * 255.0 + 0.5), clamp(pk >> 4, 0, 8), bits & 3, side); v_paint = paints[pk & 7].rgb; v_number = (pk & 7) + 1; v_ao = COLOR.g; v_obj = VERTEX; v_nrm = NORMAL;
	mat3 m = mat3(MODEL_MATRIX); v_x = normalize(m[0]); v_y = normalize(m[1]); v_z = normalize(m[2]); v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 d = CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz; v_cam = vec3(dot(d, v_x), dot(d, v_y), dot(d, v_z));
}

const int FONT[17] = int[17](0x7B6F, 0x2C97, 0x73E7, 0x73CF, 0x5BC9, 0x79CF, 0x79EF, 0x7292, 0x7BEF, 0x7BCF, 0x7927, 0x79A7, 0x6B6D, 0x7492, 0x6BAD, 0x2BED, 0x4927); // 3 x 5 dots: digits, C E N T R A L
// Dot-matrix text `5 CENTRAL`; p from the middle of the board in dots, y up.
float led_text(vec2 p, int number) {
	ivec2 c = ivec2(floor(p + vec2(17.5, 2.5))); if (c.x < 0 || c.x > 34 || c.y < 0 || c.y > 4 || c.x % 4 == 3) return 0.0; int ch = c.x / 4; if (ch == 1) return 0.0;
	int g = FONT[ch == 0 ? number : 8 + ch]; return float((g >> (14 - (4 - c.y) * 3 - c.x % 4)) & 1);
}

float near_door(int kind, float z) { vec4 a = abs(vec4(z) - doors_at[kind]); return min(min(a.x, a.y), min(a.z, a.w)); }

#ifdef RAIL_NEAR
// One lengthwise row of seats or standing people seen from the side. Returns colour and coverage.
vec4 row_of(vec3 q, float px, float pitch, float floor_y, bool standing, float k, int kind) {
	float id = floor(q.z / pitch + k * 0.37), f = (fract(q.z / pitch + k * 0.37) - 0.5) * pitch, y = q.y - floor_y, w = px + 0.012; vec4 o = vec4(0.0);
	vec3 r = vec3(id, k, floor(v_state.w * 97.0)); float who = hash1(r + 3.1), cloth = hash1(r + 7.7); bool at_door = near_door(kind, q.z) < 1.0;
	if (standing) {
		float pole = abs(f - 0.3) - 0.017; if (mod(id, 2.0) < 0.5) o = vec4(vec3(0.62, 0.50, 0.10), cover(pole, w)); // grab rails
		if (who > v_state.z * 1.5 - 0.55) return o;
	} else {
		if (at_door) return o;
		float back = round_box(vec2(f + 0.27 - (y - 0.4) * 0.14, y - 0.76), vec2(0.045, 0.40), 0.04), cush = min(round_box(vec2(f + 0.03, y - 0.43), vec2(0.24, 0.05), 0.04), round_box(vec2(f + 0.02, y - 0.2), vec2(0.05, 0.2), 0.02));
		o = vec4(v_paint * 0.35 + 0.03, cover(min(back, cush), w)); if (who > v_state.z) return o;
	}
	float tall = 0.94 + 0.12 * cloth, head_y = (standing ? 1.62 : 1.20) * tall, lean = standing ? 0.0 : -0.09, way = fract(cloth * 31.0) < 0.5 || !standing ? 1.0 : -1.0, a = (f - lean) * way; vec3 skin = mix(vec3(0.42, 0.26, 0.18), vec3(0.12, 0.065, 0.04), fract(who * 13.0));
	float head = length(vec2(a - 0.02, (y - head_y) * 0.80)) - 0.088, neck = round_box(vec2(a, y - head_y + 0.13), vec2(0.045, 0.08), 0.03), torso = standing ? round_box(vec2(a + 0.01 * y, y - head_y + 0.47), vec2(0.125, 0.33), 0.11) : round_box(vec2(a, y - 0.76), vec2(0.125, 0.29), 0.10); float legs = standing ? round_box(vec2(a, y - 0.47 * tall), vec2(0.095, 0.50 * tall), 0.05) : min(round_box(vec2(a - 0.2, y - 0.51), vec2(0.23, 0.07), 0.06), round_box(vec2(a - 0.39, y - 0.25), vec2(0.055, 0.26), 0.04)), arm = standing ? 1.0 : round_box(vec2(a - 0.12, y - 0.68 + a * 0.35), vec2(0.13, 0.042), 0.04);
	vec3 wear = cloth < 0.3 ? vec3(0.035, 0.042, 0.062) : cloth < 0.5 ? vec3(0.27, 0.26, 0.24) : cloth < 0.62 ? vec3(0.19, 0.05, 0.045) : cloth < 0.8 ? vec3(0.055, 0.105, 0.17) : vec3(0.13, 0.115, 0.075), pants = fract(who * 7.0) < 0.5 ? vec3(0.025, 0.03, 0.045) : vec3(0.075, 0.07, 0.06); wear *= 0.70 + 0.55 * smoothstep(-0.12, 0.10, a * -way) * smoothstep(0.3, 1.1, y); // light from the windows
	float cl = cover(legs, w), cb = cover(torso, w), cn = cover(neck, w), ch = cover(head, w), ca = cover(arm, w), hair = smoothstep(0.0, 0.02, length(vec2(a - 0.062, (y - head_y + 0.03) * 0.82)) - 0.082); vec3 hc = fract(who * 29.0) < 0.75 ? vec3(0.022, 0.016, 0.012) : vec3(0.16, 0.12, 0.08); o.rgb = mix(o.rgb, pants, cl); o.rgb = mix(o.rgb, skin * 0.7, cn); o.rgb = mix(o.rgb, wear, cb); o.rgb = mix(o.rgb, wear * 1.25, ca); o.rgb = mix(o.rgb, mix(skin, hc, hair), ch); o.a = max(o.a, max(max(cb, ch), max(max(cl, cn), ca))); return o;
}

// What is seen through a side window or an open door: seats, people, floor, ceiling lights, windows opposite. w: light that the surface sends out itself.
vec4 inside(vec3 p, vec3 dir, float s, int f, int kind, float px) {
	vec4 B = BAND[f], K = BITS[f], R = ROOM[f]; vec3 d = vec3(-s * max(-s * dir.x, 0.03), abs(dir.y) < 1e-3 ? 1e-3 : dir.y, dir.z);
	float tw = (-s * R.x - p.x) / d.x, ty = max(((d.y < 0.0 ? K.w : R.y) - p.y) / d.y, 0.0), t = min(tw, ty); vec3 h = p + d * t; vec4 bg;
	if (tw < ty) {
		float pane = max(abs(fract(h.z / K.y) - 0.5) * K.y - K.y * 0.5 + 0.07, max(B.x + 0.06 - h.y, h.y - B.y + 0.06)); float dl = near_door(kind, h.z); if (dl < K.x + 0.1) pane = max(dl - K.x + 0.12, max(B.z + 0.3 - h.y, h.y - B.w + 0.2));
		bg = vec4(mix(vec3(0.33, 0.335, 0.33) * (0.45 + 0.55 * smoothstep(K.w, R.y, h.y)) * (0.8 + 0.2 * cos(h.z / K.y * TAU)), mix(vec3(0.36, 0.42, 0.47), vec3(0.01, 0.012, 0.02), night), cover(pane, 0.03 + px)), 0.0);
	} else if (d.y < 0.0) bg = vec4(vec3(0.085, 0.09, 0.10) + 0.05 * step(0.5, fract(h.x * 1.5 + 0.25)), 0.0);
	else { float strip = cover(abs(abs(h.x) - 0.42) - 0.05, 0.03 + px); bg = vec4(vec3(0.46), strip); }
	for (int k = 0; k < 3; k++) { // near row, aisle, far row
		float x = s * (0.62 - 0.62 * float(k)) * R.x, tk = (x - p.x) / d.x; if (tk <= 0.0 || tk > t) continue; vec4 c = row_of(p + d * tk, px, K.z, K.w, k == 1, float(k) * s, kind);
		c.rgb *= 1.0 - 0.22 * float(k); if (c.a > 0.5) return vec4(c.rgb, 0.0); bg = mix(bg, vec4(c.rgb, 0.0), c.a);
	}
	return bg;
}
#endif

void fragment() {
	int mat = v_id.x, kind = v_id.y, lamps = v_id.z; vec3 n = normalize(v_nrm + vec3(1e-6)), o = v_obj, to_cam = normalize(v_cam - o + vec3(1e-5)); float px = length(fwidth(o)) * 0.75 + 1e-5;
	vec3 col = vec3(0.0), glow = vec3(0.0); float rough = 0.5, metal = 0.0, sp = 0.5, ao = v_ao; bool shiny = false; float mirror = 0.0; vec3 light = vec3(1.0, 0.90, 0.74);
	if (mat == 0) {
		int f = int(spec[kind].w + 0.5); vec4 B = BAND[f], K = BITS[f], R = ROOM[f]; float zb = spec[kind].x, zn = spec[kind].y, nl = spec[kind].z, ax = abs(o.x), s = o.x > 0.0 ? 1.0 : -1.0; bool nose = zn < 90.0; float zf = nose ? zn + nl : -zb;
		float flat_side = smoothstep(0.35, 0.6, abs(n.x)); shiny = true; rough = 0.17;
		vec3 white = f == 0 ? vec3(0.50, 0.515, 0.53) : f == 1 ? vec3(0.50, 0.51, 0.515) : vec3(0.57, 0.57, 0.555); col = white;

		// ---- livery
		if (f == 0) {
			float up = nose ? smoothstep(zn - 3.4, zn + 1.4, o.z) : 0.0, c = max(o.y - mix(1.20, 1.60, up), mix(0.86, -0.5, up) - o.y); col = mix(col, v_paint, cover(c, px)); col = mix(col, v_paint * 0.55, cover(abs(o.y - mix(0.80, -0.6, up)) - 0.018, px));
			col = mix(col, vec3(0.045, 0.048, 0.052), cover(o.y - 0.70 + (nose ? 0.14 * smoothstep(zn, zn + 2.0, o.z) : 0.0), px)); float roof = 3.34 - o.y + (nose ? max(0.0, o.z - zn + 0.2) * 1.4 : 0.0); col = mix(col, vec3(0.16, 0.165, 0.17), cover(roof, px));
		} else if (f == 1) {
			float up = nose ? smoothstep(zn - 0.9, zn - 0.3, o.z) : 0.0; col = mix(col, v_paint, cover(abs(o.y - 1.36) - mix(0.13, 0.9, up), px)); col = mix(col, v_paint, cover(abs(o.y - 3.02) - 0.07, px)); col *= 1.0 - 0.10 * step(0.5, fract(o.y / 0.09)) * step(o.y, 1.2) * clamp(1.0 - px * 14.0, 0.0, 1.0); col = mix(col, vec3(0.04), cover(o.y - 0.74, px)); // steel with a band in the color of the line
		} else {
			float up = nose ? smoothstep(zn - 2.4, zn + 0.6, o.z) : 0.0; col = mix(col, v_paint, cover(o.y - 0.98, px)); col = mix(col, v_paint, cover(abs(o.y - 2.62) - 0.05, px)); col = mix(col, vec3(0.04), cover(o.y - mix(0.27, 0.34, up), px));
		}

		// ---- glass bands
		float gap = f == 0 ? 0.30 : -3.0, ze = min(o.z - zb - 0.45, (nose ? zn - gap : zf - 0.45) - o.z), yb = max(B.x - o.y, o.y - B.y); vec2 q = vec2(-ze, yb) + 0.14; float band = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 0.14;
		float zs = nose ? (f == 0 ? zn + 0.30 : zn - 0.55) : 99.0; vec2 v = vec2(zs - o.z + (o.y - R.z) * 0.55, max(R.z - o.y, o.y - R.w)) + 0.10; float visor = length(max(v, 0.0)) + min(max(v.x, v.y), 0.0) - 0.10;
		if (abs(n.x) < 0.45 && !(nose && o.z > zn)) band = 1.0;
		float dark = cover(min(band, visor), px), pane = 0.0, screen = cover(visor + 0.09, px);
		col = mix(col, vec3(0.010, 0.011, 0.012), dark); rough = mix(rough, 0.07, dark);
		float dp = max(abs(fract(o.z / K.y) - 0.5) * K.y - K.y * 0.5 + 0.045, yb + 0.07); pane = cover(max(dp, band + 0.06), px) * (1.0 - cover(visor, px));

		// ---- doors: two leaves that slide apart on the outside
		float u = near_door(kind, o.z), open = o.x > 0.0 ? v_state.x : v_state.y, sl = open * K.x * 0.97, dy = max(B.z - o.y, o.y - B.w), door = 0.0;
		if (ax > R.x * 0.72 && u < 3.0) {
			float jamb = cover(max(u - K.x - 0.10, dy - 0.09), px); col = mix(col, f == 2 ? v_paint * 0.8 : white * 0.85, jamb); pane *= 1.0 - jamb; dark *= 1.0 - jamb; rough = mix(rough, 0.25, jamb);
			float hole = cover(max(u - K.x, dy), px), ul = u - sl, leaf = cover(max(max(-ul, ul - K.x), dy), px); float wy = f == 0 ? 1.28 : f == 1 ? 1.62 : 0.70, glass_d = round_box(vec2(ul - K.x * 0.5, o.y - (wy + B.w - 0.13) * 0.5), vec2(K.x * 0.5 - 0.09, (B.w - 0.13 - wy) * 0.5), 0.06);
			door = hole * (1.0 - leaf); vec3 lc = v_paint; float edge = min(min(ul, K.x - ul), -dy);
			col = mix(col, lc, leaf); dark = mix(dark, 0.0, leaf); rough = mix(rough, 0.2, leaf); float lg = cover(glass_d, px) * leaf; col = mix(col, vec3(0.010), lg); pane = mix(pane, 0.0, leaf); pane = max(pane, lg); col *= 1.0 - 0.8 * leaf * clamp((0.009 + 0.5 * px - edge) / px, 0.0, min(1.0, 0.018 / px));
			float shade = open * (1.0 - leaf) * (1.0 - hole) * smoothstep(0.10, 0.0, abs(ul - K.x)) * step(dy, 0.0); ao *= 1.0 - 0.5 * shade; // shadow beside an open leaf
			float bar = cover(max(abs(ul - 0.05) - 0.012, abs(o.y - 1.45 + (f == 0 ? 0.0 : f == 1 ? -0.55 : 0.25)) - 0.22), px) * leaf; col = mix(col, vec3(0.5), bar);
			if (open > 0.02) glow += vec3(1.0, 0.35, 0.05) * 2.0 * cover(max(u - 0.09, abs(o.y - B.w - 0.05) - 0.02), px); // lamp above an open door
		}

		// ---- what is behind the glass
#ifdef RAIL_NEAR
		if (pane + door > 0.004) {
			vec4 r = inside(o, -to_cam, s, f, kind, px); vec3 lit = r.rgb * light; float g = clamp(pane + door, 0.0, 1.0);
			col = mix(col, r.rgb * mix(0.34, 0.75, door), g); rough = mix(rough, mix(0.03, 0.8, door), g); sp = mix(sp, 0.6, pane); mirror = pane * (1.0 - door);
			glow += g * (lit * mix(0.07, 0.95, night) + vec3(1.0, 0.95, 0.86) * r.w * mix(0.35, 2.2, night));
		}
		if (screen > 0.004) { // driver's cab: rear wall, desk, driver
			vec3 d = -to_cam; vec3 cc = vec3(0.012); if (d.z < -0.05) { vec3 h = o + d * ((zn + nl * 0.30 - o.z) / d.z); float y0 = R.z; cc = vec3(0.020, 0.021, 0.023) * (0.6 + 0.8 * smoothstep(y0, y0 + 1.4, h.y)); if (lamps == 1) { float hd = length(vec2(h.x - 0.05, (h.y - y0 - 0.52) * 0.85)) - 0.10, bd = round_box(vec2(h.x - 0.05, h.y - y0 - 0.02), vec2(0.23, 0.36), 0.14); cc = mix(cc, vec3(0.05, 0.07, 0.12), cover(bd, px + 0.02)); cc = mix(cc, vec3(0.20, 0.12, 0.08), cover(hd, px + 0.02)); } }
			col = mix(col, cc, screen); glow += screen * cc * night * 0.5; sp = mix(sp, 0.6, screen); mirror = max(mirror, 0.45 * screen);
			vec2 w = vec2(ax, o.y); float t = clamp(dot(w - vec2(0.12, R.z + 0.06), vec2(0.45, 0.62)) / 0.587, 0.0, 1.0), wiper = length(w - vec2(0.12, R.z + 0.06) - vec2(0.45, 0.62) * t) - 0.012; if (n.z > 0.2) { col = mix(col, vec3(0.03), cover(wiper, px) * screen); rough = mix(rough, 0.6, cover(wiper, px) * screen); }
		}
#else
		{
			float g = clamp(pane + door, 0.0, 1.0), cell = hash1(vec3(floor(o.z / K.y), s, v_state.w * 50.0)), seat = abs(fract(o.z / K.z) - 0.5) * K.z, man = step(hash1(vec3(floor(o.z / K.z), s, 5.0)), v_state.z) * cover(max(seat - 0.17, o.y - K.w - 1.25), 0.06 + px); vec3 r = mix(vec3(0.05, 0.052, 0.055) + 0.10 * smoothstep(B.x, B.y, o.y), vec3(0.035), man);
			col = mix(col, r * 0.5, g); rough = mix(rough, 0.05, g); sp = mix(sp, 0.6, g); mirror = max(pane * (1.0 - door), 0.45 * screen); float across = max(abs(fract(o.z / K.y + 0.35) - 0.5) * K.y - K.y * 0.5 + 0.22, abs(o.y - (B.x + B.y) * 0.5) - (B.y - B.x) * 0.36); glow += g * light * night * mix(0.30 + 0.14 * cell, 0.05, max(man * 0.85, 0.75 * cover(across, 0.12 + px))) * mix(0.7, 1.15, smoothstep(B.x, B.y, o.y)); // dark windows opposite
		}
#endif

		// ---- lamps, displays, seams
		if (nose && o.z > zn + nl * 0.3) {
			vec2 L = lamp_at[kind].xy, a = vec2(ax - L.x, o.y - L.y); a.y -= a.x * (f == 0 ? 0.32 : f == 1 ? 0.10 : 0.0); vec2 hs = f == 0 ? vec2(0.24, 0.055) : f == 1 ? vec2(0.28, 0.035) : vec2(0.17, 0.07);
			float unit = round_box(a + vec2(0.0, 0.055), hs + vec2(0.05, 0.10), 0.05), head = round_box(a, hs, hs.y * 0.9), tail = round_box(a + vec2(0.0, 0.125), vec2(hs.x, 0.030), 0.028), front = smoothstep(0.05, 0.2, n.z), cu = cover(unit, px) * front, ch = cover(head, px) * front, ct = cover(tail, px) * front;
			col = mix(col, vec3(0.012), cu); rough = mix(rough, 0.08, cu); float lens = 0.6 + 0.4 * step(0.3, fract(a.x / 0.09)); col = mix(col, vec3(0.45, 0.47, 0.5) * lens, ch); col = mix(col, vec3(0.28, 0.01, 0.01), ct);
			if (lamps == 1) glow += ch * vec3(0.95, 0.97, 1.0) * mix(2.2, 9.0, night) * lens; else if (lamps == 2) glow += ct * vec3(1.0, 0.03, 0.012) * mix(1.6, 2.6, night);
			// route display at the top of the windscreen
			vec2 b = vec2(o.x, o.y - R.w + (f == 0 ? 0.24 : 0.20)); float led = round_box(b, vec2(0.52, 0.095), 0.01), let = led_text(b / 0.027, v_number); if (n.z > 0.1) glow += cover(led, px) * vec3(1.0, 0.44, 0.04) * mix(let, 0.42, clamp(px / 0.03, 0.0, 1.0)) * mix(1.1, 1.6, night);
			float hatch = abs(round_box(vec2(o.x, o.y - (f == 0 ? 0.82 : f == 1 ? 1.02 : 0.5)), vec2(0.42, f == 2 ? 0.08 : 0.2), 0.08)) - 0.006; col *= 1.0 - 0.7 * cover(hatch, px) * min(1.0, 0.012 / px) * front;
		}
		float seam = min(abs(fract(o.z / 3.7 + 0.31) - 0.5) * 3.7, abs(o.y - 0.9) + (flat_side < 0.5 ? 1.0 : 0.0)); col *= 1.0 - 0.45 * clamp((0.004 + 0.5 * px - seam) / px, 0.0, min(1.0, 0.008 / px)) * (1.0 - dark);
		vec2 sb = vec2(-s * (o.z - doors_at[kind].x + K.x + 0.68), o.y - B.y + 0.18); if (ax > R.x * 0.8) { float c = cover(round_box(sb, vec2(0.40, 0.08), 0.01), px); col = mix(col, vec3(0.006), c); mirror *= 1.0 - c; glow = mix(glow, vec3(1.0, 0.44, 0.04) * mix(led_text(sb / 0.021, v_number), 0.42, clamp(px / 0.024, 0.0, 1.0)) * mix(0.8, 1.4, night), c); }
		// brake dust and rain marks low on the sides
		float dirt = (1.0 - smoothstep(0.3, 1.2, o.y)) * (0.10 + 0.16 * hash1(vec3(floor(o.z * 2.2), 1.0, 1.0)) * (1.0 - clamp(px * 3.0, 0.0, 1.0))); col = mix(col, vec3(0.13, 0.11, 0.09), dirt); rough = mix(rough, 0.55, dirt * 2.0); glow += col * vec3(1.0, 0.86, 0.68) * night * 0.045; // light of the street or platform
	}
	else if (mat == 1) { col = vec3(0.030, 0.031, 0.033); rough = 0.7; sp = 0.3; }
	else if (mat == 2) { col = vec3(0.34, 0.33, 0.32); metal = 0.8; rough = 0.35; }
	else if (mat == 3) { float w = 0.5 + 0.5 * sin(o.z * 58.0); col = vec3(0.028) * mix(0.35 + 0.9 * w, 0.8, clamp(px * 20.0, 0.0, 1.0)); rough = 0.85; sp = 0.2; }
	else if (mat == 4) { col = vec3(0.23, 0.235, 0.24); rough = 0.6; float g = abs(fract(o.z / 0.11) - 0.5); if (n.y < 0.5 && abs(n.x) > 0.3) col *= mix(0.55 + 0.6 * smoothstep(0.1, 0.3, g), 0.9, clamp(px * 12.0, 0.0, 1.0)); }
	else if (mat == 5) { float out_x = (kind < 3 ? 1.28 + 0.98 * max(v_state.x, v_state.y) : 1.20 + 0.22 * max(v_state.x, v_state.y)); col = abs(o.x) > out_x - 0.09 ? vec3(0.50, 0.33, 0.015) : vec3(0.11, 0.112, 0.115) * (0.7 + 0.6 * step(0.5, fract(o.z / 0.06))); rough = 0.6; }
	else if (mat == 6) { col = vec3(0.10, 0.10, 0.105); metal = 0.4; rough = 0.45; }
	else if (mat == 7) { col = vec3(0.015); rough = 0.12; shiny = true; }
	else if (mat == 8) { col = v_paint; rough = 0.25; }
	else { col = v_id.y == 6 || v_id.y == 7 || v_id.y == 8 ? vec3(0.52, 0.52, 0.507) : vec3(0.55); rough = 0.35; float g = abs(fract(o.z / 1.1) - 0.5) * 1.1; col *= 1.0 - 0.5 * clamp((0.005 + 0.5 * px - g) / px, 0.0, min(1.0, 0.01 / px)); }

	if (shiny) { vec3 wn = v_x * n.x + v_y * n.y + v_z * n.z, wc = v_x * to_cam.x + v_y * to_cam.y + v_z * to_cam.z; float sk = skyline(v_world, reflect(-wc, wn)); sp *= sk; mirror *= mix(0.30, 0.12, night) * (0.7 + 0.6 * pow(clamp(1.0 - dot(n, to_cam), 0.0, 1.0), 2.0)); col = mix(col, vec3(0.62, 0.70, 0.74) * sk, mirror); metal = max(metal, mirror * 0.95); }
	ALBEDO = mix(col, vec3(0.72), 0.85 * data_view); METALLIC = metal * (1.0 - data_view); ROUGHNESS = clamp(rough, 0.03, 1.0); SPECULAR = sp; AO = ao; AO_LIGHT_AFFECT = 0.35; EMISSION = glow * (1.0 - data_view);
}
