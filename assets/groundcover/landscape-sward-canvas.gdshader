shader_type canvas_item;
// UV.x is a stable root phase, UV.y a local blade height. World time and wind come from the scene.
uniform vec2 lean = vec2(0.0);
uniform float phase = 0.0;
void vertex(){
    VERTEX += lean * UV.y * UV.y * (0.72 + 0.28 * sin(phase + UV.x));
}
