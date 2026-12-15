shader_type spatial;
#include "building_mask.gdshaderinc"
varying vec3 wp;
void vertex() {
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
void fragment() {
    if (wp.y>.005 && wall_removed(wp)) discard;
    ALBEDO=COLOR.rgb;
    ROUGHNESS=.9;
}
