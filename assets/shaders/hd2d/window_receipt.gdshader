shader_type spatial;
// An optional threshold-crossing light cue, not another light. Receive actual directional shadow attenuation.
// Writes no depth; opaque furniture/actors still occlude. No texture reads, animated noise or volumetrics.
render_mode blend_add, depth_draw_never, cull_disabled, ambient_light_disabled, specular_disabled;
uniform float gain : hint_range(0.0, 0.3) = 0.0;
void fragment() {
    float edge = min(min(UV.x,1.0-UV.x),min(UV.y,1.0-UV.y));
    ALBEDO = vec3(0.70,0.54,0.30);
    ALPHA = gain * smoothstep(0.0,0.12,edge);
}
void light() {
    if (LIGHT_IS_DIRECTIONAL) {
        DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR * max(0.0,dot(NORMAL,LIGHT)) / PI;
    }
}
