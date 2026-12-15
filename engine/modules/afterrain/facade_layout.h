#pragma once

#include "core/math/aabb.h"
#include "core/templates/hash_map.h"
#include "core/variant/variant.h"

// A facade strip carries its original corner, horizontal run and window
// spacing. Store it once, independent of the visual LOD or current weather.
class FacadeLayout {
	struct Strip {
		Vector3 corner;
		Vector3 along;
		Vector3 normal;
		float pitch, height, style;
		int columns;
	};
	Vector<Strip> strips;
	HashMap<Vector2i, Vector<int>> cells;
	static Vector2i key(Vector3 point);

public:
	void build(const PackedVector3Array &source);
	Vector<AABB> glazing(const AABB &opening, Vector3 point, Vector3 normal, const AABB &member, bool tower) const;
};
