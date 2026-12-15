shader_type spatial;
render_mode skip_vertex_transform, cull_disabled, unshaded, blend_mix, depth_draw_never, fog_disabled;
#include "cards.gdshaderinc"

uniform sampler2D flow_tile : filter_linear_mipmap, repeat_enable;

// Offset the finer billows along the coarse eddies. Texture gradients filter
// the smallest curls in the distance instead of flickering at subpixel size.
float curl_field(vec2 p, float t) {
    vec2 flow=vec2(texture(flow_tile,p).r,texture(flow_tile,p+.416).r)-.5;
    vec2 s=p+.135*flow;
    float cell=texture(flow_tile,s+vec2(.21,.03*t)).r;
    float fine=texture(flow_tile,2.63*s-vec2(.04,.09)*t).r;
    return .32*flow.r+.51*cell+.27*fine+.11;
}

void fragment() {
    float t=clamp(packet.x/max(.01,packet.y),0.,1.);
    float seed=fract(packet.w);
    float kind=floor(packet.w);
    vec2 q=UV*2.-1.;
    float r=length(q);
    float a;
    vec3 tint;
    if(kind==8.) {
        // A wind-stretched filament burns off faster at its narrow end.
        vec2 p=q*vec2(.147,.122)+seed*vec2(3.6,1.37)+vec2(.043,.37)*t;
        float n=curl_field(p,t);
        float tongue=q.x+.135*sin(4.7*q.y-7.*t+seed*29.)+.36*(n-.5);
        float width=.61+.23*q.y;
        float density=1.-length(vec2(tongue/width,q.y))+(n-.5)*1.72-.24*t;
        float filament=curl_field(p*1.69+vec2(.016,.14*t),t);
        density+=(filament-.5)*.67;
        float hot=smoothstep(.14,.93,density+.25*q.y-.48*t+.24*(filament-.5));
        vec3 deep=vec3(1.18,.063,.009);
        vec3 orange=vec3(4.92,.81,.038);
        vec3 white=vec3(8.7,5.6,2.31);
        tint=mix(mix(deep,orange,smoothstep(.01,.64,hot)),white,hot*hot*hot);
        tint*=mix(vec3(1.),COLOR.rgb,.38);
        a=smoothstep(.065,.36,density)*(.64+.32*hot);
        a*=smoothstep(.0,.062,t)*(1.-smoothstep(.54,1.,t));
    } else if(kind==9.) {
        float chip=max(abs(q.x+.23*q.y),max(.84*q.y-.34*q.x,-q.y+.39*q.x));
        a=(1.-smoothstep(.59,.73,chip))*(1.-smoothstep(.55,1.,t));
        float ember=step(.52,seed)*pow(1.-t,4.);
        tint=COLOR.rgb*(.4+.33*q.y)+vec3(3.4,.41,.024)*ember;
    } else {
        vec2 p=q*.168+seed*vec2(3.2,5.7)+vec2(.034,.081)*t;
        float n=curl_field(p,t);
        float smoke=step(.5,kind);
        float billow=.82-r+(n-.5)*1.41;
        float cloud=smoothstep(-.17,.53,billow);
        // Directional self-shadow and hot under-light. Keep the motion
        // coherent with the actual advected plume as the kernel expands.
        float flank=curl_field(p+vec2(-.016,-.021),t);
        float rim=smoothstep(.12,.47,n-flank+.14)*(1.-.68*cloud);
        float shade=.27+.61*n+.24*(1.-q.y)+.61*(n-flank);
        tint=COLOR.rgb*shade*mix(1.,.56,smoke);
        float bounce=(1.-smoothstep(.015,.38,t))*(.48+.37*q.y+.33*n);
        tint+=smoke*(vec3(1.12,.237,.035)*bounce*cloud+vec3(.25,.198,.11)*rim);
        a=cloud*smoothstep(.0,.14,t)*(1.-smoothstep(.21,1.,t));
        a*=mix(.56,.91,smoke)*smoothstep(.03,.56,n+.23*billow);
    }
    ALBEDO=tint;
    ALPHA=COLOR.a*a*(1.-smoothstep(.81,1.,r))*soft_edge(SCREEN_UV,VERTEX.z,INV_PROJECTION_MATRIX);
}
