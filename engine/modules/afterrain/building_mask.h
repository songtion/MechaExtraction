#pragma once

#include "core/io/image.h"
#include "core/math/aabb.h"

// Sparse 32 m cells for disconnected facade and window batches.
class BuildingMask {
	Vector<AABB> cuts;
public:
	void add(const AABB &bounds);
	Ref<Image> encode() const;
};
