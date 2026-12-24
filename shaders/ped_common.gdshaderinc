// Shared by the near and far people shaders: GPU skinning from the animation texture, skin and cloth shading.
// INSTANCE_CUSTOM: x animation row (with fraction), y avatar + 32 highlight + 64 phone + 128 shadow + 256 x fading (0 to 15), z and w packed colour changes for upper and lower clothes.
// COLOR: r part (0 body, 1 head, 2 hair, 3 helmet, 4 phone) / 8, g clothing region / 4, b eye.
uniform sampler2DArray color_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2DArray anim_tex : filter_nearest, repeat_disable;
#ifdef PED_NEAR
uniform sampler2DArray normal_tex : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2DArray hair_tex : source_color, filter_linear_mipmap, repeat_disable;
varying flat float v_fade; // 0 solid, 1 gone
#endif
global uniform float data_view;

varying flat ivec3 v_id;   // avatar, part, highlight
varying flat vec3 v_tint;  // hue turn, saturation, brightness
varying float v_eye;
varying float v_up;

void bone_rows(int bone, int row, int layer, float w, inout vec4 a, inout vec4 b, inout vec4 c) {
	a += w * texelFetch(anim_tex, ivec3(bone * 3, row, layer), 0);
	b += w * texelFetch(anim_tex, ivec3(bone * 3 + 1, row, layer), 0);
	c += w * texelFetch(anim_tex, ivec3(bone * 3 + 2, row, layer), 0);
}

vec3 unpack_tint(float p) {
	uint u = uint(p + 0.5);
	return vec3(float(u & 255u), float((u >> 8u) & 255u), float((u >> 16u) & 255u)) / vec3(255.0, 127.5, 127.5);
}

vec3 recolour(vec3 c, vec3 t) {
	// hue turn around the grey axis, then saturation and brightness
	float ang = t.x * TAU, cs = cos(ang), sn = sin(ang);
	vec3 k = vec3(0.57735);
	vec3 h = c * cs + cross(k, c) * sn + k * dot(k, c) * (1.0 - cs);
	float l = dot(h, vec3(0.3, 0.59, 0.11));
	return clamp(mix(vec3(l), h, t.y) * t.z, 0.0, 0.95);
}
