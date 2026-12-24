// One opaque material for every building and lot mesh, near and far.
// Vertex data (see MeshBuf.cs):
//   UV      metres along / up the surface            UV2     facade grid (bays, floors), parking grid or sign atlas uv
//   CUSTOM0 tint rgb (sRGB), texture layer           CUSTOM1 kind, style, bay width * 16, floor height * 32
//   CUSTOM2 trim index, ao, height code, night glow  CUSTOM3 pivot x, pivot z (0..1 of the lot), flags, bay count (0 = keep grid)
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_schlick_ggx;
#include "ground_common.gdshaderinc"

global uniform float night;
global uniform float data_view;
global uniform float dry_land;

instance uniform float construct = 1.0;
instance uniform float powered = 1.0;
instance uniform float decay = 0.0;
instance uniform float highlight = 0.0;
instance uniform float tint_seed = 0.0;
// Lot corners moved in lot space (metres): front = FL.xz, FR.xz; back = BL.xz, BR.xz.
instance uniform vec4 warp_front = vec4(0.0);
instance uniform vec4 warp_back = vec4(0.0);
instance uniform vec2 lot_size = vec2(16.0);
// 1 where the left (x) or right (y) side of the lot faces a street: blind walls on that side get windows.
instance uniform vec2 open_sides = vec2(0.0);

uniform sampler2DArray tex_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_normal : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_signs : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 styles[192];   // 4 per facade style, see FacadeStyles.cs
uniform vec4 trims[64];     // linear rgb, metalness
uniform vec4 layers[32];    // 1/width, 1/height, normal strength, metalness

const int K_SURFACE = 0, K_FACADE = 1, K_LAWN = 2, K_PARKING = 3, K_SIGN = 4, K_LAMP = 5, K_WATER = 6, K_BEACON = 7;

// ---- BRANDS begin: signs and painted parts that show the business in this building (kind 8, see Brands.cs and LotSigns.cs).
// Style byte: bits 0-2 what (0 sign, 1 square logo, 2 and 3 the same as loose letters on the wall, 4-6 plain surface in a brand colour, 7 neon), bits 3-5 pool. Floor byte: number of the shop in the building.
const int K_BRAND = 8;
instance uniform int brand = 0; // Brands.For(look, wealth, seed).Id
uniform sampler2D tex_brands : source_color, filter_linear_mipmap_anisotropic, repeat_disable; // rgb day look, a how much it shines at night
uniform sampler2D brand_colors : filter_nearest, repeat_disable; // sRGB, one column per brand
uniform ivec4 brand_pools[15];
uniform ivec2 brand_tiers;
const int BRAND_MIX[7] = { 0, 1, 2, 0, 4, 2, 1 };
int brand_at(int id, int slot, int pool) { // same as Brands.Slot
	if (slot <= 0) return id;
	int t = id < brand_tiers.x ? 0 : (id < brand_tiers.y ? 1 : 2), p = pool == 0 ? BRAND_MIX[(id + slot) % 7] : pool - 1, k = id * 5 + slot;
	ivec4 r = brand_pools[t * 5 + p];
	bool chain = r.w == 0 || (r.y > 0 && (id + slot * 3) % 4 != 0);
	int first = chain ? r.x : r.z, n = max(chain ? r.y : r.w, 1), b = first + k % n;
	return b == id ? first + (k + 1) % n : b;
}
// ---- BRANDS end

varying flat vec4 v_tint;   // rgb, layer
varying flat vec4 v_mat;    // kind, style, bay width, floor height
varying flat vec4 v_trim;   // rgb, metalness
varying flat vec2 v_misc;   // seed, building height
varying vec4 v_uv;          // uv, uv2
varying vec4 v_pos;         // world xz, lot y, ao
varying float v_glow;
varying vec3 v_tan;

float hash1(float n) { return fract(sin(n * 12.9898) * 43758.547); }
float hash2(vec2 p) { p = fract(p * vec2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x + p.y); }
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }

