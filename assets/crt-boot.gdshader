shader_type canvas_item;
render_mode unshaded;
uniform float motion = 1.0;
uniform float curvature = 0.075;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    vec2 bent = p * (1.0 + curvature * dot(p, p));
    vec2 uv = bent * 0.5 + 0.5;
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) {
        COLOR = vec4(0.006, 0.012, 0.009, 1.0);
    } else {
        vec2 step_uv = TEXTURE_PIXEL_SIZE * 1.4;
        vec3 core = texture(TEXTURE, uv).rgb;
        vec3 glow = texture(TEXTURE, uv + vec2(step_uv.x, 0.0)).rgb
                  + texture(TEXTURE, uv - vec2(step_uv.x, 0.0)).rgb
                  + texture(TEXTURE, uv + vec2(0.0, step_uv.y)).rgb
                  + texture(TEXTURE, uv - vec2(0.0, step_uv.y)).rgb;
        float scan = 0.94 + 0.06 * sin(uv.y / TEXTURE_PIXEL_SIZE.y * 3.14159);
        float grille = 0.985 + 0.015 * sin(uv.x / TEXTURE_PIXEL_SIZE.x * 2.0944);
        float flicker = 1.0 - motion * (0.009 * sin(TIME * 29.0) + 0.005 * sin(TIME * 61.0));
        float vignette = 1.0 - 0.25 * pow(length(p) * 0.71, 2.4);
        float grain = fract(sin(dot(floor(uv / TEXTURE_PIXEL_SIZE), vec2(12.9898, 78.233)) + floor(TIME * 18.0) * motion) * 43758.5453);
        vec3 phosphor = (core + glow * 0.045) * scan * grille * flicker * vignette;
        phosphor += vec3(0.001, 0.005, 0.002) * grain;
        COLOR = vec4(phosphor, 1.0);
    }
}
