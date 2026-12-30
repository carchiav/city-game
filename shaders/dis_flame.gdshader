shader_type spatial;
// Flames of a wildfire: upright cards that turn to the camera and lean with the wind. INSTANCE_CUSTOM: when it began on the clock of DisasterView, seed, size in metres, seconds it lasts.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
global uniform float data_view;
uniform float clock = 0.0;
uniform vec2 wind = vec2(-1.0, 0.0);
varying float v_seed; varying float v_on;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
void vertex() {
	v_seed = INSTANCE_CUSTOM.y; float age = clock - INSTANCE_CUSTOM.x; v_on = smoothstep(0.0, 1.6, age) * (1.0 - smoothstep(INSTANCE_CUSTOM.w - 1.8, INSTANCE_CUSTOM.w, age));
	float beat = 0.75 + 0.45 * noise(vec2(TIME * 4.0, v_seed * 91.0)), s = INSTANCE_CUSTOM.z * (0.35 + 0.65 * v_on) * step(0.001, v_on); vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz, to = CAMERA_POSITION_WORLD - o; vec3 r = normalize(vec3(to.z, 0.0, -to.x) + vec3(1e-5));
	float up = VERTEX.y * s * 1.7 * beat; vec3 w = o + r * VERTEX.x * s + vec3(wind.x * up * 0.55, up, wind.y * up * 0.55) + normalize(to) * 0.7; POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w, 1.0));
}
void fragment() {
	vec2 u = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y); float t = TIME * 1.5 + v_seed * 37.0; float n = noise(vec2(u.x * 2.4 + v_seed * 19.0, u.y * 2.6 - t * 1.9)) * 0.62 + noise(vec2(u.x * 5.5 - v_seed * 7.0, u.y * 6.0 - t * 3.1)) * 0.38;
	float wide = (1.0 - u.y) * 0.95 * smoothstep(0.0, 0.14, u.y + 0.10), body = smoothstep(0.0, 0.55, wide - abs(u.x + (n - 0.5) * 0.7 * u.y) + (n - 0.55) * 0.65), core = smoothstep(0.35, 1.0, body * (1.15 - u.y));
	body *= smoothstep(0.0, 0.30, u.y + (1.0 - abs(u.x)) * 0.10 - 0.10 + 0.08 * n) * (1.0 - smoothstep(0.75, 1.0, u.y)); vec3 c = mix(vec3(0.90, 0.13, 0.01), vec3(1.0, 0.40, 0.05), core); c = mix(c, vec3(1.0, 0.62, 0.17), core * core * 0.8);
	ALBEDO = c * body * v_on * (0.6 + 0.8 * core) * (1.0 - data_view);
}