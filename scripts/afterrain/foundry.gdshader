shader_type spatial;
#include "damage.gdshaderinc"
#include "building_mask.gdshaderinc"
render_mode diffuse_burley, specular_schlick_ggx;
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
    vec3 wear=texture(rust,plane*.194).rgb;
    vec3 dirt=texture(cement,plane*.233).rgb;
    vec3 finish=texture(alloy_orm,p*.63).rgb;
    vec3 relief=texture(alloy_normal,p*.63).rgb;
    float stain=smoothstep(.085,.38,wear.r-wear.b+.13*(dirt.r-.45));
    vec3 paint=pow(max(vec3(.015),COLOR.rgb),vec3(1.82));
    vec2 spacing=yard?vec2(4.,6.):vec2(1.72,2.4);
    vec2 panel=abs(fract(p/spacing+.5)-.5)*spacing;
    float edge=min(panel.x,panel.y);
    float fade=1.-smoothstep(16.,56.,length(VERTEX));
    float seam=(1.-smoothstep(.006,.021,edge))*fade;
    float bolts=(1.-smoothstep(.014,.024,length(panel-.064)))*fade;
    vec3 base=mix(paint*(.56+.81*wear.g),vec3(.29,.092,.036),stain*.78);
    if(yard) {
        base=mix(vec3(.18,.163,.15),dirt,.64);
        relief=texture(cast_normal,plane*.24).rgb;
        finish=texture(cast_orm,plane*.24).rgb;
        float track=abs(mod(plane.x+5.,10.)-5.);
        float line=(1.-smoothstep(.041,.055,abs(track-3.82)))*step(.52,mod(plane.y,2.7));
        base=mix(base,vec3(.59,.37,.084),line*smoothstep(.28,.67,finish.r)*.71);
        vec2 grate=abs(mod(plane+vec2(4.,5.),vec2(8.,10.))-vec2(4.,5.));
        if(grate.x<.4 && grate.y<.63){
            float holes=step(.34,fract(plane.x*28.))*step(.15,fract(plane.y*9.));
            base=vec3(.118,.076,.059)*(1.-holes*.78*fade);
            finish.gb=vec2(.49,.72);
        }
        base*=.73+.73*texture(cement,plane*.052).g;
    }
    vec2 slope=relief.rg*2.-1.;
    if(yard) {
        grain_finish(mortar_detail,p*.45,length(VERTEX),1.,false,slope,base,finish.g);
    } else {
        grain_finish(mill_detail,p*.72,length(VERTEX),.92,true,slope,base,finish.g);
    }
    relief.rg=.5+.5*slope;
    ALBEDO=base*(1.-.71*seam)*(.57+.57*finish.r)+.061*bolts;
    NORMAL_MAP=relief;
    NORMAL_MAP_DEPTH=yard?.82:.54;
    float polished=finish.b*(1.-stain);
    float lip=(1.-smoothstep(.001,.012,abs(edge-.025)))*fade;
    float scuff=yard?0.:max(lip,bolts)*(.52+.48*finish.r)*(1.-stain);
    ALBEDO=mix(ALBEDO,vec3(.47,.39,.31),scuff);
    ROUGHNESS=mix(clamp(finish.g*(1.-.43*polished)+stain*.31,.174,.93),.106,scuff);
    CLEARCOAT=.24*polished+.41*scuff;
    CLEARCOAT_ROUGHNESS=.19-.13*scuff;
    ANISOTROPY=.39*polished;
    ANISOTROPY_FLOW=vec2(1.,0.);
    METALLIC=mix(polished,.96,scuff);
    ALBEDO=mix(ALBEDO,vec3(.37,.315,.27),smoothstep(.025,.12,-fold));
    ALBEDO*=1.-.49*max(fold,0.);
    AO=finish.r*(1.-.42*seam);
    if(wp.y>103.9 && outward.y<-.8) {
        vec2 bay=abs(fract(wp.xz/vec2(19.,38.))-.5);
        float pane=step(bay.x,.34)*step(bay.y,.43)*step(.052,fract(wp.z*.22));
        EMISSION=vec3(1.,.87,.67)*(.16+pane*(2.3+wear.g));
    }
}
