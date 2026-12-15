shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;

void fragment(){
    float x=abs(2.*UV.x-1.);
    float core=exp2(-x*x*57.);
    float halo=(1.-x)*(1.-x);
    float reveal=smoothstep(.48,1.96,length(VERTEX));
    ALBEDO=mix(COLOR.rgb*1.48,vec3(1.12),core*.44);
    ALPHA=UV.y*reveal*(.44*core+.38*halo);
}
