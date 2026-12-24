// Buildings of the web map as plain pale volumes, tinted by use (MapBuildings.cs bakes them, no textures). They lie down and become
// footprints when seen from far away or from straight above. Without MOVING the shader never writes VERTEX, so the engine draws
// depth and shadows from bare positions; MOVING only serves the moment in which the buildings rise or lie down. LIT draws the selected building once more over itself.
#include "map_common.gdshaderinc"
global uniform vec3 env_cam;

const int USES = 12; // homes, shops, offices, industry, civic, school, health, park, parking, transit, utilities, farm (MapMode.UseOf)
const int LOT[12] = { 0xE7E4DE, 0xF5EDDA, 0xF1EADC, 0xE4E4E7, 0xEDE6DD, 0xE4EAF0, 0xF5E4E2, 0xCBE6C1, 0xE6E6EB, 0xE2E4F1, 0xE3E3E6, 0xECEEDB };
const int ROOF[12] = { 0xF1EEE9, 0xFBF1DB, 0xF6EEDE, 0xE9EAED, 0xF2EAE0, 0xEAF0F5, 0xFAE9E7, 0xDCEED4, 0xECECF1, 0xE8EAF6, 0xE9E9EC, 0xF0EDDF };
const int FLAT[12] = { 0xDEDAD3, 0xEEE1C4, 0xE8DEC8, 0xD5D6DA, 0xE1D7CA, 0xCFDAE3, 0xEFD0CC, 0xB4D7A8, 0xD8D8DF, 0xCBCFE6, 0xD4D4D8, 0xDEDAC8 };

varying flat vec3 v_col;
varying vec3 v_h; // metres above the ground of the lot, how much wall there is to shade, distance

void vertex() {
	// CUSTOM0: use + 32 * what (0 building, 1 paved ground, 2 lawn, 3 water), shade of a wall, height above the ground * 128 in two bytes
	ivec4 q = ivec4(CUSTOM0 * 255.0 + 0.5); int use = min(q.x & 31, USES - 1), what = q.x >> 5; float h = float(q.z * 256 + q.w) / 128.0;
	if (what == 0) v_col = mix(map_rgb(FLAT[use]), map_rgb(ROOF[use]), map_state.x) * (1.0 - map_state.x * CUSTOM0.y);
	else if (what == 3) v_col = map_rgb(0xAFD9F2);
	else {
		v_col = map_rgb(LOT[use]); if (use == 7 && what == 1) v_col = mix(v_col, vec3(1.0), 0.42);                 // paths and courts in a park
		if (what == 2 && use >= 4 && use != 7 && use != 8 && use != 10) v_col = map_rgb(0xD5EACB);                 // planted civic lots
	}
	vec3 p = VERTEX;
#ifdef MOVING
	if (h > 0.3) p.y -= (h - 0.3) * (1.0 - max(map_state.x, 0.012));
	VERTEX = p;
#endif
	NORMAL = vec3(0.0, 1.0, 0.0); v_h = vec3(h, what == 0 && q.y > 12 ? map_state.x : 0.0, distance((MODEL_MATRIX * vec4(p, 1.0)).xyz, env_cam));
#ifdef LIT
	vec4 v = MODELVIEW_MATRIX * vec4(p, 1.0); v.xyz *= 0.9985; POSITION = PROJECTION_MATRIX * v; // just in front of itself
#endif
}

void fragment() {
	vec3 c = v_col * (1.0 - 0.07 * v_h.y * exp(-v_h.x * 0.16)); // a little darker where a wall meets the ground
#ifdef LIT
	c = mix(c, map_rgb(0x5B9BF0), 0.6);
#endif
	c = map_haze(c, v_h.z); ALBEDO = c * MAP_SHADE; EMISSION = c * (1.0 - MAP_SHADE);
}