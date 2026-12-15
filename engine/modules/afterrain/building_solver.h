#pragma once

#include "structural_support.h"
#include "facade_layout.h"
#include "core/math/transform_3d.h"
#include "core/templates/hash_map.h"

// No scene objects, rendering calls or managed callbacks. Owned by one
// queued worker per raid, in impact order, with parallel spatial setup.
class BuildingSolver {
public:
	struct Member {
		Transform3D pose;
		Vector3 size;
		AABB bounds;
		Vector<AABB> parts;
		StructuralSupport supports;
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
		Vector<AABB> parts;
		bool gone;
		Vector3 point;
		Vector3 lean;
		Vector<AABB> windows;
		Vector3 normal;
	};
	FacadeLayout facade;
	Vector<Member> members;
	Vector<Change> changes;
	void index_members();
	void impact(const Hit &hit);

private:
	HashMap<Vector2i, Vector<int>> cells;
	static Vector2i cell(const Vector3 &at);
	static void prepare(void *data, uint32_t i);
	bool supported(const Member &child) const;
	void fail(int id, Vector3 at);
};
