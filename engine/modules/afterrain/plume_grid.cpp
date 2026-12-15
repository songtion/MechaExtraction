#include "plume_grid.h"
#include "core/object/class_db.h"
#include "scene/3d/multimesh_instance_3d.h"
#include "scene/3d/physics/collision_shape_3d.h"
#include "scene/3d/physics/static_body_3d.h"
#include "scene/resources/3d/box_shape_3d.h"
#include "scene/resources/3d/primitive_meshes.h"

void AfterRainPlumeGrid::_bind_methods() {
	ClassDB::bind_method(D_METHOD("bake", "root"), &AfterRainPlumeGrid::bake);
	ClassDB::bind_method(D_METHOD("replace", "id", "pose", "boxes"), &AfterRainPlumeGrid::replace);
	ClassDB::bind_method(D_METHOD("poll"), &AfterRainPlumeGrid::poll);
}

Ref<Image> AfterRainPlumeGrid::bake(Node3D *root) {
	if (!root || !solids.is_empty()) {
		return Ref<Image>();
	}
	Node *hall = root->get_node_or_null(NodePath("Foundry"));
	TypedArray<Node> colliders = root->find_children("*", "CollisionShape3D", true, false);
	for (int i = 0; i < colliders.size(); i++) {
		Object *node = colliders[i];
		auto *shape = Object::cast_to<CollisionShape3D>(node);
		auto *body = shape ? Object::cast_to<StaticBody3D>(shape->get_parent()) : nullptr;
		if (!body || !(body->get_collision_layer() & 1) || shape->is_disabled() || (hall && body->get_parent() == hall)) {
			continue;
		}
		Ref<BoxShape3D> box = shape->get_shape();
		if (box.is_null()) {
			continue;
		}
		if (body->has_meta("load_bearing")) {
			body->set_meta("plume_offset", solids.size());
		}
		if (shape->has_meta("map_member")) {
			shape->set_meta("plume_offset", solids.size());
		}
		Transform3D t = shape->get_global_transform();
		solids.push_back({ t.orthonormalized(), box->get_size() * t.basis.get_scale().abs(), false });
	}
	int pipes = 0;
	if (hall) {
		TypedArray<Node> batches = hall->find_children("*", "MultiMeshInstance3D", true, false);
		for (int i = 0; i < batches.size(); i++) {
			Object *node = batches[i];
			auto *instance = Object::cast_to<MultiMeshInstance3D>(node);
			Ref<MultiMesh> batch = instance->get_multimesh();
			if (batch.is_null()) {
				continue;
			}
			Ref<Mesh> mesh = batch->get_mesh();
			bool pipe = Object::cast_to<CylinderMesh>(mesh.ptr()) != nullptr;
			if (!pipe && !Object::cast_to<BoxMesh>(mesh.ptr())) {
				continue;
			}
			Transform3D base = instance->get_global_transform();
			for (int k = 0; k < batch->get_instance_count(); k++) {
				Transform3D t = base * batch->get_instance_transform(k);
				Vector3 size = t.basis.get_scale().abs();
				if (size.y >= .21f && size.x >= .097f && size.z > .001f) {
					solids.push_back({ t.orthonormalized(), size, pipe });
					pipes += pipe;
				}
			}
		}
	}
	job.source = solids;
	task = WorkerThreadPool::get_singleton()->add_native_task(pack, &job, true, "AfterRain initial smoke grid");
	finish();
	print_line(vformat("PLUME_GRID boxes=%d cylinders=%d bytes=%d native=1", solids.size() - pipes, pipes, job.image->get_height() * WIDTH * 16));
	return job.image;
}

void AfterRainPlumeGrid::pack(void *data) {
	Job &snapshot = *static_cast<Job *>(data);
	auto slot = [](float x) { return CLAMP(int(Math::floor(x * .25f)) + SIDE / 2, 0, SIDE - 1); };
	Vector<Vector<int>> cells;
	cells.resize(SIDE * SIDE);
	Vector<int> *cell = cells.ptrw();
	Vector<Color> texels;
	texels.resize(SIDE * SIDE);
	auto add = [&](const Solid &s) {
		Vector3 half = s.size * .5f;
		Vector3 p = s.pose.origin;
		AABB aabb = s.pose.xform(AABB(-half, s.size)).grow(1.7f);
		Quaternion q = s.pose.basis.get_rotation_quaternion();
		int start = texels.size();
		texels.push_back(Color(p.x, p.y, p.z, s.pipe ? 1.f : 0.f));
		texels.push_back(Color(half.x, half.y, half.z, aabb.size.y * .5f));
		texels.push_back(Color(q.x, q.y, q.z, q.w));
		for (int z = slot(aabb.position.z); z <= slot(aabb.get_end().z); z++) {
			for (int x = slot(aabb.position.x); x <= slot(aabb.get_end().x); x++) {
				cell[z * SIDE + x].push_back(start);
			}
		}
	};
	for (int i = 0; i < snapshot.source.size(); ++i) {
		const Vector<Solid> *parts = snapshot.overrides.getptr(i);
		if (parts) {
			for (const Solid &part : *parts) {
				add(part);
			}
		} else {
			add(snapshot.source[i]);
		}
	}
	for (int i = 0; i < SIDE * SIDE; ++i) {
		const Vector<int> &list = cell[i];
		texels.write[i] = Color(texels.size(), list.size(), 0, 0);
		for (int j = 0; j < list.size(); j += 4) {
			Color group;
			for (int k = 0; k < 4 && j + k < list.size(); k++) {
				group[k] = list[j + k];
			}
			texels.push_back(group);
		}
	}
	const int rows = (texels.size() + WIDTH - 1) / WIDTH;
	PackedByteArray bytes;
	bytes.resize(WIDTH * rows * sizeof(Color));
	memcpy(bytes.ptrw(), texels.ptr(), texels.size() * sizeof(Color));
	snapshot.image = Image::create_from_data(WIDTH, rows, false, Image::FORMAT_RGBAF, bytes);
}

void AfterRainPlumeGrid::replace(int id, const Transform3D &pose, const PackedVector3Array &boxes) {
	if (id < 0 || id >= solids.size() || (boxes.size() % 2)) {
		return;
	}
	Vector<Solid> &parts = replacements[id];
	parts.clear();
	for (int i = 0; i < boxes.size(); i += 2) {
		parts.push_back({ Transform3D(pose.basis, pose.xform(boxes[i])), boxes[i + 1], false });
	}
	dirty = true;
}

Ref<Image> AfterRainPlumeGrid::poll() {
	Ref<Image> result;
	if (task != WorkerThreadPool::INVALID_TASK_ID) {
		if (!WorkerThreadPool::get_singleton()->is_task_completed(task)) {
			return result;
		}
		finish();
		result = job.image;
	}
	if (dirty) {
		dirty = false;
		// Only copy the sparse override map. The original district stays immutable.
		job.overrides = replacements;
		task = WorkerThreadPool::get_singleton()->add_native_task(pack, &job, false, "AfterRain refresh smoke grid");
	}
	return result;
}

void AfterRainPlumeGrid::finish() {
	if (task != WorkerThreadPool::INVALID_TASK_ID) {
		WorkerThreadPool::get_singleton()->wait_for_task_completion(task);
		task = WorkerThreadPool::INVALID_TASK_ID;
	}
}

AfterRainPlumeGrid::~AfterRainPlumeGrid() {
	finish();
}
