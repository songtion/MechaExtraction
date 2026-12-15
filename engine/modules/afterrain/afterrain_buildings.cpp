#include "afterrain_buildings.h"
#include "fracture_patterns.h"
#include "core/object/class_db.h"
#include "core/io/file_access.h"
#include "core/config/project_settings.h"
#include "scene/3d/multimesh_instance_3d.h"
#include "scene/3d/physics/collision_shape_3d.h"
#include "scene/resources/3d/box_shape_3d.h"

#ifdef TOOLS_ENABLED
Dictionary AfterRainBuildings::bake() {
	return WallSection::bake();
}
#endif

void AfterRainBuildings::_bind_methods() {
#ifdef TOOLS_ENABLED
	ClassDB::bind_static_method("AfterRainBuildings", D_METHOD("bake"), &AfterRainBuildings::bake);
#endif
	ClassDB::bind_integer_constant(get_class_static(), StringName(), "COLLIDERS", BuildingSolver::COLLIDERS);
	ClassDB::bind_integer_constant(get_class_static(), StringName(), "SHELLS", BuildingSolver::SHELLS);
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
	Ref<FileAccess> file = FileAccess::open("res://scripts/afterrain/collapse.bin", FileAccess::READ);
	ERR_FAIL_COND_V_MSG(file.is_null(), 0, "Missing AfterRain collapse library. Run the editor bake before packaging.");
	const Variant baked = file->get_var(false);
	ERR_FAIL_COND_V_MSG(baked.get_type() != Variant::DICTIONARY || !solver.library.load(baked) || !mask.load(baked), 0, "Invalid AfterRain collapse library.");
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
				link.material = instance->get_material_override();
				link.slot = k;
				link.tint = batch->get_instance_color(k);
				break;
			}
		}
	}
	Node *district = root->get_node_or_null(NodePath("AfterRain"));
	if (district && district->has_meta("facade_layout")) {
		solver.facade.build(district->get_meta("facade_layout"), district->get_meta("facade_codes", PackedColorArray()));
	}
	solver.gravity = GLOBAL_GET("physics/3d/default_gravity");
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
			link.batch->set_instance_transform(link.slot, Transform3D(Basis().scaled(Vector3(.001f, .001f, .001f)), Vector3(0, -1000, 0)));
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
		info["material"] = link.material;
		info["detached"] = change.detached;
		info["bay"] = change.bay;
		const bool aligned = m.tower < 0 && m.pose.basis.is_equal_approx(Basis());
		const int profile = change.slot < 0 ? -1 : (change.id + change.slot) % FracturePatterns::COUNT;
		info["profile"] = profile;
		// The first entry is the wall. Subsequent entries follow deck_cuts
		// in the order in which the solver released the remaining seats.
		for (int i = 0; i < change.deck_cuts.size(); ++i) {
			const Dictionary deck = change.pieces[i+1];
			const int variant = (change.id + int(deck["slot"])) % FracturePatterns::COUNT;
			mask.add(change.deck_cuts[i].grow(.002f), aligned ? 1 + variant + FracturePatterns::COUNT : 0);
		}
		info["pieces"] = change.pieces;
		info["motion"] = change.motion;
		info["corner"] = change.corner;
		info["level"] = change.level;
		info["strength"] = change.strength;
		info["indirect"] = change.indirect;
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
		if (m.tower < 0 || !change.detached || change.bay) {
			// Include projecting mullions, ledges and rain hoods.
			AABB cut = change.void_space.grow(change.gone ? .78f : .085f);
			if (change.detached && !change.bay && !change.gone) {
				// Clear trim only on the outer faces, never across the surviving
				// floor or the adjacent, still supported side of a corner.
				for (int axis : { 0, 2 }) {
					if (Math::abs(change.void_space.position[axis] - m.bounds.position[axis]) < .01f) {
						cut.position[axis] -= .7f;
						cut.size[axis] += .7f;
					}
					if (Math::abs(change.void_space.get_end()[axis] - m.bounds.get_end()[axis]) < .01f) {
						cut.size[axis] += .7f;
					}
				}
			}
			if (!change.detached || change.bay) {
				Vector3 offset = m.pose.xform_inv(change.point) / m.size;
				int face = offset.abs().max_axis_index();
				Vector3 extension = m.pose.basis.get_column(face) * (offset[face] < 0 ? -.88f : .88f);
				cut = cut.merge(AABB(cut.position + extension, cut.size));
			}
			int code = 0;
			if (aligned && profile >= 0 && Math::abs(change.normal.y) < .01f && m.size.y >= 2.6f) {
				const int axis = change.normal.abs().max_axis_index();
				code = (1 + profile + axis * FracturePatterns::COUNT) * (change.normal[axis] < 0.f ? -1 : 1);
			}
			mask.add(cut,code);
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
