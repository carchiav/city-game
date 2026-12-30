shader_type spatial;
render_mode cull_disabled, specular_disabled;
// Far trees (leathery leaves of kinds 5 and up let little light through): one quad each, turned to the camera, with pictures for four camera heights blended in pairs.
#include "env_tree.gdshaderinc"

uniform sampler2DArray far_tex : source_color, repeat_disable, filter_linear_mipmap;
uniform sampler2DArray far_normal : repeat_disable, filter_linear_mipmap;
uniform float half_size[9];
uniform float mesh_shadow = 0.0;    // 0: these pictures cast the shadows of the near trees too

varying flat vec3 v_tint;
varying flat vec2 v_fade;
varying flat vec3 v_layer;      // two layers and the blend between them
varying flat vec3 v_right;
varying flat vec3 v_up;
varying flat float v_height;
varying float v_open;           // crown shade, carried from fragment() to light()

void vertex() {
	vec3 base = MODEL_MATRIX[3].xyz;
	float d = distance(base, env_cam);
	vec2 f = lod_fade(d);
	bool shadow = shadow_pass(PROJECTION_MATRIX);
	float h = MODEL_MATRIX[1].y, wide = MODEL_MATRIX[0].x / h;
	float kind = INSTANCE_CUSTOM.y;
	if ((f.x <= 0.0 && !shadow) || (shadow && f.x < 0.5 && mesh_shadow > 0.5)) {
		VERTEX = vec3(0.0);
	} else {
		vec3 mid = base + vec3(0.0, h * 0.5, 0.0);
		vec3 back = shadow ? env_sun_dir : normalize(env_cam - mid);
		back.y = max(back.y, 0.0); back = normalize(back + vec3(1e-4, 0.0, 0.0));
		vec3 right = normalize(vec3(back.z, 0.0, -back.x)), up = cross(back, right);
		float s = half_size[int(kind + 0.5)] * h;
		vec3 world = mid + (right * UV.x * wide + up * UV.y) * s;
		VERTEX = vec3((world.x - base.x) / MODEL_MATRIX[0].x, (world.y - base.y) / h, (world.z - base.z) / MODEL_MATRIX[2].z);
		v_right = right; v_up = up;
		NORMAL = back;
		float e = asin(clamp(back.y, 0.0, 1.0)) / (PI / 6.0), e0 = min(floor(e), 2.0);
		float first = kind * 16.0 + INSTANCE_CUSTOM.z * 4.0;
		v_layer = vec3(first + e0, first + e0 + 1.0, clamp(e - e0, 0.0, 1.0));
	}
	v_height = h;
	v_fade = shadow ? vec2(1.0, 0.0) : f;
	v_tint = tree_tint(INSTANCE_CUSTOM.x, kind) * grove_tint(base.xz);
	UV = vec2(UV.x * 0.5 + 0.5, 0.5 - UV.y * 0.5);
}

void fragment() {
	vec4 a = texture(far_tex, vec3(UV, v_layer.x)), b = texture(far_tex, vec3(UV, v_layer.y));
	vec4 c = mix(a, b, v_layer.z);
	if (c.a < 0.42) { discard; }
	if (v_fade.x < 1.0 && env_dither(FRAGCOORD.xy) >= v_fade.x) { discard; }
	vec3 m = texture(far_normal, vec3(UV, v_layer.z < 0.5 ? v_layer.x : v_layer.y)).rgb;
	vec2 e = m.xy * 2.0 - 1.0;
	vec3 n = v_right * e.x + v_up * e.y + cross(v_right, v_up) * sqrt(max(1.0 - dot(e, e), 0.02));
	ALBEDO = mix((a.rgb * a.a * (1.0 - v_layer.z) + b.rgb * b.a * v_layer.z) / max(c.a, 0.01) * v_tint, vec3(0.60), 0.85 * data_view) * mix(1.0, m.b, 0.6);
	v_open = m.b;
	// look up shadows a little towards the sun, so a tree is not cut by its own flat shadow picture
	LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(env_sun_dir * v_height * 0.55, 0.0)).xyz;
	AO = mix(0.30, 1.0, m.b);
	ROUGHNESS = 0.9;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}

void light() {
	DIFFUSE_LIGHT += leaf_light(NORMAL, LIGHT, VIEW, ATTENUATION, LIGHT_COLOR, v_layer.x > 79.5 ? 0.36 : 0.8) * mix(0.22, 1.0, v_open) * (LIGHT_IS_DIRECTIONAL ? 1.0 : ATTENUATION);
}