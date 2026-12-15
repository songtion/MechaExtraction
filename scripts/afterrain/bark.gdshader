shader_type spatial;
#include "res://scripts/afterrain/wind.gdshaderinc"
#include "res://scripts/afterrain/exposure.gdshaderinc"
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform sampler2D bark_normal:hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bark_orm:filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool old_growth=false;
varying float altitude;
void vertex() {
    vec3 pos=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    altitude=pos.y;
    float flex=(1.-smoothstep(.06,.67,COLOR.g))*smoothstep(1.25,5.8,altitude);
    VERTEX.xz+=city_wind(pos,TIME-.26)*flex*(.12+.064*climate.x);
}
float bark_hash(vec2 p) {
    vec3 a=fract(p.xyx*vec3(.1031,.1067,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float grain(vec2 uv,float ribs,float hz) {
    vec2 p=uv*vec2(ribs,hz);
    vec2 i=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    vec2 a=vec2(mod(i.x,ribs),i.y),b=vec2(mod(i.x+1.,ribs),i.y);
    return mix(mix(bark_hash(a),bark_hash(b),f.x),
               mix(bark_hash(a+vec2(0.,1.)),bark_hash(b+vec2(0.,1.)),f.x),f.y);
}
void fragment() {
    // Giant boles have many metres of circumference per wrap.
    vec2 stem=old_growth ? UV*vec2(7.,.53) : UV;
    float fold=grain(stem,9.,1.16);
    float warp=grain(stem,16.,6.5);
    vec2 bark=stem+vec2(.042*fold+.009*warp,.014*warp);
    float flake=grain(bark,31.,3.2);
    float scab=grain(bark+vec2(.007*flake,.022*fold),67.,18.);
    float fissure=smoothstep(.69,.88,1.-flake+.23*(scab-.5));
    float pale=grain(bark,17.,11.);
    float closeup=1.-smoothstep(.007,.044,fwidth(stem.x));
    float ridge=mix(.46,smoothstep(.22,.68,flake),closeup);
    float exposure=COLOR.r*(.72+.64*fold);
    vec3 c=mix(vec3(.065,.043,.036),vec3(.236,.164,.104),ridge)*exposure;
    c=mix(c,vec3(.245,.223,.178),smoothstep(.71,.91,pale)*.46*closeup);
    float moss=smoothstep(.55,.84,fold*.52+pale*.35+COLOR.g*.26+COLOR.b*.085);
    c=mix(c,vec3(.067,.099,.038)*(.46+.81*flake),moss*.79);
    vec2 uv=stem*vec2(1.,.61)+vec2(.016*fold,0.);
    vec3 surface=texture(bark_orm,uv).rgb;
    vec2 relief=texture(bark_normal,uv).rg*2.-1.;
    vec3 a=dFdx(VERTEX),b=dFdy(VERTEX);
    vec2 du=dFdx(uv),dv=dFdy(uv);
    vec3 side=cross(b,NORMAL),up=cross(NORMAL,a);
    vec3 x=side*du.x+up*dv.x;
    vec3 y=side*du.y+up*dv.y;
    float inv=inversesqrt(max(1e-16,max(dot(x,x),dot(y,y))));
    float wet=(1.-smoothstep(.12,1.85,altitude))*(.48+.52*fold);
    NORMAL=normalize(NORMAL+(relief.x*x-relief.y*y)*(inv*.91*sign(dot(a,side))));
    vec3 lichen=vec3(.086,.126,.045)*(.58+.72*pale);
    c=mix(c,lichen,wet*smoothstep(.41,.73,flake)*.72);
    float fine=grain(bark,126.,71.);
    // Split bark follows the same cylindrical coordinates as the limb.
    // Band-limit the fine flakes, then tilt the shading normal by their height.
    vec2 furrows=bark+vec2(.008*(scab-.5)+.002*(fine-.5),.042*(warp-.5));
    float band=grain(furrows,44.,6.7);
    float crack=abs(2.*band-1.);
    float notch=(1.-smoothstep(.012,.153,crack))*(.46+.54*scab);
    float lip=smoothstep(.064,.18,crack)*(1.-smoothstep(.19,.39,crack));
    float scale=grain(furrows+vec2(.002*band,0.),106.,36.);
    float flint=smoothstep(.37,.71,scale+.22*(fine-.5));
    float body=closeup*smoothstep(.08,.63,COLOR.g);
    float height=body*(.0042*lip-.0065*notch+.0023*flint+.0015*fine);
    float det=dot(a,side);
    vec3 gradient=side*dFdx(height)+up*dFdy(height);
    NORMAL=normalize(NORMAL-sign(det)*gradient/max(.000001,abs(det)));
    float relief_light=1.+closeup*(.43*(scab-.5)-.25*fissure+.29*(fine-.5));
    relief_light*=1.+body*(.28*lip-.58*notch+.29*(flint-.5));
    vec3 wood=mix(c,vec3(.32,.302,.221),.38*body*smoothstep(.58,.82,pale+.23*(scale-.5)));
    ALBEDO=wood*(.27+1.19*surface.r)*(1.-wet*.19)*relief_light;
    AO=surface.r*(1.-.47*body*notch);
    EMISSION=ALBEDO*vec3(.061,.068,.069)*AO;
    SPECULAR=.27;
    ROUGHNESS=clamp(surface.g-.32*wet,.41,.99);
    vec3 world=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 coat=weather_layer(world,mat3(INV_VIEW_MATRIX)*NORMAL,1.-surface.r,TIME);
    weather_finish(coat,world,ALBEDO,ROUGHNESS);
}
