shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;
#include "env_common.gdshaderinc"
#include "env_heights.gdshaderinc"
global uniform float dry_land;
uniform sampler2D grass_a : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D paving : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 wp;
// Lies on the ground as it is drawn at that distance, or the bare land would come up through the grass between the points.
void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float d = distance(wp, env_cam), off = height_off(wp.xz, d); wp.y += off; VERTEX.y += off;
	if (PROJECTION_MATRIX[3][3] == 0.0) { POSITION = ground_position(VIEW_MATRIX, PROJECTION_MATRIX, wp, d); }
}
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
void fragment() {
	// COLOR.r kind (0 garden, 0.35 driveway, 0.5 parking, 0.68 paving, 1 planted), COLOR.g tone, COLOR.b how thin it grows (0 to 1), UV metres across and deep
	if (COLOR.b > 0.01 && noise(wp.xz * 0.9) * 0.55 + noise(wp.xz * 3.1) * 0.45 < COLOR.b * 0.95) discard;
	vec3 g = texture(grass_a, wp.xz * 0.27).rgb; float mow = step(0.5, fract(UV.x / 1.6)); vec3 lawn = g * mix(vec3(0.62, 0.78, 0.46), vec3(0.78, 0.84, 0.52), COLOR.g) * (0.94 + 0.09 * mow);
	vec3 a = texture(paving, wp.xz * 0.22).rgb * 0.62; float stripe = smoothstep(0.07, 0.03, abs(fract(UV.x / 2.6) * 2.6 - 1.3)) * step(0.4, UV.y) * step(UV.y, 5.2); a = mix(a, vec3(0.78), stripe * 0.75);
	float patches = noise(wp.xz * 0.045) * 0.55 + noise(wp.xz * 0.17) * 0.3 + noise(wp.xz * 0.9) * 0.15;
	vec3 wild = g * mix(vec3(0.60, 0.74, 0.42), vec3(0.88, 0.86, 0.56), patches);
	// Dry country: lawns are thriftier and empty lots go back to straw and bare soil.
	lawn = mix(lawn, mix(lawn, vec3(dot(lawn, vec3(0.45))) * vec3(1.45, 1.12, 0.62), 0.25 + 0.45 * COLOR.g * patches), dry_land);
	wild = mix(wild, mix(vec3(0.225, 0.158, 0.078), vec3(0.345, 0.262, 0.140), smoothstep(0.3, 0.7, patches)) * (0.62 + 0.38 * dot(g, vec3(0.333)) / 0.14), dry_land * (0.30 + 0.30 * patches));
	wild = mix(lawn, wild, smoothstep(0.0, 1.0, COLOR.a)); // where it borders on lawn it turns into it
	vec3 plain = texture(paving, wp.xz * 0.22).rgb * 0.62, slab = vec3(0.42, 0.41, 0.385) * (0.9 + 0.2 * noise(wp.xz * 1.3)) * (1.0 - 0.3 * step(0.97, max(fract(wp.x * 0.62), fract(wp.z * 0.62)))); // driveway and paving in front of a lot
	vec3 c = COLOR.r < 0.25 ? lawn : COLOR.r < 0.42 ? plain : COLOR.r < 0.6 ? a : COLOR.r < 0.75 ? slab : wild; float edge = smoothstep(0.0, 0.22, COLOR.a);
	ALBEDO = mix(c, vec3(0.72, 0.72, 0.70), data_view); ROUGHNESS = 0.95; SPECULAR = 0.2;
}