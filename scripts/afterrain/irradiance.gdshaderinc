// Six XZ slices from AfterRainField. The atlas is linear data, not sRGB.
// Alpha encodes free space. Never filter across adjacent slice boundaries.
uniform sampler2D rain_light : filter_linear, repeat_disable;
uniform vec3 rain_origin;
uniform float rain_gain = 0.0;

vec3 rain_indirect(vec3 position, vec3 normal) {
    if (rain_gain <= 0.0) {
        return vec3(0.);
    }
    vec3 probe = (position + normal * .85 - rain_origin) * .5;
    vec2 edge = min(probe.xz, 31. - probe.xz);
    float weight = smoothstep(0., 4., min(edge.x, edge.y));
    weight *= 1. - smoothstep(3.5, 5., probe.y);
    // The lowest probe is one metre above the road.
    weight *= smoothstep(-1.4, -.4, probe.y);
    if (weight <= 0.) {
        return vec3(0.);
    }
    float layer = clamp(probe.y, 0., 5.);
    vec2 texel = (clamp(probe.xz, vec2(0.), vec2(31.)) + .5) / vec2(32., 192.);
    vec2 lo = texel + vec2(0., floor(layer) / 6.);
    vec2 hi = texel + vec2(0., min(floor(layer) + 1., 5.) / 6.);
    vec4 sample_light = mix(textureLod(rain_light, lo, 0.), textureLod(rain_light, hi, 0.), fract(layer));
    return sample_light.rgb * (weight * rain_gain * .5 / max(.25, sample_light.a));
}
