shader_type spatial;
// Dust that bursts from a building as it gives way, swells and settles. INSTANCE_CUSTOM: when it began on the clock of DisasterView, seed, size in metres, seconds it lasts.
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
global uniform float data_view;
global uniform float night;
uniform float clock = 0.0;
varying float v_age; varying float v_seed;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
uniform sampler2D depth_tex : hint_depth_texture, repeat_disable, filter_nearest;
// Thin where something solid is close behind, so that a puff does not end in a straight line on the ground.
float soft(vec2 at, float z, mat4 inv, float metres) { vec4 a = inv * vec4(at * 2.0 - 1.0, textureLod(depth_tex, at, 0.0).r, 1.0); return smoothstep(0.0, metres, z - a.z / a.w); }
varying float v_z;
void vertex() {
	v_seed = INSTANCE_CUSTOM.y; v_age = (clock - INSTANCE_CUSTOM.x) / max(INSTANCE_CUSTOM.w, 0.1); float a = clamp(v_age, 0.0, 1.0), grow = 1.0 - pow(1.0 - a, 3.0); vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float w = v_seed * 6.2832; o += vec3(cos(w), 0.0, sin(w)) * INSTANCE_CUSTOM.z * 0.55 * grow + vec3(3.0, 0.0, 1.6) * a * a; o.y += INSTANCE_CUSTOM.z * (0.20 + 0.42 * grow * fract(v_seed * 7.3));
	float s = v_age < 0.0 || v_age > 1.0 ? 0.0 : INSTANCE_CUSTOM.z * (0.18 + 0.55 * grow); vec3 f = normalize(CAMERA_POSITION_WORLD - o), r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); float q = w + a * 0.8; vec2 v = mat2(vec2(cos(q), sin(q)), vec2(-sin(q), cos(q))) * VERTEX.xy;
	vec4 at = VIEW_MATRIX * vec4(o + (r * v.x + u * v.y) * s, 1.0); v_z = at.z; POSITION = PROJECTION_MATRIX * at;
}
void fragment() {
	vec2 u = UV * 2.0 - 1.0; float d = length(u), n = noise(u * 2.0 + v_seed * 31.0) * 0.6 + noise(u * 5.0 - v_seed * 17.0 + v_age) * 0.4, a = smoothstep(1.0, 0.1, d + (n - 0.5) * 0.8) * smoothstep(1.0, 0.7, d);
	ALBEDO = mix(vec3(0.50, 0.45, 0.38), vec3(0.66, 0.61, 0.53), n) * mix(1.0, 0.13, night); ALPHA = clamp(a * 0.80 * smoothstep(0.0, 0.05, v_age) * pow(max(1.0 - v_age, 0.0), 1.3) * soft(SCREEN_UV, v_z, INV_PROJECTION_MATRIX, 5.0) * (1.0 - data_view), 0.0, 1.0);
}