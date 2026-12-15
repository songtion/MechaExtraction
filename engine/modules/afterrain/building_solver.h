#pragma once

#include "structural_support.h"
#include "collapse_geometry.h"
#include "core/math/transform_3d.h"
#include "core/templates/hash_map.h"

// No scene objects, rendering calls or managed callbacks. Owned by one
// queued worker per raid, in impact order, with parallel spatial setup.
class BuildingSolver {
public:
	enum { COLLIDERS = 8192, SHELLS = 128 };
	struct Member {
		Transform3D pose;
		Vector3 size;
		AABB bounds;
		CollapseGeometry::Layout layout;
		Vector<AABB> parts;
		Vector<StructuralSupport> storeys;
		Vector<AABB> missing;
		int tower = -1;
		bool removed = false;
		struct Mark { Vector3 point; float wear; };
		Vector<Mark> marks;
	};
	struct Hit {
		Vector3 point;
		Vector3 normal;
		float power;
		int tower;
		bool indirect;
		bool blast;
	};
	struct Change {
		int id;
		AABB void_space;
		int slot = -1;
		Vector<AABB> parts;
		bool gone;
		Vector3 point;
		Vector3 lean;
		Vector<AABB> windows;
		Vector3 normal;
		bool detached = false;
		bool bay = false;
		Vector<AABB> deck_cuts;
		int corner = -1;
		int level = 0;
		bool indirect = false;
		PackedFloat32Array strength;
		Array pieces;
		Dictionary motion;
	};
	float gravity = 9.8f;
	FacadeLayout facade;
	WallSection::Library library;
	Vector<Member> members;
	Vector<Change> changes;
	void index_members();
	void impact(const Hit &hit);

private:
	int occupied = 0;
	int active = 0;
	bool reserve(const Member &m, int remaining);
	HashMap<Vector2i, Vector<int>> cells;
	static Vector2i cell(const Vector3 &at);
	static void prepare(void *data, uint32_t i);
	bool supported(const Member &child) const;
	void release_bay(int id, int wall, const Hit &hit, Vector3 face);
	void detach(int id, Vector3 at, int floor, int corner, bool indirect);
	void propagate(int id, const AABB &affected);
	void fail(int id, Vector3 at, bool indirect = true);
};
