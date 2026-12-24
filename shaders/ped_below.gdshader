// People in a subway station, seen through the ground. The depth is moved the same way as in subway_solid, so trains and platforms hide them the right way round.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back, fog_disabled, shadows_disabled;
#define PED_BELOW
#include "res://shaders/ped_common.gdshaderinc"
#include "res://shaders/ped_body.gdshaderinc"