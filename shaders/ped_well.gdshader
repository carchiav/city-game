// People on the stairs of a subway station. Nothing is dug there: the ground goes on over the stairs, and the steps are painted into a flat
// opening. Whoever is below it is only drawn where the view passes through the opening, and at the depth of the opening itself.
shader_type spatial;
render_mode cull_disabled;
#define PED_NEAR
#define PED_WELL
uniform vec4 well_at[8];  // middle of each opening
uniform vec4 well_dir[8]; // x, z of the way out, half width, half length
uniform int wells = 0;
varying flat vec4 v_at;
varying flat vec4 v_dir;
#include "res://shaders/ped_common.gdshaderinc"
#include "res://shaders/ped_body.gdshaderinc"