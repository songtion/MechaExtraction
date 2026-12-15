shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
#include "wind.gdshaderinc"
#include "exposure.gdshaderinc"
varying vec3 world;
varying vec2 life;
void vertex() {
    vec3 root=MODEL_MATRIX[3].xyz;
    float extent=length(MODEL_MATRIX[0].xyz);
    float reach=VERTEX.y;
    float distance_m=distance(root,CAMERA_POSITION_WORLD);
    float nearby=1.-smoothstep(19.,32.,distance_m);
    float phase=dot(root,vec3(.74,.43,1.11))+INSTANCE_CUSTOM.z;
    float beat=sin(5.37*TIME+phase+UV.y*.69);
    VERTEX.z*=extent;
    VERTEX.z+=reach*extent*(.065*beat+.051*sin(phase+reach));
    VERTEX*=nearby;
    vec2 air=city_wind(root,TIME-.26);
    vec3 sway=vec3(air.x,-.094*climate.w*reach,air.y)*(.12+.064*climate.x)*(1.+reach*.53);
    VERTEX+=inverse(mat3(MODEL_MATRIX))*sway;
    world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    life=INSTANCE_CUSTOM.xy;
}
void fragment() {
    float leaf=COLOR.g;
    float x=abs(UV.x-.5);
    float px=max(.001,fwidth(UV.x));
    float rib=1.-smoothstep(.0,max(.029,px),x);
    // Teeth disappear before they become isolated, shimmering pixels.
    float tooth=abs(fract(UV.y*17.7+COLOR.b*3.+.31*UV.x)-.5);
    float detail=1.-smoothstep(.012,.12,px);
    if(leaf>.5 && x>.5-detail*(.083*tooth+.017*sin(24.*UV.y+COLOR.b))) discard;
    float side=abs(fract(7.*UV.y-2.6*x+.28*x*x+.55*COLOR.b)-.5);
    float vein=(1.-smoothstep(.01,.12,side))*(1.-smoothstep(.03,.21,fwidth(UV.y)));
    float pigment=clamp(.98*life.x+.19*COLOR.b+.19*UV.y,0.,1.);
    vec3 green=mix(vec3(.014,.046,.019),vec3(.275,.404,.062),pigment);
    green*=mix(vec3(.77,.99,1.),vec3(1.32,.83,.54),smoothstep(.31,.91,life.y));
    green*=COLOR.r*(.86+.34*rib+.17*vein+.22*x);
    green*=mix(vec3(1.),vec3(.84,1.,.89),life.y);
    green*=1.+.12*detail*sin(29.*UV.y+14.*x+3.1*life.x)*cos(18.*UV.y-31.*x);
    EMISSION=green*leaf*.052;
    ALBEDO=mix(vec3(.069,.04,.017),green,leaf);
    // Back faces share the same central vein and transmit warm direct light.
    vec3 n=normalize(NORMAL);
    vec3 coat=weather_layer(world,mat3(INV_VIEW_MATRIX)*n,.17,TIME);
    ROUGHNESS=.51+.18*COLOR.b+.06*rib;
    weather_finish(coat,world,ALBEDO,ROUGHNESS);
    BACKLIGHT=leaf*green*vec3(.96,.84,.44)*(1.-.44*rib)*(1.-coat.y);
    AO=.6+.4*pigment;
    SPECULAR=.24+.09*coat.x;
}
