// Lawns and beaches of the real San Diego, where the map has them (src/World/RealGround.cs).
uniform sampler2D real_tex : filter_linear, repeat_disable;     // 0.5 nothing, more is lawn, less is sand; one point every 16 m
uniform vec4 real_box = vec4(0.0);                               // corner in metres, length of a side, 0 when there is none

// x: how much lawn, y: how much sand. The edge wanders a little, as the points lie far apart.
vec2 real_here(vec2 p, float wander) {
	if (real_box.w < 0.5) { return vec2(0.0); }
	float v = (texture(real_tex, (p - real_box.xy) / real_box.z).r - 0.50196) * 2.0;
	return vec2(smoothstep(0.30, 0.56, v + wander), smoothstep(0.36, 0.60, -v + wander));
}
