// Linear, tileable RG slope, B reflectance variation, A exposed material.
// Fade the normal before its features become subpixel at grazing angles.
void grain_finish(sampler2D packed_map, vec2 coord, float meters, float amount,
                  bool steel, inout vec2 slope, inout vec3 paint, inout float rough){
    vec2 dx=dFdx(coord), dy=dFdy(coord);
    float blend=amount*(1.-smoothstep(10.,28.,meters));
    if(blend>.001){
        vec4 tile=textureGrad(packed_map,coord,dx,dy);
        float footprint=max(length(dx),length(dy));
        float detail=blend*(1.-smoothstep(.003,.024,footprint));
        float stain=tile.a-.36;
        float chip=tile.b-(steel?.506:.557);
        slope+=(tile.rg*2.-1.)*detail*(steel?.78:.97);
        paint*=max(.28,1.+blend*(1.89*chip-.12*stain));
        if(steel) paint*=mix(vec3(1.),vec3(1.04,.81,.65),tile.a*blend);
        rough=clamp(rough+blend*((steel?.27:.106)*stain-.33*chip),.126,.989);
    }
}
