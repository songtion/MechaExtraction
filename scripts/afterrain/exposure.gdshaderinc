// Surface accumulators shared across the district. The single-channel roof
// field contains world Y, sampled at 0.5 m per texel in a 1024 m square.
uniform sampler2D weather_roof : filter_nearest, repeat_disable;
uniform vec4 climate = vec4(0.);

float wx_hash(vec2 p) {
    vec3 a=fract(p.xyx*vec3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float wx_noise(vec2 p) {
    vec2 i=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(wx_hash(i),wx_hash(i+vec2(1.,0.)),f.x),
               mix(wx_hash(i+vec2(0.,1.)),wx_hash(i+1.),f.x),f.y);
}
float open_air(vec3 p, vec3 n) {
    float top=textureLod(weather_roof,(p.xz+.4*n.xz)/1024.+.5,0.).r;
    return 1.-smoothstep(.15,.46,top-p.y);
}
// Returns retained water, powder coverage, and the moving film on the surface.
vec3 weather_layer(vec3 world, vec3 n, float recess, float t) {
    if (climate.z+climate.w+climate.x<.0001 || n.y<-.15) return vec3(0.);
    float exposure=open_air(world,n);
    if(exposure<.001) return vec3(0.);
    float wet=climate.z*exposure;
    float ice=0.;
    if(climate.w>0. && n.y>.09) {
        vec2 p=world.xz+world.y*.27;
        float drift=wx_noise(p*vec2(.43,.77))*.56+wx_noise(p*vec2(2.1,3.3))*.3+wx_noise(p*17.)*.14;
        float threshold=.06+.87*drift-.18*recess+.34*(1.-n.y);
        ice=smoothstep(threshold-.094,threshold+.13,climate.w)*smoothstep(.08,.77,n.y)*exposure;
    }
    float run=0.;
    if(climate.x>0.) {
        bool wall=abs(n.y)<.65;
        vec2 q=wall ? vec2(dot(world.xz,abs(n.zx)),-world.y) : world.xz;
        float warp=wx_noise(q*vec2(3.4,1.71))+.27*wx_noise(q*9.);
        q.x+=warp*(wall?.042:.19);
        float lane=wx_noise(vec2(q.x*32.,floor(q.y*.13)));
        float trail=wx_noise(vec2(q.x*58.,(q.y-t*1.67)*2.6));
        float bead=wx_noise(vec2(q.x*84.,(q.y-t*.73)*16.));
        run=climate.x*exposure*smoothstep(.47,.87,lane*.62+.24*trail+.27*bead+.18*recess);
    }
    return vec3(wet,ice,run);
}
void weather_finish(vec3 layer, vec3 world, inout vec3 base, inout float rough) {
    if(layer.x+layer.y+layer.z<.0001) return;
    float film=clamp(.61*layer.x+.84*layer.z,0.,1.);
    base*=1.-.34*film;
    rough=mix(rough,min(rough,.107),film);
    if(layer.y>0.) {
        float fleck=wx_noise(world.xz*119.+world.y);
        float clump=wx_noise(world.xz*5.4+world.y*.31);
        vec3 white=vec3(.69,.762,.795)*(.79+.24*clump+.096*fleck);
        base=mix(base,white,layer.y);
        rough=mix(rough,.78+.14*fleck,layer.y);
    }
}
