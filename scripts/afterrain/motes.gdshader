shader_type spatial;
render_mode cull_disabled, blend_add, depth_draw_never, specular_disabled;
uniform float storm=0.;
uniform bool industrial=false;
uniform float boundary=0.;
varying float glint;

void vertex(){
    vec4 seed=INSTANCE_CUSTOM;
    vec3 cell=vec3(24.,12.,24.);
    vec3 eye=INV_VIEW_MATRIX[3].xyz;
    float a=TIME*(.49+seed.y*.46)+seed.x*38.;
    vec3 wind=vec3(.23+.13*seed.z,industrial?.164:-.085,.104);
    vec3 p=seed.xyz*cell+wind*TIME+.21*vec3(sin(a),cos(a*1.62),sin(a*.75));
    vec3 q=mod(p-eye+.5*cell,cell)-.5*cell;
    float d=length(q);
    float fade=smoothstep(.78,2.,d)*(1.-smoothstep(7.5,11.6,d));
    fade*=1.-smoothstep(4.7,5.88,abs(q.y));
    float tumble=pow(abs(cos(a)),7.);
    glint=fade*(.18+.65*tumble)*(.26+1.42*boundary)*(1.-storm);
    vec2 size=vec2(.005+.018*seed.w*seed.w)+d*.00155;
    size.y*=.76+.48*abs(sin(a));
    VERTEX=eye+q+mat3(INV_VIEW_MATRIX)*vec3(VERTEX.xy*size,0.);
    NORMAL=INV_VIEW_MATRIX[2].xyz;
}
void fragment(){
    vec2 p=UV*2.-1.;
    float halo=.74*exp2(-8.7*dot(p,p))+.26*exp2(-3.3*dot(p,p));
    ALBEDO=industrial ? vec3(.98,.67,.43) : vec3(1.,.965,.67);
    ALPHA=halo*glint;
}
void light(){
    // Forward scattering under backlighting. Gate directional light by
    // the actual local shadow; point sources still light the motes at night.
    float phase=.24+1.26*pow(max(0.,dot(-VIEW,LIGHT)),4.);
    float lit=LIGHT_IS_DIRECTIONAL?smoothstep(.09,.86,ATTENUATION)*phase:ATTENUATION*.46;
    DIFFUSE_LIGHT+=ALBEDO*LIGHT_COLOR*lit;
}
