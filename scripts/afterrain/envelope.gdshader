shader_type spatial;
#include "exposure.gdshaderinc"
varying vec3 wp;
varying vec3 wn;
varying vec3 sphere;
void vertex() {
    sphere=VERTEX*2.;
    float angle=atan(sphere.z,sphere.y+.00001);
    VERTEX.yz*=1.-.009*cos(angle*18.);
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment() {
    float u=atan(sphere.z,sphere.y+.00001);
    float lobe=.5+.5*cos(u*18.);
    float band=abs(fract(sphere.x*5.+.5)-.5);
    float strap=1.-smoothstep(.021,.048+fwidth(sphere.x)*2.,band);
    float trim=max(strap,smoothstep(.87,.92,abs(sphere.x)));
    vec3 cloth=COLOR.rgb*(.48+.17*wx_noise(wp.xy*.41)-.17*lobe*lobe);
    ALBEDO=mix(cloth,vec3(.085,.053,.031),trim);
    METALLIC=.37*trim;
    ROUGHNESS=.76-.31*trim;
    BACKLIGHT=cloth*.29*(1.-trim);
    weather_finish(weather_layer(wp,wn,0.,TIME),wp,ALBEDO,ROUGHNESS);
}
