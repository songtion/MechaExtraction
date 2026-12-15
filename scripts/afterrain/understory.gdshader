shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
#include "exposure.gdshaderinc"
#include "wind.gdshaderinc"

varying vec3 leaf_normal;
varying vec3 wp;
varying float fern;

void vertex() {
    vec3 root=MODEL_MATRIX[3].xyz;
    float age=INSTANCE_CUSTOM.g;
    fern=INSTANCE_CUSTOM.a;
    float phase=INSTANCE_CUSTOM.r*6.2832;
    float tip=UV2.x;
    float travel=distance(CAMERA_POSITION_WORLD,root);
    // Collapse a whole tuft down to the existing meadow before its cell sleeps.
    float near_weight=1.-smoothstep(9.,16.,travel);
    vec3 pos=mat3(MODEL_MATRIX)*VERTEX;
    float sway=tip*tip*(.055+.043*climate.x)*(.67+.52*INSTANCE_CUSTOM.b);
    vec2 air=city_wind(root,TIME-.42*tip);
    float ripple=sin(TIME*4.37+phase+UV2.y*13.-tip*.73);
    vec2 bend=air*sway+vec2(-.3,1.)*ripple*sway*.31;
    pos.xz+=bend;
    pos.y-=length(bend)*(.23+.59*climate.w);
    wp=root+pos*near_weight;
    VERTEX*=near_weight;
    // Undo the instance rotation and nonuniform scale for a world-space gust.
    vec3 shift=vec3(bend.x,-length(bend)*(.23+.59*climate.w),bend.y);
    VERTEX+=transpose(MODEL_NORMAL_MATRIX)*shift*near_weight;
    leaf_normal=normalize(MODEL_NORMAL_MATRIX*NORMAL+vec3(bend.x,.16,bend.y));
    float old=smoothstep(.44,.99,age+.33*UV2.y)*(.76-.46*fern);
    COLOR.rgb*=mix(vec3(.84,1.,.96),vec3(1.53,.79,.62),old)*(.68+.56*INSTANCE_CUSTOM.b);
}

void fragment() {
    float midrib=1.-smoothstep(.0,max(.081,fwidth(UV.x)),abs(UV.x-.5));
    float edge=abs(2.*UV.x-1.);
    float veins=sin(37.*UV.y-2.6*edge)*(1.-smoothstep(.06,.18,fwidth(UV.y)));
    vec3 pigment=COLOR.rgb*(.87+.17*midrib+.078*veins*fern+.13*edge);
    vec3 n=normalize(leaf_normal);
    vec3 coat=weather_layer(wp,n,.18,TIME);
    coat.y*=smoothstep(.08,.64,UV2.x);
    NORMAL=mat3(VIEW_MATRIX)*n;
    ALBEDO=pigment;
    ROUGHNESS=.69-.14*fern+.12*edge;
    weather_finish(coat,wp,ALBEDO,ROUGHNESS);
    float height=smoothstep(.0,.91,UV2.x);
    float thin=(.52+.48*height)*(1.-.47*midrib);
    BACKLIGHT=pigment*vec3(1.04,.93,.51)*thin*(1.-coat.y);
    SPECULAR=.19+.08*coat.x;
    AO=.34+.66*height;
    AO_LIGHT_AFFECT=.24;
}
