#pragma once

#include "core/object/ref_counted.h"
#include "scene/3d/light_3d.h"
#include "scene/resources/environment.h"

// Per-view lighting state. Profiles contain art direction, never scene paths
// or map IDs. Only configure() and weather() touch render resources (main thread).
class AfterRainAtmosphere : public RefCounted {
	GDCLASS(AfterRainAtmosphere, RefCounted);

	Color fog, ambient, beam;
	float density = 0, volume = 0, fill = 0, direct = 0, softness = 0;
	bool sheltered = false;
	Vector4 last = Vector4(-1, -1, -1, -1);
	float last_power = -1;
	Ref<Environment> environment;
	ObjectID light_id;

protected:
	static void _bind_methods();

public:
	void configure(const Ref<Environment> &p_environment, DirectionalLight3D *p_light, const Dictionary &p_profile, bool p_forward, bool p_local_gi);
	void weather(const Vector4 &p_state, double p_seconds);
};
