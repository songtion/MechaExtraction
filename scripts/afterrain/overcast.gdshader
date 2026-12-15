shader_type sky;
render_mode disable_fog;
uniform vec3 sun_direction = vec3(.172,.56,.81);
uniform float overcast = 0.;
uniform bool cloud_sea = false;

float seed2(vec2 v) {
	vec3 a = fract(v.xyx * vec3(.1031, .11369, .13787));
	a += dot(a, a.yzx + 19.19);
	return fract((a.x + a.y) * a.z);
}

float breeze(vec2 p) {
	vec2 i = floor(p);
	vec2 t = fract(p);
	t = t*t*(3.0-2.0*t);
	return mix(mix(seed2(i),seed2(i+vec2(1,0)),t.x),
		mix(seed2(i+vec2(0,1)),seed2(i+vec2(1,1)),t.x),t.y)-.5;
}

float fractal(vec2 p){
	float s=0.,am=.6;
	for(int i=0;i<6;i++){
		s+=am*breeze(p);
		p=mat2(vec2(1.667,1.24),vec2(-1.24,1.667))*p+vec2(41.,34.);
		am*=.55;
	}
	return s;
}
void sky(){
	vec3 d=normalize(EYEDIR);
	float hor=1.-smoothstep(.02,.54,d.y);
	vec2 p=vec2(d.x,d.z)*.866/(max(d.y,0.)+.135);
	float m=fractal(p*1.36+vec2(4.4,13.9));
	float detail=fractal(p*3.4+vec2(m*.38));
	float c=smoothstep(-.23,.37,m+.286*detail);
	float glare=pow(max(0.,dot(d,normalize(sun_direction))),9.);
	// A cooler sky in open shade and a bright aerosol band toward the horizon.
	vec3 clear=mix(vec3(.132,.274,.396),vec3(.48,.64,.688),pow(hor,1.6));
	float billow=smoothstep(.11,.86,c+.21*detail);
	vec3 cloud=mix(vec3(.325,.395,.435),vec3(.894,.936,.979),billow);
	vec3 color=mix(clear,cloud,smoothstep(.18,.69,c)*.92);
	float edge=smoothstep(.04,.48,m+detail*.54);
	float lining=smoothstep(.12,.47,m+.13*detail)*smoothstep(-.45,-.14,-m);
	color+=glare*vec3(1.,.962,.725)*(.165+edge*.35+lining*.255);
	color+=pow(max(0.,dot(d,normalize(sun_direction))),213.)*vec3(2.78,2.35,1.63);
	float disc=1.-smoothstep(.0043,.0063,length(d-normalize(sun_direction)));
	color+=disc*vec3(16.,14.,10.);
	color*=1.-.36*smoothstep(.26,.56,d.y)*(1.-edge);
	color=mix(color,vec3(.24,.303,.35)*(.78+.58*c)+.07*glare,overcast*.97);
	if (cloud_sea && d.y<.11) {
		vec2 bank=d.xz/(.155+max(0.,-d.y));
		float roll=fractal(bank*1.4+vec2(9.,5.));
		float crest=fractal(bank*4.5+.85*roll);
		vec3 mist=mix(vec3(.274,.409,.623),vec3(1.26,1.17,.95),smoothstep(-.4,.31,roll+.25*crest));
		color=mix(mist*(1.-.32*overcast),color,smoothstep(-.17,.11,d.y));
	}
	COLOR=cloud_sea?color:mix(vec3(.315,.389,.426),color,smoothstep(-.18,.02,d.y));
}
