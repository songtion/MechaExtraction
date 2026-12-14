shader_type spatial;
render_mode cull_disabled, diffuse_lambert;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 wp;
varying vec3 wn;
float hash(vec2 p) {
	vec3 q=fract(p.xyx*vec3(.1031,.1030,.0973));
	q+=dot(q,q.yzx+33.33);
	return fract((q.x+q.y)*q.z);
}
float noise(vec2 x){
	vec2 i=floor(x), f=fract(x);
	f=f*f*(3.-2.*f);
	return mix(mix(hash(i),hash(i+vec2(1.,0.)),f.x),mix(hash(i+vec2(0.,1.)),hash(i+1.),f.x),f.y);
}
vec2 ripple(vec2 p) {
	vec2 id=floor(p);
	vec2 d=fract(p)-.18-.64*vec2(hash(id),hash(id+vec2(9.,17.)));
	float t=fract(TIME*.55+hash(id-vec2(7.)));
	float ring=length(d)-t*.33;
	return normalize(d+.0001)*cos(ring*170.)*(1.-smoothstep(.012,.063,abs(ring)))*(1.-t)*smoothstep(.0,.13,t);
}
void vertex(){
	wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
	wn=MODEL_NORMAL_MATRIX*NORMAL;
}
void fragment(){
	vec2 p=abs(wn.y)>.78 ? wp.xz : vec2(wp.x*.87+wp.z,wp.y);
	float n=noise(p*1.77)*.52+noise(p*4.1)*.31+noise(p*15.)*.17;
	float stroke=noise(p*vec2(21.,6.))*.42+noise(p*vec2(7.,2.))*.58;
	vec3 col=COLOR.rgb;
	float grit=noise(p*66.)*.62+noise(p*151.)*.38;
	float pigment=.69+(n-.5)*.73+(stroke-.5)*.31+(grit-.5)*.49;
	bool road=wp.y<.001 && abs(wn.y)>.78;
	ROUGHNESS=.85;
	if(road){
		vec2 uv=p*vec2(.203,.203);
		vec3 tar=texture(asphalt,uv).rgb;
		vec3 grit2=texture(asphalt,mat2(vec2(.88,.48),vec2(-.48,.88))*uv*.41).rgb;
		tar=mix(tar,grit2, .14+.28*noise(p*.43));
		float tone=dot(tar,vec3(.24,.66,.1));
		col=mix(col,tar*1.145,.69);
		float wave=noise(p*vec2(.51,.87))*.51+.49*noise(p*.293);
		float low=wave*.65+.18*n+stroke*.12+.05*grit;
		float faded=smoothstep(.365,.515,n*.39+stroke*.23+.19*grit+.19*clamp(tone*3.81,.0,1.));
		float dist=abs(p.x)-3.51;
		float stripes=1.-smoothstep(.042,.05,abs(dist));
		stripes=max(stripes,(1.-smoothstep(.052,.054,abs(abs(p.x-.44)-.102)))*step(.86,mod(p.y+2.6,3.4)));
		float stop=step(.41,mod(p.x,1.05))*step(abs(p.y+13.),1.43)*step(abs(p.x),3.43);
		col=mix(col, vec3(.8,.747,.612),max(stripes,stop)*faded*.88);
		float moss=smoothstep(1.46,3.94,abs(p.x)+4.74*(low-.45));
		col=mix(col,vec3(.097,.115,.034),moss*.89);
		float level=low*.72+.23*noise(p*.64)+.05*(1.-tone);
		float water=smoothstep(.552,.563,level)*(1.-moss);
		float wet=smoothstep(.39,.555,level);
		col*=mix(vec3(1.),vec3(.47,.51,.53),wet);
		vec3 offset=vec3(tone-texture(asphalt,uv+vec2(.0012,0.)).g,0.,tone-texture(asphalt,uv+vec2(0.,.0012)).g);
		vec2 ripples=ripple(p*.54)+ripple(p*.71+4.3);
		vec3 reflect_normal=vec3(ripples.x*.014,.0,ripples.y*.014+.006*(stroke-.5));
		NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*mix(clamp(offset*.84,vec3(-.15),vec3(.15)),reflect_normal,water));
		float fresnel=pow(1.-max(0.,dot(NORMAL,VIEW)),4.);
		ROUGHNESS=mix(mix(.88,.57,wet),.081,water);
		// Broken reflections from the far side of the avenue, outside the SSR frame.
		vec3 ray=mat3(INV_VIEW_MATRIX)*reflect(-VIEW,NORMAL);
		vec3 hit=wp+ray*max(.01,(-64.-wp.z)/min(-.001,ray.z));
		vec2 m=hit.xy-vec2(12.,18.)+vec2(stroke-.5,grit-.5)*1.08;
		float belt=(1.-smoothstep(13.,18.,abs(m.x)))*(1.-smoothstep(.52,1.79,abs(m.y)));
		float head=1.-smoothstep(2.1,2.64,length(m-vec2(0.,1.96)));
		float body=(1.-smoothstep(1.74,3.7,abs(m.x)))*(1.-smoothstep(-.77,.52,m.y));
		float broken=1.-smoothstep(9.,15.,hit.y+hit.x*.48+noise(hit.xy*.89)*1.13);
		float shadow=clamp(head+belt+body+broken,.0,1.);
		METALLIC=water*mix(.18,.49,shadow);
		
		SPECULAR=(.33+.152*water)*(1.-.41*shadow*water);
		EMISSION=vec3(.029,.039,.043)*water*fresnel*(1.-shadow);
		EMISSION+=vec3(.65,.29,.051)*water*(1.-smoothstep(.15,1.02,length((m+vec2(0.,2.5))*vec2(1.,.65))));
		float d=length((wp.xz-vec2(0.,-.025))*vec2(1.45,1.14));
		pigment*=1.-.49*(1.-smoothstep(.034,.47,d));
	} else {
		vec3 masonry=texture(stone,p*vec2(.23,-.24)).rgb;
		col*=.53+1.66*masonry;
		float drip=noise(p*vec2(7.5,.65))*.51+.49*noise(p*vec2(21.,1.1));
		col=mix(col,col*vec3(.48,.34,.22),smoothstep(.38,.78,drip+.36*(n-.5)));
	}
	ALBEDO=col*pigment;
}
