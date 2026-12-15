shader_type spatial;
render_mode skip_vertex_transform, unshaded, cull_disabled, blend_mix, depth_draw_never;
#include "wind.gdshaderinc"
uniform int kind;
uniform sampler2D weather_roof : filter_nearest,repeat_disable;
uniform vec4 climate;
varying float intensity;
varying float age;
varying float shape_seed;

void vertex() {
    vec4 s=INSTANCE_CUSTOM;
    bool snow=kind==1;
    bool splash=kind==2;
    vec3 camera=INV_VIEW_MATRIX[3].xyz;
    float t=TIME;
    float gust=sin(t*.85+s.y*9.)+.36*sin(t*2.2+s.x*21.);
    float speed=snow ? .94+s.w*1.22 : 10.+s.w*6.1;
    vec3 size=splash ? vec3(28.,1.,28.) : vec3(38.,22.,38.);
    vec3 drift=vec3(t*(1.23+s.z*.73),-t*speed,t*.48);
    drift.xz+=vec2(gust,cos(t*1.6+s.z*55.))*(snow?.61:.1);
    float clock=t*(1.72+s.z)+s.y*117.;
    age=fract(clock);
    if(splash) drift=vec3(floor(clock)*vec2(8.731,9.973),0.).xzy;
    vec3 pos=mod(s.xyz*size+drift-camera+size*.5,size)-size*.5+camera;
    if(!splash) pos.xz+=city_wind(pos,t)*(snow?.84:.19);
    float height=textureLod(weather_roof,pos.xz/1024.+.5,0.).r;
    if(splash) pos.y=height+.006+(.014+.047*s.w)*4.*age*(1.-age);
    vec3 view=mat3(VIEW_MATRIX)*(pos-camera);
    float dist=length(view);
    intensity=(1.-smoothstep(12.,18.9,dist))*smoothstep(.25,1.2,dist);
    if(!splash) intensity*=smoothstep(height-.02,height+.12,pos.y);
    if(splash) intensity*=1.-smoothstep(.36,.94,age);
    else intensity*=1.-smoothstep(9.,11.,abs(pos.y-camera.y));
    shape_seed=s.w;
    vec2 p=VERTEX.xy;
    if(snow) {
        float turn=t*(1.+s.z)+s.w*24.;
        p=mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)))*p;
        view.xy+=p*(.013+.036*s.w*s.w);
    } else if(splash) {
        view.xy+=p*vec2(.028+age*.12,.034+s.z*.03);
    } else {
        vec3 trail=mat3(VIEW_MATRIX)*vec3(1.23+s.z*.73+.1*gust,-speed,.48);
        vec2 lateral=normalize(vec2(-trail.y,trail.x)+.0001);
        view+=trail*p.y*(.014+.017*s.z);
        view.xy+=lateral*p.x*(.0035+.0013*dist);
    }
    VERTEX=view;
}
void fragment(){
    vec2 p=UV*2.-1.;
    float a;
    if(kind==1){
        float radial=length(p);
        float lobe=sin(atan(p.y,p.x+.0001)*6.+shape_seed*13.);
        a=(1.-smoothstep(.14,.98,radial+.096*lobe))*(.66+.34*shape_seed);
        ALBEDO=vec3(.92,.96,1.07);
    } else if(kind==2) {
        vec2 split=vec2(.19+.54*shape_seed,.18-.66*shape_seed);
        a=.53*(1.-smoothstep(.035,.28,length(p-split)));
        a+=.41*(1.-smoothstep(.012,.23,length(p+split*vec2(.91,.63))));
        a+=.21*exp(-5.*p.x*p.x-16.*p.y*p.y);
        ALBEDO=vec3(.65,.79,.88);
    } else {
        a=(1.-smoothstep(.0,1.,abs(p.x)))*(1.-p.y*p.y)*(.28+.4*shape_seed);
        ALBEDO=vec3(.59,.7,.76);
    }
    ALPHA=a*intensity;
}
