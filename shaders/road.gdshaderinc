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
uniform sampler2DArray road_data : filter_nearest, repeat_disable; // 128 x 128 for every 16,384 roads (SlotTexture): congestion, volume, highlight
uniform vec3 players[8]; // the colors of the players, for the roads they have selected (Session.Lights)
uniform sampler2DArray kerb_data : filter_nearest, repeat_disable, hint_default_black; // 512 x 1024 for every 16,384 roads: one bit for each parking place in front of a driveway (City.KerbMarks)
uniform sampler2DArray lane_data : filter_nearest, repeat_disable, hint_default_black; // 128 x 128 for every 16,384 roads: the arrows of the lanes, red and green for the end of the road, blue and alpha for its start (LaneRules.Arrows)
uniform float traffic_view = 0.0;
#ifdef GHOST
uniform vec4 ghost_color : source_color = vec4(0.25, 0.65, 1.0, 0.75);
#endif

varying flat vec2 v_surf;
varying vec4 v_c;
varying vec3 v_w;
varying float v_top;

// Indexed by RoadKind: street, road, one-way, avenue, highway, ramp, path, four-lane road, wide one-way, boulevard, wide highway, rail, subway, angled parking, one-way angled parking,
// then road, avenue, four-lane road and boulevard with an extra lane each way instead of parking, two-lane highway, four-lane highway, narrow highway, promenade, highways with five and six lanes.
const float ASPH[25] = float[](4.8, 5.6, 5.6, 11.0, 7.3, 3.3, 1.5, 8.4, 5.2, 14.2, 9.1, 4.6, 3.1, 8.9, 8.8, 5.6, 11.0, 8.4, 14.2, 6.3, 10.8, 5.5, 6.5, 10.9, 12.7);
const float PARK[25] = float[](1.9, 2.2, 2.2, 2.4, 0.0, 0.0, 0.0, 2.0, 0.0, 2.3, 0.0, 0.0, 0.0, 5.3, 5.3, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
const float LANEW[25] = float[](2.9, 3.4, 3.4, 3.3, 3.6, 3.8, 1.5, 3.2, 3.3, 3.3, 3.6, 4.4, 4.6, 3.6, 3.5, 2.8, 3.0, 2.8, 3.05, 3.7, 3.6, 3.6, 6.5, 3.6, 3.6);
const float MEDH[25] = float[](0.0, 0.0, 0.0, 2.0, 0.0, 0.0, 0.0, 0.0, 0.0, 2.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 2.0, 0.0, 2.0, 0.0, 1.2, 0.0, 0.0, 0.0, 0.0);
const int LANES[25] = int[](1, 1, 2, 2, 3, 1, 1, 2, 3, 3, 4, 1, 1, 1, 2, 2, 3, 3, 4, 1, 2, 2, 1, 5, 6); // each way, or all of them on one-way roads
const int ONEW[25] = int[](0, 0, 1, 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 1, 1);
// Flags on a stretch of road
const int F_STOP_A = 1, F_STOP_B = 2, F_JUNCTION = 4, F_BUS = 8, F_TRAM = 16, F_NOPARK = 32, F_TURN_A = 64, F_TURN_B = 128, F_NOTRUCK = 256, F_RIGHT_A = 512, F_RIGHT_B = 1024, F_GRASS = 2048, F_PAVED = 4096, F_ON_A = 8192, F_ON_B = 16384, F_BEND = 32768; // ON: the same street goes on at this end
const int F_LOOP_A = 65536, F_LOOP_B = 131072, F_SWAP_A = 262144, F_SWAP_B = 524288, F_RAIL_A = 1048576, F_RAIL_B = 2097152; // streetcars turn back at this end: around a loop, or over to the other track. The numbers are those of TramTurns.cs
const int F_BARE = 4194304; // no lines of its own: LanePaint.cs draws them from the lanes
const float LOOPR[25] = float[](0.0, 0.0, 0.0, 9.4, 0.0, 0.0, 0.0, 0.0, 0.0, 12.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 9.4, 0.0, 12.4, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
// How wide the grass beside the kerb is.
const float VERGE[25] = float[](1.15, 0.0, 0.0, 1.6, 0.0, 0.0, 0.0, 1.0, 0.0, 2.0, 0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 1.6, 1.0, 2.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
const float LOOP_SET = 4.0, LOOP_EASE = 12.0, OPEN_FROM = 1.8, OPEN_TO = 7.6;
const float POCKET = 40.0, TAPER = 12.0; // length of a turn pocket and of the bit where it opens; the same numbers steer the cars (Lanes.cs)
void vertex() {
	v_surf = UV2;
	v_c = CUSTOM0;
	v_w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_top = step(0.7, NORMAL.y);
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

// One side of the road seen by the traffic on it: x across (right positive), d metres to the stop line, n lanes.
void approach(int t, float x, float s, float d, float fx, float fs, bool stop, bool pocket, bool only_right, int marks, inout float white, inout float yellow) {
	float as = ASPH[t], lw = LANEW[t], med = MEDH[t]; int n = LANES[t]; bool one = ONEW[t] == 1;
	float k = pocket ? smoothstep(POCKET + TAPER, POCKET, d) : 0.0;
	// Where lanes start and how wide they are, without and with the pocket.
	float left0 = one ? -0.5 * float(n) * lw : med, w1 = one ? 2.0 * as / float(n + 1) : med > 0.0 ? (as - med) / float(n + 1) : 2.0 * as / float(2 * n + 1);
	float left1 = one ? -as : med > 0.0 ? med : -as + float(n) * w1;
	float solid = stop && d < 24.0 ? 1.0 : dashes(s, 3.0, 10.0, fs);
	for (int i = 1; i < n; i++) white = max(white, stripe(x, mix(left0 + float(i) * lw, left1 + float(i + 1) * w1, k), 0.055, fx) * max(solid, step(0.5, k)));
	if (k > 0.02) white = max(white, stripe(x, mix(left0, left1 + w1, k), 0.055, fx) * step(0.6, k));
	if (!one && med <= 0.0) { float c = mix(0.0, left1, k); yellow = max(yellow, k > 0.02 ? max(stripe(x, c - 0.13, 0.05, fx), stripe(x, c + 0.13, 0.05, fx)) : 0.0); }
	if ((stop || marks >= 0x8000) && marks != 0 && d > 5.0 && d < 9.4) {
		// Every lane shows where it leads.
		float w = mix(lw, w1, step(0.5, k)), l0 = mix(left0, left1, step(0.5, k)); int m = min(5, n + (k > 0.5 ? 1 : 0));
		for (int i = 0; i < m; i++) { int h = marks >> (i * 3); vec2 p = vec2(x - l0 - (float(i) + 0.5) * w, 9.0 - d); if ((h & 1) != 0) white = max(white, arrow(p, -1.0)); if ((h & 2) != 0) white = max(white, arrow(p, 0.0)); if ((h & 4) != 0) white = max(white, arrow(p, 1.0)); }
	}
	if (stop) {
		float lo = (one ? mix(-(as - PARK[t] * step(0.1, PARK[t]) * (1.0 - k)), -as, k) : med > 0.0 ? med : mix(0.0, left1, k)) + 0.25;
		white = max(white, step(lo, x) * step(x, as - 0.4) * span(d, 0.5, 0.95, fs));
		if (marks != 0) { } else if (only_right && d > 5.0 && d < 9.4) { white = max(white, arrow(vec2(x - left0 - (float(n) - 0.5) * lw, 9.0 - d), 1.0)); }
		else if (d > 5.0 && d < 9.4 && (n > 1 || pocket)) {
			float w = mix(lw, w1, step(0.5, k)), l0 = mix(left0, left1, step(0.5, k)); int m = n + (k > 0.5 ? 1 : 0);
			for (int i = 0; i < m; i++) white = max(white, arrow(vec2(x - l0 - (float(i) + 0.5) * w, 9.0 - d), i == 0 ? -1.0 : 0.0));
		}
	}
}

// Metres to the middle of the rails of a loop: x across, d metres to the end of the road.
float loop_track(float R, float c, float x, float d) {
	float k = R + LOOP_EASE, ce = c + LOOP_EASE, up = sqrt(k * k - ce * ce), ct = ce / k, st = up / k, q = 1000.0;
	vec2 p = vec2(abs(x), LOOP_SET + R - d), v = vec2(p.x - ce, p.y + up);
	if (p.y * ct > -p.x * st) q = abs(length(p) - R);
	if (v.y >= 0.0 && v.x < 0.0 && v.y * ct <= -v.x * st) q = min(q, abs(length(v) - LOOP_EASE));
	return q;
}
// The same for the way over to the other track on a narrow street: x to the right of the traffic that arrives here, y metres from where the road begins, run its length.
float swap_track(float c, float x, float y, float run, bool both) {
	float wide = c > 2.5 ? 24.0 : 16.0, a = max(both ? min(31.5, run * 0.5) : 0.5, run - 32.5 - wide), w = min(wide, max(4.0, run - a - 2.0)), t = (y - a) / w;
	if (t < 0.0 || t > 1.0) return 1000.0;
	float slope = 12.0 * c * t * (1.0 - t) / w; return abs(x - c * (1.0 - 2.0 * t * t * (3.0 - 2.0 * t))) / sqrt(1.0 + slope * slope);
}

// Whether parking place i of this road lies in front of a driveway.
bool shut(int slot, bool right, int i) {
	if (slot < 0 || slot >> 14 >= textureSize(kerb_data, 0).z || i < 0 || i > 127) return false;
	int b = int(texelFetch(kerb_data, ivec3((slot & 15) * 32 + (right ? 16 : 0) + i / 8, slot >> 4 & 1023, slot >> 14), 0).r * 255.0 + 0.5);
	return ((b >> (i % 8)) & 1) != 0;
}

// How far a merge lane is open, a metres after it begins and b before it ends (RoadEdge.MergeOpen).
float merge_open(float a, float b, bool opens, bool closes) { float t = min(40.0, (a + b) * 0.45); return (opens ? smoothstep(0.0, t, a) : 1.0) * (closes ? smoothstep(0.0, t, b) : 1.0); }
// The line along the outside of a highway, l metres from the middle: solid, broken past a ramp, and moved out by a merge lane behind a row of short thick dashes.
float edge_line(float x, float l, float lw, float k, bool past, bool off, float s, float fx, float fs) {
	if (k <= 0.0) return stripe(x, l, 0.08, fx) * (past ? dashes(s, 1.0, 4.0, fs) : 1.0);
	return max(stripe(x, l + lw * k, 0.08, fx) * (past ? dashes(s, 1.0, 4.0, fs) : 1.0), stripe(x, l - 0.15, off ? 0.16 : 0.1, fx) * dashes(s, off ? 1.6 : 1.0, 4.0, fs) * step(0.3, k));
}

// The lane beside a highway that leads into an exit: an arrow to the right every now and then, x from its middle, d metres before it leaves.
float exit_arrows(float x, float d) { if (abs(x) > 1.4 || d > 230.0) return 0.0; float m = mod(d - 14.0, 60.0); return m < 5.0 && d > 14.0 ? arrow(vec2(x * 0.8 + 0.1, (5.0 - m) * 0.62 - 0.2), 1.0) : 0.0; }
void paint(int t, float x, float s, float d0, float d1, int fl, int slot, out float white, out float yellow) {
	white = 0.0; yellow = 0.0; if ((fl & F_BARE) != 0) return;
	float fx = fwidth(x), fs = fwidth(s), ax = abs(x), as = ASPH[t], lw = LANEW[t], pk = (fl & F_NOPARK) != 0 ? 0.0 : PARK[t]; int n = LANES[t];
	bool stopA = (fl & F_STOP_A) != 0, stopB = (fl & F_STOP_B) != 0, pocketA = (fl & F_TURN_A) != 0, pocketB = (fl & F_TURN_B) != 0;
	float mergeR = 0.0, mergeL = 0.0; if (t == 4 || t == 10 || t >= 19) { if (pocketB) mergeR = merge_open(d0, d1, (fl & F_RIGHT_A) != 0, (fl & F_RIGHT_B) != 0); if (pocketA) mergeL = merge_open(d1, d0, (fl & F_GRASS) != 0, (fl & F_PAVED) != 0); }
	bool offR = (fl & F_LOOP_A) != 0, offL = (fl & F_LOOP_B) != 0; // on highways: the merge lane on that side ends in an exit
	if (t == 4 || t == 10 || t == 21 || t >= 23) {
		float e = 0.5 * float(n) * lw + 0.15;
		for (int i = 1; i < n; i++) white = max(white, stripe(x, (float(i) - 0.5 * float(n)) * lw, 0.065, fx) * dashes(s, 3.5, 12.0, fs));
		white = max(white, edge_line(x, e, lw, mergeR, (fl & F_ON_A) != 0, offR, s, fx, fs)); if (offR) white = max(white, exit_arrows(x - e - 0.5 * lw, d1)); yellow = stripe(x, -e, 0.08, fx) * ((fl & F_ON_B) != 0 ? dashes(s, 1.0, 4.0, fs) : 1.0); return;
	}
	if (t >= 19) { // two-way highways: a solid line at the shoulder, yellow in the middle or beside the barrier
		float m = MEDH[t]; for (int i = 1; i < n; i++) white = max(white, stripe(ax, m + float(i) * lw, 0.065, fx) * dashes(s, 3.5, 12.0, fs)); white = max(white, edge_line(ax, m + float(n) * lw + 0.12, lw, x > 0.0 ? mergeR : mergeL, (fl & (x > 0.0 ? F_ON_A : F_ON_B)) != 0, x > 0.0 ? offR : offL, s, fx, fs)); if (x > 0.0 ? offR : offL) white = max(white, exit_arrows(ax - m - (float(n) + 0.5) * lw, x > 0.0 ? d1 : d0));
		yellow = m > 0.0 ? stripe(ax, m - 0.14, 0.08, fx) : max(stripe(x, -0.13, 0.055, fx), stripe(x, 0.13, 0.055, fx)); if (stopB && x > m) white = max(white, span(d1, 0.5, 0.95, fs) * step(x, m + float(n) * lw)); if (stopA && x < -m) white = max(white, span(d0, 0.5, 0.95, fs) * step(-x, m + float(n) * lw)); return;
	}
	if (t == 5) { white = stripe(x, 2.05, 0.08, fx); yellow = stripe(x, -2.05, 0.08, fx); return; }
	bool one = ONEW[t] == 1; float gone = 0.0; // how far the pockets have pushed the middle line aside
	if (!one && pocketB) gone = max(gone, smoothstep(POCKET + TAPER, POCKET, d1)); if (!one && pocketA) gone = max(gone, smoothstep(POCKET + TAPER, POCKET, d0));
	bool loopA = (fl & F_LOOP_A) != 0, loopB = (fl & F_LOOP_B) != 0;
	if (MEDH[t] > 0.0) yellow = stripe(ax, MEDH[t] + 0.28, 0.055, fx) * (loopA && d0 > OPEN_FROM && d0 < OPEN_TO || loopB && d1 > OPEN_FROM && d1 < OPEN_TO ? 0.0 : 1.0);
	else if (!one && gone < 0.02) yellow = t == 0 ? stripe(x, 0.0, 0.05, fx) * dashes(s, 3.0, 9.0, fs) * 0.8 : max(stripe(x, -0.13, 0.05, fx), stripe(x, 0.13, 0.05, fx));
	int marksA = 0, marksB = 0;
#ifndef GHOST
	if (slot >= 0 && min(d0, d1) < 10.0) { ivec4 h = ivec4(texelFetch(lane_data, ivec3(slot & 127, slot >> 7 & 127, slot >> 14), 0) * 255.0 + 0.5); marksB = h.r + h.g * 256; marksA = h.b + h.a * 256; }
#endif
	if (one) approach(t, x, s, d1, fx, fs, stopB, pocketB, (fl & F_RIGHT_B) != 0, marksB, white, yellow);
	else {
		// Each half belongs to the traffic arriving at its end, except where a pocket reaches across the middle.
		float w1 = 2.0 * as / float(2 * n + 1), cut = MEDH[t] > 0.0 ? 0.0 : -as + float(n) * w1 - 0.4;
		bool nearB = d1 < d0; float mid = nearB && pocketB && gone > 0.02 ? cut * gone : !nearB && pocketA && gone > 0.02 ? -cut * gone : 0.0;
		if (x > mid) approach(t, x, s, d1, fx, fs, stopB, pocketB, (fl & F_RIGHT_B) != 0, marksB, white, yellow); else approach(t, -x, s, d0, fx, fs, stopA, pocketA, (fl & F_RIGHT_A) != 0, marksA, white, yellow);
	}
	if (pk > 0.0) {
		// Parking lane with a tick for every bay, kept clear of junctions and turn pockets.
		bool onA = (fl & F_ON_A) != 0, onB = (fl & F_ON_B) != 0; float a = onA ? 99.0 : pocketA ? d0 - POCKET - TAPER + 9.0 : d0, b = onB ? 99.0 : pocketB ? d1 - POCKET - TAPER + 9.0 : d1;
		if (loopA || loopB) { float r = LOOPR[t], q = as - pk - 1.7, no = LOOP_SET + r + sqrt(max(0.0, r * r - q * q)) + 1.5 - 9.0; if (loopA) a = min(a, d0 - no); if (loopB) b = min(b, d1 - no); }
		float keep = smoothstep(9.0, 9.4, min(a, b));
		// Between two pieces of a street the last bay ends right at the joint (City.Stalls does the same sum).
		float stall = t == 13 || t == 14 ? 3.0 : 6.2, from = onA ? s - d0 : 0.0, u = s - from; if (onB) { float len = u + d1; stall = len / max(1.0, floor(len / stall + 0.25)); } if ((fl & F_BEND) != 0) slot = -1;
		float in_bay = step(as - pk - 0.3, ax), ticks; bool right = x > 0.0;
		if (t == 13 || t == 14) {
			// Slanted bays: the line runs forwards as it nears the kerb, for the traffic on that side.
			float way = t == 14 || x > 0.0 ? 1.0 : -1.0, along = u - way * (ax - (as - pk)) * 0.577; ticks = stripe(mod(along + stall * 0.5, stall), stall * 0.5, 0.058, max(fs, fx * 0.577)) * step(as - pk, ax);
				if (ticks * keep > 0.0) { int n = int(round(along / stall)); if (shut(slot, right, n - 1) && shut(slot, right, n)) ticks = 0.0; } white = max(white, ticks * 0.85 * keep);
		} else if (in_bay * keep > 0.0) {
				float line = stripe(ax, as - pk, 0.045, fx); ticks = stripe(mod(u + stall * 0.5, stall), stall * 0.5, 0.05, fs) * step(as - pk, ax);
				if (line > 0.0 && shut(slot, right, int(floor(u / stall)))) line = 0.0;
				if (ticks > 0.0) { int n = int(round(u / stall)); if (shut(slot, right, n - 1) && shut(slot, right, n)) ticks = 0.0; }
				white = max(white, max(line * 0.8, ticks * 0.75) * keep);
			}
	}
	if ((fl & F_BUS) != 0) {
		// A solid line fences off the outer lane, broken where cars may cross it to turn.
		float l = one ? 0.5 * float(n) * lw - lw : MEDH[t] + float(n - 1) * lw; float at = one ? x : ax, near = one ? d1 : (x > 0.0 ? d1 : d0);
		white = max(white, max(stripe(at, l - 0.10, 0.06, fx), stripe(at, l + 0.10, 0.06, fx)) * (near < 26.0 ? dashes(s, 1.0, 2.0, fs) : 1.0));
	}
}
vec3 heat(float v) {
	vec3 a = vec3(0.13, 0.72, 0.33), b = vec3(0.98, 0.80, 0.15), c = vec3(0.93, 0.18, 0.12), d = vec3(0.45, 0.02, 0.08);
	return v < 0.6 ? mix(a, b, v / 0.6) : v < 1.0 ? mix(b, c, (v - 0.6) / 0.4) : mix(c, d, clamp(v - 1.0, 0.0, 1.0));
}

// How a street ages. All of these return what the colour is multiplied with; p in metres on the map, x and s across and along the road, px metres in one pixel.
// Cracks sealed with tar: thin black lines that wander, and now and then one straight across.
float tar_lines(vec2 p, float x, float s, float old, float px) {
	float n = gc_noise(p * 0.21 + 0.12 * gc_noise(p * 0.9)), g = max(length(vec2(dFdx(n), dFdy(n))) / px, 0.02), id = floor(s / 9.0 + 0.5); ivec2 at = ivec2(int(id) + int(old * 900.0), 7); float h = gc_cell(at);
	float d = abs(n - 0.5) / g + 0.06 * smoothstep(0.62, 0.42, gc_noise(p * 0.047 + 7.0) * 0.8 + old * 0.35), across = abs(s - (id + (h - 0.5) * 0.6) * 9.0 - (gc_noise(vec2(x * 0.7, id * 5.0)) - 0.5) * 0.8) + step(old * 0.75, gc_cell(at + 31)) * 9.0;
	return 1.0 - 0.45 * smoothstep(0.045 + px * 0.5, 0.018, min(d, across));
}
// Squares cut open for pipes and closed again, darker or paler than the road around them, with a seam of tar.
float repairs(float x, float s, float old, float seed, float px) {
	vec2 cell = vec2(3.6, 11.0), q = vec2(x + 40.0, s + seed * 50.0) / cell, id = floor(q); ivec2 at = ivec2(id) + ivec2(int(seed * 4000.0), 0); float h = gc_cell(at); if (h > 0.05 + 0.16 * old) return 1.0;
	float k = gc_cell(at + ivec2(0, 71)), j = gc_cell(at + ivec2(0, 173)); vec2 half_ = vec2(mix(0.45, 1.5, k), mix(0.5, 4.2, j * j)), mid = vec2(0.5) * cell + (vec2(j, k) - 0.5) * (cell - 2.0 * half_), e = abs((q - id) * cell - mid) - half_; float d = max(e.x, e.y), soft = px * 0.7 + 0.004;
	return mix(1.0, gc_cell(at + ivec2(0, 311)) < 0.7 ? mix(0.70, 0.84, k) : 1.16, smoothstep(soft, -soft, d)) * (1.0 - 0.35 * smoothstep(0.035 + soft, 0.012, abs(d)));
}

void fragment() {
	int surf = int(v_surf.x + 0.5);
	int type = clamp(int(v_c.x + 0.5), 0, 24);
	int fl = int(v_c.w + 0.5);
	// What the player chose for the strip beside the kerb: grass where there was paving, or paving where there was grass.
	if (surf == 2 && (fl & F_GRASS) != 0 && abs(UV.x) < ASPH[type] + 1.45) surf = 4; if (surf == 4 && (fl & F_PAVED) != 0) surf = 2;
	bool junction = (fl & 4) != 0;
	float x = UV.x, s = UV.y;
	vec2 w = v_w.xz;
	vec3 alb; float rough = 0.85, spec = 0.4; vec3 nrm = vec3(0.5, 0.5, 1.0); float nd = 0.0;
	float macro = gc_noise(w * 0.05) * 0.6 + gc_noise(w * 0.31) * 0.4, px = max(max(length(dFdx(w)), length(dFdy(w))), 0.0005);
	int row = v_surf.y >= 0.0 ? int(v_surf.y + 0.5) : -1; vec4 rd = row >= 0 ? texelFetch(road_data, ivec3(row & 127, row >> 7 & 127, row >> 14), 0) : vec4(0.0);

	if (surf == 0 || surf == 1 || surf == 7 || surf == 11) {
		// The green of the texture leaves out its red specks. The same stones again, turned and six times as large, so that nothing repeats.
		vec3 tex = texture(asphalt_col, w * 0.21).rgb; float broad = texture(asphalt_col, vec2(w.x * 0.8 + w.y * 0.6, w.y * 0.8 - w.x * 0.6) * 0.036).g;
		float g = tex.g * 0.8 + tex.b * 0.2;
		float age = type == 0 ? 1.18 : (type == 4 || type == 5 || type == 10 || type >= 19 ? 0.86 : 1.0);
		// Every stretch has its own age: fresh and dark, or bleached and cracked. What the city lets go to ruin (alpha of road_data, 1 = as new) counts on top.
		float own = row >= 0 ? gc_cell(ivec2(row, 5)) : 0.5, ruin = rd.a > 0.0 ? 1.0 - rd.a : 0.0, old = clamp(own * 0.8 + ruin, 0.0, 1.0), ends = surf == 0 ? smoothstep(0.0, 14.0, min(v_c.y, v_c.z)) : 0.0;
		alb = vec3(g) * vec3(1.0, 0.985, 0.962) * age * mix(0.78, 1.14, macro) * clamp(0.62 + broad * 6.2, 0.75, 1.35) * mix(1.0, mix(0.84, 1.17, old), ends);
		nrm = texture(asphalt_nrm, w * 0.21).rgb; nd = 0.7;
		rough = 0.88;
		// Tar seams and patches.
		if (px < 0.10) alb *= mix(tar_lines(w, x, surf == 0 && !junction ? s : 1000.0, max(old, 0.35), px), 1.0, smoothstep(0.04, 0.10, px));
		if (surf == 0) {
			// Darker, smoother wheel tracks and an oil line in each lane.
			float lw = LANEW[type]; float inner = MEDH[type]; bool odd = ONEW[type] == 1 && LANES[type] % 2 == 1;
			float lx = odd ? mod(x + lw * 0.5, lw) - lw * 0.5 : mod(abs(x) - inner, lw) - lw * 0.5;
			float lanes = abs(x) < ASPH[type] - PARK[type] ? 1.0 : 0.0;
			float track = exp(-pow((abs(lx) - 0.78) / 0.28, 2.0)) * lanes;
			float oil = exp(-pow(lx / 0.3, 2.0)) * lanes;
			// More where many drive, and most where they brake and wait for a light.
			float d = ONEW[type] == 1 || x > 0.0 ? ((fl & F_STOP_B) != 0 ? v_c.z : 99.0) : (fl & F_STOP_A) != 0 ? v_c.y : 99.0, wait = smoothstep(38.0, 4.0, d), streak = 0.55 + 0.9 * gc_noise(vec2(floor(abs(x) / lw) * 9.0 + own * 40.0, s * 0.045));
			alb *= 1.0 - (track * (0.17 + 0.12 * rd.g + 0.08 * wait) + oil * (0.09 + 0.14 * wait) * (0.4 + 1.2 * gc_noise(w * 0.8))) * streak;
			if (px < 0.5 && !junction) alb *= mix(repairs(x, s, old, own, px), 1.0, smoothstep(0.2, 0.5, px));
			// Dust and grit where no wheel sweeps: along the kerb, and between parked cars.
			float side = ASPH[type] - abs(x), grit = gc_noise(vec2(x * 1.3, s * 0.35) + own * 17.0) * 0.6 + gc_noise(w * 2.1) * 0.4; if (type != 5) alb = mix(alb, alb * mix(vec3(0.70, 0.69, 0.68), vec3(1.10, 1.02, 0.86), dry_land * 0.6), smoothstep(0.95, 0.05, side + grit * 0.7) * 0.8);
			if (PARK[type] > 0.0 && side < PARK[type]) alb *= 1.0 - 0.28 * smoothstep(0.58, 0.80, gc_noise(vec2(x * 1.1, s * 0.62) + own * 9.0));
			// Lids over the sewers.
			if (px < 0.06 && !(PARK[type] > 0.0 && side < PARK[type])) { ivec2 id = ivec2(int(floor(s / 41.0)), row); float off = length(vec2(lx - lw * 0.10, s - (float(id.x) + 0.3 + 0.4 * gc_cell(id)) * 41.0)); if (gc_cell(id + ivec2(int(floor(x / lw)) * 97, 13)) < 0.28) { float lid = smoothstep(0.33 + px, 0.33 - px, off), rim = smoothstep(0.05 + px, 0.03, abs(off - 0.35)); alb = mix(alb * (1.0 - 0.45 * rim), vec3(0.105, 0.100, 0.095) * (0.75 + 0.5 * step(0.5, fract(off * 11.0))), lid); rough = mix(rough, 0.55, lid); } }
			rough -= track * 0.12;
			float white, yellow; paint(type, x, s, v_c.y, v_c.z, fl, v_surf.y < 0.0 ? -1 : int(v_surf.y + 0.5), white, yellow);
			float wear = mix(0.72, 1.0, smoothstep(0.25, 0.6, gc_noise(w * 2.3) + 0.25 - track * 0.2));
			alb = mix(alb, vec3(0.66, 0.66, 0.64), white * wear * 0.92);
			alb = mix(alb, vec3(0.80, 0.55, 0.10), yellow * wear * 0.92);
			rough = mix(rough, 0.6, max(white, yellow) * wear);
			if ((fl & F_BUS) != 0) {
				float l = ONEW[type] == 1 ? 0.5 * float(LANES[type]) * lw - lw : MEDH[type] + float(LANES[type] - 1) * lw, at = ONEW[type] == 1 ? x : abs(x);
				float on = step(l + 0.17, at) * step(at, l + lw); alb = mix(alb, vec3(0.30, 0.085, 0.055) * mix(0.8, 1.15, macro), on * 0.72 * (1.0 - max(white, yellow)));
			}
			if ((fl & F_TRAM) != 0) {
				// Two grooved rails set in concrete, in the inner lane of each direction.
				float c = ONEW[type] == 1 ? (0.5 - 0.5 * float(LANES[type])) * lw : MEDH[type] + 0.5 * lw, at = ONEW[type] == 1 || (fl & F_RAIL_A) != 0 ? x : (fl & F_RAIL_B) != 0 ? -x : abs(x), fx = fwidth(x), q = abs(at - c);
				float slab = span(q, -2.0, 1.15, fx), groove = stripe(q, 0.655, 0.035, fx), rail = stripe(q, 0.7175, 0.035, fx);
				if ((fl & (F_LOOP_A | F_LOOP_B | F_SWAP_A | F_SWAP_B)) != 0) {
					// The rails that lead around, or over to the other track.
					float d0 = v_c.y, d1 = v_c.z, run = d0 + d1, m = 1000.0; bool both = (fl & F_SWAP_A) != 0 && (fl & F_SWAP_B) != 0;
					if ((fl & F_LOOP_A) != 0) m = min(m, loop_track(LOOPR[type], c, x, d0)); if ((fl & F_LOOP_B) != 0) m = min(m, loop_track(LOOPR[type], c, x, d1));
					if ((fl & F_SWAP_A) != 0) m = min(m, swap_track(c, -x, d1, run, both)); if ((fl & F_SWAP_B) != 0) m = min(m, swap_track(c, x, d0, run, both));
					float fs = fwidth(s), fm = clamp(fwidth(m), min(fx, fs), max(fx, fs)); slab = max(slab, span(m, -2.0, 1.15, fm)); groove = max(groove, stripe(m, 0.655, 0.035, fm)); rail = max(rail, stripe(m, 0.7175, 0.035, fm));
				}
				alb = mix(alb, vec3(0.20, 0.195, 0.185) * mix(0.85, 1.1, macro), slab * 0.55 * (1.0 - max(white, yellow)));
				alb = mix(mix(alb, vec3(0.02), groove), vec3(0.42, 0.42, 0.43), rail); rough = mix(rough, 0.28, rail); spec = mix(spec, 0.8, rail);
			}
		} else if (surf == 11) {
			// Streetcar rails across a junction.
			float q = abs(x), fx = fwidth(x), groove = stripe(q, 0.655, 0.035, fx), rail = stripe(q, 0.7175, 0.035, fx);
			alb = mix(alb, vec3(0.20, 0.195, 0.185) * mix(0.85, 1.1, macro), 0.55); alb = mix(mix(alb, vec3(0.02), groove), vec3(0.42, 0.42, 0.43), rail); rough = mix(rough, 0.28, rail); spec = mix(spec, 0.8, rail);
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
			// Slabs from different years, some of them replaced, and what people and trees leave on them.
			float slab = gc_cell(junction ? ivec2(floor(vec2(x, s) / 1.6 + 0.5)) : ivec2(int(floor(s / 1.6 + 0.5)), row * 2 + int(x > 0.0)));
			alb *= mix(0.89, 1.05, slab) * (slab > 0.93 ? vec3(1.08, 1.07, 1.05) : vec3(1.0)) * mix(vec3(0.86, 0.845, 0.82), vec3(1.03), gc_noise(w * 0.19 + 9.0) * 0.6 + gc_noise(w * 0.83) * 0.4);
			alb *= 1.0 - 0.25 * smoothstep(0.62, 0.8, gc_noise(w * 1.7)) * smoothstep(0.5, 0.7, gc_noise(w * 0.4));
		} else if (surf == 5) {
			alb *= mix(0.72, 1.0, smoothstep(0.25, 0.7, gc_noise(vec2(s * 0.8 + x, v_w.y * 0.5))));
		}
		rough = 0.9;
	} else if (surf == 9) {
		// Track bed: crushed stone with concrete sleepers under each of the two tracks.
		vec3 tex = texture(asphalt_col, w * 0.55).rgb; float g = dot(tex, vec3(0.333)), grit = gc_noise(w * 9.0);
		alb = vec3(0.235, 0.215, 0.195) * (0.62 + 2.2 * g) * mix(0.75, 1.15, grit) * mix(0.85, 1.08, macro); nrm = texture(asphalt_nrm, w * 0.55).rgb; nd = 1.0; rough = 0.97; spec = 0.2;
		float q = abs(abs(x) - 2.2), fs = fwidth(s), sl = span(mod(s, 0.62), 0.0, 0.26, fs); sl = mix(sl, 0.42, clamp(fs * 2.4 - 0.4, 0.0, 1.0)) * step(q, 1.28);
		alb = mix(alb, vec3(0.36, 0.35, 0.33) * mix(0.8, 1.05, grit), sl); nd *= 1.0 - 0.8 * sl; alb *= 1.0 - 0.35 * exp(-pow((q - 0.72) / 0.22, 2.0));
	} else if (surf == 10) {
		// Rail heads: bright steel on top, rust brown on the sides.
		alb = mix(vec3(0.16, 0.10, 0.07), vec3(0.50, 0.50, 0.51), v_top) * mix(0.9, 1.05, macro); rough = mix(0.8, 0.25, v_top); spec = 0.7;
	} else if (surf == 8) {
		// Foot paths: pale compacted gravel, trodden smoother down the middle.
		vec3 tex = texture(asphalt_col, w * 0.33).rgb; float g = dot(tex, vec3(0.333));
		float tread = junction ? 0.6 : exp(-x * x * 1.1);
		alb = (vec3(0.30, 0.262, 0.205) + (g - 0.12) * 0.9) * mix(0.84, 1.10, macro) * mix(0.90, 1.05, tread);
		nrm = texture(asphalt_nrm, w * 0.33).rgb; nd = 0.5; rough = 0.95; spec = 0.2;
		if (type == 22) {
			// Promenade: pale concrete slabs with a dark band across every 6 m and along both sides.
			vec2 g2 = junction ? w : vec2(x, s); vec2 fw = fwidth(g2) + 0.0001, m = abs(fract(g2 / 1.5 + 0.5) - 0.5) * 1.5, l = clamp((0.022 - m) / fw + 0.5, 0.0, 1.0) * clamp(0.044 / fw, 0.0, 1.0);
			float tone = gc_cell(ivec2(floor(g2 / 1.5))), far = clamp(max(fw.x, fw.y) * 0.7, 0.0, 1.0), band = junction ? 0.0 : max(span(abs(x), 5.0, 5.75, fw.x), span(mod(s, 6.0), 0.0, 0.75, fw.y));
			alb = vec3(0.47, 0.445, 0.405) * mix(mix(0.90, 1.06, tone), 0.98, far) * mix(0.88, 1.06, macro) + (g - 0.12) * 0.35; alb = mix(alb, vec3(0.235, 0.215, 0.195), band * 0.8); alb *= 1.0 - 0.45 * max(l.x, l.y); rough = 0.85; nd = 0.25;
		}
	} else {
		// Grass strips and medians: thirsty turf that thins out to bare soil along its edges and where feet cross it.
		float off = abs(x), from = ASPH[type] + 0.2, wide = max(VERGE[type], (fl & F_GRASS) != 0 ? 1.25 : 0.0), edge = junction || type == 6 || type == 22 ? 9.0 : off < MEDH[type] ? MEDH[type] - 0.2 - off : min(off - from, from + wide - off);
		float rag = px < 0.5 ? mix(gc_noise(w * 2.7) * 0.6 + gc_noise(w * 8.3) * 0.4, 0.5, smoothstep(0.1, 0.5, px)) : 0.5, blade = texture(grass_col, w * 0.35).g;
		alb = turf(texture(grass_col, vec2(w.x * 0.8 + w.y * 0.6, w.y * 0.8 - w.x * 0.6) * 0.62).rgb * mix(vec3(1.0), vec3(1.20, 0.90, 0.88), dry_land) * (0.55 + 3.6 * blade), w, 0.45, dry_land, px);
		float bare = max(smoothstep(0.34, 0.06, edge + (rag - 0.5) * 0.55), 0.8 * smoothstep(0.66, 0.80, gc_noise(vec2(w.x * 0.6 - w.y * 0.8, w.x * 0.8 + w.y * 0.6) * 0.41 + 31.0) * 0.70 + rag * 0.30));
		alb = mix(alb, mix(vec3(0.120, 0.086, 0.054), vec3(0.200, 0.146, 0.092), dry_land * 0.7 + 0.3 * macro) * (0.55 + 0.9 * rag), bare * 0.88);
		rough = 0.95; spec = 0.15;
	}

	// Leaves that fell on the strip and into the gutter.
	if (px < 0.05 && (surf == 4 || surf == 0 && !junction && VERGE[type] > 0.0 && abs(x) > ASPH[type] - 0.5)) {
		vec2 q = vec2(w.x * 0.788 + w.y * 0.616, w.y * 0.788 - w.x * 0.616) * 5.5; ivec2 id = ivec2(floor(q)); float h = gc_cell(id), turn = h * 380.0; vec2 d = q - vec2(id) - 0.5 - (vec2(gc_cell(id + 1011), gc_cell(id + 2023)) - 0.5) * 0.6; d = vec2(d.x * cos(turn) + d.y * sin(turn), d.y * cos(turn) - d.x * sin(turn));
		float leaf = step(h, 0.10 * smoothstep(0.35, 0.7, gc_noise(w * 0.33 + 71.0)) + 0.012) * smoothstep(1.0, 0.8, length(d / vec2(0.26, 0.14))) * smoothstep(0.05, 0.02, px); alb = mix(alb, mix(vec3(0.20, 0.105, 0.040), vec3(0.34, 0.235, 0.075), gc_cell(id + 3005)), leaf * 0.9);
	}

	vec3 emit = vec3(0.0);
	if (surf != 5) {
		float pool;
		if (junction) { vec2 at = surf == 11 ? v_c.yz : vec2(x, s); pool = exp(-dot(at, at) / 210.0) * 0.8; }
		else if (type == 11 || type == 12) pool = 0.0;
		else if (type == 6) {
			vec2 r = vec2(x - 1.7, mod(s, 28.0) - 14.0); pool = exp(-dot(r, r) / 22.0);
		} else if (type == 22) {
			vec2 r = vec2(abs(x) - 6.0, mod(s, 28.0) - 14.0); pool = exp(-dot(r, r) / 30.0);
		} else {
			float side = ASPH[type] - 1.2;
			vec2 r = vec2(x - side, abs(mod(s - 9.0 + 18.0, 36.0) - 18.0)), l = vec2(x + side, abs(mod(s - 27.0 + 18.0, 36.0) - 18.0));
			pool = exp(-dot(r, r) / 60.0) + exp(-dot(l, l) / 60.0);
		}
		emit = alb * vec3(1.0, 0.80, 0.55) * pool * night * 1.5;
	}

	if (v_surf.y >= 0.0) {
		if (traffic_view > 0.0 && surf == 0) { float tv = min(traffic_view, 1.0); vec3 c = traffic_view > 1.5 && rd.r > 0.98 ? vec3(0.30, 0.31, 0.33) : heat(rd.r * 1.5); alb = mix(alb, c, 0.85 * tv); emit = mix(emit, c * 0.35, tv); } // 2 is the parking map: the top value is a road where nobody can park
		float hi = rd.b > 0.0 ? 1.0 : 0.0; vec3 sel = rd.b > 0.8 ? vec3(0.35, 0.75, 1.0) : players[clamp(int(rd.b * 10.2 + 0.5) - 1, 0, 7)]; // Game.Glow
		alb = mix(alb, sel, hi * (rd.b > 0.8 ? 0.45 : 0.38)); emit += (rd.b > 0.8 ? vec3(0.08, 0.22, 0.35) : sel * 0.07) * hi;
	}
	float dv = data_view * (1.0 - ((surf == 0) ? min(traffic_view, 1.0) : 0.0));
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
