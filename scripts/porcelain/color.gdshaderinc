// Viewer mixes its ramps in display space. Forward+ expects linear output.
uniform bool filmic_scene = false;

// Reserve highlight range for ACES and bloom in the bay and the raid.
vec3 scene_rgb(vec3 c) {
    return filmic_scene ? c*(.46+.48*c*c) : c;
}

vec3 display_rgb(vec3 c) {
    return mix(12.92*c, 1.055*pow(max(c,vec3(0.0)),vec3(1.0/2.4))-0.055, step(vec3(0.0031308),c));
}

vec3 linear_rgb(vec3 c) {
    c = clamp(c,vec3(0.0),vec3(1.0));
    return mix(c/12.92, pow((c+0.055)/1.055,vec3(2.4)),step(vec3(0.04045),c));
}
