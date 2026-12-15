// Depth below the intact surface, mineral grain and moisture share one UV.
// March only in the near field. Use a fixed gradient LOD within the loop so
// samples across a crack never fetch unrelated mip levels.
uniform sampler2D cast_relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform float relief_scale = 1.;

vec2 relief_uv(sampler2D field, vec2 uv, vec2 projected_eye, float facing, float distance_m) {
    float f = abs(facing);
    float weight = (1.-smoothstep(8.,22.,distance_m))*smoothstep(.095,.31,f)*relief_scale;
    float footprint = max(length(dFdx(uv)),length(dFdy(uv)))*2048.;
    float lod = clamp(log2(max(1.,footprint))+.28,0.,5.);
    if(weight<.002) return uv;
    // At grazing incidence the ray covers several texels per step. Refine
    // only the first crossing to follow the rounded shoulder of deep cuts.
    int steps = int(mix(15.,7.,clamp(f,0.,1.)));
    float dz = 1./float(steps);
    vec2 ray = -projected_eye*(weight/max(.22,f));
    float z = 0.;
    float gap = textureLod(field,uv,lod).r;
    for(int i=0; i<15; i++) {
        if(i>=steps || gap<=0.) break;
        float before = gap;
        z += dz;
        gap = textureLod(field,uv+ray*z,lod).r-z;
        if(gap<=0.) {
            float span=dz;
            if(z>dz && distance_m<7.) {
                span*=.5;
                float mid=z-span;
                float diff=textureLod(field,uv+ray*mid,lod).r-mid;
                if(diff<0.) { z=mid; gap=diff; }
                else { before=diff; }
            }
            z-=span*(-gap)/max(.00001,before-gap);
            break;
        }
    }
    return uv+ray*z;
}

vec2 surface_eye(vec3 eye, vec3 normal) {
    if(abs(normal.y)>.75) return eye.xz;
    return vec2(abs(normal.x)>.75 ? eye.z : eye.x,-eye.y);
}
