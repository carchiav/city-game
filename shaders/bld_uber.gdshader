// One opaque material for every building and lot mesh, near and far.
// Vertex data (see MeshBuf.cs):
//   UV      metres along / up the surface            UV2     facade grid (bays, floors), parking grid or sign atlas uv
//   CUSTOM0 tint rgb (sRGB), texture layer           CUSTOM1 kind, style, bay width * 16, floor height * 32
//   CUSTOM2 trim index, ao, height code, night glow  CUSTOM3 pivot x, pivot z (0..1 of the lot), flags, bay count (0 = keep grid)
//   flags: 1 and 2 how it bends (Fit), 4 loose prop, 8 painted, 16 rotor, 32 and 64 blind walls, 128 keeps to the snug outline
// BuildingFactory compiles this file four times. With FAR defined it draws the merged blocks of far buildings (FarMesh.cs): corners
// are already bent, turned to the world and tinted, and what differs per building comes from a small table per block (FarRows).
//   CUSTOM1 kind, style, bay width in whole metres, floor height * 32     CUSTOM2 trim index, ao, height code, night glow
//   CUSTOM3 row in the table (low, high byte), pattern seed, rest of the bay width * 256; CUSTOM0.a layer + 128 for loose props
// Integrated graphics spend most of their time fetching what corners carry, in every pass: depth, shadows and colour. FAR with STILL
// never writes VERTEX, so the engine draws depth and shadows of a block from bare positions, at a third of the cost. It serves
// every block without building sites or detailed models in it. FIT does the same for a detailed mesh that was bent for one lot.
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_schlick_ggx;
#include "res://shaders/ground_common.gdshaderinc"

global uniform float night;
global uniform float data_view;
global uniform sampler2D data_map : source_color, filter_linear, repeat_disable;
global uniform vec4 map_dims; global uniform float data_tint; // 1 while the colors of a data map lie on the ground: buildings take them on too
global uniform float dry_land;
uniform vec3 players[3]; // the colors of the players, for what they have selected (Session.Lights)

#ifdef FAR
uniform ivec4 lots[512]; // sign number, ground height, turn of the lot, state: see FarRows in FarMesh.cs
#else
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
instance uniform int brand = 0; // Brands.For(look, wealth, seed).Id
#endif

uniform sampler2DArray tex_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_normal : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_signs : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 styles[192];   // 4 per facade style, see FacadeStyles.cs
uniform vec4 trims[64];     // linear rgb, metalness
uniform vec4 layers[32];    // 1/width, 1/height, normal strength, metalness

const int K_SURFACE = 0, K_FACADE = 1, K_LAWN = 2, K_PARKING = 3, K_SIGN = 4, K_LAMP = 5, K_WATER = 6, K_BEACON = 7, K_WELL = 9; // well: stairs down below the street, seen through a flat opening

// ---- BRANDS begin: signs and painted parts that show the business in this building (kind 8, see Brands.cs and LotSigns.cs).
// Style byte: bits 0-2 what (0 sign, 1 square logo, 2 and 3 the same as loose letters on the wall, 4-6 plain surface in a brand colour, 7 neon), bits 3-5 pool. Floor byte: number of the shop in the building.
const int K_BRAND = 8;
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

varying flat vec4 v_c0;     // CUSTOM0
varying flat vec4 v_c1;     // CUSTOM1
varying flat vec4 v_c2;     // CUSTOM2
varying flat vec4 v_c3;     // far: CUSTOM3; near: bay width, direction across the lot, pattern seed
varying vec4 v_uv;          // uv, uv2
varying vec4 v_pos;         // world xz, lot y, ao

float hash1(float n) { return fract(sin(n * 12.9898) * 43758.547); }
float hash2(vec2 p) { p = fract(p * vec2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x + p.y); }
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
#ifndef FAR
// Four random bytes of a building. FarBaker.Luck does the same sums, so a building keeps its colour and lit windows at any distance.
uvec4 luck() { uint h = floatBitsToUint(tint_seed); h = (h ^ (h >> 15u)) * 2654435761u; h = (h ^ (h >> 13u)) * 3266489917u; h ^= h >> 16u; return uvec4(h & 255u, (h >> 8u) & 255u, (h >> 16u) & 255u, h >> 24u); }
#endif

