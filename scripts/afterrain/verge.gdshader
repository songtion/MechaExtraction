shader_type spatial;
#include "exposure.gdshaderinc"
#include "wind.gdshaderinc"
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap;
varying float herb;
void vertex(){
    herb=step(COLOR.r*1.13,COLOR.g);
    vec3 at=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    vec2 sway=city_wind(at,TIME)*herb*max(0.,VERTEX.y)*.14;
    VERTEX+=transpose(mat3(MODEL_MATRIX))*vec3(sway.x,0.,sway.y);
}
void fragment(){
    vec3 pos=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 wn=mat3(INV_VIEW_MATRIX)*NORMAL;
    vec2 uv=(pos.xz+pos.y*vec2(.4,.88))*1.8;
    vec3 stone=texture(cast_orm,uv).rgb;
    vec2 grain=texture(cast_normal,uv).xy*2.-1.;
    float leaf=smoothstep(.23,.73,herb);
    vec3 tint=COLOR.rgb*mix(vec3(.85),vec3(.53,.67,.41),leaf);
    vec3 coat=weather_layer(pos,wn,.38,TIME);
    ALBEDO=tint*stone.r*(.69+.42*stone.g);
    ROUGHNESS=mix(.85,.58,leaf);
    weather_finish(coat,pos,ALBEDO,ROUGHNESS);
    NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*vec3(grain.x,0.,grain.y)*(.48-.34*leaf));
    BACKLIGHT=tint*leaf*.3;
    AO=stone.r;
}
