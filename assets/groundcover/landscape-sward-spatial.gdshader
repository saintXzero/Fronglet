shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
uniform float sward_phase = 0.0;
instance uniform vec2 sward_flow = vec2(0.0);
varying vec3 fold_color;
void vertex(){
    vec2 root=MODEL_MATRIX[3].xz;
    // Instance bases have different headings. Project the same world direction into each leaf's
    // local frame so neighbouring tufts bend together (rotated geometry must not rotate the wind).
    vec2 axis_x=normalize(MODEL_MATRIX[0].xz), axis_z=normalize(MODEL_MATRIX[2].xz);
    vec2 local=vec2(dot(sward_flow,axis_x),dot(sward_flow,axis_z));
    float lobe=0.76 + 0.24*sin(sward_phase+dot(root,vec2(1.2,0.86)));
    VERTEX.xz+=local*UV.y*UV.y*lobe*0.015;
    fold_color=pow(max(COLOR.rgb,vec3(0.0)),vec3(1.60));
}
void fragment(){
    ALBEDO=fold_color; ROUGHNESS=1.0; METALLIC=0.0;
    if(!FRONT_FACING){NORMAL=-NORMAL;}
    NORMAL=normalize(mix(NORMAL,(VIEW_MATRIX*vec4(0.0,1.0,0.0,0.0)).xyz,0.73));
}
