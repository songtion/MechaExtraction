#include "afterrain_buildings.h"
#include "core/object/class_db.h"
#include "scene/3d/multimesh_instance_3d.h"
#include "scene/3d/physics/collision_shape_3d.h"
#include "scene/resources/3d/box_shape_3d.h"

void AfterRainBuildings::_bind_methods() {
	ClassDB::bind_method(D_METHOD("build", "root"), &AfterRainBuildings::build);
	ClassDB::bind_method(D_METHOD("submit", "point", "normal", "power", "tower", "indirect", "blast"), &AfterRainBuildings::submit);
	ClassDB::bind_method(D_METHOD("poll"), &AfterRainBuildings::poll);
	ClassDB::bind_method(D_METHOD("idle"), &AfterRainBuildings::idle);
	ClassDB::bind_method(D_METHOD("atlas"), &AfterRainBuildings::atlas);
	ClassDB::bind_method(D_METHOD("support", "point", "size", "power"), &AfterRainBuildings::support);
}

int AfterRainBuildings::build(Node3D *root) {
	if (!root || !idle() || !links.is_empty()) {
		return 0;
	}
	// Snapshot scene data here. Worker jobs never touch a Node or MultiMesh.
	HashMap<Vector3i, Vector<int>> lookup;
	TypedArray<Node> boxes = root->find_children("*", "CollisionShape3D", true, false);
	for (int i = 0; i < boxes.size(); ++i) {
		Object *node = boxes[i];
		CollisionShape3D *shape = Object::cast_to<CollisionShape3D>(node);
		if (!shape || shape->is_disabled()) {
			continue;
		}
		int tower = int(shape->get_parent()->get_meta("load_bearing", -1));
		if (tower < 0 && !shape->has_meta("map_member")) {
			continue;
		}
		Ref<BoxShape3D> box = shape->get_shape();
		if (box.is_null()) {
			continue;
		}
		BuildingSolver::Member m;
		m.pose = shape->get_global_transform();
		m.size = box->get_size();
		m.tower = tower;
		if (!m.size.is_finite() || MIN(m.size.x, MIN(m.size.y, m.size.z)) < .03f) {
			continue;
		}
		Link link;
		link.shape = shape->get_instance_id();
		lookup[Vector3i((m.pose.origin * 32).round())].push_back(links.size());
		links.push_back(link);
		solver.members.push_back(m);
	}
	TypedArray<Node> batches = root->find_children("*", "MultiMeshInstance3D", true, false);
	for (int i = 0; i < batches.size(); ++i) {
		Object *node = batches[i];
		MultiMeshInstance3D *instance = Object::cast_to<MultiMeshInstance3D>(node);
		if (!instance || !instance->has_meta("map_batch")) {
			continue;
		}
		Ref<MultiMesh> batch = instance->get_multimesh();
		Transform3D world = instance->get_global_transform();
		for (int k = 0; k < batch->get_instance_count(); ++k) {
			Transform3D pose = world * batch->get_instance_transform(k);
			const Vector<int> *candidates = lookup.getptr(Vector3i((pose.origin * 32).round()));
			if (!candidates) {
				continue;
			}
			for (int j : *candidates) {
				const BuildingSolver::Member &m = solver.members[j];
				if (links[j].slot >= 0 || pose.basis.get_scale().abs().distance_to(m.size) > .018f ||
						pose.basis.get_column(0).normalized().dot(m.pose.basis.get_column(0)) < .999f) {
					continue;
				}
				Link &link = links.write[j];
				link.batch = batch;
				link.slot = k;
				link.tint = batch->get_instance_color(k);
				break;
			}
		}
	}
	Node *district = root->get_node_or_null(NodePath("AfterRain"));
	if (district && district->has_meta("facade_layout")) {
		solver.facade.build(district->get_meta("facade_layout"));
	}
	solver.index_members();
	return links.size();
}

void AfterRainBuildings::submit(Vector3 point, Vector3 normal, float power, int tower, bool indirect, bool blast) {
	if (power > 0 && Math::is_finite(power) && point.is_finite() && normal.is_finite() && normal.length_squared() > .01f) {
		queue.push_back({ point, normal.normalized(), power, tower, indirect, blast });
		dispatch();
	}
}

