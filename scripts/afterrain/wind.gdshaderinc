// Phase lag bends low-frequency branches first and then their tips.
vec2 city_wind(vec3 p,float t) {
    float wave=dot(p.xz,vec2(.27,.112))-.93*t;
    float crest=smoothstep(-.62,.92,sin(wave+.38*sin(.52*t+.18*p.z)));
    float flutter=sin(2.31*wave-1.77*t+.39*p.y);
    return vec2(1.,.38)*(.28+.76*crest+.14*flutter)+vec2(-.12,.31)*sin(wave*.72+.1*p.z);
}
