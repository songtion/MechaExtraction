shader_type spatial;
render_mode depth_draw_never, specular_schlick_ggx;

// Double-sided geometry has polished faces and a denser cut rim.
void fragment() {
    float edge=COLOR.r;
    float grazing=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),4.);
    ALBEDO=mix(vec3(.078,.13,.135),vec3(.36,.55,.49),edge);
    ROUGHNESS=.038+.067*edge;
    SPECULAR=.84;
    CLEARCOAT=.92;
    CLEARCOAT_ROUGHNESS=.047;
    ALPHA=.235+.58*edge+.48*grazing;
}
