// AfterRainPlumeGrid packs world XZ cells and oriented solids. No depth-buffer
// dependence, so the simulation also works behind a wall and off camera.
uniform sampler2D solid_grid : filter_nearest, repeat_disable;
uniform bool collide_world=false;

vec4 solid_texel(int id) {
    return texelFetch(solid_grid,ivec2(id%1024,id/1024),0);
}
vec3 rotate_by(vec4 q,vec3 v) {
    return v+2.*cross(q.xyz,cross(q.xyz,v)+q.w*v);
}

// Signed clearance and unit normal of the closest feature. Keep a second
// contact for smoke cards that run up a wall and meet the underside of a roof.
vec4 clearance(vec3 point,float reach,out vec4 second) {
    vec4 best=vec4(0.,0.,0.,reach);
    second=best;
    ivec2 cell=ivec2(floor(point.xz*.25))+ivec2(136);
    if(any(lessThan(cell,ivec2(0))) || any(greaterThanEqual(cell,ivec2(272)))) return best;
    ivec2 span=ivec2(solid_texel(cell.y*272+cell.x).xy);
    vec4 indices=vec4(0.);
    for(int j=0;j<span.y;j++) {
        if(j%4==0) indices=solid_texel(span.x+j/4);
        int offset=int(indices[j%4]);
        vec4 origin=solid_texel(offset);
        vec4 half_size=solid_texel(offset+1);
        vec3 d=point-origin.xyz;
        if(abs(d.y)>half_size.w) continue;
        vec4 q=solid_texel(offset+2);
        vec3 local=rotate_by(vec4(-q.xyz,q.w),d);
        vec3 h=half_size.xyz;
        float radius=length(local.xz);
        if(origin.w>.5) {
            local=vec3(radius,local.y,0.);
            h.z=10000.;
        }
        vec3 gap=abs(local)-h;
        float largest=max(gap.x,max(gap.y,gap.z));
        if(largest>=second.w) continue;
        vec3 outside=max(gap,vec3(0.));
        float dist=largest<=0.?largest:length(outside);
        if(dist>=second.w) continue;
        vec3 axis=largest==gap.x?vec3(1.,0.,0.):(largest==gap.y?vec3(0.,1.,0.):vec3(0.,0.,1.));
        vec3 n=(dist>.00001?outside/dist:axis)*mix(vec3(-1.),vec3(1.),step(vec3(0.),local));
        if(origin.w>.5) {
            vec2 radial=radius>.00001?rotate_by(vec4(-q.xyz,q.w),d).xz/radius:vec2(1.,0.);
            n.xz=radial*n.x;
        }
        vec4 plane=vec4(rotate_by(q,n),dist);
        if(dist<best.w) { second=best; best=plane; }
        else second=plane;
    }
    return best;
}
