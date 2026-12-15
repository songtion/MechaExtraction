shader_type sky;
render_mode disable_fog;
uniform vec3 sun_direction = vec3(.172,.56,.81);
uniform float overcast = 0.;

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
	vec3 storm=mix(vec3(.235,.315,.309),vec3(.695,.826,.795),c);
	vec3 color=mix(storm,vec3(.66,.745,.773),hor*.186);
	float edge=smoothstep(.04,.48,m+detail*.54);
	float lining=smoothstep(.12,.47,m+.13*detail)*smoothstep(-.45,-.14,-m);
	color+=glare*vec3(1.,.962,.725)*(.37+edge*.64+lining*.16);
	color+=pow(max(0.,dot(d,normalize(sun_direction))),213.)*vec3(3.24,2.98,2.38);
	float disc=1.-smoothstep(.0043,.0063,length(d-normalize(sun_direction)));
	color+=disc*vec3(16.,14.,10.);
	color*=1.-.36*smoothstep(.26,.56,d.y)*(1.-edge);
	color=mix(color,vec3(.24,.303,.35)*(.78+.58*c)+.07*glare,overcast*.97);
	COLOR=mix(vec3(.315,.389,.426),color,smoothstep(-.18,.02,d.y));
}
