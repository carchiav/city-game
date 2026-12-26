shader_type spatial;
// Head and tail lamps of far traffic. From high above both show, white in front and red behind.
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, cull_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/far_car.gdshaderinc"
global uniform float night;
varying flat vec3 v_c;

void vertex() {
	vec3 p, d; bool on = far_car(MODEL_MATRIX, INSTANCE_CUSTOM, COLOR.a, p, d) && night > 0.15; bool head = VERTEX.z > 0.0;
	p += d * VERTEX.z * INSTANCE_CUSTOM.w * 0.5 + vec3(0.0, 0.8, 0.0); vec3 to = CAMERA_POSITION_WORLD - p; float dist = length(to); to /= dist;
	float px = dist * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y), face = dot(d, to) * VERTEX.z, s = max(head ? 1.1 : 0.8, px * (head ? 2.1 : 1.7));
	float k = mix(0.16, 1.0, smoothstep(-0.25, 0.7, face)) * smoothstep(0.15, 0.5, night); if (face < -0.35) k *= 0.3; bool brake = INSTANCE_CUSTOM.y >= 0.0;
	v_c = (head ? vec3(1.0, 0.92, 0.78) * (brake ? 0.4 : 0.95) : vec3(1.0, 0.06, 0.025) * (brake ? 1.0 : 0.75)) * k;
	vec4 v = VIEW_MATRIX * vec4(p + to * min(dist * 0.004, 7.0), 1.0); v.xy += (UV * 2.0 - 1.0) * s; if (!on) v = vec4(0.0, 0.0, 9000.0, 1.0); VERTEX = v.xyz;
}

void fragment() { float r = length(UV * 2.0 - 1.0), a = max(0.0, 1.0 - r); ALBEDO = v_c * (a * a + 0.5 * exp(-r * r * 12.0)); }