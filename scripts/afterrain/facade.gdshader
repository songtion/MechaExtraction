shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
#include "irradiance.gdshaderinc"
#include "relief.gdshaderinc"
#include "exposure.gdshaderinc"

uniform sampler2D masonry : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D wall_orm : repeat_enable, filter_linear_mipmap_anisotropic;
#include "micro.gdshaderinc"
uniform sampler2D mortar_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D mill_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cast_orm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap;
varying vec3 wp;
varying vec3 outward;
uniform bool open_bays = false;

#include "shards.gdshaderinc"
#include "damage.gdshaderinc"
instance uniform vec4 moving_bay = vec4(0.);
instance uniform vec2 moving_layout = vec2(0.);
instance uniform vec3 moving_code = vec3(0.);
void vertex() {
    if (moving_bay.z > 0.) {
        UV = moving_bay.xy + vec2(UV.x, 1. - UV.y) * moving_bay.zw;
        UV2 = moving_layout;
        COLOR = vec4(moving_code, 1.);
    }
    wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
    outward = MODEL_NORMAL_MATRIX * NORMAL;
    // Keep the overlay and the backing concrete in distinct depth layers
    // at long range. Bias toward the eye by at most 4 mm, not toward the sky.
    vec3 view_pos = (MODELVIEW_MATRIX * vec4(VERTEX,1.)).xyz;
    float pull = (UV2.x>1. ? .002 : .004) * smoothstep(18.,112.,-view_pos.z);
    if (moving_bay.z <= 0.) VERTEX += transpose(mat3(MODELVIEW_MATRIX)) * (-view_pos * pull / max(.01,length(view_pos)));
}

