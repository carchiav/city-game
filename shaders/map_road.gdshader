shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, ambient_light_disabled, specular_disabled, fog_disabled;
// Streets, tracks and transit lines of the web map: flat ribbons with a width of their own on screen, soft edges and round ends.
// Every stretch is drawn twice, first all casings and then all fills, so junctions flow together (MapRoads.cs has the order).
// VERTEX lies on the centre line. CUSTOM0: direction to the right (x, z), side (-1, 1), end (-1 start, 1 end, 0 between).
// CUSTOM1: class, data slot, flags, and for a transit line its sideways shift in interface units, for a road how slanted it ends (metres along for each metre to the right).
// UV: metres along the whole road, its length. UV2: half width in metres, smallest half width in interface units.
#include "map_common.gdshaderinc"
global uniform vec3 env_cam;

uniform int part = 1;             // 0 casing, 1 fill
uniform float traffic = 0.0;      // 1 shows live traffic
uniform float parking = 0.0;      // 1: these are not cars that drive but places that are taken (City.ParkLook)
uniform int lit_slot = -1;        // the selected road
uniform sampler2DArray road_state : filter_nearest, repeat_disable; // 128 x 128 for every 16,384 roads (SlotTexture): how busy each direction is (halved), share of the length its queue covers

const int F_ONEWAY = 1, F_OPEN_A = 2, F_OPEN_B = 4, F_CUT_A = 8, F_CUT_B = 16; // open: goes on without a joint, so no round casing there; cut: no round end on the fill either, it would cover the traffic of the next stretch
const int F_JAMMED = 32, F_BANDS = 64; // a road once more on top of a junction it runs on across: whole but only while traffic is shown, or nothing but its traffic
const int LAST = 8; // classes: 0 street, 1 avenue, 2 ramp, 3 highway, 4 foot path, 5 railway, 6 subway, 7 streetcar, 8 transit line

varying flat vec4 v_a;  // class, slot, flags, interface units per metre
varying vec4 v_b;       // sideways, along, length, half width: metres
varying flat vec3 v_col;
varying float v_far;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; vec4 v = VIEW_MATRIX * vec4(w, 1.0);
	float mpu = 2.0 * max(-v.z, 0.5) / (abs(PROJECTION_MATRIX[1][1]) * map_state.y); // metres per interface unit at this distance
	vec2 right = CUSTOM0.xy, along = vec2(right.y, -right.x); int cls = int(CUSTOM1.x + 0.5);
	float width = max(UV2.x, UV2.y * mpu);
	if (cls == LAST) width -= part == 1 ? 1.1 * mpu : 0.0; else if (part == 0) width += clamp(width / mpu * 0.35, 0.5, cls == 3 ? 1.3 : 1.0) * mpu;
	int fl = int(CUSTOM1.z + 0.5); bool stops = (fl & (CUSTOM0.w < 0.0 ? (part == 0 ? F_OPEN_A : F_CUT_A) : (part == 0 ? F_OPEN_B : F_CUT_B))) != 0;
	// where a road goes on, both stretches end on the same line; the fills overlap by half a pixel, so nothing shines through
	float room = width + 2.0 * mpu, end = CUSTOM0.w * (stops ? (part == 0 ? 0.0 : 0.5 * mpu) : width + 1.5 * mpu), slant = cls < 4 ? CUSTOM1.w : 0.0, shift = cls < 4 ? 0.0 : CUSTOM1.w;
	w.xz += right * (CUSTOM0.z * room + shift * mpu) + along * (end + CUSTOM0.z * room * slant);
	v_a = vec4(CUSTOM1.xyz, 1.0 / mpu); v_b = vec4(CUSTOM0.z * room, UV.x + end, UV.y, width); v_col = COLOR.rgb;
	VERTEX = w - MODEL_MATRIX[3].xyz; NORMAL = vec3(0.0, 1.0, 0.0);
	// a little nearer to the camera than it is, so the ground never cuts through a ribbon wider than its road
	v = VIEW_MATRIX * vec4(w, 1.0); float d = length(v.xyz); v.xyz *= 1.0 - min(0.5 / d + 0.0022, 0.3); v_far = d; POSITION = PROJECTION_MATRIX * v;
	if (cls == LAST || cls == 6) POSITION.z = mix(POSITION.w, POSITION.z, 0.02); // tunnels and transit lines lie on top of everything: they run under the tallest buildings, and nobody can follow a line that breaks off behind each of them
}

vec3 jam(float v) {
	vec3 c = mix(map_rgb(0x57BD74), map_rgb(0xF4A02A), smoothstep(0.55, 0.57, v));
	return mix(mix(c, map_rgb(0xE2483D), smoothstep(0.84, 0.86, v)), map_rgb(0x9A1F26), smoothstep(1.10, 1.12, v));
}
// Dashes that keep about the same length on screen: their period doubles as the view goes up.
float dashes(float s, float period, float on, float upm, float fs) {
	float p = period * exp2(floor(log2(max(9.0 / (period * upm), 1.0)) + 0.999)), m = mod(s, p), w = max(fs, 0.0001);
	return clamp((on * p * 0.5 - abs(m - on * p * 0.5)) / w + 0.5, 0.0, 1.0);
}

