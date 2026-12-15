uniform sampler2D depth_buffer : hint_depth_texture, repeat_disable, filter_nearest;
#include "solids.gdshaderinc"
varying vec2 wall_gap;
varying vec4 packet;
uniform sampler2D life_data : filter_linear,repeat_disable;

float fx_hash(vec2 v) {
    vec3 q=fract(v.xyx*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}

float fx_noise(vec2 uv) {
    vec2 p=floor(uv);
    vec2 q=fract(uv);
    q=q*q*(3.-2.*q);
    return mix(mix(fx_hash(p),fx_hash(p+vec2(1.,0.)),q.x),
               mix(fx_hash(p+vec2(0.,1.)),fx_hash(p+1.),q.x),q.y);
}

void vertex() {
    packet=INSTANCE_CUSTOM;
    float row=floor(packet.w/16.)*2.;
    packet.w=mod(packet.w,16.);
    float kind=floor(packet.w);
    float phase=fract(packet.w);
    float age=clamp(packet.x/max(.01,packet.y),0.,1.);
    vec2 uv=(vec2(age*127.,row)+.5)/vec2(textureSize(life_data,0));
    COLOR*=textureLod(life_data,uv,0.);
    uv.y+=1./float(textureSize(life_data,0).y);
    float size=packet.z*textureLod(life_data,uv,0.).x;
    vec3 center=(VIEW_MATRIX*MODEL_MATRIX[3]).xyz;
    vec2 xy=VERTEX.xy;
    if(kind==9.) {
        float angle=phase*6.283+packet.x*(7.+phase*13.);
        vec2 spin=vec2(cos(angle),sin(angle));
        xy.x*=.21+.72*abs(cos(angle*1.31));
        xy=mat2(spin,vec2(-spin.y,spin.x))*xy;
    } else if(kind==8.) {
        vec2 v=(mat3(VIEW_MATRIX)*MODEL_MATRIX[1].xyz).xy;
        vec2 rise=normalize(vec2(v.x*.59,1.7+max(.0,v.y)));
        xy=vec2(rise.y,-rise.x)*xy.x*(.83+.32*phase)+rise*(xy.y+.06)*(1.17+.37*phase);
    } else if (kind<1.5) {
        float angle=6.283*phase+(phase-.5)*age*1.9;
        vec2 cs=vec2(cos(angle),sin(angle));
        xy=mat2(cs,vec2(-cs.y,cs.x))*xy*(.46+1.4*sqrt(age));
    } else if (kind<3.5) {
        vec2 v=(mat3(VIEW_MATRIX)*MODEL_MATRIX[1].xyz).xy;
        float speed=length(v);
        vec2 along=speed>.001?v/speed:vec2(0.,1.);
        vec2 perp=vec2(-along.y,along.x);
        float trail=min(speed,25.)*(kind<2.5?.031:.052);
        xy=perp*xy.x*(.36+.37*phase)+along*(xy.y-.29)*(1.+trail/max(.01,size));
    } else if (kind<4.5) {
        xy*=1.16-.49*age;
    } else {
        xy*=.18+.92*(1.-(1.-age)*(1.-age));
    }
    VERTEX=center+vec3(xy*size,0.);
    wall_gap=vec2(2.);
    if(collide_world && packet.x>=0. && (kind<2. || kind>=4.)) {
        vec4 second;
        vec4 face=clearance(MODEL_MATRIX[3].xyz,1.68,second);
        vec3 offset=mat3(INV_VIEW_MATRIX)*vec3(xy*size,0.);
        wall_gap=vec2(face.w+dot(face.xyz,offset),second.w+dot(second.xyz,offset));
    }
    NORMAL=vec3(0.,0.,1.);
    if(packet.x<0.) VERTEX=vec3(0.,0.,1.);
}

float soft_edge(vec2 uv, float view_z, mat4 inv_project) {
    float raw=textureLod(depth_buffer,uv,0.).r;
    vec4 pos=inv_project*vec4(uv*2.-1.,raw,1.);
    float depth=-pos.z/max(pos.w,.00001);
    float barrier=smoothstep(.0,min(.19,.065*packet.z+.014),min(wall_gap.x,wall_gap.y));
    return barrier*smoothstep(.0,min(.42,.12*packet.z+.028),depth+view_z) * smoothstep(.14,.79,-view_z);
}
