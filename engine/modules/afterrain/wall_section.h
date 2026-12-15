#pragma once

#include "core/math/aabb.h"
#include "core/templates/vector.h"

namespace WallSection {
// Local coordinates. A deep solid becomes a shell on the first through cut.
Vector<AABB> shell(const Vector3 &size);
Vector<AABB> subtract(const Vector<AABB> &input, const AABB &hole);
AABB opening(const Vector3 &size, Vector3 point, int axis, int side, float power);
}
