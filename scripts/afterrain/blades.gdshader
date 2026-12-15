shader_type spatial;
#include "exposure.gdshaderinc"
#include "wind.gdshaderinc"
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
void vertex(){
    vec3 world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    float phase=dot(world.xz,vec2(1.18,.72))+world.y*.71;
    float wind=sin(phase-TIME*1.64)+.33*sin(phase*2.3-TIME*3.62);
    vec3 drift=vec3(.047,.0,.022)*wind*UV.y*UV.y;
    drift.xz+=city_wind(world,TIME-UV.y*.25)*UV.y*UV.y*(.094+.07*climate.x);
    drift.y-=length(drift.xz)*.31+.05*climate.w*UV.y;
    VERTEX+=transpose(mat3(MODEL_MATRIX))*drift;
}
void fragment(){
    ALBEDO=COLOR.rgb;
    BACKLIGHT=COLOR.rgb*UV.y*.47;
    ROUGHNESS=.61+.23*(1.-UV.y);
    vec3 at=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 coat=weather_layer(at,vec3(0.,.82,0.),.1,TIME);
    coat.y*=smoothstep(.0,.61,UV.y);
    weather_finish(coat,at,ALBEDO,ROUGHNESS);
    SPECULAR=.17;
    AO=mix(.54,1.,UV.y);
}
