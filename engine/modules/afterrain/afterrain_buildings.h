#pragma once

#include "building_solver.h"
#include "building_mask.h"
#include "core/object/ref_counted.h"
#include "core/object/worker_thread_pool.h"
#include "scene/3d/node_3d.h"
#include "scene/resources/multimesh.h"

class AfterRainBuildings : public RefCounted {
	GDCLASS(AfterRainBuildings, RefCounted);
	struct Link {
		ObjectID shape;
		Ref<MultiMesh> batch;
		Ref<Material> material;
		int slot = -1;
		Color tint;
	};
	Vector<Link> links;
	BuildingSolver solver;
	BuildingMask mask;
	Vector<BuildingSolver::Hit> queue;
	Vector<BuildingSolver::Hit> work;
	WorkerThreadPool::TaskID task = WorkerThreadPool::INVALID_TASK_ID;
	static void solve(void *self);
	void dispatch();
	void finish();
	StructuralSupport bearing;

protected:
	static void _bind_methods();

public:
	#ifdef TOOLS_ENABLED
	static Dictionary bake();
#endif
	int build(Node3D *root);
	void submit(Vector3 point, Vector3 normal, float power, int tower, bool indirect, bool blast);
	Array poll();
	bool idle() const;
	Ref<Image> atlas() const;
	Dictionary support(Vector3 point, Vector3 size, float power);
	~AfterRainBuildings();
};
