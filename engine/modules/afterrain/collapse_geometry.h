#pragma once

#include "facade_layout.h"
#include "wall_section.h"
#include "core/math/transform_3d.h"

namespace CollapseGeometry {
struct Piece {
	AABB bounds;
	int floor;
	int zones;
	int above = -1;
	int below = -1;
	bool attached = true;
	Vector<FacadeLayout::Face> faces;
	Dictionary snapshot(int index, const Transform3D &pose) const;
};

struct Layout {
	Vector<Piece> pieces;
	AABB paths[5];
	void bind(const Vector<WallSection::Cell> &cells, Vector3 size, int floors, const Transform3D &pose, const FacadeLayout &facade);
	int nearest(Vector3 point) const;
};
}
