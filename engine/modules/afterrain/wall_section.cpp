#include "wall_section.h"

static void retain_box(Vector<AABB> &out, const Vector3 &low, const Vector3 &high) {
	Vector3 s = high - low;
	if (s.x >= .032f && s.y >= .032f && s.z >= .032f) {
		out.push_back(AABB(low, s));
	}
}

Vector<AABB> WallSection::subtract(const Vector<AABB> &input, const AABB &hole) {
	Vector<AABB> result;
	for (const AABB &part : input) {
		if (!part.intersects(hole)) {
			result.push_back(part);
			continue;
		}
		AABB cut = part.intersection(hole);
		Vector3 low = part.position, high = part.get_end();
		// Partition into non-overlapping strips. Both collision and rendering
		// consume this exact partition, including after overlapping cuts.
		for (int axis = 0; axis < 3; axis++) {
			Vector3 end = high;
			end[axis] = cut.position[axis];
			retain_box(result, low, end);
			low[axis] = end[axis];
			Vector3 start = low;
			start[axis] = cut.get_end()[axis];
			retain_box(result, start, high);
			high[axis] = start[axis];
		}
	}
	return result;
}

Vector<AABB> WallSection::shell(const Vector3 &size) {
	Vector<AABB> result;
	const Vector3 half = size * .5f;
	result.push_back(AABB(-half, size));
	if (MIN(size.x, size.z) < 5.f || size.y < 3.2f) {
		return result;
	}
	// Leave the roof, a weather skin and walkable slabs. The local origin
	// of the old solid was at its center, not the base of the building.
	Vector3 inner = half - Vector3(.44f, .32f, .44f);
	AABB room(-inner, inner * 2);
	room.position.y = -half.y - .01f;
	room.size.y = size.y - .31f;
	result = subtract(result, room);
	int floors = MAX(1, int(Math::round(size.y / 3.7f)));
	for (int i = 1; i < floors; i++) {
		result.push_back(AABB(Vector3(-inner.x, size.y * (float(i) / floors - .5f) - .23f, -inner.z),
				Vector3(inner.x * 2, .23f, inner.z * 2)));
	}
	return result;
}

AABB WallSection::opening(const Vector3 &size, Vector3 point, int axis, int side, float power) {
	const float span = CLAMP(1.16f + .24f * power, 1.25f, 2.8f);
	const bool hollow = MIN(size.x, size.z) >= 5.f && size.y >= 3.2f;
	const float depth = hollow ? (axis == 1 ? .55f : .96f) : MIN(size[axis], 4.8f);
	Vector3 half(span, span * 1.16f, span);
	half[axis] = depth * .5f + .025f;
	point[axis] = side * (size[axis] - depth) * .5f;
	if (axis != 1 && point.y - half.y < -size.y * .5f + .55f) {
		point.y = -size.y * .5f + half.y - .04f;
	}
	return AABB(point - half, half * 2);
}