void vertex() {
	vec4 c1 = CUSTOM1 * 255.0, c2 = CUSTOM2 * 255.0, c3 = CUSTOM3 * 255.0;
	int flags = int(c3.z + 0.5), mode = flags & 3;
	bool prop = (flags & 4) != 0, paint = (flags & 8) != 0;
	vec3 p = VERTEX, n = NORMAL;
	vec2 uv = UV, g = UV2;
	if ((flags & 16) != 0) { // wind turbine rotor turns about the hub, 90 m up
		float a = TIME * 0.9 + tint_seed * 5.0, ca = cos(a), sa = sin(a); mat2 m = mat2(vec2(ca, sa), vec2(-sa, ca));
		p.xy = m * (p.xy - vec2(0.0, 90.0)) + vec2(0.0, 90.0); n.xy = m * n.xy;
	}
	float height = c2.z * c2.z / 160.0;
	bool level = abs(n.y) > 0.9;

	// construction: everything above the current level is squashed onto it, loose props wait below ground
	if (construct < 0.999) {
		if (prop) p.y = min(p.y, -1.5);
		else if (p.y > 0.12) {
			float top = max(0.4, (height + 0.5) * smoothstep(0.02, 0.62, construct));
			if (p.y > top) { if (!level) { uv.y -= p.y - top; g.y -= (p.y - top) * 32.0 / max(c1.w, 1.0); } p.y = top; }
		}
	}
	float lot_y = p.y;

	// fit the rectangular lot to the real one
	float bay = c1.z / 16.0;
	vec2 tdir = vec2(1.0, 0.0);
	if (dot(abs(warp_front) + abs(warp_back), vec4(1.0)) > 0.001) {
		vec2 h = lot_size * 0.5;
		vec2 fl = vec2(-h.x, h.y) + warp_front.xy, fr = h + warp_front.zw, bl = -h + warp_back.xy, br = vec2(h.x, -h.y) + warp_back.zw;
		vec2 pivot = (CUSTOM3.xy - 0.5) * lot_size;
		vec2 q = (mode == 0 ? p.xz : pivot) / lot_size + 0.5;
		vec2 pos = mix(mix(bl, br, q.x), mix(fl, fr, q.x), q.y);
		vec2 jx = mix(br - bl, fr - fl, q.y) / lot_size.x, jz = mix(fl - bl, fr - br, q.x) / lot_size.y;
		float det = max(jx.x * jz.y - jx.y * jz.x, 0.02), lx = max(length(jx), 0.05);
		tdir = jx / lx;
		if (mode == 0) {
			p.xz = pos;
			if (level) uv = vec2(p.x, -p.z);
			else {
				vec2 t = normalize(vec2(n.z, -n.x));
				float stretch = length(jx * t.x + jz * t.y), bays = floor(c3.w + 0.5);
				uv.x *= stretch;
				if (bays > 0.5) { float m = max(1.0, floor(bays * stretch + 0.5)) / bays; g.x *= m; bay *= stretch / m; }
				else bay *= stretch;
			}
			n = normalize(vec3((jz.y * n.x - jx.y * n.z) / det, n.y, (jx.x * n.z - jz.x * n.x) / det));
		} else {
			float s = clamp(min(lx, det / lx), 0.3, 1.0);
			vec2 d = (p.xz - pivot) * s, side = vec2(-tdir.y, tdir.x);
			p.xz = pos + tdir * d.x + side * d.y;
			if (mode == 1 && p.y > 0.0) p.y = 0.06 + (p.y - 0.06) * s;
			n = vec3(tdir.x * n.x + side.x * n.z, n.y, tdir.y * n.x + side.y * n.z);
		}
	}
	VERTEX = p;
	NORMAL = n;
	v_tan = MODELVIEW_NORMAL_MATRIX * (level ? vec3(tdir.x, 0.0, tdir.y) : normalize(vec3(n.z, 0.0, -n.x)));

	vec3 tint = to_lin(CUSTOM0.rgb);
	// painted walls and roofs drift in hue and brightness from lot to lot
	vec3 r = vec3(hash1(tint_seed + 1.3), hash1(tint_seed + 7.1), hash1(tint_seed + 13.7)) - 0.5;
	tint *= paint ? 1.0 + r.x * 0.20 + (r - (r.x + r.y + r.z) / 3.0) * vec3(0.09, 0.06, 0.10) : vec3(1.0 + r.x * 0.05);
	v_tint = vec4(tint, floor(CUSTOM0.a * 255.0 + 0.5));
	float kind = floor(c1.x + 0.5);
	if (((flags & 32) != 0 && open_sides.x < 0.5) || ((flags & 64) != 0 && open_sides.y < 0.5)) kind = float(K_SURFACE);
	v_mat = vec4(kind, floor(c1.y + 0.5), max(bay, 0.05), max(c1.w / 32.0, 0.05));
	v_trim = trims[int(c2.x + 0.5) & 63];
	v_misc = vec2(fract(dot(CUSTOM0.rgb, vec3(3.1, 7.7, 1.9)) + dot(round(NORMAL.xz * 2.0), vec2(0.37, 0.71)) + hash1(tint_seed)), height);
	v_uv = vec4(uv, g);
	vec3 w = (MODEL_MATRIX * vec4(p, 1.0)).xyz;
	v_pos = vec4(w.xz, lot_y, CUSTOM2.y);
	v_glow = CUSTOM2.w;
	// ---- BRANDS begin
	if (int(v_mat.x + 0.5) == K_BRAND) {
		int style = int(v_mat.y + 0.5), what = style & 7, id = brand_at(brand, int(c1.w + 0.5), style >> 3);
		if (what > 3) { v_tint.rgb = to_lin(texelFetch(brand_colors, ivec2(id, what - 4), 0).rgb); v_mat.x = float(what == 7 ? K_LAMP : K_SURFACE); }
		else v_uv.zw = ((what & 1) == 0 ? vec2(float(id % 8) * 256.0, float(id / 8) * 64.0) + 1.0 + g * vec2(254.0, 62.0) : vec2(float(id % 42) * 48.0, 3520.0 + float(id / 42) * 48.0) + 1.0 + g * 46.0) / vec2(2048.0, 4096.0);
		if (what < 4) v_mat.z = textureLod(tex_brands, ((what & 1) == 0 ? vec2(float(id % 8) * 256.0 + 252.0, float(id / 8) * 64.0 + 32.0) : vec2(float(id % 42) * 48.0 + 2.0, 3522.0 + float(id / 42) * 48.0)) / vec2(2048.0, 4096.0), 0.0).a; if (what == 2 && abs(textureLod(tex_brands, vec2(float(id % 8) * 256.0 + 3.0, float(id / 8) * 64.0 + 32.0) / vec2(2048.0, 4096.0), 0.0).a - 0.52) < 0.05) v_mat.w = 0.56; else if (what < 4) v_mat.w = v_mat.z; // some logos stand on a field that glows a little
		v_mat.y = what > 1 ? 1.0 : 0.0;
	}
	// ---- BRANDS end
}

