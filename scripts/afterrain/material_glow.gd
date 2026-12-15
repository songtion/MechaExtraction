extends CompositorEffect
# Forward+ only. Extract pre-tonemap specular peaks at half resolution.
# Alpha stores reverse Z. Protect near silhouettes from distant glare.
const CONTEXT := &"afterrain_highlights"
const COMPUTE := """
#version 450
layout(local_size_x=8,local_size_y=8,local_size_z=1) in;
layout(set=0,binding=0,rgba16f) uniform restrict image2D hdr;
layout(set=0,binding=1,rgba16f) uniform restrict image2D halo;
layout(set=0,binding=2) uniform sampler2D surface;
layout(set=0,binding=3) uniform sampler2D depth_tex;
layout(set=0,binding=4,rgba16f) uniform restrict image2D veil;
layout(set=0,binding=5,rgba16f) uniform restrict image2D optics;
layout(set=0,binding=6,rgba16f) uniform restrict image2D exposure_history;
layout(set=0,binding=7,rgba16f) uniform restrict image2D glints;
layout(push_constant,std430) uniform Params { ivec4 pass_size; vec4 sun; vec4 adaptation; };

// One group samples 32 x 32 strata. Limit the influence of pin lights,
// but give large bright openings more weight than a pure geometric mean.
shared vec3 moments[64];
void meter(ivec2 dims) {
    int lane=int(gl_LocalInvocationIndex);
    vec3 sample_sum=vec3(0.);
    for(int j=0;j<4;j++) for(int i=0;i<4;i++){
        vec2 uv=(vec2(gl_LocalInvocationID.xy)+vec2(i,j)*8.+.5)/32.;
        vec3 c=imageLoad(hdr,ivec2(uv*vec2(dims))).rgb;
        float y=clamp(dot(c,vec3(.2126,.7152,.0722)),.009,2.7);
        vec2 axis=uv-.5;
        float w=.24+exp2(-10.*dot(axis,axis));
        sample_sum+=w*vec3(log2(y),smoothstep(.58,2.04,y),1.);
    }
    moments[lane]=sample_sum;
    barrier();
    for(int step_size=32;step_size>0;step_size/=2) {
        if(lane<step_size) moments[lane]+=moments[lane+step_size];
        barrier();
    }
    if(lane==0){
        vec2 key=moments[0].xy/moments[0].z;
        float goal=clamp(.715*(log2(.15)-key.x)-.68*key.y,-1.91,1.42);
        float ev=goal;
        if(adaptation.y<.5) {
            float previous=imageLoad(exposure_history,ivec2(0)).r;
            float rate=goal<previous ? 3.72 : .86;
            ev=mix(previous,goal,1.-exp(-rate*adaptation.x));
        }
        imageStore(exposure_history,ivec2(0),vec4(ev,exp2(ev),goal,1.));
    }
}

// Integrate the visible sky along rays to the projected sun. Reverse-Z
// rejects roofs and leaf silhouettes. Interleaved jitter softens banding.
vec3 shafts(ivec2 p,ivec2 dims,float z) {
    if((pass_size.w & 2)==0 || sun.z<=.001 || z<.000001) return vec3(0.);
    vec2 uv=(vec2(p)*2.+1.)/vec2(dims);
    vec2 ray=sun.xy-uv;
    float r=length(ray*vec2(float(dims.x)/float(dims.y),1.));
    float forward=1.-smoothstep(.1,1.23,r);
    float meters=sun.w/z;
    float fog=1.-exp(-max(0.,meters-2.3)*.046);
    if(forward*fog<.015) return vec3(0.);
    float noise=fract(52.982*fract(dot(vec2(p),vec2(.06711056,.00583715))));
    // A roof close to the receiver should leave a shadow in the haze.
    // Concentrate taps near the receiver and attenuate a segment after
    // crossing a blocker. Clear sky already scatters in the fog volume.
    float lit=0.,transmission=1.,weight=0.;
    for(int i=0;i<24;i++) {
        float u=(float(i)+noise)/24.;
        float t=u*(.4+.6*u);
        vec2 sample_uv=uv+ray*(t*.95);
        if(any(lessThan(sample_uv,vec2(0.))) || any(greaterThanEqual(sample_uv,vec2(1.)))) break;
        float scene_z=textureLod(depth_tex,sample_uv,0.).r;
        // A distant building still masks sunlight. Allow a softer transition
        // only near the far clip, where depth approaches the clear value.
        float sky=1.-smoothstep(.000001,sun.w/1450.,scene_z);
        float nearer=smoothstep(z*1.04,z*1.72,scene_z);
        transmission*=1.-.22*nearer;
        float w=(.7+.6*u)*exp2(-1.68*t);
        lit+=w*sky*transmission;
        weight+=w;
    }
    float beam=lit/max(9.,weight);
    return vec3(1.,.84,.53)*beam*sun.z*forward*fog*(.47+.57*beam);
}
// Distant landmarks opt out of the city's short-range fog. Keep their
// silhouette, with atmospheric fill instead of clipping to paper white.
float distant(float d) {
    return d>0. ? 1.-smoothstep(sun.w/950.,sun.w/340.,d) : 0.;
}
// Opposing samples cancel the slope of any plane in reverse Z. Only
// concavities contribute. Reject depth discontinuities beyond the contact
// radius so a foreground leaf cannot cast a dark halo on a distant wall.
float contact_pair(ivec2 p,ivec2 limit,ivec2 step_uv,float z,float meters,float span) {
    vec2 depths=vec2(texelFetch(depth_tex,clamp(p+step_uv,ivec2(0),limit),0).r,
                      texelFetch(depth_tex,clamp(p-step_uv,ivec2(0),limit),0).r);
    vec2 delta=(depths-z)/z;
    float gap=max(abs(delta.x),abs(delta.y))*meters;
    float weight=1.-smoothstep(.105,.39,gap);
    vec2 slope=delta*span;
    vec2 horizon=slope*inversesqrt(1.+slope*slope);
    return weight*clamp(horizon.x+horizon.y-.064,0.,1.);
}
float contact(ivec2 p,ivec2 size,float depth) {
    if(depth<=sun.w/28.) return 1.;
    float meters=sun.w/depth;
    float px=.87*float(size.y);
    float radius=clamp(.041*px/meters,1.,11.);
    int near_px=max(1,int(radius*.53+.5));
    int far_px=int(radius+.5);
    ivec2 limit=size-1;
    float edge=contact_pair(p,limit,ivec2(near_px,0),depth,meters,px/float(near_px));
    edge+=contact_pair(p,limit,ivec2(0,near_px),depth,meters,px/float(near_px));
    edge+=contact_pair(p,limit,ivec2(far_px,far_px),depth,meters,px*.707/float(far_px));
    edge+=contact_pair(p,limit,ivec2(-far_px,far_px),depth,meters,px*.707/float(far_px));
    return 1.-min(.365,.123*edge)*(1.-smoothstep(13.,28.,meters));
}
// Lens-space effects are generated only from visible HDR peaks. The
// diffuse threshold in the extraction pass keeps white walls out.
vec3 highlight(vec2 uv,ivec2 coarse) {
    if(any(lessThan(uv,vec2(0.))) || any(greaterThanEqual(uv,vec2(1.)))) return vec3(0.);
    ivec2 p=ivec2(uv*vec2(coarse+1));
    vec3 signal=vec3(0.);
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++) {
        vec3 c=imageLoad(veil,clamp(p+ivec2(x,y),ivec2(0),coarse)).rgb;
        float energy=max(max(c.r,c.g),c.b);
        signal+=c*smoothstep(.045,.42,energy);
    }
    return signal/9.;
}
vec3 lens(vec2 uv,ivec2 coarse,ivec2 dims) {
    vec2 aspect=vec2(float(dims.x)/float(dims.y),1.);
    vec2 axis=uv-.5;
    vec3 scatter=vec3(0.);
    // Short horizontal diffraction around a specular glint. The extent
    // follows the viewport rather than a fixed number of output pixels.
    for(int i=-6;i<=6;i++){
        vec2 q=uv+vec2(float(i)*.009,0.)/aspect;
        vec3 c=imageLoad(veil,clamp(ivec2(q*vec2(coarse+1)),ivec2(0),coarse)).rgb;
        scatter+=c*(exp2(-.56*abs(float(i)))*.031);
    }
    vec3 g1=highlight(.5-axis*1.32,coarse);
    vec3 g2=highlight(.5-axis*2.75,coarse);
    vec3 g3=highlight(.5+axis*.78,coarse);
    scatter+=(g1*vec3(.012,.024,.019)+g2*vec3(.036,.017,.008)+g3*vec3(.007,.011,.018));
    if(sun.z<=.001 || any(lessThan(sun.xy,vec2(0.))) || any(greaterThan(sun.xy,vec2(1.)))) return scatter;
    // Partial solar disc occlusion through trees and gaps between roofs.
    ivec2 disc=ivec2(sun.xy*vec2(dims));
    float visibility=0.;
    for(int y=-2;y<=2;y++) for(int x=-2;x<=2;x++){
        vec2 offset=vec2(x,y)*.0033/aspect;
        float z=textureLod(depth_tex,sun.xy+offset,0.).r;
        visibility+=1.-smoothstep(.0000003,.000002,z);
    }
    float exposed=smoothstep(.03,1.2,imageLoad(veil,clamp(disc/4,ivec2(0),coarse)).g);
    float border=min(min(sun.x,sun.y),min(1.-sun.x,1.-sun.y));
    float power=visibility*.04*sun.z*exposed*smoothstep(0.,.065,border);
    vec2 source=(sun.xy-.5)*aspect;
    vec2 delta=axis*aspect-source;
    float dist=length(delta);
    vec2 pupil=axis*aspect+source*.65;
    float rim=length(pupil);
    float arc=exp2(-abs(rim-.156)*173.);
    vec3 glow=vec3(.72,.56,.32)*exp2(-dist*10.5);
    glow+=vec3(.47,.37,.25)*exp2(-abs(delta.y)*132.-abs(delta.x)*8.);
    glow+=vec3(.085,.146,.095)*arc*(.34+.66*smoothstep(.02,.27,length(source)));
    glow+=vec3(.092,.059,.023)*(1.-smoothstep(.026,.043,length(axis*aspect+source*1.37)));
    glow+=vec3(.028,.053,.11)*exp2(-length(axis*aspect-source*.42)*24.);
    return scatter+glow*power;
}
// Isolate sharp HDR points from luminous areas (sky, fire, whole strips of
// glass). The centroid is sub-tile, in pixels, so the star follows the tip.
vec4 find_glint(ivec2 tile, ivec2 last,ivec2 coarse) {
    float peak=0.;
    ivec2 source=ivec2(0);
    for(int y=0;y<4;y++) for(int x=0;x<4;x++){
        ivec2 pos=min(tile*4+ivec2(x,y),last);
        vec4 sample_h=imageLoad(halo,pos);
        float v=dot(sample_h.rgb,vec3(.29,.59,.12));
        if(sample_h.w>0. && v>peak) { peak=v; source=pos; }
    }
    if(peak<.57) return vec4(0.);
    vec3 center=imageLoad(halo,source).rgb;
    vec2 offset=vec2(0.);
    float total=0.;
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++) {
        ivec2 pos=clamp(source+ivec2(x,y),ivec2(0),last);
        float v=dot(imageLoad(halo,pos).rgb,vec3(.29,.59,.12));
        if(v>peak) return vec4(0.);
        offset+=vec2(x,y)*v;
        total+=v;
    }
    float surround=dot(imageLoad(veil,min(source/2,coarse)).rgb,vec3(.29,.59,.12));
    float localized=1.-smoothstep(.23,.78,surround/peak);
    float energy=localized*smoothstep(.57,2.8,peak);
    vec2 subpixel=vec2(source-4*tile)*2.+1.+2.*offset/total;
    return vec4(subpixel,energy,clamp((center.r-center.b)/peak,-1.,1.));
}

shared uint n_glints;
shared vec4 stars[49];
void gather_glints(ivec2 dims) {
    uint lane=gl_LocalInvocationIndex;
    if(lane==0u) n_glints=0u;
    barrier();
    if(lane<49u) {
        ivec2 tile=ivec2(gl_WorkGroupID.xy)+ivec2(lane%7u,lane/7u)-3;
        if(all(greaterThanEqual(tile,ivec2(0))) && all(lessThan(tile,(dims+7)/8))) {
            vec4 star=imageLoad(glints,tile);
            if(star.z>.004) {
                star.xy+=vec2(tile*8);
                stars[atomicAdd(n_glints,1u)]=star;
            }
        }
    }
    barrier();
}
vec3 diffraction(ivec2 p) {
    vec3 rays=vec3(0.);
    for(uint i=0u;i<n_glints;i++) {
        vec4 star=stars[i];
        vec2 d=vec2(p)+.5-star.xy;
        float radius=length(d);
        if(radius>=24.) continue;
        vec2 v=abs(mat2(.978,.208,-.208,.978)*d);
        float core=exp2(-radius*.68);
        float falloff=1.-smoothstep(1.,11.+13.*star.z,radius);
        float width=.48+.67*falloff;
        float spike=exp2(-2.7*min(v.x,v.y)/width)*falloff;
        float diagonal=exp2(-1.92*abs(v.x-v.y)/width)*falloff*falloff;
        vec3 tint=vec3(1.+.27*star.w,1.,1.-.48*star.w);
        rays+=tint*star.z*(.87*core+.64*spike+.19*diagonal);
    }
    return min(rays,vec3(2.4));
}

void main() {
    ivec2 p=ivec2(gl_GlobalInvocationID.xy);
    ivec2 dims=pass_size.xy;
    if(pass_size.z==4) {
        meter(dims);
        return;
    }
    ivec2 last=(dims+1)/2-1;
    if(pass_size.z==0) {
        if(any(greaterThan(p,last))) return;
        vec3 sum=vec3(0.);
        float z=0.;
        for(int j=0;j<2;j++) for(int i=0;i<2;i++) {
            ivec2 q=min(p*2+ivec2(i,j),dims-1);
            vec3 c=max(imageLoad(hdr,q).rgb,vec3(0.));
            float d=texelFetch(depth_tex,q,0).r;
            float a=texelFetch(surface,q,0).a;
            // Dynamic objects occupy the upper half of Godot's roughness code.
            float rough=min(a,1.-a)*(255./127.);
            float peak=max(c.r,max(c.g,c.b));
            float threshold=mix(.62,2.93,smoothstep(.104,.76,rough));
            if(d<.000001) threshold=1.84;
            float excess=max(0.,peak-threshold);
            sum+=c*((1.-distant(d))*min(5.,excess)*smoothstep(0.,.52,excess)/max(.001,peak));
            z=max(z,d);
        }
        imageStore(halo,p,vec4(sum*.25+shafts(p,dims,z),z*512.));
        return;
    }
    // The wider lobe integrates the same HDR peaks after a tent reduction.
    // Preserve the brightest contributor's depth, not a blended foreground Z.
    ivec2 coarse=(dims+3)/4-1;
    if(pass_size.z==1) {
        if(any(greaterThan(p,coarse))) return;
        vec3 light=vec3(0.);
        float focus=0.,peak=0.;
        for(int y=-1;y<=2;y++) for(int x=-1;x<=2;x++) {
            vec4 s=imageLoad(halo,clamp(p*2+ivec2(x,y),ivec2(0),last));
            float w=(x==0 || x==1 ? 3. : 1.)*(y==0 || y==1 ? 3. : 1.);
            float b=w*dot(s.rgb,vec3(.24,.68,.08));
            if(b>peak) { peak=b; focus=s.a; }
            light+=w*s.rgb;
        }
        imageStore(veil,p,vec4(light/64.,focus));
        return;
    }
    if(pass_size.z==2) {
        ivec2 extent=(dims+7)/8;
        if(any(greaterThanEqual(p,extent))) return;
        vec2 uv=(vec2(p)+.5)/vec2(extent);
        imageStore(optics,p,vec4(lens(uv,coarse,dims),1.));
        imageStore(glints,p,find_glint(p,last,coarse));
        return;
    }
    // All lanes, including the viewport fringe, must reach both barriers.
    if((pass_size.w & 1)!=0) gather_glints(dims);
    if(any(greaterThanEqual(p,dims))) return;
    float z=texelFetch(depth_tex,p,0).r*512.;
    vec3 glow=vec3(0.);
    vec2 center=(vec2(p)+.5)*.5-.5;
    float total=0.;
    vec3 wide=vec3(0.);
    float spread=0.;
    vec2 mid=(vec2(p)+.5)*.25-.5;
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++) {
        ivec2 q=p/2+ivec2(x,y);
        vec4 s=imageLoad(halo,clamp(q,ivec2(0),last));
        vec2 o=vec2(q)-center;
        float w=exp2(-1.64*dot(o,o));
        float near_mask=1.-smoothstep(.08,.54,(z-s.a)/max(.00001,z));
        glow+=s.rgb*(w*near_mask);
        total+=w;
        ivec2 tile=p/4+ivec2(x,y);
        vec4 v=imageLoad(veil,clamp(tile,ivec2(0),coarse));
        vec2 d=vec2(tile)-mid;
        float weight=exp2(-1.53*dot(d,d));
        float visibility=1.-smoothstep(.05,.41,(z-v.a)/max(.00001,z));
        wide+=v.rgb*(weight*visibility);
        spread+=weight;
    }
    vec4 raw=imageLoad(hdr,p);
    float code=texelFetch(surface,p,0).a;
    float matte=smoothstep(.11,.31,min(code,1.-code)*(255./127.));
    float receiver=matte*(1.-smoothstep(.46,1.44,max(raw.r,max(raw.g,raw.b))));
    if(receiver>.01) raw.rgb*=mix(1.,contact(p,dims,z/512.),receiver);
    float haze=distant(z/512.);
    if(haze>0.) {
        vec3 color=max(raw.rgb,vec3(0.));
        vec3 air=vec3(.112,.157,.181)+.265*color/(1.+color);
        raw.rgb=mix(raw.rgb,air,haze);
    }
    vec3 scatter=glow*(.178/max(.01,total))+wide*(.153/max(.01,spread));
    if((pass_size.w & 1)!=0) {
        scatter+=diffraction(p);
        ivec2 top=(dims+7)/8-1;
        vec2 uv=(vec2(p)+.5)*vec2(top+1)/vec2(dims)-.5;
        ivec2 a=clamp(ivec2(floor(uv)),ivec2(0),top);
        ivec2 b=clamp(ivec2(floor(uv))+1,ivec2(0),top);
        vec2 f=fract(uv);
        scatter+=mix(mix(imageLoad(optics,a).rgb,imageLoad(optics,ivec2(b.x,a.y)).rgb,f.x),
                     mix(imageLoad(optics,ivec2(a.x,b.y)).rgb,imageLoad(optics,b).rgb,f.x),f.y);
    }
    raw.rgb+=scatter/(1.+.35*max(raw.rgb,vec3(0.)));
    if(adaptation.z>.5) {
        vec3 history=imageLoad(exposure_history,ivec2(0)).rgb;
        float y=dot(max(raw.rgb,vec3(0.)),vec3(.2126,.7152,.0722));
        // A bright surround reduces perceived detail below the toe. After
        // dark adaptation an opening in shade initially exceeds display white.
        float daylight=smoothstep(-.62,.83,-history.x);
        float shadow=1.-smoothstep(.025,.215,y);
        float glare=smoothstep(.15,1.45,history.x)*smoothstep(.18,.96,y);
        raw.rgb*=history.y*(1.-.52*daylight*shadow)*(1.+.53*glare);
    }
    // Compress haze after adaptation. Otherwise a dark foreground can drive
    // the distant skyline back into display white. Never compress clear sky.
    if(z>0. && z<sun.w*512./36. && sun.z>.0) {
        float meters=sun.w*512./z;
        float peak=max(raw.r,max(raw.g,raw.b));
        float over=max(peak-.247,0.);
        float shoulder=.247+over/(1.+4.25*over);
        float skyward=1.-smoothstep(.15,.87,length(sun.xy-(vec2(p)+.5)/vec2(dims)));
        float weight=smoothstep(36.,96.,meters)*(.61+.39*skyward);
        raw.rgb*=mix(1.,shoulder/max(.247,peak),weight);
    }
    imageStore(hdr,p,raw);
}
"""
var native_pass: RefCounted
var rd: RenderingDevice
var shader: RID
var pipeline: RID
var point: RID
var lens_enabled := not OS.get_cmdline_user_args().has("--no-rain-flare")
var render_lens := true
var render_shafts := true
var adaptive := not OS.get_cmdline_user_args().has("--no-rain-exposure")
var frame_seconds := .016
var dispatched := false
var light := Vector4(-4.,-4.,0.,.05)
var shafts_enabled := not OS.get_cmdline_user_args().has("--no-rain-shafts")

