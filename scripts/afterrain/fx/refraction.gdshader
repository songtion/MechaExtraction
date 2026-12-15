shader_type spatial;
render_mode skip_vertex_transform, cull_disabled, unshaded, blend_mix, depth_draw_never, fog_disabled;
#include "cards.gdshaderinc"

uniform sampler2D flow_tile : filter_linear_mipmap, repeat_enable;
uniform sampler2D opaque_scene : hint_screen_texture, filter_linear, repeat_disable;

void fragment() {
    float t=clamp(packet.x/max(packet.y,.01),0.,1.);
    vec2 q=UV*2.-1.;
    float radius=length(q);
    float phase=fract(packet.w);
    float envelope=(1.-smoothstep(.74,1.,radius))*(1.-smoothstep(.08,1.,t));
    vec2 shift=vec2(0.);
    if(packet.w<7.) {
        // Signed compression and rarefaction bands travel with the front.
        float d=(radius-.72)*13.;
        float wave=d*exp(-d*d*.86);
        shift=q/max(.02,radius)*wave*21.;
    } else {
        // Two advected scales create an upward, rapidly cooling heat plume.
        vec2 p=q*vec2(.23,.128)+phase+vec2(.036,.39)*t;
        vec2 flow=vec2(texture(flow_tile,p).r,texture(flow_tile,p+.416).r)-.5;
        shift=(flow+vec2(0.,.07))*13.;
        envelope*=1.-smoothstep(.08,.88,radius);
    }
    vec2 pixel=1./VIEWPORT_SIZE;
    float fade=soft_edge(SCREEN_UV,VERTEX.z,INV_PROJECTION_MATRIX);
    vec2 warp=shift*(pixel*clamp(8./max(.25,-VERTEX.z),.25,1.35))*envelope;
    vec2 uv=clamp(SCREEN_UV+warp,pixel,1.-pixel);
    // A displaced sample that would pull a nearer actor into the wave is rejected.
    float visible=soft_edge(uv,VERTEX.z,INV_PROJECTION_MATRIX);
    float edge=smoothstep(0.,.65,length(warp*VIEWPORT_SIZE));
    ALBEDO=textureLod(opaque_scene,uv,0.).rgb;
    ALPHA=fade*visible*edge*COLOR.a;
}
