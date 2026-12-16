shader_type spatial;
render_mode unshaded, cull_disabled;
#include "res://scripts/porcelain/color.gdshaderinc"

// One frame of reference for the imported shells and every articulated accessory.
uniform mat3 actor_axes = mat3(1.0);
uniform vec3 paint = vec3(1.0);
uniform vec2 actor_water = vec2(0.0);
varying vec3 base;

void vertex() {
    base = display_rgb(COLOR.rgb)*paint;
}

void fragment() {
    mat3 to_actor = transpose(actor_axes)*mat3(INV_VIEW_MATRIX);
    vec3 n = normalize(to_actor*NORMAL);
    vec3 v = normalize(to_actor*VIEW);
    vec3 l = normalize(vec3(-.46,.56,.70));
    float d = dot(l,n);
    float lit = .34*smoothstep(-.29,-.19,d)+.66*smoothstep(.08,.16,d);
    float rear = dot(n,normalize(vec3(.48,.59,-.72)));
    float fill = .24*smoothstep(.04,.24,rear)+.40*smoothstep(.54,.68,rear);
    lit = max(lit,fill*smoothstep(-.04,.48,-n.z));
    vec3 shadow = base*vec3(.72,.71,.79)+vec3(.025,.021,.055);
    vec3 c = mix(shadow,base,lit);
    float spec = dot(n,normalize(v+l));
    c += vec3(.061,.065,.075)*smoothstep(.92,.98,spec);
    c += vec3(.074,.079,.092)*(1.-smoothstep(.06,.29,abs(dot(n,v))))*max(d,0.);
    c += actor_water.x*(vec3(.09,.10,.12)*smoothstep(.965,.99,spec)-.045*c);
    // Mantle and equipment use vertex alpha as a finish code, including lit strips.
    ALBEDO = COLOR.a < .1 ? COLOR.rgb*3.8 : scene_rgb(linear_rgb(c));
}
