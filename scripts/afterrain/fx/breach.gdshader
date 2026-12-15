shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D aggregate : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec2 half_span;
uniform bool through_floor;
uniform float depth;
uniform float variation;
uniform sampler2D windows : filter_nearest, repeat_disable;
uniform int window_count=0;

varying vec3 wp;
varying float cavity;
varying float base_edge;
varying vec3 slope;

float chip(float u,float v) {
    vec3 p=fract(vec3(u,v,variation+.7)*vec3(.1031,.11369,.13787));
    p+=dot(p,p.yzx+19.19);
    return fract((p.x+p.y)*p.z);
}
void vertex() {
    // One strip runs round all four edges. Close the seam exactly, including
    // its random displacement. The outside edge terminates inside the wall.
    float u=mod(round(UV.x*160.),160.);
    float v=UV.y;
    float f=fract(u/40.)*2.-1.;
    vec2 box=u<40.?vec2(f,-1.):u<80.?vec2(1.,f):u<120.?vec2(-f,1.):vec2(-1.,-f);
    float level=round(v*7.);
    float rough=chip(u,level);
    float variation_u=chip(u,2.)*.115+chip(floor(u/4.),4.)*.085;
    float bevel=pow(abs(f),5.)*.32;
    float jagged=variation_u+bevel+.064*rough;
    float lip=smoothstep(.0,.35,v);
    float inset=mix(-.13-.035*rough,jagged,lip);
    vec2 tilt=box*pow(abs(box),vec2(5.));
    slope=MODELVIEW_NORMAL_MATRIX*normalize(vec3(-tilt,.14+1.85*(1.-lip)));
    vec2 xy=box*(half_span-inset);
    float d=v<.14?-.015:v<.29?.045-.056*rough:v<.43?-.015-.092*rough:
        -.15-(v-.43)/.57*(depth-.125)+.092*(rough-.5);
    if(through_floor && box.y<0.) xy.y=mix(xy.y,-half_span.y-.04,pow(-box.y,5.));
    VERTEX=vec3(xy,d);
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    cavity=.84+.19*rough-.28*smoothstep(.22,.96,v);
    base_edge=box.y;
}
void fragment() {
    if(through_floor && base_edge<-.9999) discard;
    // Material belongs to the original facade. A fracture lip does not
    // create stone across a missing pane or its frame.
    for(int i=0;i<window_count;i++) {
        vec3 lo=texelFetch(windows,ivec2(0,i),0).xyz;
        vec3 hi=texelFetch(windows,ivec2(1,i),0).xyz;
        if(all(greaterThanEqual(wp,lo)) && all(lessThanEqual(wp,hi))) discard;
    }
    vec3 face=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
    if(dot(face,VIEW)<0.) face=-face;
    vec3 n=abs((INV_VIEW_MATRIX*vec4(face,0.)).xyz);
    vec2 uv=n.x>max(n.z,n.y)?wp.zy:(n.z>n.y?wp.xy:wp.xz);
    vec4 grain=texture(aggregate,uv*.88);
    vec3 cement=texture(stone,uv*.31).rgb;
    float pit=grain.a*.76+.2;
    ALBEDO=mix(vec3(.18,.155,.12),cement,.34)*cavity*(.36+.55*pit);
    vec3 smooth_face=normalize(slope);
    if(dot(smooth_face,VIEW)<0.) smooth_face=-smooth_face;
    NORMAL=normalize(mix(face,smooth_face,.61)+.53*vec3(grain.rg-.5,0.));
    ROUGHNESS=.92;
}
