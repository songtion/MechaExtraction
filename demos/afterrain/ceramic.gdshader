shader_type spatial;
render_mode cull_disabled;
uniform sampler2D patina_tex : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool copper = false;
varying vec3 p;
varying vec3 nor;
void vertex(){
	p=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
	nor=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment(){
	vec2 q=vec2(p.x+p.z*.37,-p.y);
	vec3 stain=texture(patina_tex,q*.145).rgb;
	vec3 patina=texture(patina_tex,q*vec2(.208,.123)+vec2(.16,.71)).rgb;
	float wear=smoothstep(.22,.75,stain.g*.72+patina.g*.5);
	vec3 porcelain=mix(vec3(.093,.064,.04),vec3(.69,.641,.525),.22+.78*wear);
	ALBEDO=copper ? COLOR.rgb*(.53+.64*patina.rrg) : porcelain*(.83+.32*patina.g);
	ROUGHNESS=mix(.83,.43,wear);
	METALLIC=copper?.39:.15;
	float grazing=pow(1.-max(.0,dot(NORMAL,VIEW)),3.);
	EMISSION=vec3(.128,.098,.052)*grazing;
}
