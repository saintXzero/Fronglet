shader_type spatial;
// A single slit inside a real pane-to-floor prism. No billboard, depth read, TIME noise,
// emissive pass, free-standing fake light or fog volume. The shadow map and opaque scene
// depth still decide which fragments can show. A projected strip is not volumetric transport.
render_mode blend_add, depth_draw_never, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled;
uniform float gain : hint_range(0.0,0.18) = 0.0;
void fragment() {
    float soft_width = 1.0 - smoothstep(0.10, 0.98, abs(2.0*UV.x-1.0));
    float feather = smoothstep(0.0,0.12,UV.y) * (1.0-smoothstep(0.50,1.0,UV.y));
    ALBEDO = vec3(0.73,0.60,0.37);
    ALPHA = gain*soft_width*feather;
}
void light() {
    if (LIGHT_IS_DIRECTIONAL) {
        DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI;
    }
}
