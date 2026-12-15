shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D plaster : source_color, repeat_enable, filter_linear_mipmap;
varying vec3 location;
varying flat float seed;
varying flat float layer;
varying vec3 wp;

void vertex(){
    seed=fract(dot(INSTANCE_CUSTOM.xyz,vec3(.75487,.231,.515)));
    layer=UV2.x;
    // Broken lift cord. Vary the height of the whole blind together.
    if (layer>1.5 && layer<3.5) {
        VERTEX.y=.5-(.5-VERTEX.y)*(.24+1.2*seed)+(.5-VERTEX.y)*VERTEX.x*(seed-.55)*.21;
    }
    location=VERTEX;
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    if (length(MODEL_MATRIX[3].xyz-CAMERA_POSITION_WORLD)>35.) VERTEX=vec3(0.);
}

#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    if (wall_removed(wp)) discard;
    vec2 p=UV+seed;
    vec3 grit=texture(plaster,p*vec2(1.4,.83)).rgb;
    float reveal=1.-smoothstep(.28,.47,abs(location.x));
    float open=reveal*(1.-smoothstep(.32,.52,abs(location.y)));
    vec3 color=mix(vec3(.082,.108,.113),vec3(.21,.175,.125),seed);
    color*=.46+grit*2.1;
    if(layer<.5) {
        vec2 panel=fract(UV*vec2(5.,2.)+seed);
        color*=.82+.18*smoothstep(.01,.024,min(panel.x,panel.y));
        color*=.24+.37*open;
    } else if(layer<1.5) {
        color*=.23+.5*smoothstep(-.44,.0,location.z);
    } else if(layer<2.5) {
        color=vec3(.38,.34,.26)*(.39+.61*grit.r)*(.43+.57*(1.-UV.y));
    } else {
        color=vec3(.024,.027,.024);
    }
    ALBEDO=color*(layer<1.5?.16:.29);
    SPECULAR=layer==4.?.42:.16;
    AO=.54+.46*open;
    ROUGHNESS=layer>=2.?.44:.92;
    METALLIC=layer==4.?.77:0.;
    EMISSION=color*(.031+.069*open);
}
