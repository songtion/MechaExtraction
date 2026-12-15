#pragma once

#include "core/io/image.h"
#include "core/math/aabb.h"

// Sparse 32 m cells for disconnected facade and window batches.
class BuildingMask {
	struct Cut {
		AABB box;
		int code;
	};
	Vector<Cut> cuts;
	PackedColorArray contours;
public:
	bool load(const Dictionary &data);
	void add(const AABB &bounds, int code = 0);
	Ref<Image> encode() const;
};