// Construction: everything above the current level is squashed onto it (a little stays of the order, so no two faces share a height). Loose props wait below ground and rise at the very end.
void raise(float built, bool prop, bool level, float height, float floor_h, inout vec3 p, inout vec2 uv, inout vec2 g) {
	float last = smoothstep(0.84, 1.0, built); if (prop) p.y = last > 0.0 ? p.y * last - 0.06 * (1.0 - last) : min(p.y, -1.5);
	else if (p.y > 0.12) {
		float top = max(0.4, (height + 0.5) * smoothstep(0.02, 0.62, built));
		if (p.y > top) { if (!level) { uv.y -= p.y - top; g.y -= (p.y - top) * 32.0 / max(floor_h, 1.0); } p.y = top + (p.y - top) * 0.004; }
	}
}

#if !defined(FAR) && !defined(FIT)
// Courts, drives and free-standing shops keep to a calmer outline that never gets much wider than the front: the same sums as Outline in LotBend.cs.
void snug(vec2 fl, vec2 fr, inout vec2 bl, inout vec2 br) {
	float most = 1.15 * max(distance(fl, fr), 0.9 * lot_size.x), w = distance(bl, br);
	if (w <= most) return;
	vec2 e = (br - bl) / w;
	bl += e * (clamp(((fl.x + fr.x) * 0.5 - bl.x) / max(e.x, 0.2), most * 0.5, w - most * 0.5) - most * 0.5); br = bl + e * most;
}
#endif

