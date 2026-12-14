shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// The two linear maps share the baked oxide relief. UV is in metres.
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap_anisotropic;

// Local orientation keeps dried runs and sediment attached to articulated parts.
varying float local_up;
void vertex() {
    local_up = NORMAL.y;
}

// Reconstruct a cotangent frame in view space. The baked normal's green
// component points up the image, against increasing V. A collapsed UV at a
// spindle or pole yields zero displacement instead of an invalid tangent.
vec3 relief(vec3 p, vec3 n, vec2 uv, vec2 slope) {
    vec3 dx = dFdx(p), dy = dFdy(p);
    vec2 sx = dFdx(uv), sy = dFdy(uv);
    vec3 x = cross(dy, n), y = cross(n, dx);
    vec3 u = x * sx.x + y * sy.x;
    vec3 v = x * sx.y + y * sy.y;
    float scale = inversesqrt(max(1e-18, max(dot(u, u), dot(v, v))));
    return normalize(n + (u * slope.x - v * slope.y) * (scale * sign(dot(dx, x))));
}

void fragment() {
    // Linear RGB tint. Alpha encodes lens, rubber, mechanism, steel or enamel
    // in steps of 0.25. The entire mesh stays in the opaque pass.
    float kind = floor(COLOR.a * 4.0 + 0.5);
    float edge = smoothstep(.28, .95, UV2.x);
    vec2 uv = UV * 1.43;
    vec3 orm = texture(alloy_orm, uv).rgb;
    vec2 slope = texture(alloy_normal, uv).rg * 2.0 - 1.0;
    float bloom = 1.0 - texture(alloy_orm, UV * .44 + vec2(.33, .17)).b;
    float run = 1.0 - texture(alloy_orm, UV * vec2(1.91, .21) + vec2(.61, .37)).b;
    float pit = 1.0 - orm.r;
    float exposed = smoothstep(.28, .95, local_up);
    float underside = smoothstep(.04, .88, -local_up);
    float stain = run * (1.0 - abs(local_up));
    float grime = clamp(.47 * pit + .28 * underside + .27 * stain + .12 * bloom, 0.0, 1.0);
    float wet = exposed * smoothstep(.33, .82, bloom + .33 * pit);
    float corrosion = .44 * (1.0 - orm.b) + .28 * bloom + .12 * stain + .40 * pit;
    // Fresh steel along rubbed edges interrupts the older, dark oxide.
    float rub = edge * (.25 + .75 * orm.b) * (1.0 - .61 * bloom);
    vec3 rust = mix(vec3(.064, .024, .013), vec3(.24, .084, .027), orm.r * bloom);
    vec3 steel = vec3(.38, .39, .385);
    vec3 base = COLOR.rgb;
    vec3 glow = vec3(0.0);
    float metal = 0.0;
    float rough = orm.g;
    float strength = .42;
    float ao = orm.r;
    float spec = .48;

    if (kind > 3.5) {
        // A dark primer lip separates chipped enamel from the exposed substrate.
        float wear = corrosion + edge * .39;
        float primer = smoothstep(.52, .67, wear);
        float chip = smoothstep(.64, .79, wear);
        float oxide = smoothstep(.45, .85, corrosion) * (1.0 - rub);
        vec3 enamel = base * mix(vec3(1.0), vec3(.70, .53, .38), stain * .56);
        base = mix(enamel, vec3(.098, .084, .069), primer);
        base = mix(base, mix(steel, rust, oxide), chip);
        base = mix(base, steel * 1.21, rub * .68);
        metal = max(chip * (1.0 - oxide), rub) * .94;
        rough = mix(.43 + .20 * grime + .11 * bloom, orm.g, chip);
        strength = .18 + .49 * primer;
        ao = mix(1.0, orm.r, .38 + .62 * primer);
    } else if (kind > 1.5) {
        // The oil-darkened drive train retains a lower value than cast armour.
        float dark = 1.0 - step(2.5, kind);
        float oxide = smoothstep(.32, .86, corrosion) * (1.0 - rub);
        base = mix(base, rust * (1.0 - .46 * dark), oxide * .86);
        base = mix(base, steel, rub * (.69 - .28 * dark));
        metal = mix(.94 - .28 * dark, .035, oxide);
        rough = mix(orm.g, .50 + .25 * oxide, .24 + .30 * dark);
        strength = .31 + .39 * oxide;
    } else if (kind > .5) {
        base *= .81 + .31 * orm.r;
        rough = .79 + .10 * orm.g;
        strength = .12;
        spec = .32;
    } else {
        // Concentric iris on the lens cap. Blend to a point light at distance.
        float radius = UV2.y;
        float footprint = fwidth(radius);
        float pupil = 1.0 - smoothstep(.23, .36, radius);
        float ring = 1.0 - smoothstep(.03, .074, abs(radius-.74));
        float glass = pow(1.0 - max(0.0,dot(NORMAL,VIEW)), 3.);
        float light = 4.1*pupil + ring*1.37 + .17*(1.-radius);
        glow = base * mix(light, 3.1, smoothstep(.13, .38, footprint));
        base = mix(vec3(.004,.006,.011), base*.21, pupil+ring*.55) + glass*.27;
        rough = .108;
        spec = .56;
        ao = 1.0;
        strength = 0.0;
    }

    if (kind > .5) {
        base *= 1.0 - .57 * grime - .14 * wet;
        rough = mix(rough, .23, wet * .52 + rub * .46);
    }
    NORMAL = relief(VERTEX, NORMAL, uv, slope * strength);
    ALBEDO = base;
    AO = ao;
    AO_LIGHT_AFFECT = .31;
    METALLIC = metal;
    ROUGHNESS = rough;
    SPECULAR = spec;
    EMISSION = glow;
}
