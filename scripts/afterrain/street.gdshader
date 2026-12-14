shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bitumen_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bitumen_orm : repeat_enable, filter_linear_mipmap_anisotropic;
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
	wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment(){
	bool flat_face=abs(wn.y)>.78;
	vec2 p=flat_face ? wp.xz : vec2(abs(wn.x)>abs(wn.z)?wp.z:wp.x,-wp.y);
	float n=noise(p*1.77)*.52+noise(p*4.1)*.31+noise(p*15.)*.17;
	float stroke=noise(p*vec2(21.,6.))*.42+noise(p*vec2(7.,2.))*.58;
	vec3 col=pow(max(COLOR.rgb,vec3(.001)),vec3(1.63));
	float grit=noise(p*66.);
	float pigment=.76+(n-.5)*.53+(stroke-.5)*.19+(grit-.5)*.24;
	bool road = abs(wp.y) < .006 && wn.y > .98;
	ROUGHNESS=.85;
	if(road){
		vec2 uv=p*.203;
		vec2 fractures=p*.141 + vec2(.22,.07);
		vec3 bed=texture(bitumen_orm,fractures).rgb;
		vec2 slope=texture(bitumen_normal,fractures).rg*2.-1.;
		vec3 tar=texture(asphalt,uv).rgb;
		vec3 grit2=texture(asphalt,mat2(vec2(.88,.48),vec2(-.48,.88))*uv*.41).rgb;
		tar=mix(tar,grit2, .14+.28*noise(p*.43));
		float tone=dot(tar,vec3(.24,.66,.1));
		col=mix(col,tar*1.145,.69);
		float wave=noise(p*vec2(.51,.87))*.51+.49*noise(p*.293);
		float low=wave*.65+.18*n+stroke*.12+.05*grit;
		float faded=smoothstep(.365,.515,n*.39+stroke*.23+.19*grit+.19*clamp(tone*3.81,.0,1.));
		// Project the study's painted avenue onto the procedural 76 m grid.
		vec2 grid=mod(p+vec2(494.+38.),76.)-38.;
		bool across=abs(grid.y)<abs(grid.x);
		vec2 route=across ? grid.yx : grid.xy;
		float crossroad=smoothstep(5.,8.,abs(route.y));
		float dist=abs(route.x)-4.35;
		float stripes=1.-smoothstep(.046,.065,abs(dist));
		stripes=max(stripes,(1.-smoothstep(.048,.06,abs(abs(route.x)-.108)))*step(.86,mod(route.y+2.6,3.4)));
		float stop=step(.41,mod(route.x,1.05))*step(abs(abs(route.y)-8.1),1.45)*step(abs(route.x),4.26);
		float highway = 1.-smoothstep(460.,493.,max(abs(p.x),abs(p.y)));
		highway *= smoothstep(112.,137.,length(p));
		float paint=max(stripes*crossroad,stop)*faded*highway*smoothstep(.42,.89,bed.r);
		col=mix(col, vec3(.8,.747,.612),paint*.84);
		float moss=smoothstep(3.35,6.5,abs(route.x)+4.7*(low-.45));
		moss*=1.-smoothstep(6.2,13.,abs(route.x));
		col=mix(col,vec3(.097,.115,.034),moss*.86);

		float level=low*.72+.23*noise(p*.64)+.05*(1.-tone)+.042*(.89-bed.r);
		float water=smoothstep(.509,.537,level)*(1.-moss);
		float wet=smoothstep(.39,.555,level);
		col*=mix(vec3(1.),vec3(.47,.51,.53),wet);
		col*=mix(.16,1.,bed.r);
		vec3 offset=vec3(slope.x,0.,-slope.y)*mix(.81,.33,wet);
		vec2 ripples=ripple(p*.54)+ripple(p*.71+4.3);
		vec3 reflect_normal=vec3(ripples.x*.014,.0,ripples.y*.014+.006*(stroke-.5));
		NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*mix(offset,reflect_normal,water));
		float fresnel=pow(1.-max(0.,dot(NORMAL,VIEW)),4.);
		ROUGHNESS=mix(mix(bed.g,max(.28,bed.g*.59),wet),.113,water);
		AO=mix(bed.r,1.,water);
		AO_LIGHT_AFFECT=.42;
		// Reflect the real street and sky. The camera can travel in any direction.
		METALLIC=0.;
		SPECULAR=.32+.10*water;
		EMISSION=vec3(.065,.071,.089)*water*fresnel + col*.052;
	} else {
		vec2 uv=p*vec2(.2174,.18);
		vec3 masonry=texture(stone,uv).rgb;
		vec3 cast_data=texture(cast_orm,uv).rgb;
		vec2 slope=texture(cast_normal,uv).rg*2.-1.;
		col*=.63+1.33*mix(masonry,vec3(dot(masonry,vec3(.3,.58,.12))),.42);
		float drip=noise(p*vec2(7.5,1.6))*.51+.49*noise(p*vec2(21.,2.3));
		col=mix(col,col*vec3(.56,.52,.47),smoothstep(.38,.78,drip+.36*(n-.5)));
		float base=(1.-smoothstep(.15,2.4,abs(wp.y)))*smoothstep(.23,.68,drip*.52+n*.48);
		col=mix(col,col*vec3(.44,.51,.21),base);
		col*=mix(.23,1.,cast_data.r);
		vec3 tilt=flat_face ? vec3(slope.x,0.,-slope.y) : (abs(wn.x)>abs(wn.z) ? vec3(0.,slope.y,slope.x) : vec3(slope,0.));
		NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*(tilt-wn*dot(tilt,wn))*.83);
		ROUGHNESS=clamp(cast_data.g-base*.14,.47,.98);
		SPECULAR=.32;
		AO=cast_data.r;
		AO_LIGHT_AFFECT=.42;
	}
	ALBEDO=col*pigment;
}




