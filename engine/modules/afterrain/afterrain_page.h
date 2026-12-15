#pragma once

#include "core/object/ref_counted.h"
#include "core/variant/typed_array.h"
#include "scene/3d/mesh_instance_3d.h"

// One page is one existing batch of architectural details. The wall underneath
// is always present. This permits dropping thin disconnected faces without
// opening holes in the building or having to stitch neighbouring pages.
class AfterRainPage : public RefCounted {
	GDCLASS(AfterRainPage, RefCounted);

	struct Face {
		Vector3 corners[4];
		Vector3 normal;
		float tangent[4];
		Color color;
		uint8_t last_level = 0;
	};
	struct Cluster {
		AABB bounds;
		int first = 0;
		int count = 0;
		int right = -1;
		int level = 3;
	};
	Vector<Face> faces;
	Vector<Cluster> tree;
	int triangles = 0;
	int uploads = 0;
	int leaves = 0;
	int split(int p_first, int p_count);
	bool select(int p_node, const Vector3 &p_eye, const Plane *p_planes, float p_focal, bool p_culled);
	void upload(MeshInstance3D *p_instance);

protected:
	static void _bind_methods();

public:
	bool build(const Array &p_arrays);
	bool refresh(MeshInstance3D *p_instance, const Vector3 &p_eye, const TypedArray<Plane> &p_planes, float p_focal);
	Dictionary stats() const;
};
