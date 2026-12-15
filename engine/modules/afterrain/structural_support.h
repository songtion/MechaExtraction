#pragma once

#include "core/variant/variant.h"

// Coordinates are local to the bearing footprint, measured from its base.
struct StructuralSupport {
	float strength[4] = { 1, 1, 1, 1 };
	Vector3 eccentricity;
	int lost_corner = -1;
	static Vector3 corner(int i);
	bool apply(const Vector3 &at, const Vector3 &size, float load);
	PackedFloat32Array state() const;
};
