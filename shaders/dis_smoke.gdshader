shader_type spatial;
// The smoke of a wildfire: big puffs that rise and are carried off by the wind, lit from below by the fire. INSTANCE_CUSTOM: when it began on the clock of DisasterView, seed, size in metres, seconds it lasts.
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
global uniform float data_view;
global uniform float night;
uniform float clock = 0.0;
uniform vec2 wind = vec2(-1.0, 0.0);
varying float v_age; varying float v_seed; varying float v_near;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
uniform sampler2D depth_tex : hint_depth_texture, repeat_disable, filter_nearest;
// Thin where something solid is close behind, so that a puff does not end in a straight line on the ground.
float soft(vec2 at, float z, mat4 inv, float metres) { vec4 a = inv * vec4(at * 2.0 - 1.0, textureLod(depth_tex, at, 0.0).r, 1.0); return smoothstep(0.0, metres, z - a.z / a.w); }
varying float v_z;
void vertex() {
	v_seed = INSTANCE_CUSTOM.y; v_age = (clock - INSTANCE_CUSTOM.x) / max(INSTANCE_CUSTOM.w, 0.1); float a = clamp(v_age, 0.0, 1.0), secs = a * INSTANCE_CUSTOM.w; vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz; float z = INSTANCE_CUSTOM.z;
	o += vec3(wind.x, 0.0, wind.y) * secs * (4.0 + 12.0 * a) + vec3(sin(v_seed * 40.0 + a * 3.0), 0.0, cos(v_seed * 57.0 + a * 2.0)) * z * 0.35 * a; o.y += 4.0 + z * 4.2 * (1.0 - pow(1.0 - a, 1.7)) * (0.7 + 0.6 * fract(v_seed * 5.7));
	float s = v_age < 0.0 || v_age > 1.0 ? 0.0 : z * (0.5 + 2.4 * a); vec3 to = CAMERA_POSITION_WORLD - o; v_near = smoothstep(s * 0.7, s * 1.9, length(to)); vec3 f = normalize(to), r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); float q = v_seed * 6.28 + a * 0.9; vec2 v = mat2(vec2(cos(q), sin(q)), vec2(-sin(q), cos(q))) * VERTEX.xy;
	vec4 at = VIEW_MATRIX * vec4(o + (r * v.x + u * v.y) * s, 1.0); v_z = at.z; POSITION = PROJECTION_MATRIX * at;
}
void fragment() {
	vec2 u = UV * 2.0 - 1.0; float d = length(u), n = noise(u * 1.9 + v_seed * 31.0 + v_age) * 0.6 + noise(u * 4.6 - v_seed * 17.0) * 0.4, a = smoothstep(1.0, 0.05, d + (n - 0.5) * 0.9) * smoothstep(1.0, 0.7, d);
	vec3 day = mix(vec3(0.13, 0.105, 0.09), vec3(0.46, 0.41, 0.37), smoothstep(0.0, 0.55, v_age)) * (0.75 + 0.5 * n); ALBEDO = day * mix(1.0, 0.10, night) + vec3(0.75, 0.24, 0.05) * pow(max(1.0 - v_age, 0.0), 7.0) * mix(0.25, 0.8, night) * (0.6 + 0.6 * n);
	ALPHA = clamp(a * 0.62 * smoothstep(0.0, 0.05, v_age) * pow(max(1.0 - v_age, 0.0), 0.8) * v_near * soft(SCREEN_UV, v_z, INV_PROJECTION_MATRIX, 9.0) * (1.0 - data_view), 0.0, 1.0);
}