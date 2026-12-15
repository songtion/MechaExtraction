shader_type particles;
render_mode disable_velocity;
#include "res://scripts/afterrain/wind.gdshaderinc"
uniform sampler2D life_data : filter_linear,repeat_disable;

// Emit packets carry age, lifetime, diameter, and shape + random phase.
// The orthogonal basis also carries drag and vertical acceleration as
// positive column lengths. No per-emitter material duplication is needed.
void start() {
    if (RESTART_CUSTOM) { ACTIVE = false; }
}

void process() {
    CUSTOM.x += DELTA;
    if (CUSTOM.x >= CUSTOM.y) {
        ACTIVE = false;
    } else if (CUSTOM.x > 0.) {
        float drag = max(0., length(TRANSFORM[0].xyz)-1.);
        float lift = (length(TRANSFORM[2].xyz)-1.)*32.;
        float dt = min(CUSTOM.x, DELTA);
        vec3 old = VELOCITY;
        float kind=floor(mod(CUSTOM.w,16.));
        if(kind<2. || kind==8. || kind==9.) {
            vec2 wind=city_wind(TRANSFORM[3].xyz,TIME);
            float heat=kind==8. ? 1.8 : 2.8;
            VELOCITY.xz+=wind*dt*heat;
        }
        float phase=fract(CUSTOM.w)*6.283;
        float swirl=texelFetch(life_data,ivec2(0,int(floor(CUSTOM.w/16.))*2+1),0).g;
        VELOCITY.xz+=swirl*dt*vec2(sin(phase+CUSTOM.x*6.),cos(phase*3.+CUSTOM.x*5.));
        VELOCITY.y += lift*dt;
        VELOCITY *= exp(-drag*dt);
        TRANSFORM[3].xyz += (old+VELOCITY)*(.5*dt);
        float speed = length(VELOCITY);
        vec3 axis = speed>.001 ? VELOCITY/speed : vec3(0.,1.,0.);
        vec3 pole = abs(axis.y)>.95 ? vec3(0.,0.,1.) : vec3(0.,1.,0.);
        vec3 across = normalize(cross(axis,pole));
        TRANSFORM[0].xyz = across*(1.+drag);
        // The middle column carries the true speed for view-space streaks.
        TRANSFORM[1].xyz = axis*max(.001,speed);
        TRANSFORM[2].xyz = cross(across,axis)*(1.+lift/32.);
    }
}
