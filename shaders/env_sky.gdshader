shader_type sky;
render_mode disable_fog;
#include "env_common.gdshaderinc"

uniform sampler2D cloud_tex : repeat_enable, filter_linear_mipmap;
uniform float cover = 0.42;
uniform float refresh = 0.0;        // changing it re-renders the reflection cubemap
uniform vec3 ground_col = vec3(0.10, 0.12, 0.06);

float hash31(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }

float stars(vec3 d) {
	vec3 p = d * 190.0, i = floor(p);
	float h = hash31(i);
	if (h < 0.9935) { return 0.0; }
	float r = length(fract(p) - 0.5);
	return smoothstep(0.32, 0.0, r) * (h - 0.9935) * 150.0;
}

vec4 clouds(vec3 d, float t) {
	vec2 p = d.xz / (d.y + 0.10) * 0.17 + vec2(t * 0.0011, t * 0.0005);
	float far = 1.0 / (d.y + 0.10);
	float lod = AT_CUBEMAP_PASS ? 3.0 : clamp(log2(far) - 0.9, 0.0, 4.0);
	vec2 a = textureLod(cloud_tex, p, lod).rg;
	float fine = textureLod(cloud_tex, p * 3.7 + 0.31, lod + 0.5).g;
	float edge = 1.0 - cover;
	float dens = a.r - (1.0 - fine) * 0.16 - (1.0 - a.g) * 0.08;
	float body = smoothstep(edge - 0.02, edge + 0.26, dens);
	if (body <= 0.0) { return vec4(0.0); }
	// light: compare with the density a step towards the sun
	vec2 s = env_sun_dir.xz / (0.35 + env_sun_dir.y) * 0.028;
	float towards = textureLod(cloud_tex, p + s, lod + 0.5).r - (1.0 - fine) * 0.10;
	float lit = clamp(0.62 + (dens - towards) * 2.6, 0.0, 1.0);
	float thick = smoothstep(edge + 0.05, edge + 0.55, dens);
	float mu = max(dot(d, env_sun_dir), 0.0);
	vec3 bright = env_sun_col * 0.62 + env_zenith * 0.55;
	vec3 dark = env_horizon * 0.50 + env_zenith * 0.42;
	vec3 c = mix(dark, bright, lit * (1.0 - 0.42 * thick));
	c += env_sun_col * pow(mu, 24.0) * (1.0 - body) * 0.7;   // silver lining
	float haze = smoothstep(0.015, 0.20, d.y);
	return vec4(c, body * haze * 0.96);
}

void sky() {
	vec3 d = EYEDIR;
	vec3 c = env_sky(d);
	if (d.y < 0.0) {
		vec3 g = ground_col * (env_sun_col * max(env_sun_dir.y, 0.05) + env_zenith);
		c = mix(c, g, AT_CUBEMAP_PASS ? smoothstep(0.0, -0.08, d.y) : 0.0);
	} else {
		float mu = dot(d, env_sun_dir);
		if (!AT_CUBEMAP_PASS) {
			if (night > 0.35) { c += vec3(0.75, 0.85, 1.0) * stars(d) * (night - 0.35) * 0.9 * smoothstep(0.02, 0.25, d.y); }
			float disc = mix(smoothstep(0.99985, 0.99993, mu) * 14.0, smoothstep(0.99980, 0.99984, mu) * 5.0, step(0.5, night));
			c += env_sun_col * disc;
		}
		if (d.y > 0.01) {
			vec4 cl = clouds(d, AT_CUBEMAP_PASS ? 0.0 : env_time);
			c = mix(c, cl.rgb, cl.a);
		}
	}
	COLOR = mix(c, vec3(0.62, 0.66, 0.70), data_view * 0.6);
}