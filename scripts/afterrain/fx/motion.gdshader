shader_type particles;
render_mode disable_velocity;
#include "res://scripts/afterrain/wind.gdshaderinc"
#include "solids.gdshaderinc"
uniform sampler2D life_data : filter_linear,repeat_disable;

// Emit packets carry age, lifetime, diameter, and shape + random phase.
// The orthogonal basis also carries drag and vertical acceleration as
// positive column lengths. No per-emitter material duplication is needed.
void start() {
    if (RESTART_CUSTOM) { ACTIVE = false; }
    // Do not seed particles on the far side of a thin baffle when the
    // emitter's random disc straddles it. March from the actual source.
    vec3 offset=TRANSFORM[1].xyz;
    if(collide_world && ACTIVE && length(offset)>.001) {
        vec3 center=TRANSFORM[3].xyz-offset;
        int steps=clamp(int(ceil(length(offset)/.072)),1,32);
        for(int i=1;i<=steps;i++) {
            vec4 other;
            if(clearance(center+offset*(float(i)/float(steps)),.055,other).w<.01) {
                ACTIVE=false;
                break;
            }
        }
    }
    TRANSFORM[1].xyz=vec3(0.,1.,0.);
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
        vec3 travel=(old+VELOCITY)*(.5*dt);
        if(collide_world && (kind<=3. || kind>=7.)) {
            bool gas=kind<2. || kind==7. || kind==8.;
            float radius=gas?clamp(CUSTOM.z*.113,.036,.29):.024;
            // Keep the substep smaller than the diameter of a spark even
            // at burst speed, avoiding tunnelling through thin barriers.
            int steps=clamp(int(ceil(length(travel)/min(.093,radius*1.7))),1,16);
            vec3 stride=travel/float(steps);
            vec3 pos=TRANSFORM[3].xyz;
            for(int i=0;i<steps;i++) {
                pos+=stride;
                vec4 other;
                vec4 hit=clearance(pos,radius+.001,other);
                if(hit.w>=radius) continue;
                if(hit.w<-.21) { ACTIVE=false; break; }
                vec3 n=hit.xyz;
                pos+=n*(radius-hit.w+.001);
                float normal_speed=max(0.,-dot(VELOCITY,n));
                VELOCITY+=n*normal_speed*(gas?1.:1.34);
                if(gas) {
                    // Redirect buoyant flow along a soffit. Lateral flow
                    // diverges around a pipe and rises again past the lip.
                    vec3 spread=vec3(cos(phase),.25,sin(phase));
                    spread-=n*dot(spread,n);
                    VELOCITY+=spread*normal_speed*(.26+.51*max(0.,-n.y));
                    if(kind==8.) CUSTOM.x+=dt*.48/float(steps);
                } else VELOCITY*=.76;
                stride=VELOCITY*dt/float(steps);
            }
            TRANSFORM[3].xyz=pos;
        } else TRANSFORM[3].xyz+=travel;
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
