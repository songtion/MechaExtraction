#pragma once

#include "core/object/ref_counted.h"

class AfterRainCollapse : public RefCounted {
	GDCLASS(AfterRainCollapse, RefCounted);

protected:
	static void _bind_methods();

public:
	static Dictionary release(const Array &pieces, Transform3D pose, Vector3 lean, Vector3 point, float gravity);
	static PackedVector3Array split(const Array &pieces, Transform3D pose, Vector3 center, Vector3 contact, float speed, Vector3 incident, Vector3 spin);
	static Vector3 transfer(float speed, float mass);
};