void AfterRainBuildings::solve(void *self) {
	AfterRainBuildings *world = static_cast<AfterRainBuildings *>(self);
	for (const BuildingSolver::Hit &hit : world->work) {
		world->solver.impact(hit);
	}
}

void AfterRainBuildings::dispatch() {
	if (task != WorkerThreadPool::INVALID_TASK_ID || queue.is_empty()) {
		return;
	}
	work = queue;
	queue.clear();
	task = WorkerThreadPool::get_singleton()->add_native_task(solve, this, true, "AfterRain wall contacts");
}

void AfterRainBuildings::finish() {
	if (task != WorkerThreadPool::INVALID_TASK_ID) {
		WorkerThreadPool::get_singleton()->wait_for_task_completion(task);
		task = WorkerThreadPool::INVALID_TASK_ID;
	}
}

Array AfterRainBuildings::poll() {
	Array out;
	if (task == WorkerThreadPool::INVALID_TASK_ID || !WorkerThreadPool::get_singleton()->is_task_completed(task)) {
		return out;
	}
	finish();
	for (const BuildingSolver::Change &change : solver.changes) {
		const Link &link = links[change.id];
		const BuildingSolver::Member &m = solver.members[change.id];
		CollisionShape3D *shape = Object::cast_to<CollisionShape3D>(ObjectDB::get_instance(link.shape));
		if (!shape || !shape->is_inside_tree()) {
			continue;
		}
		shape->set_disabled(true);
		if (link.slot >= 0) {
			link.batch->set_instance_transform(link.slot, Transform3D(Basis().scaled(Vector3(.001f,.001f,.001f)), Vector3(0,-1000,0)));
		}
		PackedVector3Array boxes;
		for (const AABB &part : change.parts) {
			boxes.push_back(part.get_center());
			boxes.push_back(part.size);
		}
		Dictionary info;
		info["id"] = change.id;
		info["render_bound"] = link.slot >= 0;
		info["pose"] = m.pose;
		info["size"] = m.size;
		info["tower"] = m.tower;
		info["gone"] = change.gone;
		info["point"] = change.point;
		info["lean"] = change.lean;
		info["tint"] = link.tint;
		info["parts"] = boxes;
		info["plume"] = int((m.tower >= 0 ? shape->get_parent() : shape)->get_meta("plume_offset", -1));
		info["opening"] = change.void_space;
		info["normal"] = change.normal;
		Array windows;
		for (const AABB &bay : change.windows) {
			windows.push_back(bay);
		}
		info["windows"] = windows;
		out.push_back(info);
		if (m.tower < 0 || !change.gone) {
			// Include projecting mullions, ledges and rain hoods.
			AABB cut = change.void_space.grow(change.gone ? .78f : .085f);
			if (!change.gone) {
				Vector3 offset = m.pose.xform_inv(change.point) / m.size;
				int face = offset.abs().max_axis_index();
				Vector3 extension = m.pose.basis.get_column(face) * (offset[face] < 0 ? -.88f : .88f);
				cut = cut.merge(AABB(cut.position + extension, cut.size));
			}
			mask.add(cut);
		}
	}
	solver.changes.clear();
	dispatch();
	return out;
}

bool AfterRainBuildings::idle() const {
	return task == WorkerThreadPool::INVALID_TASK_ID && queue.is_empty();
}

Ref<Image> AfterRainBuildings::atlas() const {
	return mask.encode();
}

Dictionary AfterRainBuildings::support(Vector3 point, Vector3 size, float power) {
	Dictionary result;
	if (MIN(size.x, size.z) > .01f && point.is_finite() && size.is_finite() && power > 0.f && Math::is_finite(power)) {
		result["failed"] = bearing.apply(point, size, power);
		result["strength"] = bearing.state();
		result["lean"] = bearing.eccentricity;
	}
	return result;
}

AfterRainBuildings::~AfterRainBuildings() {
	finish();
}
