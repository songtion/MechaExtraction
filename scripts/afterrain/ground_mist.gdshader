shader_type fog;
uniform sampler2D flow : filter_linear_mipmap, repeat_enable;
uniform bool industrial = false;
uniform float storm = 0.;
uniform float boundary = 0.;
uniform vec3 eye = vec3(0.);

void fog() {
    vec3 p=WORLD_POSITION;
    // High, slow banks and faster wisps passing close to the road, both
    // stratified by height. Explicit LOD for the volumetric compute pass.
    float air=1.-smoothstep(7.,industrial?32.:23.,p.y);
    if(air>.0){
        vec2 q=p.xz+vec2(.27,-.34)*p.y;
        vec2 wind=vec2(.48,.17)*(1.+storm)*TIME;
        float bank=textureLod(flow,(q-wind*.43)*.0067,1.).r;
        vec2 shear=vec2(bank,-bank)*3.8+vec2(.76,.41)*p.y;
        float eddy=textureLod(flow,(q+shear-wind)*.018,1.).r;
        float wisp=textureLod(flow,(q-shear-1.3*wind)*.036,1.65).r;
        float cover=smoothstep(.31,.73,.47*bank+.36*eddy+.17*wisp);
        float low=1.-smoothstep(.34,1.05+4.3*eddy,p.y);
        float ground=smoothstep(-2.,.17,p.y)*low*smoothstep(.37,.71,.7*wisp+.3*eddy);
        float dust=.00022+.0048*cover*cover+.0107*ground;
        if(!industrial) {
            float gap=smoothstep(2.,11.,distance(eye,p));
            dust=.00009+.0036*cover*cover+mix(.002,.0115,gap)*ground;
        }
        float nearby=1.-smoothstep(9.,27.,distance(eye,p));
        dust+=boundary*nearby*(.0011+.0048*cover+.0013*eddy)*smoothstep(-.4,.38,p.y);
        DENSITY=air*dust*(industrial?.95:1.+.57*storm);
        vec3 shade=mix(vec3(.35,.54,.47),vec3(.76,.83,.55),cover);
        ALBEDO=industrial ? mix(vec3(.45,.39,.37),vec3(.86,.67,.44),cover) :
                            mix(shade,vec3(.68,.8,.83),storm);
    }
}
