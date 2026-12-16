shader_type spatial;
render_mode cull_disabled, specular_disabled;

uniform sampler2D portrait : source_color, filter_linear_mipmap_anisotropic;

void fragment() {
    vec3 ink = texture( portrait, UV ).rgb;
    ALBEDO = ink * 0.72;
    EMISSION = ink * 0.16;
    ROUGHNESS = 1.0;
}

// Keep the painted features legible across the bay exit and direct sunlight.
void light() {
    float wrap = smoothstep(-0.45, 0.85, dot(NORMAL, LIGHT));
    vec3 incident = LIGHT_COLOR * ATTENUATION / PI;
    DIFFUSE_LIGHT += wrap * incident / (vec3(1.0) + incident);
}
