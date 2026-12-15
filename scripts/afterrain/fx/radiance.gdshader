shader_type spatial;
render_mode skip_vertex_transform, cull_disabled, unshaded, blend_add, depth_draw_never, fog_disabled;
#include "cards.gdshaderinc"

void fragment() {
    float t=clamp(packet.x/max(.01,packet.y),0.,1.);
    vec2 q=UV*2.-1.;
    float r=length(q);
    float kind=floor(packet.w);
    vec3 hue=COLOR.rgb;
    float coverage=0.;
    if(kind<3.5) {
        float head=smoothstep(-.92,.67,-q.y);
        float edge=abs(q.x)*mix(2.4,.82,head);
        float footprint=max(.22,fwidth(q.x));
        float filter_width=1.+1.55*footprint*footprint;
        float core=exp(-edge*edge*21./filter_width)*inversesqrt(filter_width);
        float bead=exp(-29.*(q.y+.53)*(q.y+.53));
        coverage=(.29*exp(-edge*edge*3.6)+core*(.57+.91*bead))*head;
        bool hot=kind<2.5 || COLOR.r>COLOR.b;
        vec3 white=hot?vec3(1.,.79,.42):vec3(.68,.95,1.);
        hue=mix(hue,white,core*(.39+.59*bead)*(1.-t));
        hue*=hot ? vec3(7.8,3.85,1.55) : vec3(1.7,4.,6.9);
    } else if(kind<4.5) {
        float hotspot=exp(-r*r*38.);
        float rays=exp(-abs(q.y)*57.)*(1.-smoothstep(.1,.98,abs(q.x)));
        float flicker=fx_noise(q*3.8+fract(packet.w)*41.+t);
        coverage=exp(-r*r*7.)*(.23+.35*flicker)+.45*rays+hotspot;
        hue=(hue+hotspot*.65)*3.25;
    } else {
        float scale=fx_noise(normalize(q+vec2(.00001))*7.+fract(packet.w)*33.);
        float ring=abs(r-.79-.06*scale);
        coverage=exp(-ring*ring*510.)*(.035+.39*smoothstep(.31,.83,scale));
    }
    coverage*=1.-smoothstep(.87,1.,r);
    ALBEDO=hue;
    ALPHA=COLOR.a*coverage*(1.-smoothstep(.03,1.,t))*soft_edge(SCREEN_UV,VERTEX.z,INV_PROJECTION_MATRIX);
}
