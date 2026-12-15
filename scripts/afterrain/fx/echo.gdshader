shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back;

uniform float clock;
instance uniform vec4 echo; // captured pose time, speed mask, palette, lifetime
varying vec3 world;

void vertex(){
    world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}

void fragment(){
    float age=clamp((clock-echo.x)/max(.001,echo.w),0.,1.);
    float rim=1.-clamp(dot(normalize(NORMAL),VIEW),0.,1.);
    // Break up the receding contour, but leave the inside translucent.
    float phase=dot(world,vec3(9.,53.,6.));
    float grain=.79+.21*sin(phase+2.3*sin(phase*.47+world.z*19.)-age*4.);
    float fade=(1.-age)*(1.-age)*smoothstep(.62,2.48,length(VERTEX));
    ALBEDO=mix(vec3(.22,.75,1.),vec3(1.,.42,.12),echo.z);
    ALPHA=fade*echo.y*grain*(.108+.68*rim*rim);
}
