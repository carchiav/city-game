shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, diffuse_lambert, specular_disabled;
#include "env_ground.gdshaderinc"
#include "env_heights.gdshaderinc"
global uniform float dry_land;
uniform sampler2D grass_a : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D paving : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2DArray shape_tex : filter_linear, repeat_disable;   // the ground below: RG normal, B cavity, A tree cover (TerrainView.Carry)
varying vec3 wp;
// Lies on the ground as it is drawn at that distance, or the bare land would come up through the grass between the points.
void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float d = distance(wp, env_cam), off = height_off(wp.xz, d); wp.y += off; VERTEX.y += off;
	if (PROJECTION_MATRIX[3][3] == 0.0) { POSITION = ground_position(VIEW_MATRIX, PROJECTION_MATRIX, wp, d); }
}
void fragment() {
	// COLOR.r kind (0 garden, 0.35 driveway, 0.5 parking, 0.68 paving, 0.85 a plot waiting for a building, 1 planted), COLOR.g tone, or how clearly a waiting plot shows, COLOR.b how open the land is there (0 to 1), COLOR.a how wild it grows, UV metres across and deep
	vec2 p = wp.xz; float px = max(length(dFdx(p)), length(dFdy(p))), wild = COLOR.r > 0.75 ? max(smoothstep(0.0, 1.0, COLOR.a), smoothstep(0.0, 0.8, COLOR.b)) : 0.0;
	vec4 sh = texture(shape_tex, env_tile_uv(p)); vec2 e = sh.rg * 2.0 - 1.0; e *= abs(e); vec3 n = vec3(e.x, sqrt(max(1.0 - dot(e, e), 0.01)), e.y), c = vec3(0.0); float rough = 0.95;
	if (wild < 1.0) {
		if (COLOR.r < 0.25 || COLOR.r > 0.75) {
			// lawn, mown in stripes, some better kept than others
			float mow = mix(step(0.5, fract(UV.x / 1.6)), 0.5, smoothstep(0.15, 0.6, px));
			c = turf(texture(grass_a, p * 0.27).rgb * mix(vec3(0.80, 0.82, 0.56), vec3(0.96, 0.88, 0.60), COLOR.g), p, 0.75 - 0.35 * COLOR.g, dry_land, px) * (0.94 + 0.10 * mow);
		} else {
			float stain = gc_noise(p * 0.23) * 0.55 + gc_noise(p * 1.1) * 0.45;
			if (COLOR.r < 0.6) {
				// driveway and parking: worn tarmac with oil where cars stand
				c = texture(paving, p * 0.22).ggg * vec3(0.62, 0.612, 0.596) * mix(0.82, 1.20, stain);
				if (COLOR.r > 0.42) { float bay = abs(fract(UV.x / 2.6) * 2.6 - 1.3), in_bay = step(0.4, UV.y) * step(UV.y, 5.2); c *= 1.0 - 0.30 * in_bay * smoothstep(0.25, 1.0, bay) * smoothstep(0.45, 0.75, gc_noise(p * 1.9)); c = mix(c, vec3(0.62), smoothstep(0.07, 0.03, bay) * in_bay * 0.75); }
			} else { c = vec3(0.42, 0.41, 0.385) * (0.80 + 0.32 * stain) * (1.0 - 0.3 * step(0.97, max(fract(p.x * 0.62), fract(p.y * 0.62)))); }
		}
	}
	// Left to itself it is the same ground as the land around it, so no edge shows between the two.
	if (wild > 0.0) { vec3 g; float r; ground_surface(wp, n, sh.b, sh.a, g, r); c = mix(c, g, wild); rough = mix(rough, r, wild); }
	// A plot that waits for a building is a little greener. Towards open land that thins out in tufts, so no edge shows.
	if (COLOR.r > 0.75 && COLOR.r < 0.93) {
		float ragged = gc_noise(p * 0.21 + 7.0) * 0.6 + gc_noise(p * 0.67 + 2.0) * 0.4, k = smoothstep(0.0, 1.0, (COLOR.g - 0.5 * ragged) / 0.5) * (1.0 - smoothstep(800.0, 1400.0, distance(wp, env_cam)));
		c = mix(c, dot(c, vec3(0.35, 0.55, 0.10)) * vec3(0.92, 1.10, 0.50), k * 0.55);
	}
	ALBEDO = mix(c, vec3(0.72, 0.72, 0.70), data_view); ROUGHNESS = rough; SPECULAR = 0.2;
	AO = (1.0 - 0.28 * sh.a) * mix(1.0, 0.72, sh.b); NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}