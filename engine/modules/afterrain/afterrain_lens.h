#pragma once

#include "scene/3d/camera_3d.h"

class AfterRainLens : public RefCounted {
	GDCLASS(AfterRainLens, RefCounted);
	Vector3 sampled, previous;
	float depth = 13.f, focus = 13.f, timer = 0.f, zoom = 0.f, aperture = 0.f;
	bool valid = false;

protected:
	static void _bind_methods();

public:
	void sample(Camera3D *camera, float delta, bool aim, uint32_t mask);
	float update(Camera3D *camera, Vector3 subject, float delta, bool aim, bool framed, float viewport_height);
	void reset() { valid = false; timer = 0.f; depth = 13.f; }
};
