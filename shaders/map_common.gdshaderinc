// Colours, light and haze of the web map look (see MapMode.cs). A colour given here is the colour on screen: the map has an
// environment of its own without a tone curve, and the only thing that light does is to let shadows darken things a little.
global uniform vec4 map_state; // x: how tall buildings stand (0 flat, 1 real). y: height of the view in interface units. zw: where the haze begins and ends, metres

const float MAP_SHADE = 0.11; // how much darker a shadow is

vec3 map_rgb(int hex) {
	vec3 c = vec3(float((hex >> 16) & 255), float((hex >> 8) & 255), float(hex & 255)) / 255.0;
	return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
}
vec3 map_haze(vec3 c, float dist) { return mix(c, map_rgb(0xF6F6F4), smoothstep(map_state.z, map_state.w, dist)); }

void light() { DIFFUSE_LIGHT += vec3(ATTENUATION); }