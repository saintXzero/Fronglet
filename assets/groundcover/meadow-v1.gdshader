shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
// Native vertex colours shape each folded leaf. World clock is stepped on the CPU,
// so pause/reduced-motion/frozen fixtures never depend on shader TIME or on camera pixels.
uniform float wind_phase = 0.0;
uniform float wind_amount = 0.0;
uniform bool is_water = false;
varying vec3 blade_paint;
void vertex(){
    vec2 origin=MODEL_MATRIX[3].xz;
    float wave=sin(wind_phase+origin.x*1.6+origin.y*1.1)*wind_amount;
    if(is_water){VERTEX.x+=wave*.004;}
    else{VERTEX.x+=wave*.0045*UV.y*UV.y;}
    // Artist-authored mesh/instance colours are sRGB-like bytes; convert rather than
    // treating them as bright linear light. Water accents stay close to the liquid below.
    blade_paint=pow(max(COLOR.rgb,vec3(0.0)),vec3(is_water?1.48:1.75));
}
void fragment(){
    ALBEDO=blade_paint;
    ROUGHNESS=is_water?0.83:1.0;
    METALLIC=0.0;
    if(!FRONT_FACING){NORMAL=-NORMAL;}
    // A clump is a few centimetres high: softened up-facing fold normals read as
    // grass blades rather than alternating glittering/dark specks at native scale.
    if(!is_water){NORMAL=normalize(mix(NORMAL,(VIEW_MATRIX*vec4(0.0,1.0,0.0,0.0)).xyz,0.70));}
}
