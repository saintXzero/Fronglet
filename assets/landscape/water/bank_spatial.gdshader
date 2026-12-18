shader_type spatial;
render_mode cull_disabled;
#include "res://assets/landscape/water/bank.gdshaderinc"
varying vec2 world_point;
void vertex(){world_point=VERTEX.xz*100.0;}
void fragment(){
    ALBEDO=bank_color(world_point,UV);
    ROUGHNESS=0.89;
    SPECULAR=0.12;
}
