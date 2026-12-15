#include "irradiance.gdshaderinc"
#include "contacts.gdshaderinc"
uniform sampler2D rust : filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D cement : source_color,filter_linear_mipmap_anisotropic,repeat_enable;
#include "micro.gdshaderinc"
uniform sampler2D mortar_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D mill_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D cast_orm : filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D alloy_normal : hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D alloy_orm : filter_linear_mipmap_anisotropic,repeat_enable;
varying vec3 wp;
varying vec3 outward;
varying vec2 uv_m;
varying float fold;
void vertex(){
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    outward=normalize(MODEL_NORMAL_MATRIX*NORMAL);
    fold=0.;
    if(damaged && INSTANCE_CUSTOM.r>.5) {
        vec3 axis;
        vec4 hit=breach_at(wp,3,axis);
        if(hit.w>0.) {
            float d=length(hit.xyz)/hit.w;
            float push=1.-smoothstep(.08,1.,d);
            float rim=exp(-110.*(d-.78)*(d-.78));
            float depth=min(.42*length(MODEL_MATRIX[0].xyz),.41*hit.w);
            fold=push-.17*rim;
            wp-=axis*depth*fold;
            VERTEX=(inverse(MODEL_MATRIX)*vec4(wp,1.)).xyz;
            vec3 tangent=hit.xyz-outward*dot(outward,hit.xyz);
            outward=normalize(outward-tangent*(3.7*push*depth/(hit.w*hit.w)));
            NORMAL=normalize(transpose(mat3(MODEL_MATRIX))*outward);
        }
    }
    uv_m=UV*vec2(length(mat3(MODEL_MATRIX)*TANGENT),length(mat3(MODEL_MATRIX)*BINORMAL));
    if (COLOR.a>.6 && COLOR.a<.8)
        uv_m=abs(outward.y)>.65 ? wp.xz : vec2(dot(wp.xz,abs(outward.zx)),-wp.y);
}
