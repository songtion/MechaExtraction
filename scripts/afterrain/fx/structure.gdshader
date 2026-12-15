shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "../damage.gdshaderinc"
uniform sampler2D stucco : source_color,repeat_enable,filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal,repeat_enable,filter_linear_mipmap;
uniform sampler2D mill : repeat_enable,filter_linear_mipmap;
varying vec3 local;
varying vec3 axis;
varying float seed;
varying vec3 wp;
// R is the deck, G and B the two perpendicular perimeter runs.
varying flat float missing_section;
void vertex() {
    missing_section = UV2.y < -2.5 ? INSTANCE_CUSTOM.b :
        (UV2.y < -1.5 ? INSTANCE_CUSTOM.g : (UV2.y < -.5 ? INSTANCE_CUSTOM.r : 0.));
    local=VERTEX;
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    axis=NORMAL;
    seed=UV2.y>.5?.41:fract(dot(MODEL_MATRIX[3].xyz,vec3(.127,.523,.341)));
}
#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    if (missing_section > .5) discard;
    if (UV2.y<.5 && wall_removed(wp)) discard;
    vec2 p=abs(axis.y)>.7?local.xz:vec2(local.x+local.z,-local.y);
    p+=vec2(seed,seed*.39);
    vec3 wash=texture(stucco,p*.27).rgb;
    vec4 iron=texture(mill,p*.83);
    vec2 slope=texture(relief,p*.27).rg*2.-1.;
    float runoff=texture(stucco,p*vec2(1.7,.097)).r;
    float corner=1.-smoothstep(.0,.046,min(min(UV.x,1.-UV.x),min(UV.y,1.-UV.y)));
    if(UV2.x<.5){
        if(UV2.y<.5 && damaged && collapsed(wp)) discard;
        ALBEDO=mix(vec3(.136,.138,.122),wash,.66)*(.43+.22*seed+.53*runoff);
        ALBEDO*=.81+.3*corner;
        if(UV2.y>.5) ALBEDO*=mix(vec3(.34,.31,.27),vec3(.85,.81,.73),smoothstep(.04,.31,runoff));
        ROUGHNESS=.78;
        vec3 u=abs(axis.x)>.7?vec3(0.,0.,1.):vec3(1.,0.,0.);
        vec3 offset=u*slope.x+cross(axis,u)*slope.y;
        NORMAL=normalize(NORMAL+.39*mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX)*offset);
    } else if(UV2.x<1.5){
        float rust=smoothstep(.27,.62,iron.a+.21*runoff);
        ALBEDO=mix(vec3(.086,.088,.076),vec3(.183,.066,.022),rust)*(.49+iron.b);
        METALLIC=.88-.67*rust;
        ROUGHNESS=.34+.41*rust-.125*corner;
    } else {
        float panel=floor(UV.x*6.);
        if(damaged) {
            vec3 n;
            vec3 face=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
            vec2 cell=vec2((UV.x-.5)*4.95/4.716+.5,UV.y);
            vec4 h=glass_hit(wp,face,cell,vec2(4.716*length(MODEL_MATRIX[0].xyz),1.61),6.,.761,n);
            if(h.w>0.){
                vec2 cut=split_lite(wp,h,n,.004);
                if(cut.x<0.) discard;
                EMISSION=vec3(.18,.25,.22)*cut.y;
            }
        }
        float chip=fract(sin(panel*18.+floor(seed*11.))*739.);
        if(chip<.24 && UV.y>.2+.58*chip+.17*sin(UV.x*78.)) discard;
        ALBEDO=vec3(.012,.026,.034)*(.41+.78*chip);
        ROUGHNESS=.047+.06*iron.a;
        SPECULAR=.72;
        CLEARCOAT=.78;
        CLEARCOAT_ROUGHNESS=.04;
    }
}
