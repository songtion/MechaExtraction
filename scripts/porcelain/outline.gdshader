shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scripts/porcelain/color.gdshaderinc"

// Resolve only visible character pixels. Depth discontinuities and changes of
// paint stand in for the Viewer's separate part/shell attachment.
uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D paper : hint_screen_texture, filter_nearest, repeat_disable;
uniform sampler2D normals : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform int surface_kind = 0;
uniform vec3 ink;
uniform vec3 dark_ink;
uniform float width = 1.0;

float distance_at(vec2 uv, mat4 inv_proj) {
    float d = textureLod(depths,uv,0.).r;
    return -(inv_proj[2].z*d+inv_proj[3].z)/max(1.e-6,inv_proj[2].w*d+inv_proj[3].w);
}

void fragment() {
    float z = distance_at(SCREEN_UV,INV_PROJECTION_MATRIX);
    vec2 px = 1./VIEWPORT_SIZE;
    float world_pixel = 2.*px.y*abs(INV_PROJECTION_MATRIX[1].y)*mix(z,1.,PROJECTION_MATRIX[3].w);
    float strength = 0.;
    vec3 c = display_rgb(textureLod(paper,SCREEN_UV,0.).rgb);
    vec3 n = textureLod(normals,SCREEN_UV,0.).rgb;
    for (int i = 0; i < 4; i++) {
        vec2 axis = i<2 ? vec2(1.,0.) : vec2(0.,1.);
        vec2 uv = SCREEN_UV + px*axis*(i%2==0 ? 1. : -1.);
        float gap = distance_at(uv,INV_PROJECTION_MATRIX)-z;
        float seam = smoothstep(max(.003,2.*world_pixel),max(.012,5.*world_pixel),gap);
        if (surface_kind == 0) {
            vec3 other = display_rgb(textureLod(paper,uv,0.).rgb);
            vec3 delta = textureLod(normals,uv,0.).rgb-n;
            seam = max(seam,.63*smoothstep(.23,.48,length(c-other)));
            seam = max(seam,.68*smoothstep(.22,.52,length(delta)));
        }
        strength = max(strength,seam);
    }
    vec3 stroke = vec3(.316,.133,.153);
    if (surface_kind == 0) {
        float warm = smoothstep(.025,.18,c.r-c.b);
        vec3 pigment = mix(vec3(.152,.133,.222),vec3(.25,.106,.145),warm);
        stroke = min(c*vec3(.30,.235,.34),pigment+c*.057);
    } else if (surface_kind == 1) {
        stroke = c*mix(ink,dark_ink,1.-step(.35,c.g));
    }
    ALBEDO = linear_rgb(stroke);
    // Reduce the weight of a one-pixel stroke when zoomed out or on an icon.
    float density = 1./max(.0001,world_pixel);
    ALPHA = strength*width*smoothstep(24.,150.,density)*mix(.77,1.,smoothstep(300.,940.,density));
}
