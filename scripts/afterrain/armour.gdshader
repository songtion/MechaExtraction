shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform vec4 paint : source_color = vec4(1.);
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool panel = false;
uniform bool lift = false;
uniform bool contoured = false;
uniform int finish_type = 0;
uniform vec2 actor_water = vec2(0.);
uniform vec2 bay_gaze = vec2(0.);
uniform int pilot_style = 0;
uniform vec4 bay_emote = vec4(0.);
uniform vec4 bay_face = vec4(0.);
uniform vec3 bay_style = vec3(0.);
vec2 hair_and_eyes(){
    return bay_face.w > .5 ? bay_style.yz : vec2(float(pilot_style==1),float(pilot_style==2));
}
varying vec2 metric;
varying vec3 local_mm;
void vertex(){
    local_mm = VERTEX*1000.;
    if(contoured && COLOR.a>.36 && COLOR.a<.45 && VERTEX.z<-.05) {
        vec2 nose = (local_mm.xy-vec2(0.,76.))/vec2(10.,17.);
        VERTEX.z -= .009*exp(-dot(nose,nose));
    }
    // Roll the edges of a shared subdivided unit panel in physical units.
    vec3 dims=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    if(panel && !lift && max(max(abs(VERTEX.x),abs(VERTEX.y)),abs(VERTEX.z))>.49) {
        float radius=min(.024,min(dims.x,min(dims.y,dims.z))*.15);
        vec3 edge=max(vec3(.00001),dims*.5-radius);
        vec3 box=sign(VERTEX)*mix(edge,dims*.5,step(vec3(.48),abs(VERTEX)));
        vec3 core=clamp(box,-edge,edge);
        vec3 curved=normalize(box-core);
        VERTEX=(core+radius*curved)/max(vec3(.00001),dims);
        NORMAL=normalize(curved*dims);
    }
    metric=vec2(length(mat3(MODEL_MATRIX)*TANGENT),length(mat3(MODEL_MATRIX)*BINORMAL));
    if(contoured) metric=UV2;
    else if(!panel) metric*=vec2(6.28,3.14);
    if(finish_type==1 && !panel && dims.y>.28) {
        float tip=1.-smoothstep(-.5,.5,VERTEX.y);
        VERTEX.z+=tip*tip*(1.8+.48*sin(TIME*2.1+MODEL_MATRIX[3].x));
        VERTEX.x+=tip*.46*sin(TIME*3.+VERTEX.y*5.);
    }
}
vec2 water_hash(vec2 p){
    vec3 h=fract(p.xyx*vec3(.103,.117,.098));
    h+=dot(h,h.yzx+19.19);
    return fract((h.xx+h.yz)*h.zy);
}

