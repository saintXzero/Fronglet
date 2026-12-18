// Original Fronglet water. p is authoritative horizontal position in world units.
// uv.x = distance IN water, uv.y = calibrated open-water exposure. No TIME,
// screen textures, samples from the world, particles, compute or displacement.
uniform float water_clock = 0.0; // 0..2pi over exactly 48 simulation seconds
uniform vec2 water_wind = vec2(0.7, 0.7);
uniform float water_energy = 0.45;
uniform float water_seed = 0.0;
uniform vec4 bank_bed : source_color = vec4(0.5706,0.6353,0.4196,1.0);
uniform vec4 lake_silt : source_color = vec4(0.4471,0.6118,0.5412,1.0);
uniform vec4 lake_mint : source_color = vec4(0.3333,0.5725,0.5804,1.0);
uniform vec4 lake_deep : source_color = vec4(0.1961,0.3922,0.4431,1.0);
uniform vec4 wake_light : source_color = vec4(0.8588,0.8863,0.7804,1.0);
vec3 bank_color(vec2 p, vec2 field) {
    float depth = max(field.x, 0.0);
    float broad = clamp(field.y, 0.0, 1.0);
    // Common absolute coordinates on both sides of a streaming boundary.
    // Shore phase moves from high depth towards zero. The gently warped phase
    // remains mostly parallel to a real curved bank; open ripples follow wind.
    float local = sin(p.x*0.022 + p.y*0.015 + water_seed);
    float reach = sin(p.y*0.043 - p.x*0.017 + water_seed*1.7);
    float travel = depth*0.305 + 7.0*water_clock + 0.56*local + 0.28*reach;
    float group = 0.58 + 0.42*sin(p.x*0.044+p.y*0.031+water_clock+water_seed);
    float near_band = 1.0-smoothstep(22.0,42.0,depth);
    float coat = smoothstep(0.0,4.0,depth);
    float bed_fade = smoothstep(0.2,5.8,depth+0.38*local);
    vec3 col = mix(bank_bed.rgb,lake_silt.rgb,bed_fade);
    col = mix(col,lake_mint.rgb,smoothstep(2.0,17.0,depth));
    col = mix(col,lake_deep.rgb,smoothstep(14.0,57.0,depth)*(0.91+0.05*local));
    float wind_lift = 0.27+0.60*water_energy;
    // Divide the advancing front into a glancing dark trough, short pale
    // shoulder, and delayed broken wash. A spent wave disperses on the wet side.
    float crest_cos = cos(travel);
    float alias = clamp(fwidth(travel),0.08,0.85);
    float crest = smoothstep(0.86-alias*0.18,0.985,crest_cos);
    float shoulder = smoothstep(0.65,0.98,cos(travel+0.93));
    float arrive = smoothstep(0.6,4.8,depth)*(1.0-smoothstep(9.0,26.0,depth));
    float wash = (1.0-smoothstep(1.0,8.5,depth))*smoothstep(-0.2,0.9,cos(travel-1.6));
    float open_d = dot(p,water_wind)*0.164 + 0.68*local - 5.0*water_clock;
    float little = smoothstep(0.84,0.985,cos(open_d))*(0.6+0.4*reach);
    float active = broad*wind_lift;
    col *= 1.0 - 0.105*shoulder*coat*near_band*active;
    float glint = little*(1.0-near_band)*0.21 + crest*near_band*coat*0.18;
    float white = crest*arrive*0.75 + wash*0.32;
    return mix(col,wake_light.rgb,clamp((glint+white)*active*group,0.0,0.72));
}