#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    float cut_distance;
    if (wall_cut(wp,cut_distance)) discard;
    if(damaged && collapsed(wp)) discard;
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
    grain_finish(mortar_detail,p*.534,length(VERTEX),.87+.22*worn_lip,false,cast_slope,wash,cast_data.g);
    vec3 col = COLOR.rgb * wash;
    vec3 bounce = vec3(.0018,.0033,.0053);
    float mat_rough = clamp(cast_data.g - damp*.16 + moss*.12,.44,.98);
    float metal = 0.;
    float occlusion = cast_data.r;
    vec2 slope_detail = cast_slope;
    float spec = .32;
    float glaze = 0.;
    float bump = 1.;
    if (UV2.x > 1.) {
        // COLOR is interpolated even on a quad with four identical values.
        // Restore the packed integer before hashing to keep each pane
        // stable under perspective and movement at glancing angles.
        vec3 code = floor(COLOR.rgb * 255. + .5);
        float salt = code.r;
        float style = code.g / 255.;
        float bay = UV2.x;
        float h = abs(UV2.y);
        float storey = floor(UV.y / 3.7);
        bool physical = UV2.y < 0. && storey < 2.;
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
        bool occupied = ceiling >= 2.76 && (physical || room_id > .047);
        if (open_bays && physical && occupied && opening>.012 && length(VERTEX)<30.) discard;
        if (occupied && opening > -.095) {
            vec2 local = vec2(x-jamb,fy-low);
            vec2 size = vec2(bay-2.*jamb,high-low);
            vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
            vec3 across = cross(vec3(0.,1.,0.),outward);
            vec2 slope = vec2(dot(eye,across),eye.y) / max(dot(eye,outward),.25);
            vec2 inner = physical ? local : local - slope * .158;
            vec2 border = min(inner,size-inner);
            float inset = min(border.x,border.y);
            float count = style < .43 ? 3. : 2.;
            float unit = size.x/count;
            float pane = floor(inner.x/unit);
            vec2 glass_uv = vec2(fract(inner.x/unit),inner.y/size.y);
            float id = hash21(room*vec2(3.,7.)+vec2(pane*11.,5.));
            float fitting = min(glass_uv.x,1.-glass_uv.x)*unit;
            float crossbar = abs(inner.y - size.y*(.63+.12*step(.4,style)));
            if (physical) {
                if(storey>.5 && style<=.34) crossbar=10.;
            } else {
                if (room_id < .45 || floor_id < .19) crossbar = 10.;
                if (room_id < .16 && id < .64) fitting = 10.;
            }
            float frame = min(min(inset-.034,fitting),crossbar);
            float rim = 1. - smoothstep(.029-aa*.4,.04+aa*.36,frame);
            // Leave only the black rubber seal on the pane itself. The
            // projecting profile occludes it as the viewing angle changes.
            float gasket=physical ? 1.-smoothstep(20.,31.,length(VERTEX)) : 0.;
            rim=mix(rim,1.-smoothstep(.024-aa*.31,.032+aa*.23,frame),gasket);
            float relief = 1.-smoothstep(.011,.021+aa,abs(frame-.028));
            vec3 iron = mix(vec3(.051,.055,.057),vec3(.235,.093,.036),smoothstep(.18,.67,drip*.6+scar*.35+age*.21));
            grain_finish(mill_detail,p*.91,length(VERTEX),.81,true,metal_slope,iron,alloy.g);
            iron *= (.58+1.22*grit)*alloy.r;
            iron = mix(iron,vec3(.149,.061,.024),.56*(1.-alloy.b));
            iron += relief*vec3(.06,.052,.039);
            iron *= 1.-.5*smoothstep(.28,.85,scar*drip);
            iron=mix(iron,vec3(.008,.011,.012),gasket);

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
            if(physical && room_id>.13) unlit=1.;
            vec2 shard = vec2(step(.28,id)*unlit,0.);
            if (unlit > .5 && id > .28 && id < .77) {
                shard.x = .39;
                if (aa < .055) {
                    vec2 pieces = fracture(glass_uv,fract(id*17.3),aa);
                    shard = mix(pieces,shard,smoothstep(.024,.055,aa));
                }
            }
            float glint = shard.y*(.005+.023*id)*(1.-.72*drip);
            vec3 reflect_dir = mat3(INV_VIEW_MATRIX) * reflect(-VIEW,NORMAL);
            float horizon = smoothstep(-.18,.66,reflect_dir.y);
            vec3 glass = mix(vec3(.036,.064,.079),vec3(.131,.21,.24),horizon) * (.71+.56*id);
            glass *= .43;
            float sealing=1.-smoothstep(.035,.128,frame);
            float grime=clamp(.29*reveal+.32*sealing+.115*drip+.081*scar,0.,1.);
            glass = mix(glass,vec3(.024,.032,.033),grime);
            float fresnel = pow(1.-clamp(dot(VIEW,NORMAL),0.,1.),4.);
            vec3 reflection = glass*(.28+.23*horizon+.44*fresnel)*(1.-.63*grime);
            float sky_strip = smoothstep(.03,.13,reflect_dir.y)*(1.-smoothstep(.13,.31,reflect_dir.y));
            reflection += vec3(.12,.161,.158)*sky_strip*fresnel*(1.-grime);
            // The dielectric film catches the sky, direct highlights and
            // local probe/SSR. Leave the dark room visible under intact glass.
            vec3 pane_col = mix(room_col,mix(room_col*.41,glass,.29+.19*grime),shard.x);
            pane_col*=1.-.52*sealing;
            vec3 inside = mix(pane_col,iron,rim);
            if (inset < 0.) inside = limestone * wash * (.13+.34*step(inner.y,0.));
            float lip = 1.-smoothstep(.01,.037+aa,abs(opening+.042));
            vec3 jamb_col = col*(.48+.56*lip)*(1.-.32*scar);
            float cut = smoothstep(-aa,aa,opening);
            col = mix(jamb_col,inside,cut);
            vec3 interior = vec3(.0008,.0014,.0023)+room_col*.066;
            bounce = mix(bounce,mix(interior + reflection*shard.x*.41+glint*vec3(.78,.87,1.),iron*.081,rim),cut);
            float channel = cut*step(0.,inset);
            float glass_mask = shard.x * (1.-rim) * channel;
            float frame_mask = rim * channel;
            metal = alloy.b * frame_mask*(1.-gasket);
            glaze=glass_mask*(1.-.76*grime);
            float steel=mix(.55,clamp(alloy.g*.67,.18,.42),alloy.b);
            mat_rough = mix(mix(mat_rough, .043+.24*grime,glass_mask),mix(steel,.72,gasket),frame_mask);
            mat_rough = mix(mat_rough,.12,clamp(shard.y,0.,1.)*channel);
            occlusion = mix(occlusion,mix(.95-.31*reveal,alloy.r,rim),channel);
            spec = mix(.32,.84,glass_mask);
            bump = 1.-channel;
            slope_detail = cast_slope*bump + metal_slope*frame_mask*.68;
            vec2 bow=(glass_uv-.5)*vec2(.015,.009);
            slope_detail += glaze*(metal_slope*.014+vec2(id-.5,age-.5)*.032+bow);
            slope_detail += vec2(id-.5,.36)*shard.y*channel*.41;
        }
    } else {
        bounce += col*.046;
    }
    // Break the finish back to exposed aggregate along the actual cut.
    // Keep the pane and its metal surround free of masonry.
    if (cut_distance<.15 && glaze<.01 && metal<.1) {
        vec4 chips=texture(mortar_detail,p*1.32);
        float loss=1.-smoothstep(.012,.072+.056*chips.a,cut_distance);
        float edge_shadow=smoothstep(.0,.032,cut_distance);
        vec3 core=vec3(.195,.169,.136)*(.48+.9*chips.b)*(.44+.56*edge_shadow);
        col=mix(col,core,loss*.93);
        mat_rough=mix(mat_rough,.94,loss);
        slope_detail+=loss*(chips.rg-.5)*.96;
        occlusion*=1.-loss*.31;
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
    CLEARCOAT = glaze*.91*(1.-layer.y);
    CLEARCOAT_ROUGHNESS = .035+.105*(1.-glaze);
    EMISSION = bounce + col * (1. - metal) * occlusion * rain_indirect(wp, outward);
}