func aim(uv: Vector2, energy: float, camera_near: float, delta: float) -> void:
	var amount := 0. if uv.x < -1.5 else clampf(energy*.39,0.,1.5)
	RenderingServer.call_on_render_thread(set_light.bind(Vector4(uv.x,uv.y,amount,camera_near),lens_enabled,shafts_enabled,delta))

func set_light(value: Vector4, show_lens: bool, show_shafts: bool, delta: float) -> void:
	frame_seconds=clampf(delta,0.,.1)
	render_lens = show_lens
	render_shafts = show_shafts
	light = value

func _init() -> void:
	effect_callback_type = EFFECT_CALLBACK_TYPE_POST_TRANSPARENT
	access_resolved_color = true
	access_resolved_depth = true
	needs_normal_roughness = true
	RenderingServer.call_on_render_thread(setup)

func setup() -> void:
	rd = RenderingServer.get_rendering_device()
	if not rd:
		return
	if ClassDB.class_exists(&"AfterRainScreenEffects"):
		native_pass=ClassDB.instantiate(&"AfterRainScreenEffects")
		if not native_pass.call("setup",COMPUTE): push_error("Native optics pipeline failed")
		return
	# Stock editor compatibility.
	var source := RDShaderSource.new()
	source.source_compute = COMPUTE
	var spirv := rd.shader_compile_spirv_from_source(source)
	if not spirv.compile_error_compute.is_empty():
		push_error(spirv.compile_error_compute)
		return
	shader = rd.shader_create_from_spirv(spirv)
	if shader.is_valid():
		pipeline = rd.compute_pipeline_create(shader)
		point = rd.sampler_create(RDSamplerState.new())

