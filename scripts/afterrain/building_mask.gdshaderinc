// Records are packed by BuildingMask in the engine. Only the old facade
// batches read them. Replacement meshes must not erase themselves.
uniform sampler2D wall_cuts : filter_nearest, repeat_disable;
uniform bool has_wall_cuts = false;
// Each profile occupies one row at the bottom of the baked atlas.
// The sign selects the outward-facing side. The channel is the edge
// intersected by a ray from the centre of that panel.
float fracture_clearance(vec3 p,vec3 lo,vec3 hi,float cut_code) {
    int cut_id=int(abs(cut_code))-1;
    int cut_axis=cut_id/12;
    vec3 cut_q=(p-lo)/max(hi-lo,vec3(.0001))-.5;
    vec2 cut_face=cut_axis==1 ? vec2(cut_q.x,-cut_q.z) : vec2(cut_axis==2 ? cut_q.x : -cut_q.z,cut_q.y);
    cut_face.x*=sign(cut_code);
    vec2 cut_d=abs(cut_face);
    float cut_radius=2.*max(cut_d.x,cut_d.y);
    bool cut_horizontal=cut_d.x>cut_d.y;
    int cut_side=cut_horizontal ? (cut_face.x<0. ? 3 : 1) : (cut_face.y<0. ? 0 : 2);
    float cut_u=clamp((cut_horizontal ? cut_face.y : cut_face.x)/max(cut_radius,.0001)+.5,0.,1.)*255.;
    ivec2 cut_uv=ivec2(min(int(cut_u),254),textureSize(wall_cuts,0).y-1-cut_id%12);
    vec4 cut_a=texelFetch(wall_cuts,cut_uv,0);
    vec4 cut_b=texelFetch(wall_cuts,cut_uv+ivec2(1,0),0);
    vec3 cut_span=hi-lo;
    float cut_width=cut_axis==1 ? min(cut_span.x,cut_span.z) : min(cut_axis==2 ? cut_span.x : cut_span.z,cut_span.y);
    return (cut_radius-mix(cut_a[cut_side],cut_b[cut_side],cut_u-float(cut_uv.x)))*.5*cut_width;
}
bool wall_cut(vec3 p,out float cut_clearance) {
    cut_clearance=1.;
    if (!has_wall_cuts) return false;
    ivec2 cell=ivec2(floor(p.xz/32.))+ivec2(18);
    if(any(lessThan(cell,ivec2(0))) || any(greaterThanEqual(cell,ivec2(36)))) return false;
    int k=int(texelFetch(wall_cuts,cell,0).r);
    int limit=256*(textureSize(wall_cuts,0).y-36);
    while(k>=0 && k<limit) {
        limit=k;
        ivec2 record=ivec2(k%256,36+k/256);
        vec4 lo=texelFetch(wall_cuts,record,0);
        vec4 hi=texelFetch(wall_cuts,record+ivec2(1,0),0);
        if(all(greaterThanEqual(p,lo.xyz)) && all(lessThanEqual(p,hi.xyz))) {
            if(hi.w==0.) return true;
            cut_clearance=min(cut_clearance,fracture_clearance(p,lo.xyz,hi.xyz,hi.w));
            if(cut_clearance<=0.) return true;
        }
        k=int(lo.w);
    }
    return false;
}
bool wall_removed(vec3 p) {
    float cut_clearance;
    return wall_cut(p,cut_clearance);
}
