shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D scene : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform float strength : hint_range(0.,1.)=1.;
uniform vec2 gap=vec2(.65,.11);
float luma(vec3 c){ return dot(c,vec3(.23,.685,.085)); }
float dither(vec2 p){
	return fract(52.982*fract(dot(p,vec2(.06711056,.00583715))));
}
void fragment(){
	vec2 uv=SCREEN_UV;
	vec3 src=textureLod(scene,uv,0.).rgb;
	float y=luma(src);
	// All radius-dependent operations use 1080p as the reference.
	float lod=clamp(log2(1./(1080.*SCREEN_PIXEL_SIZE.y)),0.,2.);
	vec3 small=textureLod(scene,uv,1.3+lod).rgb;
	vec3 surround=textureLod(scene,uv,4.25+lod).rgb;
	vec3 veil=textureLod(scene,uv,6.18+lod).rgb;
	float fine=clamp(y-luma(small),-.082,.082);
	float local=clamp(y-luma(surround),-.25,.25);
	float lum=clamp(y+fine*.33+local*.143,.0,1.);
	float green=smoothstep(.024,.15,src.g-src.b)*smoothstep(-.065,.013,src.g-src.r);
	lum*=1.-green*.135;
	// A cool graphite toe, neutral stone midtones, and cream-white highlights.
	float v=clamp(lum*1.087-.043,.0,1.);
	float density=mix(v,smoothstep(.0,1.,v),.24);
	vec3 ash=mix(vec3(.057,.069,.076),vec3(.454,.463,.445),density*2.);
	vec3 paper=mix(vec3(.454,.463,.445),vec3(1.012,.989,.915),density*2.-1.);
	vec3 tint=mix(ash,paper,smoothstep(.38,.62,density));
	float amber=smoothstep(.054,.29,src.r-src.b)*smoothstep(.018,.1,src.r-src.g);
	vec3 chroma=(src-y)*mix(.47,.55,green);
	chroma+=amber*(src-y)*.46;
	vec3 col=tint+chroma;
	// Integrate the occluded sky along a projected world direction.
	float ray=0.;
	vec2 path=(gap-uv)*.049;
	vec2 cursor=uv+path*dither(floor(FRAGCOORD.xy));
	for(int i=0;i<13;i++){
		float open_sky=smoothstep(.796,.976,luma(textureLod(scene,cursor,2.63+lod).rgb));
		ray+=open_sky;
		cursor+=path;
	}
	float light=ray*.0115*(1.-smoothstep(.28,.92,length(uv-gap)));
	col+=light*vec3(1.,.924,.733)*(1.-col);
	float sky=smoothstep(.56,.95,luma(veil));
	float scatter=max(0.,luma(surround)-.59)*.089+sky*.075;
	col+=scatter*vec3(1.,.936,.73)*(1.-col*.64);
	vec2 vcoord=(uv-.5)*vec2(1.25,1.);
	float falloff=smoothstep(.173,.661,dot(vcoord,vcoord));
	col*=1.-.216*falloff;
	col+=vec3(.009,.011,.012)*falloff;
	float grain=dither(floor(FRAGCOORD.xy)+floor(TIME*12.)*vec2(3.,17.))-.5;
	col+=grain*.013*(1.-.7*max(0.,y-.4));
	COLOR=vec4(mix(src,col,strength),1.);
}
