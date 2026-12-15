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
layout(push_constant,std430) uniform Params { ivec4 pass_size; vec4 sun; };

// Integrate the visible sky along rays to the projected sun. Reverse-Z
// rejects roofs and leaf silhouettes. Interleaved jitter softens banding.
vec3 shafts(ivec2 p,ivec2 dims,float z) {
    if(sun.z<=.001 || z<.000001) return vec3(0.);
    vec2 uv=(vec2(p)*2.+1.)/vec2(dims);
    vec2 ray=sun.xy-uv;
    float r=length(ray*vec2(float(dims.x)/float(dims.y),1.));
    float forward=1.-smoothstep(.1,1.23,r);
    float fog=1.-exp(-max(0.,sun.w/z-1.6)*.062);
    if(forward*fog<.015) return vec3(0.);
    float noise=fract(52.982*fract(dot(vec2(p),vec2(.06711056,.00583715))));
    float lit=0.;
    for(int i=0;i<24;i++) {
        float t=(float(i)+noise)/24.;
        vec2 sample_uv=uv+ray*(t*.92);
        if(any(lessThan(sample_uv,vec2(0.))) || any(greaterThanEqual(sample_uv,vec2(1.)))) break;
        float scene_z=textureLod(depth_tex,sample_uv,0.).r;
        float sky=1.-smoothstep(.000001,sun.w/180.,scene_z);
        lit+=sky*(1.-t*.67);
    }
    return vec3(1.,.91,.61)*(lit/16.)*sun.z*forward*fog*1.34;
}
// Distant landmarks opt out of the city's short-range fog. Keep their
// silhouette, with atmospheric fill instead of clipping to paper white.
float distant(float d) {
    return d>0. ? 1.-smoothstep(sun.w/1380.,sun.w/780.,d) : 0.;
}
void main() {
    ivec2 p=ivec2(gl_GlobalInvocationID.xy);
    ivec2 dims=pass_size.xy;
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
            float threshold=mix(.88,2.9,smoothstep(.14,.78,rough));
            if(d<.000001) threshold=1.84;
            float excess=max(0.,peak-threshold);
            sum+=c*((1.-distant(d))*min(5.,excess)*smoothstep(0.,.52,excess)/max(.001,peak));
            z=max(z,d);
        }
        imageStore(halo,p,vec4(sum*.25+shafts(p,dims,z),z*512.));
        return;
    }
    if(any(greaterThanEqual(p,dims))) return;
    float z=texelFetch(depth_tex,p,0).r*512.;
    vec3 glow=vec3(0.);
    vec2 center=(vec2(p)+.5)*.5-.5;
    float total=0.;
    for(int y=-2;y<=2;y++) for(int x=-2;x<=2;x++) {
        ivec2 q=p/2+ivec2(x,y);
        vec4 s=imageLoad(halo,clamp(q,ivec2(0),last));
        vec2 o=vec2(q)-center;
        float w=exp2(-.57*dot(o,o));
        float near_mask=1.-smoothstep(.08,.54,(z-s.a)/max(.00001,z));
        glow+=s.rgb*(w*near_mask);
        total+=w;
    }
    vec4 raw=imageLoad(hdr,p);
    float haze=distant(z/512.);
    if(haze>0.) {
        vec3 color=max(raw.rgb,vec3(0.));
        vec3 air=vec3(.26,.338,.315)+.39*color/(1.+color);
        raw.rgb=mix(raw.rgb,air,haze);
    }
    raw.rgb+=glow*(.27/max(.01,total))/(1.+.29*raw.rgb);
    imageStore(hdr,p,raw);
}
"""
var rd: RenderingDevice
var shader: RID
var pipeline: RID
var point: RID
var dispatched := false
var light := Vector4(-4.,-4.,0.,.05)
var shafts_enabled := not OS.get_cmdline_user_args().has("--no-rain-shafts")

func aim(uv: Vector2, energy: float, camera_near: float) -> void:
	var amount := 0. if not shafts_enabled or uv.x < -1.5 else clampf(energy*.39,0.,1.5)
	RenderingServer.call_on_render_thread(set_light.bind(Vector4(uv.x,uv.y,amount,camera_near)))

func set_light(value: Vector4) -> void:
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

func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and rd:
		if shader.is_valid():
			rd.free_rid(shader)
		if point.is_valid():
			rd.free_rid(point)

func binding(slot: int, image: RID) -> RDUniform:
	var uniform := RDUniform.new()
	uniform.binding = slot
	if slot < 2:
		uniform.uniform_type = RenderingDevice.UNIFORM_TYPE_IMAGE
	else:
		uniform.uniform_type = RenderingDevice.UNIFORM_TYPE_SAMPLER_WITH_TEXTURE
		uniform.add_id(point)
	uniform.add_id(image)
	return uniform

func _render_callback(_stage: int, data: RenderData) -> void:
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
	var halo := buffers.get_texture(CONTEXT,&"halo")
	for view in buffers.get_view_count():
		var color := buffers.get_color_layer(view)
		var normal := buffers.get_texture_slice(&"forward_clustered",&"normal_roughness",view,0,1,1)
		var depth := buffers.get_depth_layer(view)
		var uniforms: Array[RDUniform] = [binding(0,color),binding(1,halo),binding(2,normal),binding(3,depth)]
		var descriptor := UniformSetCacheRD.get_cache(shader,0,uniforms)
		var list := rd.compute_list_begin()
		rd.compute_list_bind_compute_pipeline(list,pipeline)
		rd.compute_list_bind_uniform_set(list,descriptor,0)
		for stage in 2:
			if stage == 1:
				rd.compute_list_add_barrier(list)
			var extent := half_size if stage == 0 else size
			var params := PackedInt32Array([size.x,size.y,stage,0]).to_byte_array()
			params.append_array(PackedFloat32Array([light.x,light.y,light.z,light.w]).to_byte_array())
			rd.compute_list_set_push_constant(list,params,32)
			rd.compute_list_dispatch(list,(extent.x+7)/8,(extent.y+7)/8,1)
		rd.compute_list_end()
	dispatched = true
