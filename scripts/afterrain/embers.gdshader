shader_type spatial;
render_mode diffuse_burley, cull_disabled;
uniform sampler2D crust : filter_linear_mipmap, repeat_enable;
uniform float power = 1.;
varying vec3 local;

void vertex(){
    float seed=INSTANCE_CUSTOM.g*6.283;
    VERTEX*=.91+.12*sin(5.1*VERTEX.x+seed)*cos(VERTEX.z*4.6-seed)
        +.08*sin(9.7*VERTEX.y+3.1*VERTEX.z);
    local=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    COLOR.r=INSTANCE_CUSTOM.r;
    COLOR.g=clamp(VERTEX.y,0.,1.);
}
void fragment(){
    vec2 p=(local.xz+local.y*vec2(.44,.87))*1.91;
    vec3 grit=texture(crust,p).rgb;
    float seam=smoothstep(.35,.87,1.-grit.r+.48*(1.-COLOR.g));
    float heat=COLOR.r*(.13+1.02*seam)*(.76+.24*power);
    ALBEDO=vec3(.046,.034,.029)*(.14+.79*grit.r+.24*grit.g);
    ROUGHNESS=.89;
    EMISSION=vec3(4.8,.44,.02)*heat*heat+vec3(1.9,1.23,.23)*pow(heat,5.);
}
