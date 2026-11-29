shader_type canvas_item;
render_mode unshaded;
uniform float motion = 1.0;
uniform float curvature = 0.075;
uniform float pixel_pitch = 2.4;
uniform float glass_radius = 24.0;
vec3 crt_screen(sampler2D source, vec2 coordinate, vec2 texel_size, float time) {
    vec2 p = coordinate * 2.0 - 1.0;
    vec2 bent = p * (1.0 + curvature * dot(p, p));
    vec2 uv = bent * 0.5 + 0.5;
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) {
        return vec3(0.006, 0.012, 0.009);
    } else {
        // Construct cells in the source screen, then view that complete grid
        // through the curved-glass mapping. The cell edges bend with the text.
        vec2 grid_size = max(floor(1.0 / (texel_size * pixel_pitch)), vec2(1.0));
        vec2 grid_position = uv * grid_size;
        vec3 core = texture(source, uv).rgb;
        vec2 glow_step = texel_size * 1.35;
        vec3 glow = texture(source, uv + vec2(glow_step.x, 0.0)).rgb
                  + texture(source, uv - vec2(glow_step.x, 0.0)).rgb
                  + texture(source, uv + vec2(0.0, glow_step.y)).rgb
                  + texture(source, uv - vec2(0.0, glow_step.y)).rgb;
        vec2 cell = abs(fract(grid_position) - 0.5) - vec2(0.38);
        float cell_distance = length(max(cell, vec2(0.0))) + min(max(cell.x, cell.y), 0.0) - 0.075;
        float cell_aa = max(fwidth(cell_distance) * 0.45, 0.012);
        float phosphor_cell = 1.0 - smoothstep(-cell_aa, cell_aa, cell_distance);
        vec2 phosphor_position = fract(grid_position) - 0.5;
        float diagonal = min(abs(phosphor_position.x - phosphor_position.y), abs(phosphor_position.x + phosphor_position.y));
        float mesh_aa = max(fwidth(diagonal) * 0.4, 0.025);
        float mesh = 1.0 - smoothstep(0.11 - mesh_aa, 0.11 + mesh_aa, diagonal);
        float scan = 0.98 + 0.02 * cos(floor(grid_position.y) * 3.14159);
        float flicker = 1.0 - motion * (0.009 * sin(time * 29.0) + 0.005 * sin(time * 61.0));
        float vignette = 1.0 - 0.25 * pow(length(p) * 0.71, 2.4);
        float grain = fract(sin(dot(floor(grid_position), vec2(12.9898, 78.233)) + floor(time * 18.0) * motion) * 43758.5453);
        vec3 phosphor = (core + glow * 0.055) * scan * flicker * vignette * vec3(1.08, 1.0, 0.66);
        phosphor = phosphor * (0.48 + 0.52 * phosphor_cell) * (0.78 + 0.22 * mesh) + vec3(0.001, 0.005, 0.002) * grain * phosphor_cell;
        // Rounded tube corners have antialiased edges in the same source space.
        vec2 size = 1.0 / texel_size;
        vec2 corner = abs((uv - 0.5) * size) - (size * 0.5 - vec2(glass_radius));
        float edge_distance = length(max(corner, vec2(0.0))) + min(max(corner.x, corner.y), 0.0) - glass_radius;
        float edge_aa = max(fwidth(edge_distance), 0.5);
        float glass = 1.0 - smoothstep(-edge_aa, edge_aa, edge_distance);
        return mix(vec3(0.006, 0.012, 0.009), phosphor, glass);
    }
}
void fragment() {
    // Resolve the warped mesh at four subpixel locations, including the tube edge.
    vec2 dx = dFdx(UV) * 0.25;
    vec2 dy = dFdy(UV) * 0.25;
    vec3 color = crt_screen(TEXTURE, UV - dx - dy, TEXTURE_PIXEL_SIZE, TIME)
               + crt_screen(TEXTURE, UV + dx - dy, TEXTURE_PIXEL_SIZE, TIME)
               + crt_screen(TEXTURE, UV - dx + dy, TEXTURE_PIXEL_SIZE, TIME)
               + crt_screen(TEXTURE, UV + dx + dy, TEXTURE_PIXEL_SIZE, TIME);
    COLOR = vec4(color * 0.25, 1.0);
}
