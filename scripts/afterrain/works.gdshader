shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "irradiance.gdshaderinc"
#include "exposure.gdshaderinc"
uniform sampler2D chips : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D aggregate : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
#include "micro.gdshaderinc"
uniform sampler2D mortar_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D mill_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap;
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap;
uniform sampler2D patina_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D patina_orm : repeat_enable, filter_linear_mipmap;

varying vec3 wp;
varying vec3 wn;
varying vec3 local;
varying float salt;
void vertex() {
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
    local=VERTEX;
    salt=INSTANCE_CUSTOM.r;
}

#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    if (wall_removed(wp)) discard;
    int kind=int(UV2.x+.5);
    vec2 p=abs(wn.y)>.72 ? wp.xz : vec2(abs(wn.x)>abs(wn.z)?wp.z:wp.x,-wp.y);
    p+=vec2(salt,salt*.47);
    vec3 grit=texture(chips,p*.52).rgb;
    float stain=texture(chips,p*vec2(1.93,.185)).r;
    vec3 patina=texture(patina_orm,p*.68).rgb;
    vec3 data=texture(alloy_orm,p*1.1).rgb;
    vec2 slope=texture(alloy_normal,p*1.1).rg*2.-1.;
    float hem=min(min(UV.x,1.-UV.x),min(UV.y,1.-UV.y));
    float abrasion=1.-smoothstep(.0,.027+min(.06,fwidth(hem)),hem);
    float rust=smoothstep(.58,.87,.42*(1.-patina.b)+.27*stain+.42*(1.-patina.r)+.093*salt+.16*abrasion+.18*grit.r);
    float soil=1.-smoothstep(.05,.45,local.y+.1*stain);
    vec3 paint=COLOR.rgb;
    float metal=.78;
    float rough=.37+.19*data.g;
    vec3 glow=vec3(0.);
    if(kind>=12){
        metal=0.;
        if(kind==17){
            // Triplanar aggregate keeps the grain the same size on the
            // exposed crown and the steep, eroded sides of each fragment.
            vec3 w=wn*wn;
            w*=w;
            w/=max(.001,dot(w,vec3(1.)));
            vec3 grain=(wp+salt)*1.39;
            vec3 sediment=texture(aggregate,grain.yz).rgb*w.x
                +texture(aggregate,grain.xz).rgb*w.y+texture(aggregate,grain.xy).rgb*w.z;
            vec2 patch=(wp.xz+wp.y*vec2(.35,.78)+salt)*1.73;
            data=texture(cast_orm,patch).rgb;
            slope=texture(cast_normal,patch).rg*2.-1.;
            vec3 flecks=texture(chips,patch*1.46).rgb;
            paint*=clamp(vec3(.21)+4.92*sediment,vec3(.19),vec3(1.41));
            paint*=(.45+.54*data.r+.27*flecks.r)*mix(.18,1.,smoothstep(.05,.98,UV.y));
            paint*=.67+.65*texture(chips,patch*.24).r;
            rough=.71+.24*data.g;
            soil*=.39;
        } else if(kind==18) {
            float d=length(UV-.5);
            if(d>.18+.24*grit.g+.09*stain || grit.r<.127) discard;
            paint=vec3(.059,.047,.031)*(.43+1.65*grit.r)*texture(chips,p*2.13).rgb*2.4;
            rough=.71+.16*stain;
        } else if(kind==14 || kind==15){
            float edge=length((UV-.5)*vec2(1.,1.33));
            float footprint=.248+.24*grit.g+.086*sin(17.*UV.x+stain*3.)+.052*cos(34.*UV.y);
            if (edge>footprint || grit.r<.106) discard;
            paint=kind==15?vec3(.023,.019,.016):vec3(.078,.072,.067);
            rough=kind==15?.14+.37*edge:.83;
            paint*=.41+1.38*grit;
        } else if(kind==12){
            // Wrap the tread around the tyre, with dust caught at the shoulder.
            // Fade grooves to their average coverage once they are subpixel.
            float radius=length(local.xz);
            float shoulder=smoothstep(.261,.303,radius);
            float phase=atan(local.x,local.z)*7.63944+abs(local.y)*8.3;
            float detail=1.-smoothstep(.16,.56,fwidth(phase));
            float groove=1.-smoothstep(.055,.16,abs(fract(phase)-.5));
            float tread=shoulder*mix(.21,groove,detail);
            float ridge=1.-smoothstep(.001,.004+min(.01,fwidth(radius)),abs(radius-.236));
            float dust=smoothstep(.16,.52,grit.g+.34*stain)*(.41+.59*max(wn.y,0.));
            paint=mix(max(paint,vec3(.029,.031,.034)),vec3(.14,.113,.083),dust*.62);
            paint*=1.-.53*tread+.24*ridge;
            slope*=.29;
            slope.y+=.21*sin(phase*6.283185)*shoulder*detail;
            rough=.68+.16*stain+.09*tread-.12*ridge;
            soil*=.47;
        } else if(kind==13){
            float ink=step(.63,fract(UV.y*14.))*step(.13,hem);
            paint*=.73+.23*stain-.37*ink;
            rough=.81;
        } else if(kind==16){
            float pleat=sin(p.x*101.+grit.r*9.+p.y*26.);
            paint*=1.66+.64*pleat;
            slope.x+=.41*pleat;
            rough=.31+.16*grit.g;
        } else {
            paint*=.82+grit.r;
            rough=.88;
        }
    } else if(kind==0){
        data=texture(cast_orm,p*.42).rgb;
        slope=texture(cast_normal,p*.42).rg*2.-1.;
        paint*=.36+1.59*grit;
        paint*=mix(vec3(.44,.51,.29),vec3(1.),smoothstep(.1,.47,stain+.15*local.y));
        rough=.84;
        metal=.0;
    } else if(kind==6 || kind==7){
        bool wood=kind==6;
        vec2 grain=wood?vec2(local.x+local.z,local.y)*vec2(1.44,.23):p;
        data=texture(cast_orm,grain).rgb;
        slope=texture(cast_normal,grain).rg*2.-1.;
        float weave=sin(1542.*p.x)*sin(1647.*p.y)*(1.-smoothstep(.0008,.003,length(fwidth(p))));
        float board=fract((local.x+local.z)*5.);
        float joinery=smoothstep(.015,.032,min(board,1.-board));
        paint*=wood ? (.39+texture(chips,grain).rrr)*(.48+.52*joinery) : vec3(.64+weave*.14+.66*grit.g);
        rough=.87;
        metal=0.;
    } else if(kind==8){
        paint*=.25;
        rough=.071+.11*stain;
        metal=0.;
        slope*=.094;
    } else if(kind==11){
        float vein=abs(2.*UV.y-1.);
        float rib=1.-smoothstep(.03,.13,vein);
        float lateral=1.-smoothstep(.014,.094,abs(fract(UV.x*8.-.82*vein)-.5));
        float eaten=smoothstep(.46,.79,texture(chips,wp.xz*5.).r);
        if(vein>.8 && eaten>.7) discard;
        paint*=.47+.63*grit+vec3(.29,.21,.06)*(rib+.61*lateral);
        paint*=1.-eaten*.55;
        metal=0.;
        rough=.78;
    } else {
        if(kind==2) metal=.26;
        if(kind==3){
            float stripe=fract((local.x+local.y*.8)*2.32);
            paint=mix(vec3(.032,.027,.019),paint,smoothstep(.42,.47,stripe));
            metal=.16;
        }
        if(kind==4 || kind==10){
            rough=.18;
            metal=.13;
            float h=sin(204.*local.y)*sin(172.*local.z);
            glow=paint*(kind==10?1.97:.22)*(.8+.2*h);
        }
        if(kind==5){ metal=.13; paint*=.27; rust=0.; rough=.93; }
        if(kind==3 || kind==4 || kind==9 || kind==10) rust*=.38;
        if(kind==9){
            vec2 q=UV-.5;
            float rim=1.-smoothstep(.036,.065,hem);
            float slash=abs(fract((UV.x+.194*UV.y)*7.)-.5);
            float ink=max(rim,(1.-smoothstep(.24,.28,slash))*step(abs(q.x),.33)*step(abs(q.y),.21));
            paint=mix(paint,vec3(.15,.048,.018),ink);
            metal=.19;
        }
        vec3 oxide=mix(vec3(.052,.029,.012),vec3(.23,.086,.032),smoothstep(.13,.49,grit.r));
        paint=mix(paint,oxide,rust);
        rough=mix(rough,.81,rust);
        metal*=1.-.91*rust;
        slope=mix(slope,texture(patina_normal,p*.68).rg*2.-1.,rust);
    }
    if(kind==0 || kind==17 || kind==18) {
        grain_finish(mortar_detail,p*.81,length(VERTEX),1.,false,slope,paint,rough);
    } else if(kind==1 || kind==2 || kind==3 || kind==9) {
        grain_finish(mill_detail,p*1.09,length(VERTEX),.84,true,slope,paint,rough);
    }
    paint*=(.69+.26*salt+.33*stain)*(1.-.47*soil)*(.56+.44*data.r);
    // Exposed conductor on scraped edges, below the wetting/snow layer.
    float nick=0.;
    if (kind==1 || kind==2 || kind==3 || kind==9) {
        float rim=1.-smoothstep(.0,.009+min(.02,fwidth(hem)),hem);
        nick=rim*smoothstep(.18,.55,.19+grit.g+.28*stain)*(1.-rust);
        paint=mix(paint,vec3(.42,.393,.331)*(.65+grit.r),nick);
        metal=mix(metal,.94,nick);
        rough=mix(rough*(1.-.25*metal),.108,nick);
        slope*=1.-.68*nick;
    }
    vec3 layer=weather_layer(wp,normalize(wn),1.-data.r,TIME);
    weather_finish(layer,wp,paint,rough);
    vec3 basis_u=abs(wn.y)>.72?vec3(1.,0.,0.):normalize(cross(vec3(0.,1.,0.),wn));
    vec3 bump=basis_u*slope.x+cross(wn,basis_u)*slope.y;
    NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*bump*(.41-.28*layer.y));
    ALBEDO=paint;
    METALLIC=metal*(1.-layer.y);
    SPECULAR=kind==8?.57:.46;
    CLEARCOAT=(kind==8?.81:.29*metal+.34*nick)*(1.-layer.y);
    CLEARCOAT_ROUGHNESS=kind==8?.047:mix(max(.14,rough*.67),.053,nick);
    ROUGHNESS=rough;
    AO=data.r;
    EMISSION=glow+paint*rain_indirect(wp,wn)*data.r;
}