// Coordinates in the head's rest frame, so facial features do not swim as
// the camera moves. Preserve small ink strokes through the TAA resolve.
float disk(vec2 p, vec2 size, float blur){
    return 1.-smoothstep(1.-blur,1.+blur,length(p/size));
}
vec3 portrait(vec2 p, vec3 skin){
    float s=sign(p.x);
    vec2 q=vec2(abs(p.x),p.y);
    vec2 e=q-vec2(44.,98.);
    e.y-=.105*e.x;
    float aa=clamp(fwidth(p.y)*.044,.04,.85);
    vec3 c=mix(skin,vec3(.96,.34,.25),.25*disk(q-vec2(59.,75.),vec2(27.,15.),.86));
    float shy=bay_emote.x, proud=bay_emote.y, playful=bay_emote.z;
    vec2 cheek=q-vec2(54.,72.);
    float flush=disk(cheek,vec2(29.,11.),.83);
    float hatch=smoothstep(.36,.96,sin(cheek.x*.9-cheek.y*.56));
    c=mix(c,vec3(1.,.134,.168),(.45+.35*hatch)*flush*(shy+.34*playful));
    c*=1.-.16*disk(e-vec2(0,12),vec2(28,18),.51);
    vec3 ink=vec3(.038,.016,.029);
    vec2 iris=e-vec2(-3.,2.)-vec2(s*bay_gaze.x,bay_gaze.y);
    float r=length(iris/vec2(12.,15.));
    vec3 eye=mix(vec3(.9,.83,.76),vec3(.37,.27,.34),smoothstep(3.,18.,e.y));
    vec3 blue=mix(vec3(.068,.48,.58),vec3(.019,.046,.128),smoothstep(-13.,6.,iris.y));
    vec2 style=hair_and_eyes();
    blue=mix(blue,mix(vec3(.92,.42,.12),vec3(.14,.029,.02),smoothstep(-13.,6.,iris.y)),style.x);
    blue=mix(blue,mix(vec3(.26,.76,.62),vec3(.029,.087,.084),smoothstep(-13.,6.,iris.y)),style.y);
    blue*=.83+.17*sin(atan(iris.y,iris.x)*21.)*(1.-aa);
    blue=mix(blue,ink,smoothstep(.77,.95,r));
    blue=mix(blue,ink,disk(iris,vec2(5.,8.),aa));
    eye=mix(eye,blue,1.-smoothstep(1.-aa,1.+aa,r));
    eye=mix(eye,vec3(1.6,1.45,1.28),disk(iris-vec2(s*4.,6.),vec2(3.1),aa));
    eye+=vec3(.28,.68,.9)*disk(iris+vec2(s*4.,8.),vec2(1.8),aa);
    float blink=1.-smoothstep(.012,.107,abs(mod(TIME,4.32)-3.7));
    blink=mix(blink,bay_face.x,bay_face.w);
    blink=max(blink,step(0.,p.x)*bay_emote.w);
    blink=max(blink,.19*shy+.12*proud);
    vec2 eye_shape=e+vec2(0.,.004*e.x*e.x);
    eye_shape.y/=max(.01,1.-blink);
    c=mix(c,eye,disk(eye_shape,vec2(23.,14.),aa));
    float arc=14.*sqrt(max(0.,1.-pow(min(1.,abs(e.x)/23.),2.)));
    float lash=disk(vec2(e.x,e.y+.004*e.x*e.x-arc*(1.-blink)),vec2(24.,3.3),aa);
    lash=max(lash,disk(vec2(e.x-23.,e.y-3.+blink*4.-.55*(e.x-23.)),vec2(8.,1.75),aa));
    c=mix(c,ink,lash);
    c=mix(c,ink,.79*disk(vec2(e.x,e.y-29.+.009*e.x*e.x+(.19*shy-.15*proud)*e.x-4.*playful),vec2(24.,2.),aa));
    c*=1.-.24*disk(q-vec2(2.,68.),vec2(4.,2.1),.56);
    float smile=.01+.013*proud+.016*playful-.019*shy+.008*bay_face.y;
    float part=bay_face.z;
    vec2 lip=vec2(p.x,p.y-42.-smile*p.x*p.x);
    c=mix(c,vec3(.19,.027,.047),part*disk(lip,vec2(7.+8.*playful,1.+5.8*part),aa));
    c=mix(c,vec3(.88,.29,.35),part*disk(lip+vec2(0.,2.6),vec2(5.+5.*playful,1.75),aa));
    c=mix(c,vec3(.26,.051,.049),(.87-.65*part)*disk(vec2(p.x,p.y-43.-smile*p.x*p.x-.17*proud*p.x),vec2(15.-5.*shy+4.*playful,1.65),aa));
    return c;
}

