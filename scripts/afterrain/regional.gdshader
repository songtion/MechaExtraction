shader_type spatial;
#include "damage.gdshaderinc"
#include "building_mask.gdshaderinc"
render_mode diffuse_burley, specular_schlick_ggx;
#include "regional_geometry.gdshaderinc"
#include "exposure.gdshaderinc"
#include "relief.gdshaderinc"
uniform bool fleet = false;
uniform sampler2D gravel_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bark_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bark_orm : repeat_enable, filter_linear_mipmap_anisotropic;

// Units are metres. Filter the grooves so they disappear before they shimmer.
float groove(float dist, float w, float px) {
    return (1.-smoothstep(max(0.,w-px),w+px,dist))*(1.-smoothstep(w*2.,w*13.,px));
}

void fragment(){
    if(wp.y>.005 && wall_removed(wp)) discard;
    vec2 plane=abs(outward.y)>.65?wp.xz:vec2(dot(wp.xz,abs(outward.zx)),-wp.y);
    bool yard=outward.y>.98 && abs(wp.y)<.015;
    if(yard && damaged) {
        vec3 axis;
        vec4 hole=breach_at(wp,4,axis);
        if(excavated(hole,axis)) discard;
    }
    vec2 p=yard?plane:uv_m;
    float meters=length(VERTEX);
    float px=max(.0004,max(length(dFdx(p)),length(dFdy(p))));
    vec3 base=pow(max(COLOR.rgb,vec3(.01)),vec3(2.05));
    vec3 orm=texture(alloy_orm,p*.69).rgb;
    vec2 slope=texture(alloy_normal,p*.69).rg*2.-1.;
    float metallic=.48, rough=.47, cavity=1.;
    float wet=0.;
    if(COLOR.a<.5) {
        // Existing lab glazing strips and round ship portholes.
        vec2 frame=abs(fract(p/vec2(2.78,2.1)+.5)-.5)*vec2(2.78,2.1);
        float trim=groove(min(frame.x,frame.y),.037,px);
        if(fleet) {
            float r=length(UV-.5);
            if(r>.48) discard;
            trim=smoothstep(.35,.394,r);
        }
        vec3 refl=mat3(INV_VIEW_MATRIX)*reflect(-VIEW,NORMAL);
        base=mix(vec3(.026,.082,.097)+vec3(.04,.084,.11)*smoothstep(-.1,.6,refl.y),
            fleet?vec3(.51,.28,.075):vec3(.098,.143,.134),trim);
        metallic=mix(.26,.83,trim);
        rough=.084+.21*trim;
        slope*=.065;
        CLEARCOAT=.68;
        CLEARCOAT_ROUGHNESS=.07;
    } else if(yard && !fleet) {
        // Damp root bed with mineral gravel, eroded earth and moss on the high spots.
        vec3 eye=normalize(CAMERA_POSITION_WORLD-wp);
        vec2 earth=p*.27+.18*vec2(wx_noise(p*.44),wx_noise(p.yx*.62));
        vec2 soil=relief_uv(cast_relief,earth,eye.xz*.011,eye.y,meters);
        float basin=wx_noise(p*.156+wx_noise(p*.52)*.78);
        vec3 crust=textureGrad(cast_relief,soil,dFdx(earth),dFdy(earth)).rgb;
        vec3 gravel=texture(gravel_detail,earth*1.64).rgb;
        orm=vec3(.55+.39*gravel.b,.76,0.);
        slope=(gravel.rg*2.-1.)*.63;
        float moss=smoothstep(.34,.69,basin+.33*(orm.r-.5)-.22*crust.r);
        wet=1.-smoothstep(.13,.34,basin+.13*(orm.r-.5));
        base=mix(vec3(.128,.084,.047),vec3(.085,.126,.038),moss);
        base*=.34+.54*orm.r+.42*wx_noise(earth*3.31)+.29*gravel.b;
        cavity=.98-.17*crust.r;
        rough=.78-.59*wet;
        metallic=0.;
        grain_finish(gravel_detail,p*1.27,meters,.87,false,slope,base,rough);
        slope*=1.-.86*wet;
        base*=1.-.49*wet;
    } else if(yard && fleet) {
        // Staggered teak, caulking, recessed fasteners and transverse brass strips.
        float row=floor(p.y/.305);
        float offset=wx_hash(vec2(row,4.));
        vec2 q=vec2(p.x+4.6*offset,p.y);
        vec2 seam_dist=abs(fract(q/vec2(4.6,.305)+.5)-.5)*vec2(4.6,.305);
        float seam=groove(min(seam_dist.x,seam_dist.y),.006,px);
        float tack=groove(length(seam_dist-vec2(.061,.045)),.012,px);
        float brass=groove(abs(mod(p.x+6.,12.)-6.),.047,px);
        vec2 grain=vec2(q.y*1.83+offset,q.x*.124);
        orm=texture(bark_orm,grain).rgb;
        slope=texture(bark_normal,grain).gr*2.-1.;
        base=mix(vec3(.154,.067,.028),vec3(.31,.18,.084),offset*.67+.33*wx_noise(p*.59));
        base*=.48+.68*orm.r+.25*wx_noise(grain*vec2(57.,3.));
        base=mix(base,vec3(.47,.246,.066),max(brass,tack));
        cavity=1.-.79*seam;
        metallic=.86*max(brass,tack);
        rough=.49+.18*(orm.g-.5)-.21*metallic;
        slope*=.34;
    } else {
        vec3 rust_mask=texture(rust,plane*.18).rgb;
        float brass=step(base.b*2.1,base.r);
        float wear=smoothstep(.23,.54,rust_mask.r-rust_mask.b+.18*wx_noise(p*.76));
        vec2 frame=abs(fract(p/vec2(2.82,1.38)+.5)-.5)*vec2(2.82,1.38);
        float seam=groove(min(frame.x,frame.y),.012,px);
        float rivet=groove(length(frame-.059),.022,px);
        cavity=1.-.56*seam;
        base*=.56+.49*orm.r;
        base=mix(base,vec3(.174,.066,.023),wear*.75);
        base+=vec3(.22,.18,.13)*rivet;
        metallic=mix(.13,.78,max(brass,rivet))*(1.-wear);
        rough=.29+.31*orm.g+.17*wear;
        grain_finish(mill_detail,p*.69,meters,.78,true,slope,base,rough);
    }
    vec3 layer=weather_layer(wp,outward,1.-cavity,TIME);
    weather_finish(layer,wp,base,rough);
    float shade=yard?foot_shadow(wp,meters):0.;
    ALBEDO=base*cavity*(1.-.32*shade);
    AO=orm.r*cavity*(1.-.84*shade);
    AO_LIGHT_AFFECT=.39;
    EMISSION=rain_indirect(wp,outward)*ALBEDO*AO;
    NORMAL_MAP=vec3(slope*.5+.5,1.);
    NORMAL_MAP_DEPTH=(1.-.85*layer.y)*.72;
    ROUGHNESS=clamp(rough,.076,.98);
    METALLIC=metallic*(1.-layer.y);
}