// Coverage of [a, b] in a repeating unit cell, box filtered over a pixel of width w (no aliasing at any distance).
float pulse(float x, float w, float a, float b) {
	vec2 f = vec2(x - 0.5 * w, x + 0.5 * w);
	vec2 r = clamp(fract(f) - a, 0.0, b - a) + floor(f) * (b - a);
	return (r.y - r.x) / w;
}
// 1 where |d| < half, softened over a pixel
float line(float d, float half_w, float px) { return clamp((half_w - abs(d)) / px + 0.5, 0.0, 1.0) * min(1.0, 2.0 * half_w / px); }

void fragment() {
	int kind = int(v_mat.x + 0.5);
	float layer = v_tint.a;
	vec4 lp = layers[int(layer + 0.5)];
	vec3 N = normalize(NORMAL), T = normalize(v_tan - N * dot(v_tan, N)), B = cross(N, T);
	vec3 vts = vec3(dot(VIEW, T), dot(VIEW, B), dot(VIEW, N));
	vec2 uv = v_uv.xy;
	float y = v_pos.z, dist = -VERTEX.z;
	float ao = v_pos.w;
	vec3 emit = vec3(0.0);
	vec3 warm = vec3(1.0, 0.76, 0.48);
	float alive = powered * (1.0 - step(0.6, decay));

	if (kind == K_LAWN) uv = v_pos.xy * vec2(1.0, -1.0);
	vec3 st = vec3(uv.x * lp.x, -uv.y * lp.y, layer);
	vec4 ca = texture(tex_albedo, st), cn = texture(tex_normal, st);
	vec3 alb = 2.0 * ca.rgb * mix(vec3(0.82), v_tint.rgb, ca.a);
	vec2 nm = (cn.rg * 2.0 - 1.0) * lp.z;
	float rough = cn.b, metal = lp.w, spec = 0.4;
	ao *= mix(1.0, cn.a, 0.7);
	if (y > 0.14 && kind != K_LAWN) ao *= 0.6 + 0.4 * smoothstep(0.1, 1.7, y); // contact shade near the ground

	// soft large-scale variation so walls and paving are not one flat tone
	float mac = gc_noise(vec2(uv.x * 0.31 + v_misc.x * 40.0, uv.y * 0.13));
	alb *= 0.93 + 0.14 * mac;

	bool building = construct < 0.999 && kind != K_LAWN && kind != K_PARKING && y > 0.14;
	float clad = v_misc.y * smoothstep(0.55, 0.98, construct) * 1.04;
	bool frame_look = building && y > clad;

	if (kind == K_FACADE && !frame_look) {
		int si = int(v_mat.y + 0.5) * 4;
		vec4 A = styles[si], S1 = styles[si + 1], S2 = styles[si + 2], S3 = styles[si + 3];
		int fl = int(S3.z + 0.5);
		vec2 g = v_uv.zw, cs = v_mat.zw;
		vec2 fw = max(fwidth(g), vec2(0.0005));
		vec2 cell = floor(g), f = g - cell;
		if ((fl & 64) != 0) A.xy += (hash2(cell + v_misc.x * 13.0) - 0.5) * 0.36 * (1.0 - smoothstep(0.3, 0.9, fw.x)); // windows step sideways from floor to floor
		vec2 mp = fw * cs;                       // metres per pixel
		float px = max(mp.x, mp.y);
		float near = 1.0 - smoothstep(0.05, 0.14, px);
		float blur = smoothstep(0.3, 0.9, max(fw.x, fw.y)); // several windows per pixel: use averages
		vec2 r0 = A.xz * cs, r1 = A.yw * cs, sz = r1 - r0;
		float wx = pulse(g.x, fw.x, A.x, A.y), wy = pulse(g.y, fw.y, A.z, A.w), win = wx * wy;
		vec3 wall = alb;
		if ((fl & 128) != 0) { // segmental arch with a ring of stone
			float ax = (f.x - 0.5 * (A.x + A.y)) / (0.5 * (A.y - A.x)), in_arch = step(abs(ax), 1.0);
			float d = (A.w - f.y) * cs.y - min(0.2 * sz.x, 0.4) * ax * ax, open = clamp(d / max(px, 0.004) + 0.5, 0.0, 1.0);
			win *= mix(1.0, open, in_arch);
			float ring = in_arch * (1.0 - open) * clamp((d + 0.24) / max(px, 0.004) + 0.5, 0.0, 1.0);
			alb = mix(alb, v_trim.rgb * 0.85, ring); nm *= 1.0 - ring;
		}

		// spandrel panels, floor bands, sills and lintels
		if ((fl & 8) != 0) {
			float sp = (1.0 - wy) * wx;
			alb = mix(alb, v_trim.rgb * (0.9 + 0.2 * mac), sp); rough = mix(rough, 0.22, sp); metal = mix(metal, v_trim.a * 0.8, sp); nm *= 1.0 - sp;
		}
		if ((fl & 4) != 0) {
			float b = pulse(g.y + 0.5, fw.y, 0.5 - 0.13 / cs.y, 0.5 + 0.13 / cs.y);
			alb = mix(alb, v_trim.rgb, b); nm *= 1.0 - b; ao *= 1.0 - 0.35 * pulse(g.y, fw.y, 1.0 - 0.34 / cs.y, 1.0 - 0.13 / cs.y);
		}
		if ((fl & 1) != 0) {
			float ex = 0.07 / cs.x, sx = pulse(g.x, fw.x, max(A.x - ex, 0.0), min(A.y + ex, 1.0));
			float s = sx * pulse(g.y, fw.y, max(A.z - 0.1 / cs.y, 0.0), A.z);
			alb = mix(alb, v_trim.rgb, s); nm *= 1.0 - s;
			ao *= 1.0 - 0.4 * sx * pulse(g.y, fw.y, max(A.z - 0.2 / cs.y, 0.0), max(A.z - 0.1 / cs.y, 0.0001));
		}
		if ((fl & 2) != 0) {
			float ex = 0.12 / cs.x;
			float s = pulse(g.x, fw.x, max(A.x - ex, 0.0), min(A.y + ex, 1.0)) * pulse(g.y, fw.y, A.w, min(A.w + 0.18 / cs.y, 1.0));
			alb = mix(alb, v_trim.rgb, s); nm *= 1.0 - s;
		}

		// window: recess with parallax, frame, glass, room behind
		float rnd = hash2(cell + v_misc.x * 91.7), rnd2 = hash2(cell.yx * 1.7 + v_misc.x * 37.0 + 5.0);
		vec2 slope = vts.xy / max(vts.z, 0.12);
		vec2 q = f * cs - slope * S1.w * near;
		vec2 over = max(r0 - q, q - r1);
		float jamb = clamp(max(over.x, over.y) / max(px, 0.004) + 0.5, 0.0, 1.0) * near;
		vec2 e = min(q - r0, r1 - q);
		vec2 m = abs(fract((q - r0) / sz * S1.yz + 0.5) - 0.5) / S1.yz * sz;
		m = mix(m, vec2(9.0), step(S1.yz, vec2(1.5)));
		float mw = S1.x * 0.4;
		float exact = max(max(line(min(e.x, e.y), S1.x, px), 0.0), max(line(m.x, mw, mp.x), line(m.y, mw, mp.y)));
		float avgf = clamp(2.0 * S1.x * (1.0 / sz.x + 1.0 / sz.y) + 2.0 * mw * ((S1.y - 1.0) / sz.x + (S1.z - 1.0) / sz.y), 0.0, 0.8);
		float frm = mix(avgf, exact, 1.0 - smoothstep(0.1, 0.35, px));

		// room (interior mapping) with curtains or blinds
		float deep = 3.5 + 3.0 * rnd2;
		vec3 dir = -vec3(vts.xy, max(vts.z, 0.05));
		vec3 room = vec3(0.30, 0.28, 0.25);
		float cur = 0.0; vec3 cloth = vec3(0.62, 0.58, 0.52);
		int cm = int(S3.y + 0.5);
		vec2 lw = clamp((q - r0) / sz, 0.0, 1.0);
		if (near > 0.0) {
			vec2 dxy = mix(dir.xy, vec2(0.001), step(abs(dir.xy), vec2(0.001)));
			vec2 tw = max((step(0.0, dxy) * cs - q) / dxy, vec2(0.0));
			float tz = deep / -dir.z, tt = min(min(tw.x, tw.y), tz);
			vec3 hit = vec3(q, 0.0) + dir * tt;
			vec3 wc = mix(vec3(0.62, 0.58, 0.52), vec3(0.45, 0.52, 0.55), rnd2) * (0.8 + 0.4 * hash1(rnd * 7.0));
			vec3 rc = tt == tz ? wc : (tt == tw.x ? wc * 0.75 : (dir.y > 0.0 ? vec3(0.78) : vec3(0.26, 0.19, 0.13)));
			if (tt == tz) {
				float furn = step(hit.y, 0.35 * cs.y + 0.35 * cs.y * hash2(vec2(floor(hit.x * 1.6), rnd * 50.0)));
				vec3 goods = vec3(hash1(floor(hit.x * 3.0) + rnd * 9.0), hash1(floor(hit.y * 3.0) + rnd * 5.0), hash1(floor(hit.x * 3.0) * 1.7 + 3.0));
				rc = mix(rc, cm == 3 ? 0.15 + 0.6 * goods : wc * 0.35, furn);
			}
			rc *= exp(hit.z * 0.16);
			room = mix(room, rc, near);
		}
		if (cm == 1) { // curtains drawn a random amount from both sides
			float open = rnd < 0.18 ? 0.5 : rnd2 * 0.34;
			cur = mix(open * 2.0, smoothstep(0.5 - open - 0.02, 0.5 - open + 0.02, abs(lw.x - 0.5)), near);
			cloth = mix(vec3(0.72, 0.68, 0.62), mix(vec3(0.55, 0.35, 0.25), vec3(0.4, 0.47, 0.52), rnd), rnd2 * 0.7) * mix(0.85, 0.7 + 0.3 * sin(lw.x * sz.x * 55.0), near);
		} else if (cm == 2) { // blinds from the top
			float down = rnd < 0.35 ? 0.0 : (rnd > 0.85 ? 1.0 : rnd2 * 0.7);
			cur = mix(down, step(1.0 - down, lw.y), near);
			cloth = vec3(0.6, 0.6, 0.57) * mix(0.8, 0.72 + 0.28 * step(0.3, fract(lw.y * sz.y * 16.0)), near * (1.0 - smoothstep(0.01, 0.03, px)));
		}
		cur = mix(cur, 0.3, blur);
		vec3 inside = mix(room, cloth, cur * 0.9);

		// derelict: boarded up or broken
		float board = step(rnd, decay * 0.45) * step(0.001, decay) * (1.0 - blur), broken = step(1.0 - decay * 0.4, rnd2) * (1.0 - board);

		// coated glass mirrors the sky; a made-up skyline breaks up the reflection
		float refl = S2.a * (1.0 - 0.7 * decay);
		vec2 tilt = (vec2(rnd, rnd2) - 0.5) * 0.035 * refl * (1.0 - blur);
		vec3 Ng = normalize(N + T * tilt.x + B * tilt.y);
		vec3 rw = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, Ng), 0.0)).xyz;
		float az = atan(rw.x, rw.z) * 5.0 + v_misc.x * 6.0, sky_h = 0.05 + 0.28 * hash1(floor(az)) + 0.12 * hash1(floor(az * 3.1));
		float town = (1.0 - smoothstep(sky_h - 0.03, sky_h + 0.03, rw.y)) * (0.45 + 0.3 * hash1(floor(az * 3.1) + 9.0));
		vec3 galb = mix(mix(room * 0.16, cloth * 0.38, cur * 0.9), S2.rgb * mix(1.0, 0.45, town) * (0.92 + 0.16 * rnd * (1.0 - blur)), refl);
		float gmet = refl * 0.92, grough = mix(0.08, 0.2, blur);
		galb = mix(galb, vec3(0.012), broken * step(0.35, hash2(floor(lw * 5.0) + cell)));
		grough = mix(grough, 0.7, max(broken, 0.6 * decay));

		// lights at night: more windows switch on as it gets darker
		float on = step(rnd2 * 0.97 + 0.01, S3.x * night), lit = mix(on, S3.x * night, blur) * alive * (1.0 - board);
		vec3 lamp = mix(vec3(1.0, 0.60, 0.28), vec3(0.86, 0.93, 1.0), clamp(S3.w + (rnd - 0.5) * 0.45, 0.0, 1.0));
		vec3 gemit = lamp * mix(inside, vec3(0.42), 0.35) * lit * (0.3 + 1.5 * rnd * rnd) * 2.6 * (1.0 - frm);

		vec3 fcol = v_trim.rgb; if ((fl & 16) != 0) fcol = vec3(0.045, 0.047, 0.05);
		vec3 wcol = mix(galb, fcol, frm);
		float wmet = mix(gmet, (fl & 16) != 0 ? 0.3 : 0.0, frm), wrough = mix(grough, 0.45, frm);
		vec3 ply = vec3(0.36, 0.26, 0.16) * (0.75 + 0.25 * step(0.06, fract(lw.y * 5.0))) * (0.8 + 0.4 * rnd2);
		wcol = mix(wcol, ply, board); wmet *= 1.0 - board; wrough = mix(wrough, 0.9, board);
		vec3 jcol = wall * (over.y > over.x ? (q.y > r1.y ? 0.35 : 1.05) : 0.62);
		if ((fl & 16) != 0) jcol = fcol;
		wcol = mix(wcol, jcol, jamb); wmet *= 1.0 - jamb; wrough = mix(wrough, 0.8, jamb);
		// shade at the top and side of the recess
		float shade = 1.0 - 0.45 * exp(-max(e.y, 0.0) * 6.0) * step(r0.y + sz.y * 0.5, q.y) * near * step(0.05, S1.w);

		alb = mix(alb, wcol * shade, win); rough = mix(rough, wrough, win); metal = mix(metal, wmet, win);
		nm *= 1.0 - win; spec = mix(spec, 0.75, win * (1.0 - frm) * (1.0 - jamb));
		emit += gemit * win * (1.0 - jamb);
		N = normalize(mix(N, Ng, win * (1.0 - frm)));

		if ((fl & 32) != 0) { // far stand-in for balconies: solid front, dark recess above
			float rail = pulse(g.y, fw.y, 0.0, 1.15 / cs.y);
			alb = mix(alb, wall, rail); metal *= 1.0 - rail; rough = mix(rough, 0.7, rail); emit *= 1.0 - rail; ao *= mix(0.55, 1.0, rail);
		}
	} else if (kind == K_LAWN) {
		alb *= grass_macro_tint(v_pos.xy) * mix(vec3(1.0), vec3(1.26, 0.90, 0.84), dry_land);
		float dry = clamp(decay * 1.3 - 0.3 * gc_noise(v_pos.xy * 0.7), 0.0, 1.0);
		vec3 dead = mix(vec3(0.20, 0.155, 0.075), vec3(0.11, 0.10, 0.045), gc_noise(v_pos.xy * 0.45)) * (0.4 + 1.2 * ca.g);
		alb = mix(alb, dead, dry);
	} else if (kind == K_PARKING) {
		// uv2.x counts bays, uv2.y runs 0..1 along a bay
		vec2 g = v_uv.zw, fw = max(fwidth(g), vec2(0.0005));
		float w = 0.05 / v_mat.z, l = 0.05 / v_mat.w;
		float ln = pulse(g.x + 0.5, fw.x, 0.5 - w, 0.5 + w);
		if (v_mat.y > 0.5) ln = max(ln, pulse(g.y + 0.5, fw.y, 0.5 - l, 0.5 + l));
		ln *= (0.55 + 0.45 * smoothstep(0.25, 0.6, gc_noise(v_pos.xy * 2.3))) * (1.0 - 0.6 * decay);
		float oil = smoothstep(0.5, 0.15, length((fract(g) - vec2(0.5, 0.42)) * vec2(2.2, 2.6))) * step(0.45, hash2(floor(g) + v_misc.x * 17.0));
		alb *= 1.0 - 0.35 * oil * (1.0 - smoothstep(0.2, 0.6, fw.x));
		alb = mix(alb, v_trim.rgb, ln); nm *= 1.0 - 0.7 * ln;
	} else if (kind == K_SIGN) {
		float t = texture(tex_signs, v_uv.zw).r;
		alb = mix(alb, v_trim.rgb, t); nm *= 0.2; rough = 0.4;
		float lit = night * alive;
		emit += (v_mat.y > 0.5 ? mix(v_tint.rgb * 0.8, v_trim.rgb * 2.2, t) : mix(vec3(0.0), v_trim.rgb * 2.4, t)) * lit;
		alb *= 1.0 - 0.5 * decay;
	} else if (kind == K_BRAND) { // BRANDS
		vec4 t = texture(tex_brands, v_uv.zw); float lit = night * alive;
		if (v_mat.y > 0.5) { float lo = fract(v_uv.z * 8.0) < 0.242 ? v_mat.w : v_mat.z, c = clamp((t.a - lo) / (0.84 - lo), 0.0, 1.0); alb = mix(alb, v_trim.rgb, c); nm *= 1.0 - c; rough = mix(rough, 0.35, c); metal = mix(metal, 0.0, c); emit += max(v_trim.rgb, vec3(0.30, 0.27, 0.22)) * c * 2.2 * lit; }
		else { alb = t.rgb; nm *= 0.15; rough = 0.4; metal = 0.0; emit += t.rgb * t.a * 2.0 * lit; }
		alb *= 1.0 - 0.5 * decay;
	} else if (kind == K_LAMP) {
		alb = v_tint.rgb; rough = 0.3; nm = vec2(0.0);
		emit += v_tint.rgb * 4.0 * night * alive;
	} else if (kind == K_BEACON) {
		alb = v_tint.rgb; emit += vec3(4.0, 0.12, 0.05) * night * powered * smoothstep(0.2, 0.6, sin(TIME * 2.6 + v_misc.x * 6.0));
	} else if (kind == K_WATER) {
		vec2 w = v_pos.xy; float t = TIME * 0.6;
		nm = vec2(sin(w.x * 5.0 + t * 2.1 + sin(w.y * 3.0)), cos(w.y * 5.7 - t * 1.7 + sin(w.x * 2.3))) * 0.035 * exp(-dist * 0.01);
		alb = v_tint.rgb * (0.85 + 0.3 * gc_noise(w * 1.5)); rough = 0.06; spec = 0.7; metal = 0.0;
	}

	if (frame_look) {
		// bare structure above the cladding: timber boards on houses, slabs and columns on larger buildings
		vec2 fwu = max(fwidth(uv), vec2(0.002));
		if (abs(N.y) > 0.5) { alb = v_misc.y < 13.0 ? vec3(0.42, 0.30, 0.17) : vec3(0.36, 0.355, 0.34); metal = 0.0; rough = 0.9; }
		else if (v_misc.y < 13.0) {
			float stud = pulse(uv.x / 0.6, fwu.x / 0.6, 0.42, 0.58), plate = pulse(y / 2.9, fwu.y / 2.9, 0.0, 0.07);
			alb = mix(vec3(0.33, 0.22, 0.12), vec3(0.52, 0.38, 0.22), max(stud, plate)) * (0.85 + 0.3 * mac); metal = 0.0; rough = 0.9;
			ao *= mix(0.6, 1.0, max(stud, plate));
		} else {
			float slab = pulse(y / 3.4, fwu.y / 3.4, 0.0, 0.1), col = pulse(uv.x / 4.5, fwu.x / 4.5, 0.0, 0.12);
			float solid = max(slab, col);
			float cy = fract(y / 3.4);
			alb = mix(vec3(0.05, 0.048, 0.045) + 0.05 * cy, vec3(0.38, 0.375, 0.36) * (0.85 + 0.3 * mac), solid);
			// scaffold tubes and sheeting on part of the front
			float tube = max(pulse(uv.x / 2.25, fwu.x / 2.25, 0.0, 0.03), pulse(y / 1.7, fwu.y / 1.7, 0.0, 0.035));
			float sheet = step(0.55, hash2(floor(vec2(uv.x / 4.5, y / 6.8)) + v_misc.x * 31.0));
			alb = mix(alb, vec3(0.10, 0.30, 0.20) * (0.8 + 0.4 * gc_noise(uv * vec2(3.0, 0.6))), sheet * 0.8);
			alb = mix(alb, vec3(0.42, 0.42, 0.40), tube);
			metal = 0.0; rough = 0.85; emit += warm * 0.5 * night * step(0.93, hash2(floor(vec2(uv.x / 4.5, y / 3.4)))) * (1.0 - solid);
		}
		nm = vec2(0.0);
	} else if (construct < 0.97 && y < 0.14 && abs(N.y) > 0.5) {
		// building site: bare earth
		alb = mix(vec3(0.17, 0.115, 0.07), vec3(0.26, 0.19, 0.125), gc_noise(v_pos.xy * 0.6)) * (0.6 + 1.1 * ca.g); metal = 0.0; rough = 0.95; nm *= 0.6;
	}

	if (decay > 0.01 && kind != K_LAWN) {
		// streaks below ledges, blotches, moss near the ground
		float streak = gc_noise(vec2(uv.x * 2.6 + 11.0, uv.y * 0.22)) * 0.6 + gc_noise(uv * 0.9) * 0.4;
		float d = decay * smoothstep(0.25, 0.75, streak);
		alb = mix(alb, vec3(dot(alb, vec3(0.3, 0.6, 0.1))) * vec3(0.62, 0.58, 0.50), 0.35 * decay + 0.4 * d);
		alb = mix(alb, vec3(0.055, 0.075, 0.03), decay * 0.5 * smoothstep(1.6, 0.0, y) * smoothstep(0.35, 0.7, streak));
		rough = mix(rough, 0.92, decay * 0.7 * (1.0 - metal)); emit *= 1.0 - 0.9 * decay;
	}

	emit += alb * warm * v_glow * v_glow * night * alive * 3.2;
	alb *= mix(1.0, ao, 0.55);

	// selection tint
	emit += vec3(0.16, 0.42, 0.85) * highlight * (0.10 + 0.55 * pow(1.0 - clamp(vts.z, 0.0, 1.0), 3.0));

	alb = mix(alb, vec3(0.72), 0.85 * data_view); emit *= 1.0 - data_view; metal *= 1.0 - data_view; rough = mix(rough, 0.9, data_view);
	ALBEDO = alb; EMISSION = emit; ROUGHNESS = clamp(rough, 0.04, 1.0); METALLIC = metal; SPECULAR = spec;
	AO = ao; AO_LIGHT_AFFECT = 0.0;
	NORMAL = normalize(N + T * nm.x + B * nm.y);
}
