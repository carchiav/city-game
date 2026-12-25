shader_type spatial;
render_mode cull_disabled;
// A bird: UV.x runs from 0 at the root of a wing to 1 at its tip, -1 is the body. INSTANCE_CUSTOM = (beat of the wings, how hard they beat, folded, how dark the wings are).
varying vec3 v_col;

void vertex() {
	float w = UV.x; v_col = COLOR.rgb;
	if (w >= 0.0) {
		float s = sign(VERTEX.x), r = abs(VERTEX.x), beat = INSTANCE_CUSTOM.x, hard = INSTANCE_CUSTOM.y, fold = INSTANCE_CUSTOM.z;
		float a = 0.12 + hard * 0.80 * sin(beat), b = a - 0.16 + hard * 0.60 * sin(beat - 0.9);
		float inner = min(r, 0.27) - 0.04, outer = max(r - 0.27, 0.0);
		vec3 open = vec3(s * (0.04 + cos(a) * inner + cos(b) * outer), VERTEX.y + sin(a) * inner + sin(b) * outer, VERTEX.z);
		float c = clamp((VERTEX.z + 0.12) / 0.19, 0.0, 1.0); // from the front edge, low on the flank, to the back edge on the spine
		vec3 shut = vec3(s * mix(0.071, 0.012, c) * (1.0 - 0.75 * w), mix(-0.012, 0.070, c) * (1.0 - 0.55 * w) + 0.012 * w, -0.115 + 0.35 * w + 0.03 * c);
		VERTEX = mix(open, shut, fold); NORMAL = normalize(mix(vec3(-s * sin(a) * 0.7, 1.0, 0.0), vec3(s * (1.0 - c), 0.35 + c, 0.0), fold));
		v_col *= mix(INSTANCE_CUSTOM.w, INSTANCE_CUSTOM.w * 0.45, smoothstep(0.72, 0.95, w));
	} else if (w < -1.5) { VERTEX.y *= INSTANCE_CUSTOM.z; VERTEX.x *= INSTANCE_CUSTOM.z; v_col = vec3(0.55, 0.24, 0.16); }
	else v_col = UV.y < 0.7 ? mix(vec3(0.16, 0.13, 0.10), vec3(0.85, 0.55, 0.12), step(0.8, COLOR.r)) : v_col * UV.y; // beak and tail
}

void fragment() { ALBEDO = v_col; ROUGHNESS = 0.85; SPECULAR = 0.2; BACKLIGHT = v_col * 0.25; }