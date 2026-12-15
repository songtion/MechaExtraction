shader_type spatial;
render_mode cull_back, depth_draw_never, fog_disabled, diffuse_burley, specular_schlick_ggx;
#include "exposure.gdshaderinc"
#include "shards.gdshaderinc"
#include "damage.gdshaderinc"
uniform sampler2D scene : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D distance_buffer : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D mill_detail : repeat_enable, filter_linear_mipmap;
uniform float glass_ior : hint_range(1.0,1.7) = 1.52;
uniform float thickness_m = .012;
varying vec3 wp;
// The hash and mullion count must agree across every triangle in this bay.
// Perspective interpolation can move even a constant integer across floor().
varying flat vec4 layout_data;
varying flat vec2 span;

void vertex() {
    layout_data=INSTANCE_CUSTOM;
    span=vec2(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz));
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    if(length(MODEL_MATRIX[3].xyz-CAMERA_POSITION_WORLD)>35.) VERTEX=vec3(0.);
}

float view_depth(vec2 uv,mat4 inverse) {
    vec4 r=inverse*vec4(uv*2.-1.,textureLod(distance_buffer,uv,0.).r,1.);
    return -r.z/max(r.w,.00001);
}

#include "res://scripts/afterrain/building_mask.gdshaderinc"
void fragment() {
    if (wall_removed(wp)) discard;
    float dist=length(VERTEX);
    if (dist>=30.) discard;
    vec2 room=layout_data.yz+vec2(1.,-1.)*layout_data.x;
    float count=floor(layout_data.w);
    float pane=floor(UV.x*count);
    float id=hash21(room*vec2(3.,7.)+vec2(11.*pane,5.));
    vec2 cell=vec2(fract(UV.x*count),UV.y);
    float aa=clamp(max(fwidth(UV.x)*span.x,fwidth(UV.y)*span.y),.001,.085);
    if (id<=.12 || hash21(room)<=.085) discard;
    vec2 shard=vec2(1.,0.);
    if(id>.28 && id<.77) shard=fracture(cell,fract(id*17.3),aa);
    if(damaged) {
        vec3 face;
        vec3 outside_dir=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
        vec4 hit=glass_hit(wp,outside_dir,UV,span,count,fract(layout_data.w),face);
        if(hit.w>0.) {
            vec2 cut=split_lite(wp,hit,face,aa);
            if(cut.x<0.) discard;
            shard.y=max(shard.y,cut.y);
        }
    }
    if(shard.x<.005 && shard.y<.005) discard;

    vec2 edge=min(cell,1.-cell)*span/vec2(count,1.);
    float gasket=1.-smoothstep(.027,.14,min(edge.x,edge.y));
    vec2 p=UV*span+vec2(id,layout_data.x*.013);
    vec4 grit=texture(mill_detail,p*.62);
    float trail=texture(mill_detail,p*vec2(1.9,.12)).a;
    float grime=clamp(.44*gasket+.19*trail+.08*grit.a,0.,1.);
    vec3 outside=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
    vec3 wet=weather_layer(wp,outside,grime,TIME);
    vec3 up=VIEW_MATRIX[1].xyz;
    vec3 right=normalize(cross(up,NORMAL));
    vec2 bow=(cell-.5)*vec2(.021,.013)+vec2(id-.5,fract(id*11.)-.5)*.019;
    float detail=1.-smoothstep(.009,.055,aa);
    vec2 slope=bow+(grit.rg-.5)*.011*detail+vec2(.056,-.09)*wet.z;
    vec3 facet=right*(id-.52)+up*(fract(id*91.)-.48);
    vec3 n=normalize(NORMAL+right*slope.x+up*slope.y+facet*shard.y*.34);

    // Air -> slab -> air. Intersect the second ray with the opaque
    // surface behind this pixel. A parallel plate displaces, not magnifies.
    vec3 ray=refract(-VIEW,n,1./glass_ior);
    float path=thickness_m/max(.31,-dot(ray,NORMAL));
    vec3 back=VERTEX+ray*path;
    vec3 out_ray=refract(ray,normalize(n-facet*(shard.y*.19+wet.z*.028)),glass_ior);
    float opaque_z=view_depth(SCREEN_UV,INV_PROJECTION_MATRIX);
    vec3 hit=back+out_ray*max(0.,(opaque_z+back.z)/max(.08,-out_ray.z));
    vec4 proj=PROJECTION_MATRIX*vec4(hit,1.);
    vec2 uv=proj.xy/max(.001,proj.w)*.5+.5;
    float separation=view_depth(uv,INV_PROJECTION_MATRIX)+VERTEX.z;
    vec2 bound=min(uv,1.-uv)*VIEWPORT_SIZE;
    float valid=smoothstep(.003,.028,separation)*smoothstep(.0,2.,min(bound.x,bound.y));
    vec3 transmitted=textureLod(scene,mix(SCREEN_UV,uv,valid),0.).rgb;
    // Two dielectric boundaries, with an iron-green tint along longer paths.
    float grazing=pow(1.-clamp(dot(n,VIEW),0.,1.),5.);
    float f0=(glass_ior-1.)/(glass_ior+1.);
    float fresnel=mix(f0*f0,1.,grazing);
    float loss=2.*fresnel/(1.+fresnel);
    if(dot(out_ray,out_ray)<.01) loss=1.;
    vec3 attenuation=exp(-path*vec3(10.2,3.9,5.8));
    NORMAL=n;
    ALBEDO=vec3(.032,.045,.042)*grime;
    float chip=clamp(shard.y*1.67,0.,1.);
    float film=mix(.043+.168*grime,.035,chip);
    // Prefilter the reflection of subpixel chips without blurring the room.
    float spread=min(.018,.2*dot(fwidth(n),fwidth(n)));
    ROUGHNESS=sqrt(film*film+spread);
    SPECULAR=mix(clamp(f0*2.5,0.,1.),.85,chip);
    CLEARCOAT=.82-.38*grime;
    CLEARCOAT_ROUGHNESS=.037+.102*grime+.035*(1.-detail);
    EMISSION=transmitted*attenuation*(1.-loss)*(1.-.64*grime);
    EMISSION+=vec3(.44,.54,.5)*chip*(.13+.42*pow(max(0.,n.y),3.)+.37*grazing);
    ALPHA=clamp(shard.x+shard.y,0.,1.);
}