#ifdef FAR
void vertex() {
	vec3 p = VERTEX; vec2 uv = UV, g = UV2;
	ivec4 lot = lots[(int(CUSTOM3.x * 255.0 + 0.5) + int(CUSTOM3.y * 255.0 + 0.5) * 256) & 511];
	float ground = intBitsToFloat(lot.y); int built = lot.w & 255; p.y -= ground;
#ifndef STILL
	if (built < 255) raise(float(built) / 255.0, CUSTOM0.a > 0.5, abs(NORMAL.y) > 0.9, CUSTOM2.z * CUSTOM2.z * 406.406, CUSTOM1.w * 255.0, p, uv, g);
	p.y += ground;
	VERTEX = (lot.w & 512) != 0 ? vec3(0.0) : p; // zero where the detailed model stands
	p.y -= ground;
#endif
	v_c0 = CUSTOM0; v_c1 = CUSTOM1; v_c2 = CUSTOM2; v_c3 = CUSTOM3; v_uv = vec4(uv, g);
	v_pos = vec4(p.xz + MODEL_MATRIX[3].xz, p.y, CUSTOM2.y);
}
#else
void vertex() {
	vec4 c1 = CUSTOM1 * 255.0, c2 = CUSTOM2 * 255.0, c3 = CUSTOM3 * 255.0;
	int flags = int(c3.z + 0.5), mode = flags & 3;
	vec3 p = VERTEX, n = NORMAL;
	vec2 uv = UV, g = UV2;
#ifndef FIT
	if ((flags & 16) != 0) { // wind turbine rotor turns about the hub, 90 m up
		float a = TIME * 0.9 + tint_seed * 5.0, ca = cos(a), sa = sin(a); mat2 m = mat2(vec2(ca, sa), vec2(-sa, ca));
		p.xy = m * (p.xy - vec2(0.0, 90.0)) + vec2(0.0, 90.0); n.xy = m * n.xy;
	}
	bool level = abs(n.y) > 0.9;
	if (construct < 0.999) raise(construct, (flags & 4) != 0, level, c2.z * c2.z / 160.0, c1.w, p, uv, g);
#endif
	float lot_y = p.y;

	// fit the rectangular lot to the real one
	float bay = c1.z / 16.0;
	vec2 tdir = vec2(1.0, 0.0);
#ifndef FIT
	if (dot(abs(warp_front) + abs(warp_back), vec4(1.0)) > 0.001) {
		vec2 h = lot_size * 0.5;
		vec2 fl = vec2(-h.x, h.y) + warp_front.xy, fr = h + warp_front.zw, bl = -h + warp_back.xy, br = vec2(h.x, -h.y) + warp_back.zw;
		if (flags >= 128) snug(fl, fr, bl, br);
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
#endif

	// painted walls and roofs drift in hue and brightness from lot to lot
	uvec4 rnd = luck(); vec3 r = vec3(rnd.xyz) / 255.0 - 0.5;
	v_c0 = vec4(to_lin(CUSTOM0.rgb) * ((flags & 8) != 0 ? 1.0 + r.x * 0.20 + (r - (r.x + r.y + r.z) / 3.0) * vec3(0.09, 0.06, 0.10) : vec3(1.0 + r.x * 0.05)), CUSTOM0.a);
	v_c1 = CUSTOM1; v_c2 = CUSTOM2;
#ifndef FIT
	if (((flags & 32) != 0 && open_sides.x < 0.5) || ((flags & 64) != 0 && open_sides.y < 0.5)) v_c1.x = 0.0; // K_SURFACE
#endif
	uvec2 turn = uvec2(ivec2(round(n.xz * 2.0)) + 2); uvec3 rgb = uvec3(CUSTOM0.rgb * 255.0 + 0.5);
	v_c3 = vec4(bay, tdir, float((rgb.x * 79u + rgb.y * 197u + rgb.z * 49u + turn.x * 95u + turn.y * 182u + rnd.w) & 255u) / 256.0);
	v_uv = vec4(uv, g);
	vec3 w = (MODEL_MATRIX * vec4(p, 1.0)).xyz;
	v_pos = vec4(w.xz, lot_y, CUSTOM2.y);
}
#endif
// Coverage of [a, b] in a repeating unit cell, box filtered over a pixel of width w (no aliasing at any distance).
float pulse(float x, float w, float a, float b) {
	vec2 f = vec2(x - 0.5 * w, x + 0.5 * w);
	vec2 r = clamp(fract(f) - a, 0.0, b - a) + floor(f) * (b - a);
	return (r.y - r.x) / w;
}
// 1 where |d| < half, softened over a pixel
float line(float d, float half_w, float px) { return clamp((half_w - abs(d)) / px + 0.5, 0.0, 1.0) * min(1.0, 2.0 * half_w / px); }

// Flat roofs and paved yards are large and lie open to the sky: what rain, dust, tires and repairs leave on them. p on the map, q along the walls of the lot, own a random number per building, px metres in one pixel.
vec3 roof_wear(vec3 alb, vec2 p, vec2 q, float own, float px) {
	float a = gc_noise(p * 0.083 + own * 50.0), b = px < 1.5 ? mix(gc_noise(vec2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) * 0.37), 0.5, smoothstep(0.5, 1.5, px)) : 0.5, n = a * 0.62 + b * 0.38;
	// Some are painted white, most have gone gray or dusty, a few are tar.
	float kin = fract(own * 7.0 + 0.3); // one color for a whole roof: with the place in it a wide roof would change halfway across
	alb *= kin < 0.24 ? vec3(0.42, 0.42, 0.44) : kin < 0.36 ? vec3(0.78, 0.55, 0.43) : kin < 0.50 ? vec3(0.86, 0.75, 0.60) : kin < 0.62 ? vec3(0.60, 0.68, 0.62) : kin < 0.74 ? vec3(0.66, 0.68, 0.72) : vec3(1.08, 1.07, 1.04);
	alb *= mix(vec3(0.74, 0.72, 0.69), vec3(1.10), smoothstep(0.22, 0.74, n));
	// where water stands it leaves a dark floor and a rim of dirt
	float pond = n + 0.10 * b, floor_ = smoothstep(0.60, 0.66, pond); alb *= mix(vec3(1.0), vec3(0.83, 0.82, 0.80), floor_ * 0.8) * (1.0 - 0.20 * smoothstep(0.045, 0.0, abs(pond - 0.615)));
	if (px < 0.35) {
		// sheets glued side by side, and a patch here and there
		float w = max(px, 0.02), seam = smoothstep(0.03 + w, 0.0, abs(fract(q.x / 2.9) * 2.9 - 1.45)), fade = 1.0 - smoothstep(0.12, 0.35, px); alb *= 1.0 - 0.22 * seam * fade * min(1.0, 0.06 / w);
		vec2 c = q / vec2(5.8, 7.3); ivec2 id = ivec2(floor(c)); float h = gc_cell(id + int(own * 999.0)); vec2 e = abs(fract(c) - vec2(0.35 + 0.3 * h * 5.0, 0.5)) * vec2(5.8, 7.3) - vec2(0.7 + 3.0 * h, 1.2); if (h < 0.16) alb *= mix(1.0, h < 0.08 ? 0.76 : 1.14, smoothstep(w, -w, max(e.x, e.y)) * fade);
	}
	return alb;
}
vec3 yard_wear(vec3 alb, vec2 p, vec2 q, float own, float px, bool slabs) {
	float a = gc_noise(p * 0.061 + 3.0), b = px < 1.5 ? mix(gc_noise(vec2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) * 0.29 + 9.0), 0.5, smoothstep(0.5, 1.5, px)) : 0.5, n = a * 0.6 + b * 0.4;
	alb *= mix(vec3(0.60, 0.585, 0.565), vec3(0.96, 0.94, 0.905), smoothstep(0.20, 0.74, n));
	if (px < 0.4) {
		float fade = 1.0 - smoothstep(0.12, 0.4, px), w = max(px, 0.015);
		// the ways trucks take over the yard, one track for each side
		float t = gc_noise(p * 0.043 + own * 30.0), d = abs(t - 0.5) / max(length(vec2(dFdx(t), dFdy(t))) / px, 0.006); alb *= 1.0 - 0.26 * fade * smoothstep(0.34, 0.10, abs(abs(d) - 0.95)) * smoothstep(0.30, 0.60, b);
		// oil and rust
		alb *= mix(vec3(1.0), vec3(0.66, 0.62, 0.58), fade * smoothstep(0.70, 0.84, gc_noise(p * 0.83 + 21.0) * 0.75 + b * 0.25));
		if (slabs) { vec2 c = q / 4.4, e = (0.5 - abs(fract(c) - 0.5)) * 4.4; alb *= (0.95 + 0.09 * gc_cell(ivec2(floor(c)) + int(own * 777.0))) * (1.0 - 0.32 * fade * smoothstep(0.022 + w, 0.0, min(e.x, e.y)) * min(1.0, 0.05 / w)); }
	}
	return alb;
}

