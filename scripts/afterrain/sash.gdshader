shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "exposure.gdshaderinc"
uniform sampler2D mill_detail : repeat_enable,filter_linear_mipmap_anisotropic;
varying vec3 wp;
varying vec3 wn;
varying vec2 strip;
varying float depth;

void vertex(){
    depth=VERTEX.z;
    vec3 center=MODEL_MATRIX[3].xyz;
    // At range the narrow gasket on the wall takes over.
    float fraction=1.-smoothstep(26.,33.,length(center-CAMERA_POSITION_WORLD));
    VERTEX.z=mix(-.009,VERTEX.z,fraction);
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
    strip=vec2(UV.x*length(MODEL_MATRIX[0].xyz),UV.y+VERTEX.z)+center.xz+center.yy;
}

#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    if (wall_removed(wp)) discard;
    vec4 tile=texture(mill_detail,strip*1.48);
    float cap=smoothstep(.09,.11,depth);
    float seal=1.-smoothstep(.023,.036,depth);
    float edge=smoothstep(.017,.029,abs(UV.y))*cap;
    float pits=texture(mill_detail,strip*4.38).b;
    float rust=smoothstep(.28,.92,tile.a*.81+.35*(.62-pits)-.36*edge);
    vec3 paint=mix(vec3(.153,.142,.126),vec3(.115,.049,.022)*(.55+.76*pits),rust);
    paint*=mix(.51,1.,cap)*(.41+tile.b);
    paint+=vec3(.165,.158,.139)*edge*(1.-rust);
    paint=mix(paint,vec3(.011,.016,.018),seal);
    vec3 layer=weather_layer(wp,normalize(wn),rust*.45,TIME);
    float nick=edge*smoothstep(.37,.69,pits+.24*tile.b)*(1.-rust);
    float rough=mix(.243-.161*nick,.69,rust);
    paint=mix(paint,vec3(.49,.464,.411),nick*.69);
    rough=mix(rough,.73,seal);
    weather_finish(layer,wp,paint,rough);
    ALBEDO=paint;
    ROUGHNESS=rough;
    METALLIC=.92*(1.-.9*rust)*(1.-seal)*(1.-layer.y);
    SPECULAR=.47;
    CLEARCOAT=(.23+.46*nick)*cap*(1.-rust);
    CLEARCOAT_ROUGHNESS=.16-.119*nick;
}