void fragment() {
    vec2 coord = contoured ? UV * metric * 3.8 : UV * (lift ? 2.35 : .59);
    vec3 oxide = texture(alloy_orm,coord).rgb;
    vec2 brushed = texture(alloy_normal,coord).rg*2.-1.;
    vec2 edge = min(UV,1.-UV);
    float rim = min(edge.x,edge.y);
    float aa = min(.1,max(fwidth(rim),.001));
    float rolled = panel ? 1.-smoothstep(.004,.059+aa,rim) : 0.;
    float trim = panel ? 1.-smoothstep(.003,.011+aa*.54,abs(rim-.078)) : 0.;
    vec2 bevel = (1.-smoothstep(vec2(.003),vec2(.043+aa),edge))*sign(UV-.5);
    vec3 exposed = mix(vec3(.095,.071,.047),vec3(.43,.42,.375),oxide.b);
    float chip = rolled*smoothstep(.32,.71,oxide.r*.4+oxide.b*.6);
    float dark = 1.-smoothstep(.026,.14,dot(paint.rgb,vec3(.27,.65,.08)));
    float wear = smoothstep(.41,.83,1.-oxide.b);
    vec3 base = paint.rgb*mix(.74,1.04,oxide.r)*(1.-.31*wear);
    base = mix(base,exposed,chip*.73)*(1.-.39*trim);
    float metal = mix(.27,.73,dark);
    float rough = .28+.23*oxide.g+.16*wear;
    if (lift) {
        vec2 q = UV-.5;
        float d = length(q);
        float track = 1.-smoothstep(.004,.009+aa,abs(d-.405));
        float hub = 1.-smoothstep(.001,.005+aa,abs(d-.297));
        float spoke = abs(sin(atan(q.y,q.x)*24.));
        float ticks = track*smoothstep(.12,.32,spoke);
        float seam = 1.-smoothstep(.001,.004+aa,min(abs(q.x),abs(q.y)));
        base = mix(vec3(.032,.048,.054),vec3(.235,.244,.216),oxide.r*.48+chip*.46);
        base *= (1.-.32*seam)*(1.-.44*trim);
        base = mix(base,vec3(.64,.39,.11),step(.446,max(abs(q.x),abs(q.y)))*smoothstep(.2,.26,fract((q.x+q.y)*13.)));
        EMISSION = vec3(.11,.56,.64)*(ticks+.42*hub)*(.8+.11*sin(TIME*2.));
        metal=.72;
        rough=.48+.29*wear;
    }
    vec2 slope = brushed*(lift ? .65 : .25+.17*wear);
    if(panel) slope += vec2(bevel.x,-bevel.y)*.36;
    NORMAL_MAP = vec3(.5+.5*clamp(slope,vec2(-.88),vec2(.88)),1.);
    ALBEDO = base;
    ROUGHNESS = clamp(rough-.16*chip+.14*trim,.19,.89);
    METALLIC = mix(metal,.88,chip);
    AO = mix(1.,oxide.r,.52);
    CLEARCOAT = (1.-wear)*(lift ? .11 : .32);
    CLEARCOAT_ROUGHNESS = .28;
    if(finish_type!=0) {
        METALLIC=0.;
        CLEARCOAT=.03;
        vec2 hair_uv=UV*vec2(panel?28.:127.,5.);
        float strand=sin(hair_uv.x*5.7+1.8*sin(hair_uv.y+hair_uv.x*.07));
        float detail=1.-smoothstep(.09,.63,fwidth(hair_uv.x));
        if(finish_type==1){
            ALBEDO=paint.rgb*(.81+.08*strand*detail);
            ROUGHNESS=.41+.037*strand*detail;
            NORMAL_MAP=vec3(.5+.083*strand*detail,.5,1.);
            RIM=.21;
            RIM_TINT=.72;
        } else {
            ALBEDO=paint.rgb*(.93+.07*oxide.r);
            NORMAL_MAP=vec3(.5+.021*brushed,1.);
            ROUGHNESS=finish_type==2?.52:.74;
        }
    }
    if(contoured){
        // Alpha encodes the finish of each joined shell. Albedo is linear.
        float code = COLOR.a;
        float hem = 1.-smoothstep(.018,.052+aa,min(UV.y,1.-UV.y));
        float polish = hem * smoothstep(.35,.76,oxide.b);
        ALBEDO = mix(COLOR.rgb*(.77+.23*oxide.r),exposed,polish*.24);
        METALLIC = code>.9 ? .39 : .82;
        ROUGHNESS = .24+.17*oxide.g+.12*wear-.08*polish;
        NORMAL_MAP = vec3(.5+.077*brushed,1.);
        CLEARCOAT = .42;
        if(code < .1){
            EMISSION=COLOR.rgb*3.8;
            ALBEDO=COLOR.rgb;
        } else if(code < .35){
            float curl=UV.x*69.+sin(UV.y*7.+UV.x*5.)*.79;
            float fiber=sin(curl)*(1.-smoothstep(.4,2.6,fwidth(curl)));
            ALBEDO=COLOR.rgb*(.72+.11*fiber+.24*UV.y);
            vec2 style=hair_and_eyes();
            vec3 dark=vec3(.18,.135,.21)+vec3(.31,.065,.092)*(1.-UV.y);
            vec3 pink=vec3(1.,.46,.41)+vec3(0.,.21,.23)*UV.y;
            ALBEDO*=mix(mix(vec3(1.),dark,style.x),pink,style.y);
            METALLIC=0.;
            NORMAL_MAP=vec3(.5+.068*fiber,.5,1.);
            ROUGHNESS=.39+.036*fiber;
            RIM=.145;
            RIM_TINT=.52;
            ANISOTROPY=.56;
            ANISOTROPY_FLOW=vec2(1.,0.);
            EMISSION=ALBEDO*vec3(.115,.122,.183);
            CLEARCOAT=.08;
        } else if(code < .45){
            ALBEDO=COLOR.rgb;
            if(local_mm.z< -36.) ALBEDO=portrait(local_mm.xy,COLOR.rgb);
            NORMAL_MAP=vec3(.5,.5,1.);
            METALLIC=0.;
            ROUGHNESS=.72;
            CLEARCOAT=.0;
            RIM=.032;
            EMISSION=ALBEDO*vec3(.25,.22,.235);
        } else if(code < .65){
            METALLIC=.06;
            ROUGHNESS=.61+.15*oxide.g;
            CLEARCOAT=.06;
        } else if(code < .73){
            ROUGHNESS=.14;
            CLEARCOAT=.92;
            CLEARCOAT_ROUGHNESS=.12;
        }
    }
    if(actor_water.x>0.) {
        vec2 plane=UV*metric;
        vec2 down=-vec2((mat3(INV_VIEW_MATRIX)*TANGENT).y,(mat3(INV_VIEW_MATRIX)*BINORMAL).y);
        vec2 coord2=plane*62.;
        vec2 seed=water_hash(floor(coord2));
        vec2 d=fract(coord2)-.21-.58*seed;
        float coverage=actor_water.x*(.68+.32*oxide.r);
        if(contoured && COLOR.a<.65) coverage*=COLOR.a<.35?.53:.34;
        float bead=(1.-smoothstep(.09,.27,length(d)))*smoothstep(seed.x,seed.x+.18,coverage);
        vec2 axis=normalize(down+vec2(.0001));
        vec2 along=vec2(dot(plane,vec2(axis.y,-axis.x)),dot(plane,axis));
        float lane=floor(along.x*41.);
        float stream=sin(lane*11.6+along.y*36.+.8*sin(along.y*48.));
        float head=fract(along.y*4.-TIME*(.37+.17*sin(lane))+sin(lane*92.));
        float width=abs(fract(along.x*41.+stream*.063)-.5);
        float drop=(1.-smoothstep(.015,.12,width))*smoothstep(.74,.98,head)*length(down)*step(.38,sin(lane*5.3));
        drop*=coverage*(.22+.78*actor_water.y);
        ALBEDO*=1.-coverage*(.23+.13*wear);
        NORMAL_MAP.xy+=bead*vec2(d.x,-d.y)*1.54+drop*axis*.28;
        ROUGHNESS=mix(ROUGHNESS,.105,clamp(.79*coverage+.44*drop,.0,1.));
        CLEARCOAT=clamp(CLEARCOAT+coverage*.73+bead+drop,0.,1.);
        CLEARCOAT_ROUGHNESS=.17-.11*max(bead,drop);
    }
}
