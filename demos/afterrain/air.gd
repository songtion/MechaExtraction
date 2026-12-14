extends Node3D
## Static sky. Angular cloud silhouettes are independent of camera translation.
## All colours are scene-linear. The parent owns exposure, lighting and fog.
const CLOUDS := """
shader_type sky;
render_mode disable_fog;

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
	vec2 p=vec2(d.x,d.z)*1.23/(max(d.y,0.)+.135);
	float m=fractal(p*1.36+vec2(4.4,13.9));
	float detail=fractal(p*3.4+vec2(m*.38));
	float c=smoothstep(-.23,.37,m+.41*detail);
	float glare=pow(max(0.,dot(d,normalize(vec3(.34,.44,-1)))),9.);
	vec3 storm=mix(vec3(.071,.138,.179),vec3(.399,.472,.486),c);
	vec3 color=mix(storm,vec3(.66,.745,.773),hor*.37);
	float edge=smoothstep(.04,.48,m+detail*.54);
	float lining=smoothstep(.12,.47,m+.13*detail)*smoothstep(-.45,-.14,-m);
	color+=glare*vec3(1.13,.97,.76)*(.073+edge*.74+lining*.48);
	color*=1.-.36*smoothstep(.26,.56,d.y)*(1.-edge);
	COLOR=mix(vec3(.315,.389,.426),color,smoothstep(-.18,.02,d.y));
}
"""
func build() -> void:
	var e: Environment = get_parent().world.environment
	var shader := Shader.new()
	shader.code = CLOUDS
	var material := ShaderMaterial.new()
	material.shader = shader
	var new_sky := Sky.new()
	new_sky.sky_material = material
	e.sky = new_sky
	flight()




# A distant flock is a single draw. Each bird has two articulated wing sections
# per side, moving about a local shoulder and a slower, gliding body.
const FLIGHT="""
shader_type spatial;
render_mode unshaded, cull_disabled;
void vertex(){
	float phase=UV.x;
	float t=TIME+phase*1.83;
	float wing=abs(VERTEX.x);
	float lift=sin(t*6.7+phase)*.86*max(.0,sin(t*1.72)*.78+.41);
	VERTEX.y+=wing*(.26+lift)-max(.0,wing-.25)*(.53+cos(t*6.7)*.42);
	VERTEX.z+=wing*.16;
	VERTEX.y+=.37*sin(t*.83)+.68*sin(t*.29)+mod(19.+TIME*2.63,84.)*.046;
	VERTEX.x+=mod(19.+TIME*2.63,84.)-19.;
	VERTEX+=CUSTOM0.xyz;
}
void fragment(){ALBEDO=vec3(.014,.021,.025);}
"""
const MOTES="""
shader_type spatial;
render_mode cull_disabled, unshaded;
varying float lit;
void vertex(){
	float k=UV.x;
	vec3 p=CUSTOM0.xyz;
	p.x+=sin(k+TIME*.42)*.65;
	p.y+=.52*cos(k+TIME*.49);
	p.z+=.65*sin(k+TIME*.34);
	VERTEX+=p;
	lit=.5+.5*sin(k+TIME*1.37);
}
void fragment(){ALBEDO=vec3(.62,.52,.36)*(.62+lit*.72);}
"""

func flight():
	var random=RandomNumberGenerator.new()
	random.seed=154
	for kind in 2:
		var geo=SurfaceTool.new()
		geo.begin(Mesh.PRIMITIVE_TRIANGLES)
		geo.set_custom_format(0,SurfaceTool.CUSTOM_RGB_FLOAT)
		var mat=ShaderMaterial.new()
		mat.shader=Shader.new()
		mat.shader.code=FLIGHT if kind==0 else MOTES
		for i in (13 if kind==0 else 108):
			var origin=Vector3(random.randf_range(-9.1,3.6),random.randf_range(20.4,24.9),random.randf_range(-59.,-41.))
			var size=random.randf_range(.65,1.14)
			if kind==1:
				origin=Vector3(random.randf_range(-6.5,6.5),random.randf_range(.64,11.74),random.randf_range(-27.,-1.89))
				size=random.randf_range(.007,.017)
			var phase=random.randf()*TAU
			for side in ([-1.,1.] if kind==0 else [1.]):
				var group=[Vector3(-.06,0.,-.16),Vector3(.26,.023,-.14),Vector3(.235,.02,.094),Vector3(.235,.02,.094),Vector3(0.,0.,.16),Vector3(-.06,0.,-.16),Vector3(.26,.023,-.14),Vector3(.58,0.,.11),Vector3(.235,.02,.094)]
				if kind==1:group=[Vector3(-.81,-.21,.17),Vector3(.52,-.73,-.48),Vector3(.67,.78,.14)]
				for p in group:
					geo.set_custom(0,Color(origin.x,origin.y,origin.z))
					geo.set_uv(Vector2(phase,0))
					geo.add_vertex(p*Vector3(side,1.,1.)*size)
		var inst=MeshInstance3D.new()
		inst.mesh=geo.commit()
		inst.material_override=mat
		inst.custom_aabb=AABB(Vector3(-16,-1,-71),Vector3(65,55,75))
		inst.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(inst)
