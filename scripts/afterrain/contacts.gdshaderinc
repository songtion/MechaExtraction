// Fixed and breakable batches share the same world-space contact field.
uniform sampler2D ground_contacts : hint_default_black, filter_linear, repeat_disable;
float foot_shadow(vec3 world_position, float meters) {
    return texture(ground_contacts,world_position.xz/1024.+.5).r * (1.-smoothstep(31.,49.,meters));
}
