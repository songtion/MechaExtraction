shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
#include "irradiance.gdshaderinc"
#include "relief.gdshaderinc"
#include "exposure.gdshaderinc"

uniform sampler2D masonry : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap;
varying vec3 wp;
varying vec3 outward;

float hash21(vec2 point) {
    vec3 q = fract(point.xyx * vec3(.1031,.103,.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

void vertex() {
    wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    outward = MODEL_NORMAL_MATRIX * NORMAL;
    // Keep the overlay and the backing concrete in distinct depth layers
    // at long range. Bias toward the eye by at most 4 mm, not toward the sky.
    vec3 view_pos = (MODELVIEW_MATRIX * vec4(VERTEX,1.)).xyz;
    float pull = (UV2.x>1. ? .002 : .004) * smoothstep(18.,112.,-view_pos.z);
    VERTEX += transpose(mat3(MODELVIEW_MATRIX)) * (-view_pos * pull / max(.01,length(view_pos)));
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

void fragment() {
    // Three frequencies of the tile give the streaks a different scale
    // from the limestone chips. The horizontal ledges use their top UV.
    vec2 p = abs(outward.y) > .8 ? wp.xz : vec2(wp.x + wp.z, -wp.y);
    vec2 rate = vec2(.2174,.18);
    vec3 eye_world = mat3(INV_VIEW_MATRIX)*VIEW;
    vec2 base_cast = p*rate;
    vec2 uv_cast = relief_uv(cast_relief,base_cast,surface_eye(eye_world,outward)*rate*.042,
                             dot(outward,eye_world),length(VERTEX));
    vec3 crust = textureGrad(cast_relief,uv_cast,dFdx(base_cast),dFdy(base_cast)).rgb;
    p += (uv_cast-base_cast)/rate;
    vec3 cast_data = texture(cast_orm,uv_cast).rgb;
    vec2 cast_slope = texture(cast_normal,uv_cast).rg * 2. - 1.;
    vec3 alloy = texture(alloy_orm,p*.55).rgb;
    vec2 metal_slope = texture(alloy_normal,p*.55).rg * 2. - 1.;
    vec3 wall = texture(masonry,p*.197).rgb;
    vec3 mineral = texture(wall_orm,p*.197).rgb;
    cast_slope += (texture(wall_normal,p*.197).rg*2.-1.) * .58;
    float fissure = smoothstep(.17,.69,crust.r);
    float worn_lip = smoothstep(.11,.26,crust.r)*(1.-fissure);
    cast_data.r *= mineral.r*(1.-.31*fissure);
    cast_data.g = mix(cast_data.g,.87,worn_lip*.47);
    cast_data.g = mix(cast_data.g, mineral.g, .38);
    vec3 broad = texture(masonry,p*.044 + vec2(.42,.11)).rgb;
    vec3 run = texture(masonry,p*vec2(.56,.058)).rgb;
    float grit = dot(wall, vec3(.23,.66,.11));
    float drip = 1. - smoothstep(.155,.483,run.g);
    float damp = 1. - smoothstep(.202,.444,broad.g*.69+run.g*.31-.084*(crust.b-.5));
    float moss = smoothstep(.53,.81,damp*.66+drip*.32+.27*(1.-smoothstep(.31,3.25,wp.y)));
    float scar = 1. - smoothstep(.16,.23,grit + .06 * (broad.g-.4));
    vec3 wash = mix(vec3(1.),vec3(.52,.58,.64),damp*.56);
    wash *= mix(vec3(1.),vec3(.82,.53,.31),drip*.62);
    wash *= mix(vec3(1.),vec3(.31,.52,.24),moss);
    wash *= (.52 + 1.04 * wall) * mix(.34,1.,cast_data.r) * (.81+.36*crust.g);
    wash *= 1.+(.07+.16*crust.g)*worn_lip;
    wash *= mix(vec3(1.),vec3(.71,.66,.58),fissure*(.54+.46*crust.b));
    wash *= 1. - .32*(1. - smoothstep(0.,1.88,wp.y));
    vec3 col = COLOR.rgb * wash;
    vec3 bounce = vec3(.0018,.0033,.0053);
    float mat_rough = clamp(cast_data.g - damp*.16 + moss*.12,.44,.98);
    float metal = 0.;
    float occlusion = cast_data.r;
    vec2 slope_detail = cast_slope;
    float spec = .32;
    float bump = 1.;
    if (UV2.x > 1.) {
        // COLOR is interpolated even on a quad with four identical values.
        // Restore the packed integer before hashing to keep each pane
        // stable under perspective and movement at glancing angles.
        vec3 code = floor(COLOR.rgb * 255. + .5);
        float salt = code.r;
        float style = code.g / 255.;
        float bay = UV2.x;
        float h = UV2.y;
        float storey = floor(UV.y / 3.7);
        float fy = UV.y - storey*3.7;
        float column = floor(UV.x/bay);
        float x = UV.x-column*bay;
        float edge_dist = min(x,bay-x);
        vec2 room = vec2(column+salt,storey-salt);
        float room_id = hash21(room);
        float floor_id = hash21(vec2(storey,salt));
        float age = hash21(vec2(salt,column));
        float aa = clamp(max(fwidth(UV.x),fwidth(UV.y)),.001,.085);
        vec3 limestone = mix(vec3(.267,.289,.293),vec3(.429,.386,.318),style);
        limestone = mix(limestone,vec3(.292,.225,.18),step(216.,code.b)*.62);
        limestone *= .84 + .32*code.b/255.;
        float shadow = 1.-smoothstep(.2,.45,edge_dist);
        float apron = 1.-smoothstep(.02,.28,abs(fy-1.05));
        float course = 1.-smoothstep(.009,.019+aa,abs(fy-.87));
        col = limestone * wash * (1. - .21*shadow - .23*apron - .44*course);
        col *= 1.-.32*scar;
        // Continuous discolouration below sills, chipped mineral crust
        // on the plinth, and occasional faded horizontal paint courses.
        float plinth = 1.-smoothstep(.54,.61,fy+grit*.09);
        if (style < .28 || style > .79) {
            vec3 paint = style < .28 ? vec3(.24,.43,.41) : vec3(.81,.48,.21);
            col *= mix(vec3(1.),paint,plinth*smoothstep(.2,.36,grit)*.79);
        }
        float leak = smoothstep(.07,.84,drip*.5+damp*.29+scar*.18+.21*shadow);
        float stains = (1.-smoothstep(.07,.98,1.23-fy)) * step(fy,1.23) * leak;
        col *= mix(vec3(1.),vec3(.56,.33,.18),stains*.74);
        float runoff = (1.-smoothstep(.14,2.54,h-UV.y))*leak;
        col *= mix(vec3(1.),vec3(.41,.45,.29),runoff*.79);
        col *= 1.-.32*(1.-smoothstep(.23,.63,h-UV.y));
        bounce += col * .071;

        // A dark reveal surrounds the inner sash. Vary the same window
        // family per block, including whole floors of burnt-out openings.
        float jamb = .286 + .29 * step(.68,style);
        float low = 1.35 + .15 * step(.48,style);
        float ceiling = h-storey*3.7;
        float high = min(3.28 - .12 * step(.68,style),ceiling-.36);
        float sill = min(fy-low,high-fy);
        float opening = min(edge_dist-jamb,sill);
        bool occupied = ceiling >= 2.76 && room_id > .047;
        if (occupied && opening > -.095) {
            vec2 local = vec2(x-jamb,fy-low);
            vec2 size = vec2(bay-2.*jamb,high-low);
            vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
            vec3 across = cross(vec3(0.,1.,0.),outward);
            vec2 slope = vec2(dot(eye,across),eye.y) / max(dot(eye,outward),.25);
            vec2 inner = local - slope * .158;
            vec2 border = min(inner,size-inner);
            float inset = min(border.x,border.y);
            float count = style < .43 ? 3. : 2.;
            float unit = size.x/count;
            float pane = floor(inner.x/unit);
            vec2 glass_uv = vec2(fract(inner.x/unit),inner.y/size.y);
            float id = hash21(room*vec2(3.,7.)+vec2(pane*11.,5.));
            float fitting = min(glass_uv.x,1.-glass_uv.x)*unit;
            float crossbar = abs(inner.y - size.y*(.63+.12*step(.4,style)));
            if (room_id < .45 || floor_id < .19) crossbar = 10.;
            if (room_id < .16 && id < .64) fitting = 10.;
            float frame = min(min(inset-.034,fitting),crossbar);
            float rim = 1. - smoothstep(.029-aa*.4,.04+aa*.36,frame);
            float relief = 1.-smoothstep(.011,.021+aa,abs(frame-.028));
            vec3 iron = mix(vec3(.051,.055,.057),vec3(.235,.093,.036),smoothstep(.18,.67,drip*.6+scar*.35+age*.21));
            iron *= (.58+1.22*grit)*alloy.r;
            iron = mix(iron,vec3(.149,.061,.024),.56*(1.-alloy.b));
            iron += relief*vec3(.06,.052,.039);
            iron *= 1.-.5*smoothstep(.28,.85,scar*drip);

            // Opaque parallax room. In a broken pane the missing glass
            // uncovers a second wall, a partition and a low window return.
            vec2 rear = (local - slope * (1.02+room_id)) / size;
            float wall_light = smoothstep(.02,.91,rear.y) * (1.-smoothstep(.75,1.21,rear.y));
            float divider = 1.-smoothstep(.035,.06,abs(rear.x-.17-.65*age));
            vec2 back_edge = min(rear,1.-rear);
            float back_wall = smoothstep(-.025,.02,min(back_edge.x,back_edge.y));
            float panel = smoothstep(-.034,.01,back_edge.x)*smoothstep(.18,.26,rear.y);
            float reveal = 1.-smoothstep(.0,.26,inset);
            vec3 room_col = mix(vec3(.005,.008,.012),vec3(.043,.055,.061),room_id*.39 + wall_light*.57);
            room_col *= (1.-.65*divider) * (1.-.62*reveal) * (.51+.49*back_wall);
            room_col += vec3(.017,.016,.014)*panel*back_wall*step(.56,room_id);
            // At a second depth, reveal slats and the silhouetted ribs of the ceiling.
            vec2 blind=(local-slope*.39)/size;
            float hanging=blind.y-.57-.32*id+blind.x*(age-.5)*.35;
            float blades=1.-smoothstep(.22,.38,abs(fract(hanging*23.)-.5));
            float shades=step(.51,age)*smoothstep(-.01,.01,hanging)*blades*(1.-smoothstep(.01,.054,aa));
            room_col=mix(room_col,vec3(.12,.116,.095)*(.57+.47*grit),shades);
            float rib=1.-smoothstep(.031,.057,abs(fract((rear.x+.032)*4.)-.5));
            room_col*=1.-.56*rib*back_wall*step(.69,rear.y);
            room_col+=vec3(.079,.062,.031)*panel*back_wall*step(.852,room_id)*step(.36,rear.y);
            float unlit = step(.18,floor_id)*step(.23,room_id);
            vec2 shard = vec2(step(.28,id)*unlit,0.);
            if (unlit > .5 && id > .28 && id < .77) {
                shard.x = .39;
                if (aa < .055) {
                    vec2 pieces = fracture(glass_uv,fract(id*17.3),aa);
                    shard = mix(pieces,shard,smoothstep(.024,.055,aa));
                }
            }
            float glint = shard.y*(.022+.145*id)*(1.-.72*drip);
            vec3 reflect_dir = mat3(INV_VIEW_MATRIX) * reflect(-VIEW,NORMAL);
            float horizon = smoothstep(-.18,.66,reflect_dir.y);
            float azimuth = (reflect_dir.x+reflect_dir.z)*6.;
            float profile = .074+.49*hash21(vec2(floor(azimuth),salt));
            float next_profile = .074+.49*hash21(vec2(floor(azimuth)+1.,salt));
            float roof = mix(profile,next_profile,smoothstep(.77,1.,fract(azimuth)));
            float skyline = 1.-smoothstep(roof-.06,roof+.06,reflect_dir.y);
            vec3 glass = mix(vec3(.036,.064,.079),vec3(.131,.21,.24),horizon) * (.71+.56*id);
            glass *= 1.-.46*skyline;
            float grime = clamp(.38*reveal + .31*drip + .21*scar,0.,1.);
            glass = mix(glass,vec3(.024,.032,.033),grime);
            float fresnel = pow(1.-clamp(dot(VIEW,NORMAL),0.,1.),4.);
            vec3 reflection = glass*(.28+.23*horizon+.44*fresnel)*(1.-.63*grime);
            float sky_strip = smoothstep(.03,.13,reflect_dir.y)*(1.-smoothstep(.13,.31,reflect_dir.y));
            reflection += vec3(.12,.161,.158)*sky_strip*fresnel*(1.-grime);
            vec3 pane_col = mix(room_col,glass,shard.x);
            vec3 inside = mix(pane_col,iron,rim);
            if (inset < 0.) inside = limestone * wash * (.13+.34*step(inner.y,0.));
            float lip = 1.-smoothstep(.01,.037+aa,abs(opening+.042));
            vec3 jamb_col = col*(.48+.56*lip)*(1.-.32*scar);
            float cut = smoothstep(-aa,aa,opening);
            col = mix(jamb_col,inside,cut);
            vec3 interior = vec3(.0008,.0014,.0023)+room_col*.066;
            bounce = mix(bounce,mix(interior + reflection*shard.x+glint*vec3(.78,.87,1.),iron*.081,rim),cut);
            float channel = cut*step(0.,inset);
            float glass_mask = shard.x * (1.-rim) * channel;
            float frame_mask = rim * channel;
            metal = alloy.b * frame_mask;
            mat_rough = mix(mix(mat_rough, .098+.37*grime,glass_mask),alloy.g,frame_mask);
            mat_rough = mix(mat_rough,.12,clamp(shard.y,0.,1.)*channel);
            occlusion = mix(occlusion,mix(.95-.31*reveal,alloy.r,rim),channel);
            spec = mix(.32,.56,glass_mask);
            bump = 1.-channel;
            slope_detail = cast_slope*bump + metal_slope*frame_mask*.68;
        }
    } else {
        bounce += col*.046;
    }
    vec3 layer=weather_layer(wp,normalize(outward),crust.r,TIME);
    weather_finish(layer,wp,col,mat_rough);
    slope_detail*=1.-.81*layer.y;
    slope_detail+=vec2(.18,-.34)*layer.z;
    metal*=1.-layer.y;
    NORMAL_MAP = vec3(.5 + .5*slope_detail,1.);
    NORMAL_MAP_DEPTH = .89;
    AO = occlusion;
    AO_LIGHT_AFFECT = .4;
    ALBEDO = col;
    METALLIC = metal;
    ROUGHNESS = mat_rough;
    SPECULAR = spec;
    EMISSION = bounce + col * (1. - metal) * occlusion * rain_indirect(wp, outward);
}
