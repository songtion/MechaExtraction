float hash21(vec2 point) {
    vec3 q = fract(point.xyx * vec3(.1031,.103,.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

// A missing section leaves oblique facets and chipped corners. The thin
// edge is confined to the glass still hanging in the sash.
vec2 fracture(vec2 uv, float seed, float aa) {
    vec3 chip = fract(seed * vec3(5.91,17.31,31.47));
    vec2 q = uv - vec2(.03,.08) - vec2(.92,.83)*chip.xy;
    q.x += q.y * (seed-.5) * .87;
    float bevel = max(abs(q.x) + .17*q.y, abs(q.y) - .24*q.x);
    float dist = max(bevel, dot(abs(q),vec2(.64,.76))) - (.35+.31*chip.z);
    float tooth = max(0.,.156 - abs(q.x+.64*q.y-.18)*2.43);
    dist += tooth - max(0.,.09 - abs(q.y-.14*q.x+.24)*1.19);
    // Fracture fans follow the pane, including the fine branch cracks on
    // surviving glass. The room stays opaque behind the missing shards.
    float angle = atan(q.y,q.x+.00001);
    float radius = length(q);
    float sectors = 8.+floor(5.*chip.z);
    float cell = (angle/6.283185+.5)*sectors+seed*7.;
    float facet = hash21(vec2(floor(cell),seed*17.));
    float wedge = abs(fract(cell)-.5)*2.;
    dist += (.1+.12*facet)*wedge-.083+.093*(facet-.5);
    float edge = 1.-smoothstep(.0006,.003+aa*.64,abs(dist-.004));
    float ray = abs(fract(cell+.021*sin(29.*radius+facet*7.))-.5);
    float width = max(aa,.0017);
    float line = 1.-smoothstep(.00045,.0016+width*.61,ray*radius*6.283185/sectors);
    float branch = 1.-smoothstep(.001,.003+width,abs(radius-.45-.19*facet+.065*wedge));
    float remnant = smoothstep(-aa,aa,dist);
    float splinter = abs(fract(cell+radius*facet*1.4+.09*facet)-.53);
    float web=(1.-smoothstep(.0004,.001+width*.42,splinter*radius))*step(.31,facet);
    float glint = edge+remnant*(.47*line+.26*branch+.22*web)*step(.27,facet);
    return vec2(remnant, glint*(1.-smoothstep(.006,.039,aa)));
}
