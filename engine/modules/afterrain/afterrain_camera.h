#pragma once

#include "core/object/ref_counted.h"
#include "scene/3d/camera_3d.h"
#include "scene/resources/3d/sphere_shape_3d.h"

// One instance per view. No game objects, actions or scene paths are stored.
class AfterRainCamera : public RefCounted {
	GDCLASS(AfterRainCamera, RefCounted);
	Ref<SphereShape3D> probe;
	Vector3 focus;
	float arm_scale = 1.f;
	Vector3 rig = Vector3(1.31f, 1.29f, 4.06f);
	Vector3 home = rig;
	float field = 57.f;
	uint32_t mask = 1;
	bool initialized = false;
	float clearance(Camera3D *camera, Vector3 pivot, Vector3 arm);

protected:
	static void _bind_methods();

public:
	AfterRainCamera();
	void configure(Vector3 offset, float fov, uint32_t collision_mask);
	Vector3 rest(Camera3D *camera, Vector3 at, Basis view);
	void follow(Camera3D *camera, Vector3 at, Vector3 velocity, Basis view, float delta, float rush, int mode);
	void reset() { initialized = false; }
};
