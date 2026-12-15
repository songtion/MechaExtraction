#pragma once

#include "core/object/ref_counted.h"
#include "servers/rendering/renderer_rd/storage_rd/render_scene_buffers_rd.h"

// Owns the render-thread pipeline. The compositor supplies its material
// program and the current frame. History belongs to each viewport and eye.
class AfterRainScreenEffects : public RefCounted {
	GDCLASS(AfterRainScreenEffects, RefCounted);
	RID shader;
	RID pipeline;
	RID point;
	StringName context = "afterrain_highlights";

protected:
	static void _bind_methods();

public:
	bool setup(const String &source);
	bool render(const Ref<RenderSceneBuffersRD> &buffers, Vector4 sun, float seconds, bool lens, bool shafts, bool adaptive);
	void release();
	~AfterRainScreenEffects();
};
