#include "screen_effects.h"
#include "core/object/class_db.h"
#include "servers/rendering/renderer_rd/uniform_set_cache_rd.h"

void AfterRainScreenEffects::_bind_methods() {
	ClassDB::bind_method(D_METHOD("setup", "source"), &AfterRainScreenEffects::setup);
	ClassDB::bind_method(D_METHOD("render", "buffers", "sun", "seconds", "lens", "shafts", "adaptive"), &AfterRainScreenEffects::render);
	ClassDB::bind_method(D_METHOD("release"), &AfterRainScreenEffects::release);
}

bool AfterRainScreenEffects::setup(const String &source) {
	RD *rd = RD::get_singleton();
	if (!rd || source.is_empty()) {
		return false;
	}
	release();
	String error;
	RD::ShaderStageSPIRVData stage;
	stage.shader_stage = RD::SHADER_STAGE_COMPUTE;
	stage.spirv = rd->shader_compile_spirv_from_source(stage.shader_stage, source, RD::SHADER_LANGUAGE_GLSL, &error);
	ERR_FAIL_COND_V_MSG(stage.spirv.is_empty(), false, error);
	Vector<RD::ShaderStageSPIRVData> stages;
	stages.push_back(stage);
	shader = rd->shader_create_from_spirv(stages, "AfterRain Optics");
	ERR_FAIL_COND_V(shader.is_null(), false);
	pipeline = rd->compute_pipeline_create(shader);
	point = rd->sampler_create(RD::SamplerState());
	return pipeline.is_valid() && point.is_valid();
}

bool AfterRainScreenEffects::render(const Ref<RenderSceneBuffersRD> &buffers, Vector4 sun, float seconds, bool lens, bool shafts, bool adaptive) {
	RD *rd = RD::get_singleton();
	UniformSetCacheRD *cache = UniformSetCacheRD::get_singleton();
	if (!rd || !cache || !pipeline.is_valid() || buffers.is_null() ||
			!buffers->has_texture("forward_clustered", "normal_roughness")) {
		return false;
	}
	const Size2i size = buffers->get_internal_size();
	if (size.x < 1 || size.y < 1) {
		return false;
	}
	const Size2i one(1, 1);
	const Size2i half = (size + one) / 2, quarter = (half + one) / 2, eighth = (quarter + one) / 2;
	auto texture = [&](const StringName &name, Size2i extent) {
		if (!buffers->has_texture(context, name)) {
			buffers->create_texture(context, name, RD::DATA_FORMAT_R16G16B16A16_SFLOAT, RD::TEXTURE_USAGE_STORAGE_BIT,
					RD::TEXTURE_SAMPLES_1, extent, 1, 1, true, false);
		}
		return buffers->get_texture(context, name);
	};
	RID halo = texture("halo", half), veil = texture("veil", quarter);
	RID optics = texture("optics", eighth), glints = texture("glints", eighth);
	struct Push {
		int32_t width, height, pass, flags;
		float sun[4];
		float seconds, reset, adaptive, pad;
	};
	static_assert(sizeof(Push) == 48);
	const Size2i extent[] = { half, quarter, eighth, size, one };
	for (uint32_t view = 0; view < buffers->get_view_count(); ++view) {
		StringName key("exposure_" + itos(view));
		bool reset = !buffers->has_texture(context, key);
		RID images[] = { buffers->get_internal_texture(view), halo,
			buffers->get_texture_slice("forward_clustered", "normal_roughness", view, 0),
			buffers->get_depth_texture(view), veil, optics, texture(key, one), glints };
		LocalVector<RD::Uniform> uniforms;
		uniforms.resize(8);
		for (int i = 0; i < 8; ++i) {
			RD::Uniform &u = uniforms[i];
			u.binding = i;
			u.uniform_type = RD::UNIFORM_TYPE_IMAGE;
			if (i == 2 || i == 3) {
				u.uniform_type = RD::UNIFORM_TYPE_SAMPLER_WITH_TEXTURE;
				u.append_id(point);
			}
			u.append_id(images[i]);
		}
		RID set = cache->get_cache_vec(shader, 0, uniforms);
		ERR_FAIL_COND_V(set.is_null(), false);
		auto list = rd->compute_list_begin();
		rd->compute_list_bind_compute_pipeline(list, pipeline);
		rd->compute_list_bind_uniform_set(list, set, 0);
		// Extraction, wide bloom, ghosts, eye adaptation, final composite.
		for (int pass : { 0, 1, 2, 4, 3 }) {
			if ((pass == 4 && !adaptive) || (pass == 2 && !lens)) {
				continue;
			}
			if (pass != 0) {
				rd->compute_list_add_barrier(list);
			}
			Push constants = { size.x, size.y, pass, int(lens) + 2 * int(shafts),
				{ float(sun.x), float(sun.y), float(sun.z), float(sun.w) },
				CLAMP(seconds, 0.f, .1f), float(reset), float(adaptive), 0.f };
			rd->compute_list_set_push_constant(list, &constants, sizeof(constants));
			rd->compute_list_dispatch(list, (extent[pass].x + 7) / 8, (extent[pass].y + 7) / 8, 1);
		}
		rd->compute_list_end();
	}
	return true;
}

void AfterRainScreenEffects::release() {
	RD *rd = RD::get_singleton();
	if (rd && shader.is_valid()) {
		rd->free_rid(shader);
	}
	if (rd && point.is_valid()) {
		rd->free_rid(point);
	}
	shader = pipeline = point = RID();
}

AfterRainScreenEffects::~AfterRainScreenEffects() {
	release();
}
