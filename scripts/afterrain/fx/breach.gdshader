shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D aggregate : repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool through_floor;
uniform float return_side=0.;
uniform sampler2D windows : filter_nearest, repeat_disable;
uniform int window_count=0;

varying vec3 wp;
varying float cavity;
varying vec2 panel;

void vertex() {
    // All displacement and face normals are part of the baked rim.
    panel=VERTEX.xy;
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    cavity=COLOR.r;
}
void fragment() {
    if(return_side!=0. && panel.x*return_side<abs(panel.y)) discard;
    if(through_floor && panel.y < -abs(panel.x)) discard;
    // Material belongs to the original facade. A fracture lip does not
    // create stone across a missing pane or its frame.
    for(int i=0;i<window_count;i++) {
        vec3 lo=texelFetch(windows,ivec2(0,i),0).xyz;
        vec3 hi=texelFetch(windows,ivec2(1,i),0).xyz;
        if(all(greaterThanEqual(wp,lo)) && all(lessThanEqual(wp,hi))) discard;
    }
    vec3 face=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
    if(dot(face,VIEW)<0.) face=-face;
    vec3 n=abs((INV_VIEW_MATRIX*vec4(face,0.)).xyz);
    vec2 uv=n.x>max(n.z,n.y)?wp.zy:(n.z>n.y?wp.xy:wp.xz);
    vec4 grain=texture(aggregate,uv*.88);
    vec3 cement=texture(stone,uv*.31).rgb;
    float pit=grain.a*.76+.2;
    ALBEDO=mix(vec3(.18,.155,.12),cement,.34)*cavity*(.36+.55*pit);
    vec3 smooth_face=normalize(NORMAL);
    if(dot(smooth_face,VIEW)<0.) smooth_face=-smooth_face;
    NORMAL=normalize(mix(face,smooth_face,.61)+.53*vec3(grain.rg-.5,0.));
    ROUGHNESS=.92;
}
