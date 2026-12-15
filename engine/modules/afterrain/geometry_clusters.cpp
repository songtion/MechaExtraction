#include "geometry_clusters.h"

int GeometryClusters::split(int p_first, int p_count) {
	int node = tree.size();
	Cluster cluster;
	cluster.first = p_first;
	cluster.count = p_count;
	cluster.bounds.position = faces[p_first].corners[0];
	for (int i = p_first; i < p_first + p_count; ++i) {
		for (const Vector3 &v : faces[i].corners) {
			cluster.bounds.expand_to(v);
		}
	}
	tree.push_back(cluster);
	if (p_count <= 48) {
		++leaves;
		return node;
	}
	// Spatial median with a balanced fallback for long coincident beams.
	int axis = cluster.bounds.get_longest_axis_index();
	real_t pivot = cluster.bounds.get_center()[axis];
	int mid = p_first;
	Face *data = faces.ptrw();
	for (int i = p_first; i < p_first + p_count; ++i) {
		if (data[i].corners[0][axis] + data[i].corners[2][axis] < 2 * pivot) {
			SWAP(data[mid], data[i]);
			++mid;
		}
	}
	if (mid - p_first < p_count / 4 || mid - p_first > p_count * 3 / 4) {
		mid = p_first + p_count / 2;
	}
	split(p_first, mid - p_first);
	int right = split(mid, p_first + p_count - mid);
	tree.write[node].right = right;
	return node;
}

bool GeometryClusters::select(int p_node, const Vector3 &p_eye, const Plane *p_planes, float p_focal, bool p_culled) {
	Cluster &c = tree.write[p_node];
	const Vector3 nearest = p_eye.clamp(c.bounds.position, c.bounds.get_end());
	const real_t distance = p_eye.distance_to(nearest);
	// Prefetch just outside the frustum. Hysteresis avoids repeated uploads on
	// a camera sway or an orbit along a streaming boundary.
	bool cold = c.level == 3;
	bool outside = p_culled || distance > (cold ? 126 : 143);
	for (int i = 0; i < 6 && !outside; ++i) {
		const Plane &plane = p_planes[i];
		outside = plane.distance_to(c.bounds.get_support(-plane.normal)) > (cold ? 6 : 12);
	}
	if (cold && outside) {
		return false;
	}
	if (c.right >= 0) {
		c.level = outside ? 3 : 0;
		bool left_changed = select(p_node + 1, p_eye, p_planes, p_focal, outside);
		bool right_changed = select(c.right, p_eye, p_planes, p_focal, outside);
		return left_changed || right_changed;
	}
	const float pixels_per_metre = p_focal / MAX(0.1f, distance);
	int level = 3;
	if (!outside) {
		if (pixels_per_metre * 0.06f >= (c.level == 0 ? 0.82f : 1.02f)) {
			level = 0;
		} else if (pixels_per_metre * 0.20f >= (c.level <= 1 ? 1.20f : 1.50f)) {
			level = 1;
		} else {
			level = 2;
		}
	}
	bool changed = c.level != level;
	c.level = level;
	return changed;
}
