// Values that every environment shader needs. The globals are registered by EnvShared.EnsureGlobals().
global uniform float night;
global uniform float data_view;
global uniform float env_time;
global uniform vec3 env_cam;
global uniform vec3 env_sun_dir;    // unit vector towards the sun (or the moon at night)
global uniform vec3 env_sun_col;
global uniform vec3 env_zenith;
global uniform vec3 env_horizon;
global uniform vec4 map_dims;       // metres along one side of the map, samples in one texture tile, tiles along one side, metres of land around it that the textures hold too
global uniform vec3 env_region;     // x: 0 temperate, 1 Southern California. y: granite boulders. z: surf from the west

// Clear-sky colour in a direction. Used by the sky itself and by water reflections, so both always agree.
vec3 env_sky(vec3 d) {
	float y = max(d.y, 0.0);
	vec3 c = mix(env_horizon, env_zenith, 1.0 - exp(-y * 4.2));
	float mu = max(dot(d, env_sun_dir), 0.0);
	float low = 1.0 - smoothstep(0.0, 0.45, env_sun_dir.y);
	c += env_sun_col * (0.035 + 0.16 * low) * pow(mu, 7.0) * exp(-y * 2.0);
	c += env_sun_col * 0.10 * pow(mu, 90.0);
	return c;
}

// Position in the tiled terrain textures (16 x 16 layers of 131 x 131 texels on the first map, one texel of border). After those come the tiles around the map: the row north, the row south, west, east.
int env_layer(ivec2 t, int k) {
	if (t.x >= 0 && t.y >= 0 && t.x < k && t.y < k) { return t.y * k + t.x; }
	return k * k + (t.y < 0 ? t.x + 1 : t.y >= k ? k + 3 + t.x : 2 * k + 4 + (t.x < 0 ? t.y : k + t.y));
}
vec3 env_tile_uv(vec2 xz) {
	vec2 p = clamp(xz, vec2(-map_dims.w), vec2(map_dims.x + map_dims.w)) * 0.25;
	float ring = step(1.0, map_dims.w);
	vec2 t = clamp(floor(p / map_dims.y), vec2(-ring), vec2(map_dims.z - 1.0 + ring));
	return vec3((p - t * map_dims.y + 1.5) / (map_dims.y + 3.0), float(env_layer(ivec2(t), int(map_dims.z))));
}

// Screen-door pattern for LOD fades.
float env_dither(vec2 frag) { return fract(52.9829189 * fract(dot(frag, vec2(0.06711056, 0.00583715)))); }