// Records are packed by BuildingMask in the engine. Only the old facade
// batches read them. Replacement meshes must not erase themselves.
uniform sampler2D wall_cuts : filter_nearest, repeat_disable;
uniform bool has_wall_cuts = false;
bool wall_removed(vec3 p) {
    if (!has_wall_cuts) return false;
    ivec2 cell=ivec2(floor(p.xz/32.))+ivec2(18);
    if(any(lessThan(cell,ivec2(0))) || any(greaterThanEqual(cell,ivec2(36)))) return false;
    int k=int(texelFetch(wall_cuts,cell,0).r);
    int limit=256*(textureSize(wall_cuts,0).y-36);
    while(k>=0 && k<limit) {
        limit=k;
        ivec2 record=ivec2(k%256,36+k/256);
        vec4 lo=texelFetch(wall_cuts,record,0);
        vec3 hi=texelFetch(wall_cuts,record+ivec2(1,0),0).xyz;
        if(all(greaterThanEqual(p,lo.xyz)) && all(lessThanEqual(p,hi))) return true;
        k=int(lo.w);
    }
    return false;
}
