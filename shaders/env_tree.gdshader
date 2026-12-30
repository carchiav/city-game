shader_type spatial;
render_mode cull_disabled, specular_disabled;
#include "env_tree.gdshaderinc"

uniform sampler2DArray tree_tex : source_color, repeat_enable, filter_linear_mipmap;
uniform float kind = 0.0;
uniform float wind = 1.0;
uniform float mesh_shadow = 0.0;  // 1: the models cast their own shadows, 0: the far pictures do it for them

varying flat vec3 v_tint;
varying flat vec2 v_fade;
varying flat float v_layer;
varying float v_shade;
varying flat float v_height;

void vertex() {
	vec3 base = MODEL_MATRIX[3].xyz;
	float d = distance(base, env_cam);
	v_height = length(MODEL_MATRIX[1].xyz);
	vec2 f = lod_fade(d);
	bool shadow = shadow_pass(PROJECTION_MATRIX);
	if ((f.x <= 0.0 && !shadow) || f.y >= 1.0 || (shadow && f.y > 0.5)) {
		VERTEX = vec3(0.0);
	} else {
		// the whole tree leans with slow gusts, twigs flutter
		float gust = 0.55 + 0.45 * sin(env_time * 0.31 + dot(base.xz, vec2(0.011, 0.007)));
		float ph = base.x * 0.13 + base.z * 0.17;
		float y = VERTEX.y;
		vec2 lean = vec2(sin(env_time * 1.1 + ph), cos(env_time * 0.83 + ph * 1.3)) * 0.0045 + vec2(0.006, 0.003);
		vec3 sway = vec3(lean.x, 0.0, lean.y) * y * y * gust;
		vec3 q = VERTEX * 9.0 + COLOR.b * 6.28;
		sway += vec3(sin(env_time * 2.3 + q.x + ph), sin(env_time * 1.9 + q.y + ph), cos(env_time * 2.7 + q.z)) * COLOR.g * 0.0032 * gust;
		VERTEX += sway * wind * min(1.0, 14.0 / v_height);
	}
	v_fade = shadow ? vec2(1.0, 0.0) : f;
	v_shade = COLOR.r;
	v_layer = floor(COLOR.a * 16.0 + 0.5);
	v_tint = is_bark(v_layer) ? vec3(1.0) : tree_tint(INSTANCE_CUSTOM.x, kind) * grove_tint(base.xz) * (0.90 + 0.20 * COLOR.b);
}

void fragment() {
	vec4 c = texture(tree_tex, vec3(UV, v_layer));
	// a card seen edge-on would show as a streak: let it dissolve
	vec3 g = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (!is_bark(v_layer)) { c.a *= smoothstep(0.08, v_layer > 9.5 && v_layer < 10.5 ? 0.14 : 0.46, abs(dot(g, VIEW))); }
	if (c.a < 0.45) { discard; }
	if (v_fade.x < 1.0 || v_fade.y > 0.0) {
		float n = env_dither(FRAGCOORD.xy);
		if (n >= v_fade.x || n < v_fade.y) { discard; }
	}
	ALBEDO = mix(c.rgb * v_tint, vec3(0.60), 0.85 * data_view) * mix(1.0, v_shade, 0.45);
	// with flat shadow pictures: look the shadow up a little towards the sun, out of the tree's own picture
	if (mesh_shadow < 0.5) { LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(env_sun_dir * v_height * 0.55, 0.0)).xyz; }
	AO = mix(0.30, 1.0, v_shade);
	ROUGHNESS = 0.9;
	// cards are seen from both sides but always shade like the outside of the crown
	NORMAL = normalize(FRONT_FACING ? NORMAL : -NORMAL);
}

void light() {
	float open = mix(mix(0.22, 0.62, mesh_shadow), 1.0, v_shade);
	DIFFUSE_LIGHT += leaf_light(NORMAL, LIGHT, VIEW, ATTENUATION, LIGHT_COLOR, is_bark(v_layer) ? 0.0 : v_shade * (kind > 4.5 ? 0.45 : 1.0)) * open * (LIGHT_IS_DIRECTIONAL ? 1.0 : ATTENUATION);
}