void fragment() {
	int cls = clamp(int(v_a.x + 0.5), 0, LAST), slot = int(v_a.y + 0.5), fl = int(v_a.z + 0.5);
	float x = v_b.x, s = v_b.y, len = v_b.z, hw = v_b.w, upm = v_a.w;
	float past = s < 0.0 ? ((fl & (part == 0 ? F_OPEN_A : F_CUT_A)) != 0 ? 0.0 : -s) : s > len ? ((fl & (part == 0 ? F_OPEN_B : F_CUT_B)) != 0 ? 0.0 : s - len) : 0.0;
	float d = past > 0.0 ? length(vec2(x, past)) : abs(x), fw = max(length(vec2(dFdx(x), dFdy(x))), 0.0001), fs = max(length(vec2(dFdx(s), dFdy(s))), 0.0001);
	float a = clamp((hw - d) / fw + 0.5, 0.0, 1.0) * clamp(2.0 * hw / fw, 0.0, 1.0);
	vec3 c;
	if (part == 0) {
		c = cls == 3 ? map_rgb(0xDDA04A) : cls == 2 ? map_rgb(0xE0AE62) : cls == 1 ? map_rgb(0xCFC5B0) : map_rgb(0xC9C5BD);
		if (cls == LAST) c = vec3(1.0); else if (cls > 3) a = 0.0;
		if (cls == 0) a *= mix(0.45, 1.0, smoothstep(0.35, 1.3, upm)); // a town full of side streets stays quiet from high up
	} else if (cls <= 3) {
		c = cls == 3 ? map_rgb(0xFBD27C) : cls == 2 ? map_rgb(0xFCDD9A) : cls == 1 ? map_rgb(0xFFF9E9) : vec3(1.0);
		bool one = (fl & F_ONEWAY) != 0, bands = (fl & F_BANDS) != 0; float px = hw * upm, shown = 0.0;
		if (traffic > 0.0) {
			vec4 q = texelFetch(road_state, ivec3(slot & 127, slot >> 7 & 127, slot >> 14), 0); vec2 v = q.rg * 2.0;
			if (q.b > 0.0 && s > len * (1.0 - q.b)) v.x = max(v.x + 0.3, 0.95); if (one) { v.y = 0.0; if (q.a > 0.0 && s > len * (1.0 - q.a) && (px < 5.0 || x > hw * 0.3)) v.x = max(v.x, 0.95); } /* the line in the exit lane: close up only that lane is red */ else if (q.a > 0.0 && s < len * q.a) v.y = max(v.y + 0.3, 0.95); // in the queue it is worse; without one, the bit that overlaps the next stretch keeps its color
			float busy, line;
			if (one || px < 3.4) { busy = max(v.x, v.y); line = px < 2.4 ? 1.0 : clamp((hw * 0.60 - abs(x)) / fw + 0.5, 0.0, 1.0); }
			else { busy = x > 0.0 ? v.x : v.y; line = clamp((hw * 0.27 - abs(abs(x) - hw * 0.46)) / fw + 0.5, 0.0, 1.0); }
			if (cls == 0 && parking < 0.5) line *= max(smoothstep(0.95, 1.4, upm), smoothstep(0.50, 0.58, busy)); // side streets only close up, or when they are busy
			shown = line * traffic * (past > 0.0 ? 0.0 : 1.0); c = mix(c, parking > 0.5 && busy > 1.4 ? map_rgb(0xB4B6BA) : jam(busy), bands ? 1.0 : shown);
		}
		if (one && upm > 1.3) {
			float size = min(15.0 / upm, hw * 1.7), y = mod(s - 14.0, 46.0) / size, ax = abs(x) / size, e = fw / size, shaft = min(0.075 - ax, min(y - 0.05, 0.62 - y)), head = min(y - 0.52, (1.0 - y) * 0.62 - ax);
			if (len > 24.0 && past == 0.0 && s + (1.0 - y) * size <= len) c = mix(c, cls >= 2 ? map_rgb(0xB9822F) : map_rgb(0xA9A59C), clamp(max(shaft, head) / e + 0.5, 0.0, 1.0) * smoothstep(1.3, 1.9, upm) * (1.0 - 0.6 * traffic));
		}
		if (slot == lit_slot) c = mix(c, map_rgb(0x5B9BF0), 0.75);
		if (bands) a *= shown; else if ((fl & F_JAMMED) != 0) a *= traffic;
	} else if (cls == 4) { c = map_rgb(0x7DB87A); a *= mix(0.75, dashes(s, 5.0, 0.58, upm, fs), 0.96); if (past > 0.0) a = 0.0; }
	else if (cls == 5) {
		c = map_rgb(0x8F9196); float gap = 1.0 - dashes(s, 9.0, 0.5, upm, fs); c = mix(c, vec3(1.0), gap * clamp((hw * 0.52 - d) / fw + 0.5, 0.0, 1.0) * step(2.0, 2.0 * hw * upm));
	} else { c = v_col; if (cls == 6) { a *= dashes(s, 18.0, 0.62, upm, fs); if (past > 0.0) a = 0.0; } } // a tunnel: dashed
	c = map_haze(c, v_far); a *= 1.0 - smoothstep(map_state.z, map_state.w, v_far) * 0.9;
	ALBEDO = c * MAP_SHADE * 0.6; EMISSION = c * (1.0 - MAP_SHADE * 0.6); ALPHA = a;
}