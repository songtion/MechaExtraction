shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_never, shadows_disabled;

// The flight limit becomes visible only in the last few metres of the approach.
varying vec3 wp;
void vertex() {
    wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
}
void fragment() {
    float fade = 1. - smoothstep(5., 26., distance(CAMERA_POSITION_WORLD, wp));
    if (fade < .001) discard;
    vec2 cell = abs(fract(vec2(wp.x + wp.z, wp.y) * .25) - .5);
    float grid = smoothstep(.493, .497, max(cell.x, cell.y));
    float stripe = (1. - smoothstep(.04,.08,cell.y)) * step(.52, fract((wp.x + wp.z - wp.y)*1.45));
    ALBEDO = vec3(1., .56, .16);
    ALPHA = fade * (.034 + .33 * grid + .52 * stripe);
}
