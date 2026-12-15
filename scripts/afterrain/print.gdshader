shader_type canvas_item;
render_mode unshaded,blend_disabled;
uniform sampler2D scene:hint_screen_texture,repeat_disable,filter_linear_mipmap;
uniform vec2 gap;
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
        vec3 ink=vec3(.031,.043,.048);
        vec3 paper=vec3(1.,.998,.964);
        float value=mix(y,smoothstep(.018,1.05,y),.34);
        col=mix(ink,paper,value);
        col+=vec3(.012,.019,.004)*4.*y*(1.-y);
        sat=.69+.06*contrast+.094*leaves+.16*amber;
        dye+=vec3(.018,.004,-.005)*leaves;
    }
    col+=dye*sat*(1.-.54*smoothstep(.66,.92,y));
    if(foundry) {
        col=mix(vec3(.047,.038,.076),vec3(1.,.949,.887),mix(y,smoothstep(.02,1.,y),.34));
        col+=dye*(.61+.27*amber)+vec3(.035,-.014,.009)*4.*y*(1.-y);
    }
    float sunlit=smoothstep(.58,.89,lum(veil));
    col+=vec3(.044,.046,.043)*sunlit*(1.-col);
    float halo=0.;
    vec2 stepUV=(gap-uv)*.042;
    vec2 cursor=uv+stepUV*dither(FRAGCOORD.xy);
    float source=(1.-smoothstep(.12,.89,length(gap-uv)));
    for (int i=0;i<11 && source>0.;i++){
        halo+=smoothstep(.706,.958,lum(textureLod(scene,cursor,lod+2.6).rgb));
        cursor+=stepUV;
    }
    col+=vec3(.93,.986,.87)*halo*.007*source*(1.-col)*(1.-overcast);
    float radiance=exp(-length((gap-uv)*vec2(1.7,1.))*13.)*sunlit;
    col+=vec3(1.,1.,.857)*radiance*.27*(1.-overcast);
    vec2 v=(uv-.5)*vec2(1.18,1.);
    col*=1.-.089*smoothstep(.148,.699,dot(v,v));
    col+=(dither(FRAGCOORD.xy)-.5)*.004;
    COLOR=vec4(col,1.);
}
