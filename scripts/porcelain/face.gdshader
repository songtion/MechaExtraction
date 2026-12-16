shader_type spatial;
render_mode unshaded, cull_disabled;
#include "res://scripts/porcelain/color.gdshaderinc"

uniform sampler2D portrait : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool painted;
uniform bool ear;
varying vec3 p;
varying vec3 head_normal;

void vertex() {
    p = VERTEX*vec3(1.,-1.,1.)/.00042+vec3(0.,1000.,0.);
    head_normal = vec3(NORMAL.x,-NORMAL.z,NORMAL.y);
}

void fragment() {
    vec3 pos = vec3(p.x,-p.z,462.-p.y)/207.4+vec3(0.,.151,0.);
    vec3 sphere = normalize((pos-vec3(0.,0.,.17))*vec3(1.,1.15,.79));
    vec3 sun = normalize(vec3(-.49,-.70,.51));
    float lip = (1.-smoothstep(24.,50.,abs(p.x)))*(1.-smoothstep(14.,34.,abs(p.y-596.)))*smoothstep(160.,188.,p.z);
    vec3 n = normalize(mix(head_normal,normalize(vec3(.011*p.x,-1.,-.33-.003*(p.y-596.))),lip*.96));
    float jaw = smoothstep(553.,634.,p.y)*(1.-smoothstep(658.,701.,p.y))*smoothstep(48.,136.,p.z)*(1.-smoothstep(96.,164.,abs(p.x)));
    vec3 jaw_n = normalize(vec3(.0077*p.x,-(p.z-45.)/130.,-(p.y-507.)/166.-.27*smoothstep(612.,666.,p.y)));
    n = normalize(mix(n,jaw_n,jaw*.88));
    float key = dot(sun,n);
    float fac = mix(dot(sun,sphere),key,.22);
    vec3 tint = mix(vec3(.72,.445,.515),vec3(.89,.657,.685),smoothstep(.022,.067,fac));
    tint = mix(tint,vec3(1.065,1.04,1.03),smoothstep(.175,.22,fac));
    vec3 skin = tint*vec3(1.,.78,.711);
    skin += vec3(.69,.82,1.)*.19*(1.-smoothstep(.044,.136,abs(dot(NORMAL,VIEW))))*max(key,0.);
    if (painted) {
        // Keep the GLB's neutral eyes, brows and mouth over the cel skin.
        vec3 face = texture(portrait,UV).rgb;
        vec3 neutral = linear_rgb(vec3(1.,.882,.851));
        float feature = smoothstep(.12,.38,length(face-neutral));
        skin = mix(skin*face/neutral,face,feature);
    } else if (ear) {
        skin = mix(skin,vec3(1.,.69,.64),.65);
    }
    ALBEDO = scene_rgb(clamp(skin,vec3(0.),vec3(1.)));
}
