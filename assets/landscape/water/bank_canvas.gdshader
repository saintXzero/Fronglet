shader_type canvas_item;
render_mode unshaded;
#include "res://assets/landscape/water/bank.gdshaderinc"
varying vec2 world_point;
void vertex(){world_point=VERTEX;}
void fragment(){
    vec4 tint=COLOR;
    COLOR=vec4(bank_color(world_point,UV)*tint.rgb,tint.a);
}
