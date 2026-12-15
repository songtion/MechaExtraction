#pragma once

#include "core/math/aabb.h"
#include "core/math/color.h"
#include "core/math/plane.h"
#include "core/templates/vector.h"

struct GeometryClusters {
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
	int leaves = 0;
	int split(int p_first, int p_count);
	bool select(int p_node, const Vector3 &p_eye, const Plane *p_planes, float p_focal, bool p_culled);
};
