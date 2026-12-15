shader_type canvas_item;
render_mode unshaded,blend_disabled;
uniform sampler2D scene:hint_screen_texture,repeat_disable,filter_linear_mipmap;
uniform vec2 gap;
uniform vec3 travel = vec3(0.);
uniform bool limestone = false;
uniform bool foundry = false;
uniform float overcast = 0.;
float lum(vec3 c){return dot(c,vec3(.24,.676,.084));}
float dither(vec2 p){ return fract(52.982*fract(dot(p,vec2(.06711056,.00583715)))); }
vec3 print_color(float y){
    // Keep shadow details readable even against a bright patch of sky.
    vec3 c0=vec3(.096,.103,.162);
    vec3 c1=vec3(.219,.227,.306);
    vec3 c2=vec3(.366,.38,.439);
    vec3 c3=vec3(.541,.565,.555);
    vec3 c4=vec3(.667,.711,.671);
    vec3 c5=vec3(.852,.894,.876);
    vec3 c6=vec3(1.,.995,.963);
    return c0+(c1-c0)*clamp(y/.19,0.,1.)+(c2-c1)*clamp((y-.19)/.165,0.,1.)+
        (c3-c2)*clamp((y-.355)/.143,0.,1.)+(c4-c3)*clamp((y-.498)/.152,0.,1.)+
        (c5-c4)*clamp((y-.65)/.181,0.,1.)+(c6-c5)*clamp((y-.831)/.169,0.,1.);
}
void fragment(){
    vec2 uv=SCREEN_UV;
    float lod=max(0.,log2(1./(1080.*SCREEN_PIXEL_SIZE.y)));
    vec3 src=textureLod(scene,uv,0.).rgb;
    // Only expose the periphery during acceleration. The subject, reticle
    // and separately composited HUD keep their full spatial resolution.
    vec2 radial=uv-vec2(.5,.478);
    float rush=travel.z*smoothstep(.198,.595,length(radial*vec2(1.17,1.)));
    if(rush>.007){
        vec2 stroke=(radial*vec2(.035,.053)+travel.xy*vec2(.026,.044))*rush;
        vec3 streak=vec3(0.);
        float jitter=dither(FRAGCOORD.xy);
        for(int i=0;i<8;i++){
            float u=(float(i)+jitter)*.125;
            streak+=textureLod(scene,uv-stroke*u,.75*rush).rgb*(1.5-u);
        }
        src=mix(src,streak/(8.5-jitter),.82*sqrt(rush));
    }
    vec3 avg=textureLod(scene,uv,lod+1.42).rgb;
    vec3 surround=textureLod(scene,uv,lod+4.2).rgb;
    vec3 veil=textureLod(scene,uv,lod+6.38).rgb;
    float orig=lum(src);
    // Avoid re-sharpening resolved silhouettes, cables and subpixel leaves.
    float edge=smoothstep(.041,.179,fwidth(orig));
    float detail=clamp(orig-lum(avg),-.062,.062)*mix(.226,.017,edge);
    float y=clamp(orig+detail+clamp(orig-lum(surround),-.19,.204)*.079,0.,1.);
    float leaves=smoothstep(.027,.16,src.g-src.b)*smoothstep(-.055,.04,src.g-src.r);
    float amber=smoothstep(.061,.225,src.r-src.b)*smoothstep(.014,.103,src.r-src.g);
    float contrast=smoothstep(.07,.48,y);
    vec3 dye=src-orig;
    vec3 col=print_color(y*(1.-leaves*.056));
    float sat=.34+.11*contrast+.32*leaves+.61*amber;
    if (limestone) {
        // Silver shadows, bone-white sun and a quiet olive midtone. Keep
        // hazard paint legible and let warm highlights roll back to white.
        vec3 ink=vec3(.014,.021,.035);
        vec3 paper=vec3(1.,.994,.977);
        float value=mix(y,smoothstep(.03,1.01,y),.50);
        float mid=4.*value*(1.-value);
        float sun=mix(.75,1.,1.-overcast)*smoothstep(.43,.88,y);
        vec3 shade=mix(vec3(-.021,.006,.038),vec3(.038,.013,-.026),sun);
        col=mix(ink,paper,value)+shade*mid;
        sat=.805+.11*contrast+.082*leaves+.09*amber;
        dye+=vec3(.022,.003,-.008)*leaves;
        // Keep chroma in light plaster and roll off saturating highlights.
        float peak=max(src.r,max(src.g,src.b));
        dye*=1.-.12*smoothstep(.79,1.,peak);
    }
    col+=dye*sat*(1.-.54*smoothstep(.66,.92,y));
    if(foundry) {
        col=mix(vec3(.033,.039,.065),vec3(1.,.963,.905),mix(y,smoothstep(.021,1.023,y),.39));
        col+=dye*(.67+.24*amber)+vec3(.026,-.003,.004)*4.*y*(1.-y);
    }
    float sunlit=smoothstep(.58,.89,lum(veil));
    col+=vec3(.032,.031,.025)*sunlit*(1.-col);
    float halo=0.;
    vec2 stepUV=(gap-uv)*.042;
    vec2 cursor=uv+stepUV*dither(FRAGCOORD.xy);
    float source=(1.-smoothstep(.12,.89,length(gap-uv)));
    if(limestone || foundry) source=0.;
    for (int i=0;i<11 && source>0.;i++){
        halo+=smoothstep(.706,.958,lum(textureLod(scene,cursor,lod+2.6).rgb));
        cursor+=stepUV;
    }
    col+=vec3(1.,.965,.795)*halo*.0042*source*(1.-col)*(1.-overcast);
    float radiance=exp(-length((gap-uv)*vec2(1.7,1.))*13.)*sunlit;
    if(!limestone && !foundry) col+=vec3(1.,1.,.857)*radiance*.27*(1.-overcast);
    vec2 v=(uv-.5)*vec2(1.18,1.);
    col*=1.-.089*smoothstep(.148,.699,dot(v,v));
    col+=(dither(FRAGCOORD.xy)-.5)*.004;
    COLOR=vec4(col,1.);
}