# The WorldEnvironment can drop its last reference on the scene thread.
# Keep the native pass alive until the render queue has drained its draws.
static func release_optics(effect: RefCounted, program: RID, sampler: RID) -> void:
	if effect:
		effect.call("release")
		return
	var device := RenderingServer.get_rendering_device()
	if device:
		if program.is_valid():
			device.free_rid(program)
		if sampler.is_valid():
			device.free_rid(sampler)

func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and rd:
		RenderingServer.call_on_render_thread(release_optics.bind(native_pass,shader,point))

func binding(slot: int, image: RID) -> RDUniform:
	var uniform := RDUniform.new()
	uniform.binding = slot
	if slot != 2 and slot != 3:
		uniform.uniform_type = RenderingDevice.UNIFORM_TYPE_IMAGE
	else:
		uniform.uniform_type = RenderingDevice.UNIFORM_TYPE_SAMPLER_WITH_TEXTURE
		uniform.add_id(point)
	uniform.add_id(image)
	return uniform

func _render_callback(_stage: int, data: RenderData) -> void:
	if native_pass:
		dispatched=native_pass.call("render",data.get_render_scene_buffers(),light,frame_seconds,render_lens,render_shafts,adaptive)
		return
	if not pipeline.is_valid():
		return
	var buffers := data.get_render_scene_buffers() as RenderSceneBuffersRD
	if not buffers or not buffers.has_texture(&"forward_clustered",&"normal_roughness"):
		return
	var size := buffers.get_internal_size()
	if size.x <= 0 or size.y <= 0:
		return
	var half_size := (size+Vector2i.ONE)/2
	if not buffers.has_texture(CONTEXT,&"halo"):
		buffers.create_texture(CONTEXT,&"halo",RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT,
			RenderingDevice.TEXTURE_USAGE_STORAGE_BIT,RenderingDevice.TEXTURE_SAMPLES_1,half_size,1,1,true,false)
	var quarter_size := (half_size+Vector2i.ONE)/2
	if not buffers.has_texture(CONTEXT,&"veil"):
		buffers.create_texture(CONTEXT,&"veil",RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT,
			RenderingDevice.TEXTURE_USAGE_STORAGE_BIT,RenderingDevice.TEXTURE_SAMPLES_1,quarter_size,1,1,true,false)
	var lens_size := (quarter_size+Vector2i.ONE)/2
	if not buffers.has_texture(CONTEXT,&"optics"):
		buffers.create_texture(CONTEXT,&"optics",RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT,
			RenderingDevice.TEXTURE_USAGE_STORAGE_BIT,
			RenderingDevice.TEXTURE_SAMPLES_1,lens_size,1,1,true,false)
	var optics := buffers.get_texture(CONTEXT,&"optics")
	if not buffers.has_texture(CONTEXT,&"glints"):
		buffers.create_texture(CONTEXT,&"glints",RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT,
			RenderingDevice.TEXTURE_USAGE_STORAGE_BIT,RenderingDevice.TEXTURE_SAMPLES_1,lens_size,1,1,true,false)
	var glints := buffers.get_texture(CONTEXT,&"glints")
	var veil := buffers.get_texture(CONTEXT,&"veil")
	var halo := buffers.get_texture(CONTEXT,&"halo")
	for view in buffers.get_view_count():
		var key := StringName("exposure_" + str(view))
		var reset := not buffers.has_texture(CONTEXT,key)
		if reset:
			buffers.create_texture(CONTEXT,key,RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT,
				RenderingDevice.TEXTURE_USAGE_STORAGE_BIT,RenderingDevice.TEXTURE_SAMPLES_1,
				Vector2i.ONE,1,1,true,false)
		var history := buffers.get_texture(CONTEXT,key)
		var color := buffers.get_color_layer(view)
		var normal := buffers.get_texture_slice(&"forward_clustered",&"normal_roughness",view,0,1,1)
		var depth := buffers.get_depth_layer(view)
		var uniforms: Array[RDUniform] = [binding(0,color),binding(1,halo),binding(2,normal),binding(3,depth),binding(4,veil),binding(5,optics),binding(6,history),binding(7,glints)]
		var descriptor := UniformSetCacheRD.get_cache(shader,0,uniforms)
		var list := rd.compute_list_begin()
		rd.compute_list_bind_compute_pipeline(list,pipeline)
		rd.compute_list_bind_uniform_set(list,descriptor,0)
		var extents := [half_size,quarter_size,lens_size,size,Vector2i.ONE]
		for stage in [0,1,2,4,3]:
			if stage == 4 and not adaptive: continue
			if stage == 2 and not render_lens: continue
			if stage > 0:
				rd.compute_list_add_barrier(list)
			var extent: Vector2i = extents[stage]
			var params := PackedInt32Array([size.x,size.y,stage,int(render_lens)+2*int(render_shafts)]).to_byte_array()
			params.append_array(PackedFloat32Array([light.x,light.y,light.z,light.w]).to_byte_array())
			params.append_array(PackedFloat32Array([frame_seconds,float(reset),float(adaptive),0.]).to_byte_array())
			rd.compute_list_set_push_constant(list,params,48)
			rd.compute_list_dispatch(list,(extent.x+7)/8,(extent.y+7)/8,1)
		rd.compute_list_end()
	dispatched = true
