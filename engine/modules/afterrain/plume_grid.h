#pragma once

#include "core/io/image.h"
#include "core/templates/hash_map.h"
#include "core/object/worker_thread_pool.h"
#include "scene/3d/node_3d.h"

// The compute pass consumes an immutable snapshot. Workers never query
// nodes, access rendering resources, or share a writable bucket.
class AfterRainPlumeGrid : public RefCounted {
	GDCLASS(AfterRainPlumeGrid, RefCounted);
	struct Solid {
		Transform3D pose;
		Vector3 size;
		bool pipe = false;
	};
	struct Job {
		Vector<Solid> source;
		HashMap<int, Vector<Solid>> overrides;
		Ref<Image> image;
	};
	static constexpr int SIDE = 272;
	static constexpr int WIDTH = 1024;
	Vector<Solid> solids;
	HashMap<int, Vector<Solid>> replacements;
	Job job;
	WorkerThreadPool::TaskID task = WorkerThreadPool::INVALID_TASK_ID;
	bool dirty = false;
	static void pack(void *data);
	void finish();

protected:
	static void _bind_methods();

public:
	Ref<Image> bake(Node3D *root);
	void replace(int id, const Transform3D &pose, const PackedVector3Array &boxes);
	Ref<Image> poll();
	~AfterRainPlumeGrid();
};
