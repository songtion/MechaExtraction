// Native AfterRainDamage atlas. Protect unmodified surfaces from both the
// lookup cost and a missing sampler on builds without the native extension.
uniform sampler2D breaches : filter_nearest, repeat_disable;
uniform bool damaged = false;

// Select the nearest valid scar *within* this lite. Filtering afterwards
// lets a large scar behind a mullion hide a nearer chip on this side.
vec4 breach_in(vec3 p,int material,out vec3 normal,vec3 facing,vec4 bounds) {
    normal=vec3(0.);
    vec4 closest=vec4(0.);
    if(!damaged) return closest;
    ivec2 c=ivec2(floor(p.xz*.125))+ivec2(64);
    if(any(lessThan(c,ivec2(0))) || any(greaterThanEqual(c,ivec2(128)))) return closest;
    ivec2 span=ivec2(texelFetch(breaches,c,0).xy);
    float best=1.28;
    for(int j=0;j<span.y;j++) {
        int k=span.x+j;
        int slot=int(texelFetch(breaches,ivec2(k%128,130+k/128),0).r);
        vec4 plane=texelFetch(breaches,ivec2(slot,129),0);
        int kind=int(plane.a);
        if(kind!=material) continue;
        vec4 origin=texelFetch(breaches,ivec2(slot,128),0);
        vec3 delta=p-origin.xyz;
        if(kind==1){
            if(dot(facing,plane.xyz)<.97) continue;
            vec2 offset=vec2(dot(delta,cross(vec3(0.,1.,0.),facing)),delta.y);
            if(any(lessThan(offset,bounds.xy)) || any(greaterThan(offset,bounds.zw))) continue;
        }
        float axial=dot(delta,plane.xyz);
        if(kind!=3) {
            if(abs(axial)>(kind==4?.026:.37)) continue;
            delta-=axial*plane.xyz;
        }
        float d=length(delta)/origin.w;
        if(d<best) {
            best=d;
            closest=vec4(delta,origin.w);
            normal=plane.xyz;
        }
    }
    return closest;
}
vec4 breach_at(vec3 p,int material,out vec3 normal){
    return breach_in(p,material,normal,vec3(0.),vec4(0.));
}

vec4 glass_hit(vec3 p,vec3 face,vec2 uv,vec2 size,float count,float split,out vec3 normal){
    float left=floor(uv.x*count)/count;
    vec2 low=vec2(left,uv.y<split?0.:split);
    vec2 high=vec2(left+1./count,uv.y<split?split:1.);
    return breach_in(p,1,normal,face,vec4((uv-high)*size,(uv-low)*size));
}

// The drop mesh and the cut share the same nineteen vertices. The cut
// edge is a chord, with a secondary network of stress fractures beyond it.
float lite_radius(float a){
    return .545+.096*sin(5.*a+.6)+.084*cos(7.*a+.32)+.045*cos(11.*a);
}
vec2 split_lite(vec3 p,vec4 hit,vec3 face,float aa) {
    vec2 offset=vec2(dot(hit.xyz,cross(vec3(0.,1.,0.),face)),hit.y);
    vec2 local=offset/hit.w;
    float phase=dot(floor((p-hit.xyz)*8.+.5),vec3(.065,.275,.045));
    float r=length(local);
    float step_a=6.2831853/19.;
    float angle=mod(atan(local.y,local.x+.000001)-phase,6.2831853);
    float a=floor(angle/step_a)*step_a;
    float d=angle-a;
    float edge=sin(step_a)/(sin(step_a-d)/lite_radius(a)+sin(d)/lite_radius(a+step_a));
    float gap=r-edge;
    float ray=d/step_a+.043*sin(41.*r+a*19.)+.13*sin(17.*r+9.*a);
    float seam=abs(fract(ray+.5)-.5)*step_a*r;
    float branch=abs(fract(ray*.53+r*2.52+.08*sin(45.*r))-.5)*.18;
    float ring=abs(gap-.147-.044*sin(7.*angle)+.014*sin(35.*angle));
    float hair=min(seam,min(branch,ring));
    float width=clamp(aa/hit.w,.001,.015);
    float lines=1.-smoothstep(.0006,.003+width,hair);
    float end=.85+.23*cos(7.*a)+.12*sin(11.*a);
    float cracks=lines*(1.-smoothstep(max(.02,end-.63),max(.16,end-.28),gap));
    float rim=1.-smoothstep(.001,.008+width,gap);
    return vec2(gap,max(rim,cracks*.79));
}

// Keep the cut inside the overlapping skirt of the displaced aggregate.
bool excavated(vec4 h,vec3 axis) {
    if(h.w<=0.) return false;
    vec3 u=normalize(cross(axis,abs(axis.y)>.9?vec3(0.,0.,-1.):vec3(0.,1.,0.)));
    vec2 xy=vec2(dot(h.xyz,u),dot(h.xyz,cross(u,axis)));
    float a=atan(xy.y,xy.x+.000001);
    float radius=.858+.096*sin(a*3.+.8)+.058*cos(a*7.)+.03*sin(a*13.)+.019*cos(a*31.);
    return length(xy)<h.w*radius;
}
bool collapsed(vec3 p){
    vec3 axis;
    vec4 h=breach_at(p,2,axis);
    return excavated(h,axis);
}
