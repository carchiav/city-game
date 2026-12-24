shader_type spatial;
// Smoke rising from a fire: soft puffs that climb, spread and drift with the wind. INSTANCE_CUSTOM: phase, seed, size.
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
global uniform float data_view;
global uniform float night;
instance uniform float level = 0.0;
instance uniform float tall = 60.0;
varying float v_age; varying float v_seed; varying float v_low;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
void vertex() {
	v_seed = INSTANCE_CUSTOM.y; v_age = fract(INSTANCE_CUSTOM.x + TIME * 0.075); float a = v_age; vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz; float h = tall * (0.35 + 0.65 * level);
	o += vec3(0.55, 0.0, 0.32) * h * a * a + vec3(sin(v_seed * 40.0 + a * 4.0), 0.0, cos(v_seed * 57.0 + a * 3.0)) * (1.0 + a * 5.0); o.y += h * a; v_low = 1.0 - a;
	float s = INSTANCE_CUSTOM.z * (0.5 + 2.7 * a) * (0.5 + 0.5 * level); vec3 f = normalize(CAMERA_POSITION_WORLD - o), r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); float q = v_seed * 6.28 + a * 1.5; vec2 v = mat2(vec2(cos(q), sin(q)), vec2(-sin(q), cos(q))) * VERTEX.xy;
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(o + (r * v.x + u * v.y) * s, 1.0));
}
void fragment() {
	vec2 u = UV * 2.0 - 1.0; float d = length(u), n = noise(u * 2.2 + v_seed * 31.0 + v_age * 2.0) * 0.65 + noise(u * 5.0 - v_seed * 17.0) * 0.35, a = smoothstep(1.0, 0.15, d + (n - 0.5) * 0.7);
	float grey = mix(0.035, 0.20, v_age) * (0.8 + 0.5 * n) * mix(1.0, 0.25, night); ALBEDO = vec3(grey) + vec3(0.55, 0.16, 0.03) * pow(max(v_low, 0.0), 9.0) * 0.6; ALPHA = clamp(a * 0.62 * smoothstep(0.0, 0.05, v_age) * (1.0 - v_age) * smoothstep(0.0, 0.25, level) * (1.0 - data_view), 0.0, 1.0);
}