void fragment() {
	// unpack what the corners carried
	vec3 wn = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	vec4 v_mat = vec4(floor(v_c1.x * 255.0 + 0.5), floor(v_c1.y * 255.0 + 0.5), 0.0, max(v_c1.w * 7.96875, 0.05)); // kind, style, bay width, floor height
	vec4 v_trim = trims[int(v_c2.x * 255.0 + 0.5) & 63]; float v_glow = v_c2.w; // rgb, metalness
	vec2 v_misc = vec2(0.0, v_c2.z * v_c2.z * 406.406); // pattern seed, building height
#ifdef FAR
	ivec4 lot = lots[(int(v_c3.x * 255.0 + 0.5) + int(v_c3.y * 255.0 + 0.5) * 256) & 511]; int worn = (lot.w >> 11) & 3;
	float construct = float(lot.w & 255) / 255.0, powered = float((lot.w >> 8) & 1), highlight = (lot.w & 1024) != 0 ? 1.0 : ((lot.w >> 13) & 3) != 0 ? float(((lot.w >> 13) & 3) + 1) : 0.0, decay = worn == 0 ? 0.0 : worn == 1 ? 0.12 : worn == 3 ? 0.55 : 1.0;
	vec4 v_tint = vec4(to_lin(v_c0.rgb) * 1.25, float(int(v_c0.a * 255.0 + 0.5) & 127)); // rgb, layer
	v_mat.z = max(v_c1.z * 255.0 + v_c3.w * 0.99609375, 0.05); v_misc.x = v_c3.z * 0.99609375;
	vec3 v_tan = vec3(float((lot.z << 16) >> 16), 0.0, float(lot.z >> 16)) / 32767.0;
	int brand = lot.x; // BRAND: the shop sign number of the building. The near versions get it as an instance uniform of the same name.
#else
	vec4 v_tint = vec4(v_c0.rgb, floor(v_c0.a * 255.0 + 0.5));
	v_mat.z = max(v_c3.x, 0.05); v_misc.x = v_c3.w;
	vec3 v_tan = mat3(MODEL_MATRIX) * vec3(v_c3.y, 0.0, v_c3.z);
#endif
	if (abs(wn.y) < 0.9) v_tan = normalize(vec3(wn.z, 0.0, -wn.x));
	v_tan = mat3(VIEW_MATRIX) * v_tan;

	vec2 sign_uv = vec2(0.0);
	if (int(v_mat.x + 0.5) == K_BRAND) { // BRANDS: which business this sign belongs to, and where its logo is
		int style = int(v_mat.y + 0.5), what = style & 7, id = brand_at(brand, int(v_c1.w * 255.0 + 0.5), style >> 3); vec2 g = v_uv.zw;
		if (what > 3) { v_tint.rgb = to_lin(texelFetch(brand_colors, ivec2(id, what - 4), 0).rgb); v_mat.x = float(what == 7 ? K_LAMP : K_SURFACE); }
		else {
			bool wide = (what & 1) == 0; sign_uv = (wide ? vec2(float(id % 8) * 256.0, float(id / 8) * 64.0) + 1.0 + g * vec2(254.0, 62.0) : vec2(float(id % 42) * 48.0, 3520.0 + float(id / 42) * 48.0) + 1.0 + g * 46.0) / vec2(2048.0, 4096.0);
			v_mat.z = textureLod(tex_brands, (wide ? vec2(float(id % 8) * 256.0 + 252.0, float(id / 8) * 64.0 + 32.0) : vec2(float(id % 42) * 48.0 + 2.0, 3522.0 + float(id / 42) * 48.0)) / vec2(2048.0, 4096.0), 0.0).a;
			v_mat.w = what == 2 && abs(textureLod(tex_brands, vec2(float(id % 8) * 256.0 + 3.0, float(id / 8) * 64.0 + 32.0) / vec2(2048.0, 4096.0), 0.0).a - 0.52) < 0.05 ? 0.56 : v_mat.z; // some logos stand on a field that glows a little
		}
		v_mat.y = what > 1 ? 1.0 : 0.0;
	}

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

	int lay = int(layer + 0.5); // numbers of Tex in BuildingLayers.cs: 0 plain, 3 concrete, 11 asphalt, 13 gravel, 27 roofing
	if (kind <= K_PARKING && kind != K_FACADE && kind != K_LAWN && wn.y > 0.96) {
		float px = max(length(dFdx(v_pos.xy)), length(dFdy(v_pos.xy)));
		if (y > 2.4 && (lay == 27 || lay == 3 || lay == 13)) alb = roof_wear(alb, v_pos.xy, v_uv.xy, v_misc.x, px);
		else if (y < 0.3 && (lay == 3 || lay == 11)) alb = yard_wear(alb, v_pos.xy, v_uv.xy, v_misc.x, px, lay == 3);
	}

	else if (kind == K_SURFACE && lay >= 6 && lay <= 9 && wn.y > 0.3 && y > 2.0) // pitched roofs: every street a little different, and some parts of town brighter than others
		alb *= mix(vec3(0.72, 0.76, 0.82), vec3(1.12, 1.03, 0.94), smoothstep(0.25, 0.75, gc_noise(v_pos.xy * 0.0024 + 5.0))) * (0.86 + 0.26 * fract(v_misc.x * 9.0));

	bool building = construct < 0.999 && kind != K_LAWN && kind != K_PARKING && y > 0.14;
	float clad = v_misc.y * smoothstep(0.55, 0.98, construct) * 1.04;
	bool frame_look = building && y > clad;

	if (kind == K_FACADE && !frame_look) {
		int si = int(v_mat.y + 0.5) * 4;
		vec4 A = styles[si], S1 = styles[si + 1], S2 = styles[si + 2], S3 = styles[si + 3];
		if (si >= 184) { // Fac.GlassDeep and GlassWarm, only on the glass towers of a Main downtown: each tower has a coating of its own
			float coat = fract(v_misc.x * 31.0 + 0.09);
			if (si == 184) S2.rgb = coat < 0.30 ? S2.rgb : coat < 0.52 ? vec3(0.070, 0.300, 0.285) : coat < 0.74 ? vec3(0.360, 0.430, 0.475) : coat < 0.88 ? vec3(0.040, 0.110, 0.230) : vec3(0.300, 0.215, 0.150);
			else S2.rgb = coat < 0.45 ? S2.rgb : coat < 0.75 ? vec3(0.480, 0.240, 0.130) : vec3(0.420, 0.400, 0.340);
		}
		int fl = int(S3.z + 0.5);
		vec2 g = v_uv.zw, cs = v_mat.zw;
		vec2 fw = max(fwidth(g), vec2(0.0005));
		vec2 cell = floor(g), f = g - cell;
		if ((fl & 64) != 0) A.xy += (hash2(cell + v_misc.x * 13.0) - 0.5) * 0.36 * (1.0 - smoothstep(0.3, 0.9, fw.x)); // windows step sideways from floor to floor
		vec2 mp = fw * cs;                       // metres per pixel
		float px = max(mp.x, mp.y);
#ifdef FAR
		const float near = 0.0; // too far away to look into a room
#else
		float near = 1.0 - smoothstep(0.05, 0.14, px);
#endif
		float blur = smoothstep(0.3, 0.9, max(fw.x, fw.y)); // several windows per pixel: use averages
		vec2 r0 = A.xz * cs, r1 = A.yw * cs, sz = r1 - r0;
		float wx = pulse(g.x, fw.x, A.x, A.y), wy = pulse(g.y, fw.y, A.z, A.w), win = wx * wy;
		// paint and stone: neighbors of the same design rarely share the same tone
		float tone = fract(v_misc.x * 23.0 + 0.17); alb *= tone < 0.22 ? vec3(1.10, 1.08, 1.05) : tone < 0.40 ? vec3(1.06, 0.97, 0.84) : tone < 0.56 ? vec3(1.04, 0.88, 0.80) : tone < 0.72 ? vec3(0.86, 0.91, 0.97) : tone < 0.84 ? vec3(0.80, 0.78, 0.77) : vec3(1.0);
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
		vec3 gemit = vec3(0.0);
		if (night * alive > 0.0) {
			// Two windows side by side belong to one home, a stretch of a floor to one office: most of their lights go on together and share a colour.
			bool home = cm == 1, work = cm == 2; float r3 = fract(rnd * 7.3 + rnd2 * 3.1), team = rnd2;
			if (home || work) team = hash2(vec2(floor((cell.x + floor(5.0 * hash1(cell.y + v_misc.x * 17.0))) / (home ? 2.0 : 5.0)), cell.y) * 1.31 + v_misc.x * 53.0);
			float kin = hash1(team * 61.0 + 2.0), many = S3.x * night * (work ? 0.74 : 1.0), on = step((rnd < (work ? 0.86 : 0.55) ? team : rnd2) * 0.97 + 0.01, many), lit = mix(on, many, blur) * (1.0 - board);
			vec3 lamp = mix(vec3(1.0, 0.60, 0.28), vec3(0.86, 0.93, 1.0), clamp(S3.w + (rnd - 0.5) * 0.45, 0.0, 1.0));
			float power = 0.3 + 1.5 * rnd * rnd, glow = 1.0, fine = 1.0 - smoothstep(0.25, 0.7, px);
			if (home) { // a lamp somewhere in the room, brighter around it; a few only have a screen on
				lamp = mix(vec3(1.0, 0.46, 0.16), vec3(1.0, 0.72, 0.42), kin); power = 0.18 + 1.0 * r3 * r3;
				if (hash1(rnd * 23.0) < 0.07) { lamp = vec3(0.26, 0.42, 1.0); power = 0.30; }
				vec2 to = (lw - vec2(0.2 + 0.6 * r3, 0.66)) * vec2(1.0, sz.y / sz.x) * vec2(2.6, 2.6 * sz.x / max(sz.y, 0.1)); glow = 0.35 + 1.25 * exp(-dot(to, to));
			} else if (work) { // rows of lights under the ceiling, the rest of the floor below them dimmer; cleaners and night shifts leave some half dark
				float tone = hash1(kin * 37.0 + 1.0); lamp = tone < 0.42 ? vec3(1.0, 0.70, 0.40) : (tone < 0.80 ? vec3(1.0, 0.86, 0.66) : vec3(0.74, 0.90, 1.0)); power = (kin < 0.45 ? 0.10 + 0.2 * kin : 0.16 + 0.30 * kin) * (0.8 + 0.4 * r3);
				glow = 0.35 + 0.75 * lw.y + 2.6 * fine * smoothstep(0.80, 0.84, lw.y) * (1.0 - smoothstep(0.90, 0.94, lw.y)) * smoothstep(0.12, 0.16, abs(fract(lw.x * 2.0) - 0.5) * 2.0 > 0.75 ? 0.0 : 1.0);
			}
			else if (cm == 3) { // shops: spots under the ceiling, goods on shelves below
				lamp = mix(vec3(1.0, 0.74, 0.48), vec3(1.0, 0.92, 0.80), kin); power = 0.26 + 0.34 * rnd;
				glow = 0.45 + 0.70 * lw.y + 2.0 * fine * smoothstep(0.86, 0.90, lw.y) * (1.0 - smoothstep(0.93, 0.96, lw.y)) * step(0.55, fract(lw.x * 6.0));
			}
			if (home || work) { // furniture and people's things stand dark in front of the light; cloth lets a little of it through evenly
				glow *= mix(1.0, 0.40 + 0.60 * smoothstep(0.0, 0.05, lw.y - 0.10 - 0.22 * hash1(floor(lw.x * 5.0) + rnd * 40.0)), fine * 0.85);
				glow = mix(mix(glow, 0.55, cur * 0.85), 0.75, blur); lamp = mix(lamp, lamp * vec3(1.0, 0.86, 0.70), cur * 0.6);
			}
			gemit = lamp * mix(inside, vec3(0.42), 0.35) * lit * alive * power * glow * 2.6 * (1.0 - frm);
		}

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
		// No two gardens alike: one is watered and mown in stripes, the next one has gone thin and yellow.
		float own = fract(v_misc.x * 5.0 + 0.13), care = fract(v_misc.x * 17.0 + 0.41), px = max(length(dFdx(v_pos.xy)), length(dFdy(v_pos.xy)));
		alb = turf(alb * mix(vec3(1.22, 0.97, 0.86), vec3(1.06, 0.90, 0.84), own) * mix(vec3(1.0), vec3(1.18, 0.92, 0.88), dry_land), v_pos.xy, 0.15 + 0.85 * care, dry_land, px);
		if (care > 0.45) alb *= 1.0 + 0.09 * (step(0.5, fract((own > 0.5 ? v_uv.x : v_uv.y) / 2.2)) - 0.5) * (1.0 - smoothstep(0.2, 0.8, px));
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
		vec4 t = texture(tex_brands, sign_uv); float lit = night * alive;
		if (v_mat.y > 0.5) { float lo = fract(sign_uv.x * 8.0) < 0.242 ? v_mat.w : v_mat.z, c = clamp((t.a - lo) / (0.84 - lo), 0.0, 1.0); alb = mix(alb, v_trim.rgb, c); nm *= 1.0 - c; rough = mix(rough, 0.35, c); metal = mix(metal, 0.0, c); emit += max(v_trim.rgb, vec3(0.30, 0.27, 0.22)) * c * 2.2 * lit; }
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
	} else if (kind == K_WELL) {
		// uv2: metres down the stairs from the top step, metres across. Follows the view ray to the steps, the walls or the passage behind them.
		vec2 g = v_uv.zw; float wide = v_mat.w, steep = 0.58, deep = 5.4, px = max(length(fwidth(g)) * 1.2, 0.002);
		vec3 d = -vec3(dot(VIEW, B), -dot(VIEW, T), max(vts.z, 0.04)); d.y = abs(d.y) < 0.0001 ? 0.0001 : d.y;
		float side = ((d.y > 0.0 ? wide : 0.0) - g.y) / d.y, fall = d.z + steep * d.x, steps = fall < -0.0001 ? -steep * g.x / fall : 1000.0, bottom = -deep / d.z, back = d.x > 0.0001 ? (v_mat.z + 4.0 - g.x) / d.x : 1000.0;
		float t = min(min(side, back), min(steps, bottom)); vec3 h = vec3(g, 0.0) + d * t, col; float above = h.z + min(steep * h.x, deep);
		if (t == side || t == back) {
			float across = t == side ? h.x : h.y; col = vec3(0.60, 0.61, 0.58) * (1.0 - 0.35 * max(pulse(across / 0.6, px / 0.6, 0.0, 0.03), pulse(h.z / 0.3, px / 0.3, 0.0, 0.06)));
			col = mix(col, v_tint.rgb * 1.3, line(above - 1.55, 0.16, px)); col = mix(col, vec3(0.09), line(above - 0.9, 0.035, px) * step(t, back - 0.001)); col = mix(col, vec3(0.44, 0.42, 0.38), step(-0.22, h.z));
		} else if (t == steps) {
			float edge = pulse(h.x / 0.3, px / 0.3, 0.80, 1.0), rise = pulse(h.x / 0.3, px / 0.3, 0.0, d.x < 0.0 ? 0.45 : 0.14);
			col = mix(vec3(0.40, 0.39, 0.365), vec3(0.17, 0.165, 0.16), rise); col = mix(col, vec3(0.62, 0.52, 0.24), edge * 0.8);
		} else col = vec3(0.36, 0.35, 0.33) * (1.0 - 0.25 * pulse(h.x / 0.6, px / 0.6, 0.0, 0.04));
		float open = exp(h.z * 0.36) * mix(1.0, 0.35, smoothstep(v_mat.z - 1.0, v_mat.z + 2.0, h.x));
		alb = col * max(open, 0.05) * (t == side ? 0.72 : 1.0); nm = vec2(0.0); rough = 0.85; metal = 0.0; spec = 0.2; ao = 1.0;
		emit += col * vec3(1.0, 0.91, 0.76) * mix(0.10, 1.0, smoothstep(0.4, deep, -h.z)) * mix(0.30, 0.95, night) * alive;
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
	} else if (construct < 0.995 && y < 0.14 && abs(N.y) > 0.5) {
		// building site: bare earth
		float bare = 1.0 - smoothstep(0.78, 0.97, construct + 0.05 * (gc_noise(v_pos.xy * 0.8) - 0.5)); alb = mix(alb, mix(vec3(0.17, 0.115, 0.07), vec3(0.26, 0.19, 0.125), gc_noise(v_pos.xy * 0.6)) * (0.6 + 1.1 * ca.g), bare); metal *= 1.0 - bare; rough = mix(rough, 0.95, bare); nm *= 1.0 - 0.4 * bare;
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
	// The tops of the glass towers in a Main downtown are lit at night, each in a color of its own; some stay dark.
	if (night > 0.0 && kind == K_FACADE && int(v_mat.y + 0.5) >= 46) {
		float crown = fract(v_misc.x * 43.0 + 0.31), up = smoothstep(v_misc.y - 15.0, v_misc.y - 4.0, y) * step(40.0, v_misc.y);
		vec3 lamp = crown < 0.28 ? vec3(0.95, 0.90, 0.80) : crown < 0.46 ? vec3(0.25, 0.60, 1.00) : crown < 0.60 ? vec3(0.20, 0.95, 0.80) : crown < 0.72 ? vec3(1.00, 0.55, 0.20) : crown < 0.80 ? vec3(0.75, 0.35, 1.00) : vec3(0.0);
		emit += lamp * up * night * alive * 0.42;
	}
	alb *= mix(1.0, ao, 0.55);

	// selection tint
	vec3 sel = highlight < 0.5 ? vec3(0.0) : highlight < 1.5 ? vec3(0.16, 0.42, 0.85) : players[clamp(int(highlight + 0.5) - 2, 0, 2)]; // 1 this player, 2 and up the others
	emit += sel * ((highlight < 1.5 ? 0.10 : 0.17) + 0.55 * pow(1.0 - clamp(vts.z, 0.0, 1.0), 3.0));

	if (data_view > 0.0) { vec3 flat_ = vec3(0.72); if (data_tint > 0.0) { vec4 dm = texture(data_map, v_pos.xy / map_dims.x); flat_ = mix(flat_, dm.rgb * (0.72 + 0.28 * max(wn.y, 0.0)), dm.a * 0.85 * data_tint); } alb = mix(alb, flat_, 0.88 * data_view); } emit *= 1.0 - data_view; metal *= 1.0 - data_view; rough = mix(rough, 0.9, data_view);
	ALBEDO = alb; EMISSION = emit; ROUGHNESS = clamp(rough, 0.04, 1.0); METALLIC = metal; SPECULAR = spec;
	AO = ao; AO_LIGHT_AFFECT = 0.0;
	NORMAL = normalize(N + T * nm.x + B * nm.y);
}
