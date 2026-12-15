shader_type spatial;
#include "damage.gdshaderinc"
#include "building_mask.gdshaderinc"
render_mode diffuse_burley, specular_schlick_ggx;
#include "irradiance.gdshaderinc"
#include "relief.gdshaderinc"
#include "exposure.gdshaderinc"
uniform sampler2D ground_contacts : hint_default_black, filter_linear, repeat_disable;
uniform sampler2D bitumen_relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
#include "micro.gdshaderinc"
uniform sampler2D mortar_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bitumen_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bitumen_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D road_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D road_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_orm : repeat_enable, filter_linear_mipmap_anisotropic;
varying vec3 wp;
varying vec3 wn;
varying vec2 surface_uv;
// Pixel coverage of a repeated mark, including the two edges of a dash.
float marking(float x,float period,float width) {
	float half_pixel=clamp(.5*fwidth(x),.006,.5*period);
	float d=abs(mod(x,period)-.5*period);
	float stripe=1.-smoothstep(.5*width-half_pixel,.5*width+half_pixel,d);
	return mix(stripe,width/period,smoothstep(.18*period,.5*period,half_pixel));
}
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
    // Move vertical backing faces only. Do not move the roof or floor.
    if (INSTANCE_CUSTOM.a<1.5 && INSTANCE_CUSTOM.r>.5 && abs(NORMAL.y)<.1)
        VERTEX-=NORMAL*(.73/length(mat3(MODEL_MATRIX)*NORMAL));
	wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
	wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
	// Use the undeformed metric coordinates for moving masonry. Light,
	// wetness, shadows and contact masks still use the true world pose.
	vec3 texpos=wp;
	vec3 axis=wn;
	if (INSTANCE_CUSTOM.a>1.5) {
		vec3 extent=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
		texpos=INSTANCE_CUSTOM.xyz+VERTEX*extent;
		axis=NORMAL;
	}
	surface_uv=abs(axis.y)>.78 ? texpos.xz : vec2(abs(axis.x)>abs(axis.z)?texpos.z:texpos.x,-texpos.y);
}
void fragment(){
	bool flat_face=abs(wn.y)>.78;
	vec2 p=surface_uv;
	float n=noise(p*1.77)*.52+noise(p*4.1)*.31+noise(p*15.)*.17;
	float stroke=noise(p*vec2(21.,6.))*.42+noise(p*vec2(7.,2.))*.58;
	vec3 col=pow(max(COLOR.rgb,vec3(.001)),vec3(1.63));
	float grit=noise(p*66.);
	float pigment=.76+(n-.5)*.53+(stroke-.5)*.19+(grit-.5)*.24;
	bool road = abs(wp.y) < .006 && wn.y > .98;
	if (!road && wp.y>.005 && wall_removed(wp)) discard;
	if(road && damaged) {
		vec3 axis;
		vec4 hit=breach_at(wp,4,axis);
		if(excavated(hit,axis)) discard;
	}
	vec3 eye=mat3(INV_VIEW_MATRIX)*VIEW;
	float distance_m=length(VERTEX);
	ROUGHNESS=.85;
	vec3 reflected=vec3(0.);
	vec3 layer=vec3(0.);
	if(road){
		vec2 bed_uv=p*.141 + vec2(.22,.07);
		vec2 fractures=relief_uv(bitumen_relief,bed_uv,eye.xz*.141*.054,eye.y,distance_m);
		vec2 uv=(p+(fractures-bed_uv)/.141)*.203;
		vec3 inset=textureGrad(bitumen_relief,fractures,dFdx(bed_uv),dFdy(bed_uv)).rgb;
		float crevice=smoothstep(.16,.71,inset.r);
		float shoulder=smoothstep(.103,.245,inset.r)*(1.-crevice);
		layer=weather_layer(wp,wn,crevice,TIME);
		vec3 bed=textureGrad(bitumen_orm,fractures,dFdx(bed_uv),dFdy(bed_uv)).rgb;
		vec2 slope=textureGrad(bitumen_normal,fractures,dFdx(bed_uv),dFdy(bed_uv)).rg*2.-1.;
		vec3 tar=texture(asphalt,uv).rgb;
		vec3 grain=texture(road_orm,uv).rgb;
		slope+=(texture(road_normal,uv).rg*2.-1.)*.61;
		bed.r*=grain.r*(1.-.36*crevice);
		bed.g=mix(bed.g,grain.g,.36);
		vec3 grit2=texture(asphalt,mat2(vec2(.88,.48),vec2(-.48,.88))*uv*.41).rgb;
		tar=mix(tar,grit2, .14+.28*noise(p*.43));
		float tone=dot(tar,vec3(.24,.66,.1));
		col=mix(col,tar*1.145,.69);
		col*=.73+.52*inset.g+(.038+.15*grit)*shoulder;
		col*=mix(vec3(1.),vec3(.69,.65,.57),crevice*inset.b);
		float wave=noise(p*vec2(.51,.87))*.51+.49*noise(p*.293);
		float low=wave*.65+.18*n+stroke*.12+.05*grit;
		float faded=smoothstep(.365,.515,n*.39+stroke*.23+.19*grit+.19*clamp(tone*3.81,.0,1.));
		// Project the study's painted avenue onto the procedural 76 m grid.
		vec2 grid=mod(p+vec2(494.+38.),76.)-38.;
		bool across=abs(grid.y)<abs(grid.x);
		vec2 route=across ? grid.yx : grid.xy;
		float crossroad=smoothstep(5.,8.,abs(route.y));
		float dist=abs(route.x)-4.35;
		// Integrate narrow lane lines over the pixel footprint at grazing angles.
		float footprint=clamp(fwidth(route.x)*.5,.009,.28);
		float paint_coverage=min(1.,.056/footprint);
		float stripes=1.-smoothstep(.056-footprint,.056+footprint,abs(dist));
		float dash=marking(route.y+2.17,3.4,2.54);
		stripes=max(stripes,(1.-smoothstep(.054-footprint,.054+footprint,abs(abs(route.x)-.108)))*dash)*paint_coverage;
		float line_end=max(.01,.5*fwidth(route.y));
		float stop=marking(route.x-.205,1.05,.64)*(1.-smoothstep(1.45-line_end,1.45+line_end,abs(abs(route.y)-8.1)));
		stop*=1.-smoothstep(4.26-footprint,4.26+footprint,abs(route.x));
		float highway = 1.-smoothstep(460.,493.,max(abs(p.x),abs(p.y)));
		highway *= smoothstep(112.,137.,length(p));
		float paint=max(stripes*crossroad,stop)*faded*highway*smoothstep(.42,.89,bed.r);
		col=mix(col, vec3(.8,.747,.612),paint*.84);
		float moss=smoothstep(3.35,6.5,abs(route.x)+4.7*(low-.45));
		moss*=1.-smoothstep(6.2,13.,abs(route.x));
		col=mix(col,vec3(.097,.115,.034),moss*.86);

		float level=low*.72+.23*noise(p*.64)+.05*(1.-tone)+.042*(.89-bed.r);
		// The film fills fissures before it covers raised aggregate or paint.
		float basin=level+.072*layer.x+.029*(.5-inset.g)+.026*(.57-grain.r)-.028*paint;
		float lip=clamp(fwidth(basin),.008,.041);
		float water=smoothstep(.552-lip,.56+lip,basin)*(1.-moss);
		float wet=smoothstep(.438,.575,level+.09*(inset.b-.5)+.11*crevice+.065*layer.x);
		water=max(water,crevice*wet*.63)*(1.-layer.y);
		col*=mix(vec3(1.),vec3(.47,.51,.53),wet);
		col*=mix(.16,1.,bed.r);
		grain_finish(gravel_detail,uv*2.34,distance_m,(1.-.66*water)*(1.-.46*paint),false,slope,col,bed.g);
		vec3 offset=vec3(slope.x,0.,-slope.y)*mix(.81,.33,wet);
		vec2 ripples=(ripple(p*.54)+ripple(p*.71+4.3))*climate.x*open_air(wp,wn);
		if(climate.x>.0 && distance_m<28.) {
			ripples+=climate.x*open_air(wp,wn)*(ripple(p*1.74)*3.6+ripple(p*2.62+4.3)*2.);
			ripples+=layer.z*vec2(.47,1.27)*sin(p.y*48.-TIME*8.+n*6.);
		}
		float meniscus=4.*water*(1.-water);
		vec2 wrinkle=vec2(stroke-.5,wave-.5)*.021+mix(.009,.054,meniscus)*slope;
		vec3 reflect_normal=vec3(ripples.x*.014+wrinkle.x,.0,ripples.y*.014+wrinkle.y);
		NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*mix(offset,reflect_normal,water));
		float variance=dot(fwidth(NORMAL),fwidth(NORMAL));
		float film_rough=.075+.044*grain.g+.085*meniscus;
		float microsurface=mix(mix(max(.55,bed.g),max(.34,bed.g*.71),wet),film_rough,water);
		ROUGHNESS=sqrt(min(1.,microsurface*microsurface+min(.082,.18*variance)));
		AO=mix(bed.r,1.,water);
		AO_LIGHT_AFFECT=.42;
		// Reflect the real street and sky. The camera can travel in any direction.
		METALLIC=0.;
		SPECULAR=.31+.055*water;
		reflected=col*.038*(1.-water);
	} else {
		vec2 rate=vec2(.2174,.18);
		vec2 uv=relief_uv(cast_relief,p*rate,surface_eye(eye,wn)*rate*.041,dot(wn,eye),distance_m);
		vec3 crust=textureGrad(cast_relief,uv,dFdx(p*rate),dFdy(p*rate)).rgb;
		layer=weather_layer(wp,wn,crust.r,TIME);
		vec3 masonry=texture(stone,uv).rgb;
		vec3 cast_data=texture(cast_orm,uv).rgb;
		vec2 slope=texture(cast_normal,uv).rg*2.-1.;
		vec3 pore=texture(wall_orm,uv).rgb;
		slope+=(texture(wall_normal,uv).rg*2.-1.)*.54;
		cast_data.r*=pore.r*(1.-.42*smoothstep(.24,.66,crust.r));
		col*=.79+.41*crust.g;
		cast_data.g=mix(cast_data.g,pore.g,.35);
		col*=.63+1.33*mix(masonry,vec3(dot(masonry,vec3(.3,.58,.12))),.42);
		float drip=noise(p*vec2(7.5,1.6))*.51+.49*noise(p*vec2(21.,2.3));
		col=mix(col,col*vec3(.56,.52,.47),smoothstep(.38,.78,drip+.36*(n-.5)));
		float base=(1.-smoothstep(.15,2.4,abs(wp.y)))*smoothstep(.23,.68,drip*.52+n*.48);
		col=mix(col,col*vec3(.44,.51,.21),base*smoothstep(.18,.59,crust.b));
		col*=mix(.23,1.,cast_data.r);
		grain_finish(mortar_detail,uv/rate*.53,distance_m,1.,false,slope,col,cast_data.g);
		vec3 tilt=flat_face ? vec3(slope.x,0.,-slope.y) : (abs(wn.x)>abs(wn.z) ? vec3(0.,slope.y,slope.x) : vec3(slope,0.));
		NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*(tilt-wn*dot(tilt,wn))*.83);
		ROUGHNESS=clamp(cast_data.g-base*.14,.47,.98);
		SPECULAR=.32;
		AO=cast_data.r;
		AO_LIGHT_AFFECT=.42;
	}
	ALBEDO=col*pigment;
	weather_finish(layer,wp,ALBEDO,ROUGHNESS);
	if(layer.y>0.) {
		vec3 powder=wn+vec3(.07*(n-.5),0.,.074*(grit-.5));
		NORMAL=normalize(mix(NORMAL,mat3(VIEW_MATRIX)*powder,layer.y*.91));
		AO=mix(AO,1.,layer.y*.75);
		reflected*=1.-layer.y;
	}
	// Static contact survives occlusion of the foot of the object in screen space.
	// Match the short clutter draw distance. Do not imprint the floor on moving slabs.
	if (road && distance_m<49.) {
		float contact=texture(ground_contacts,wp.xz/1024.+.5).r*(1.-smoothstep(31.,49.,distance_m));
		AO*=1.-.85*contact;
		AO_LIGHT_AFFECT=mix(.42,.65,contact);
		ALBEDO*=1.-.31*contact;
		SPECULAR*=1.-.69*contact;
		reflected*=1.-contact;
	}
	EMISSION=reflected + ALBEDO*rain_indirect(wp,wn)*AO;
}




