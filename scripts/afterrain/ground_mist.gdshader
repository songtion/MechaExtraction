shader_type fog;

// In world coordinates so the lanes of haze stay put through camera cuts.
void fog() {
    vec3 p = WORLD_POSITION;
    float floor_band = smoothstep(-2.,.65,p.y)*(1.-smoothstep(2.,17.,p.y));
    float drift = .52+.19*sin(p.x*.088+p.z*.033+TIME*.064)
                       +.17*sin(p.z*.13-p.x*.061-TIME*.057)
                       +.12*sin(p.x*.23+p.z*.17+p.y*.37);
    DENSITY = floor_band*(.00035+.0049*smoothstep(.27,.89,drift));
    ALBEDO = mix(vec3(.36,.56,.44),vec3(.67,.79,.55),drift);
}
