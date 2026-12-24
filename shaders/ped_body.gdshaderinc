void vertex() {
#ifdef PED_WELL
	{ vec3 me = MODEL_MATRIX[3].xyz; float near = 1e9; v_at = vec4(0.0, -1e6, 0.0, 0.0); v_dir = vec4(1.0, 0.0, 0.0, 0.0); for (int i = 0; i < wells; i++) { float d = distance(me.xz, well_at[i].xz); if (d < near) { near = d; v_at = well_at[i]; v_dir = well_dir[i]; } } }
#endif
	int data = int(INSTANCE_CUSTOM.y + 0.5);
	int avatar = data & 31;
	int part = int(COLOR.r * 8.0 + 0.5);
	v_id = ivec3(avatar, part, (data >> 5) & 1);
	v_eye = COLOR.b;
	v_tint = unpack_tint(COLOR.g > 0.12 ? INSTANCE_CUSTOM.w : INSTANCE_CUSTOM.z);
	if (COLOR.g > 0.4) v_tint = vec3(0.0, 1.0, 1.0);
	ivec4 bones = ivec4(CUSTOM0 * 255.0 + 0.5);
	int row = int(INSTANCE_CUSTOM.x);
	vec4 a = vec4(0.0), b = vec4(0.0), c = vec4(0.0);
#ifdef PED_NEAR
	float f = fract(INSTANCE_CUSTOM.x);
	for (int i = 0; i < 4; i++) {
		float w = CUSTOM1[i];
		if (w < 0.002) continue;
		bone_rows(bones[i], row, avatar, w * (1.0 - f), a, b, c);
		bone_rows(bones[i], row + 1, avatar, w * f, a, b, c);
	}
#else
	bone_rows(bones.x, row, avatar, CUSTOM1.x, a, b, c);
	if (CUSTOM1.y > 0.01) bone_rows(bones.y, row, avatar, CUSTOM1.y, a, b, c);
#endif
#ifdef PED_NEAR
	v_fade = float((data >> 8) & 15) / 15.0;
#endif
	vec4 p = vec4(VERTEX, 1.0);
	VERTEX = vec3(dot(a, p), dot(b, p), dot(c, p));
	NORMAL = normalize(vec3(dot(a.xyz, NORMAL), dot(b.xyz, NORMAL), dot(c.xyz, NORMAL)));
#ifdef PED_NEAR
	TANGENT = normalize(vec3(dot(a.xyz, TANGENT), dot(b.xyz, TANGENT), dot(c.xyz, TANGENT)));
	BINORMAL = normalize(vec3(dot(a.xyz, BINORMAL), dot(b.xyz, BINORMAL), dot(c.xyz, BINORMAL)));
#endif
	if (part == 4 && (data & 64) == 0) VERTEX = vec3(0.0);
	if ((data & 128) != 0) VERTEX -= NORMAL * 0.014; // slimmer shadow caster: no speckles where it differs from the visible mesh
	v_up = VERTEX.y;
}

void fragment() {
#ifdef PED_NEAR
	if (v_fade > 0.01 && fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) < v_fade) discard;
#endif
	int avatar = v_id.x, part = v_id.y;
	vec3 col; float skin = 0.0, cloth = 0.0, rough = 0.85, spec = 0.3;
	if (part <= 1) {
		vec4 t = texture(color_tex, vec3(UV, float(avatar * 2 + part)));
		skin = clamp(1.0 - 2.0 * t.a, 0.0, 1.0); cloth = clamp(2.0 * t.a - 1.0, 0.0, 1.0);
		col = mix(t.rgb, recolour(t.rgb, v_tint), cloth);
		float hair = (part == 1 && v_eye < 0.5) ? clamp(1.0 - abs(2.0 * t.a - 1.0), 0.0, 1.0) : 0.0;
		col *= 1.0 + 0.9 * hair;
		rough = mix(mix(0.58, 0.88, cloth), 0.5, skin);
		spec = mix(mix(0.35, 0.22, cloth), 0.42, skin);
	}
#ifdef PED_NEAR
	else if (part == 2) {
		vec4 t = texture(hair_tex, vec3(UV, float(avatar)));
		col = t.rgb * 1.9; rough = 0.58; spec = 0.3;
		ALPHA = clamp((t.a - 0.45) / max(fwidth(t.a), 0.02) + 0.5, 0.0, 1.0);
	}
#endif
	else if (part == 3) { col = recolour(vec3(0.86, 0.85, 0.80), vec3(0.0, 1.0, 1.0)); rough = 0.32; spec = 0.5; }
	else { col = vec3(0.012); rough = 0.12; spec = 0.6; }
	vec3 glow = vec3(0.0);
	if (part == 4 && UV.x > 0.05 && UV.x < 0.95 && UV.y > 0.04 && UV.y < 0.96)
		glow = mix(vec3(0.35, 0.45, 0.6), vec3(0.8), step(0.5, fract(UV.y * 7.0)) * step(0.15, UV.x) * step(UV.x, 0.8)) * 0.8 * (1.0 - data_view);
	EMISSION = glow;
#ifdef PED_NEAR
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	if (part == 0) {
		vec2 n = texture(normal_tex, vec3(UV, float(avatar))).rg;
		NORMAL_MAP = vec3(n, 1.0); NORMAL_MAP_DEPTH = mix(1.15, 0.6, skin);
	}
	if (part == 1 && v_eye > 0.5) { rough = 0.06; spec = 0.6; }
	BACKLIGHT = skin * vec3(0.10, 0.038, 0.024);
#endif
	ALBEDO = mix(col, vec3(0.72), 0.85 * data_view);
	ROUGHNESS = rough; SPECULAR = spec;
	// legs and shoes see less sky than the head does
	AO = mix(0.72, 1.0, smoothstep(0.0, 0.9, v_up)); AO_LIGHT_AFFECT = 0.0;
	if (v_id.z == 1) {
		float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
		EMISSION += vec3(0.25, 0.75, 1.0) * (rim * 1.1 + 0.02);
	}
#ifdef PED_BELOW
	float up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y; ALBEDO = (col * 1.35 + 0.015) * (0.72 + 0.28 * up); if (v_id.z == 1) ALBEDO = mix(ALBEDO, vec3(0.20, 0.72, 1.0), 0.55);
	ALPHA = 1.0; DEPTH = min(FRAGCOORD.z * 20.0, 1.0);
#endif
#ifdef PED_WELL
	DEPTH = FRAGCOORD.z; vec3 at = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, eye = CAMERA_POSITION_WORLD;
	if (at.y < v_at.y) {
		if (eye.y <= v_at.y) discard; vec3 h = mix(eye, at, (eye.y - v_at.y) / (eye.y - at.y)); vec2 q = h.xz - v_at.xz, side = vec2(v_dir.y, -v_dir.x);
		if (abs(dot(q, v_dir.xy)) > v_dir.w || abs(dot(q, side)) > v_dir.z || abs(dot(at.xz - v_at.xz, side)) > v_dir.z) discard;
		h += normalize(eye - h) * (0.08 - min(0.06, 0.006 * distance(at, h))); DEPTH = FRAGCOORD.z * VERTEX.z / (VIEW_MATRIX * vec4(h, 1.0)).z; ALBEDO *= max(0.16, exp((at.y - v_at.y) * 0.34));
	}
#endif
}
