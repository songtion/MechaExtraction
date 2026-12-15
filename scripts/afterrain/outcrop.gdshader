shader_type spatial;
#include "exposure.gdshaderinc"
#include "irradiance.gdshaderinc"
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grit : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 world;
void vertex() {
    vec3 p=VERTEX*2.;
    vec2 offset=MODEL_MATRIX[3].xz;
    vec3 rounded=sign(p)*pow(abs(p),vec3(.59));
    float wear=wx_noise(rounded.xz*1.55+offset+rounded.y*.93);
    VERTEX=rounded*(.442+.104*wear);
    world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    NORMAL=normalize(mix(p,sign(p)*pow(abs(p),vec3(2.5)),.63));
}
void fragment(){
    vec3 n=mat3(INV_VIEW_MATRIX)*NORMAL;
    vec2 p=world.xz*.39+world.y*vec2(.21,-.37);
    vec3 data=texture(grit,p).rgb;
    vec3 form=texture(cast_orm,p*.57).rgb;
    float moss=smoothstep(.43,.78,n.y*.36+.54*wx_noise(p*2.)+.23*data.b);
    ALBEDO=mix(COLOR.rgb*.26,vec3(.088,.153,.038),moss)*(.33+.57*data.b+.34*form.r);
    ROUGHNESS=.78;
    NORMAL_MAP=texture(cast_normal,p*.57).rgb;
    AO=.59+.36*data.b;
    weather_finish(weather_layer(world,n,1.-AO,TIME),world,ALBEDO,ROUGHNESS);
    EMISSION=ALBEDO*rain_indirect(world,n)*AO;
}
