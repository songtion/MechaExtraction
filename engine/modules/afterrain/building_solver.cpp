#include "building_solver.h"
#include "wall_section.h"
#include "core/object/worker_thread_pool.h"

Vector2i BuildingSolver::cell(const Vector3 &at) {
	return Vector2i(Math::floor(at.x / 16.f), Math::floor(at.z / 16.f));
}

void BuildingSolver::prepare(void *data, uint32_t i) {
	Member &m = static_cast<Member *>(data)[i];
	m.bounds = m.pose.xform(AABB(-m.size * .5f, m.size));
}

void BuildingSolver::index_members() {
	if (members.is_empty()) {
		return;
	}
	WorkerThreadPool *pool = WorkerThreadPool::get_singleton();
	auto group = pool->add_native_group_task(prepare, members.ptrw(), members.size(), -1, false, "AfterRain structural bounds");
	pool->wait_for_group_task_completion(group);
	for (int i = 0; i < members.size(); ++i) {
		AABB bounds = members[i].bounds.grow(.35f);
		Vector2i lo = cell(bounds.position), hi = cell(bounds.get_end());
		for (int x = lo.x; x <= hi.x; x++) {
			for (int z = lo.y; z <= hi.y; z++) {
				cells[Vector2i(x, z)].push_back(i);
			}
		}
	}
}

bool BuildingSolver::supported(const Member &child) const {
	// Only inspect buckets beneath this slab. A spanning roof can still
	// bear on a wall outside the bucket containing the failed support.
	const AABB base = child.bounds.grow(.05f);
	Vector2i lo = cell(base.position), hi = cell(base.get_end());
	for (int x = lo.x; x <= hi.x; ++x) {
		for (int z = lo.y; z <= hi.y; ++z) {
			const Vector<int> *bucket = cells.getptr(Vector2i(x, z));
			if (!bucket) {
				continue;
			}
			for (int i : *bucket) {
				const Member &s = members[i];
				if (!s.removed && s.bounds.position.y < child.bounds.position.y &&
						Math::abs(s.bounds.get_end().y - child.bounds.position.y) < .16f && s.bounds.intersects(base)) {
					return true;
				}
			}
		}
	}
	return false;
}

void BuildingSolver::fail(int id, Vector3 at) {
	Member &m = members.write[id];
	if (m.removed) {
		return;
	}
	m.removed = true;
	m.parts.clear();
	Change change{ id, m.bounds, {}, true, at, m.supports.eccentricity, {}, {} };
	changes.push_back(change);
	// Remove directly carried parts only when no other contact still
	// supports them. This keeps bridges and shared roofs from cascading
	// just because a nearby, unrelated building was removed.
	if (m.tower >= 0) {
		return;
	}
	const AABB top = m.bounds.grow(.12f);
	Vector2i lo = cell(top.position), hi = cell(top.get_end());
	for (int x = lo.x; x <= hi.x; x++) {
		for (int z = lo.y; z <= hi.y; z++) {
			const Vector<int> *bucket = cells.getptr(Vector2i(x, z));
			if (!bucket) {
				continue;
			}
			for (int j : *bucket) {
				const Member &child = members[j];
				if (child.removed || child.tower >= 0 || child.bounds.position.y <= m.bounds.position.y + .2f ||
						Math::abs(child.bounds.position.y - m.bounds.get_end().y) > .16f || !top.intersects(child.bounds)) {
					continue;
				}
				if (!supported(child)) {
					fail(j, child.pose.origin);
				}
			}
		}
	}
}

void BuildingSolver::impact(const Hit &hit) {
	const Vector<int> *bucket = cells.getptr(cell(hit.point));
	if (!bucket) {
		return;
	}
	int id = -1;
	float best = .34f;
	Vector3 point, normal;
	for (int i : *bucket) {
		const Member &m = members[i];
		if (m.removed || m.tower != hit.tower) {
			continue;
		}
		const Vector3 p = m.pose.xform_inv(hit.point);
		const Vector3 n = m.pose.basis.xform_inv(hit.normal);
		const Vector3 r = m.size * .5f;
		const int face = n.abs().max_axis_index();
		const float dist = p.distance_to(p.clamp(-r, r)) + Math::abs(Math::abs(p[face]) - r[face]);
		if (dist < best) {
			best = dist;
			id = i;
			point = p;
			normal = n;
		}
	}
	if (id < 0) {
		return;
	}
	Member &m = members.write[id];
	const int axis = normal.abs().max_axis_index();
	const bool narrow = MIN(m.size.x, m.size.z) < 5.f || m.size.y < 3.2f;
	float load = hit.indirect ? hit.power : hit.power * (hit.blast ? .86f : .17f);
	if (m.tower < 0 && m.supports.apply(point + Vector3(0, m.size.y * .5f, 0), m.size, load)) {
		fail(id, hit.point);
		return;
	}
	// Local repeated strikes open one hole. Remote hits cannot borrow
	// accumulated strain from the other end of a wall.
	int mark = -1;
	for (int i = 0; i < m.marks.size(); i++) {
		if (m.marks[i].point.distance_squared_to(point) < 1.96f) {
			mark = i;
			break;
		}
	}
	if (mark < 0) {
		mark = m.marks.size();
		m.marks.push_back({ point, 0.f });
	}
	Member::Mark &patch = m.marks.write[mark];
	patch.wear += hit.power;
	if (patch.wear < (narrow ? 1.92f : 2.76f)) {
		return;
	}
	patch.wear = 0.f;
	if (m.parts.is_empty()) {
		m.parts = WallSection::shell(m.size);
	}
	AABB cut = WallSection::opening(m.size, point, axis, normal[axis] < 0 ? -1 : 1, hit.power);
	if (axis != 1 && m.size.y > 2.6f) {
		// Vary the remaining jambs with height. Each strip cuts both
		// collision and mesh geometry, including at overlapping openings.
		const int across = 2 - axis;
		constexpr int ROWS = 9;
		const bool at_base = cut.position.y <= -m.size.y * .5f;
		for (int row = 0; row < ROWS; ++row) {
			AABB band = cut;
			band.size.y = cut.size.y / ROWS;
			band.position.y += band.size.y * row;
			const float t = (row + .5f) / ROWS;
			const float edge = at_base ? t : Math::abs(2.f * t - 1.f);
			const float bevel = .46f * edge * edge * edge * edge;
			float l = bevel + .028f * ((id + row * 3) % 7);
			float r = bevel + .031f * ((id + row * 5) % 6);
			band.position[across] += l;
			band.size[across] -= l + r;
			m.parts = WallSection::subtract(m.parts, band);
		}
	} else {
		m.parts = WallSection::subtract(m.parts, cut);
	}
	const AABB opening = m.pose.xform(cut);
	const Vector3 face = m.pose.basis.get_column(axis) * (normal[axis] < 0 ? -1.f : 1.f);
	Vector<AABB> windows = facade.glazing(opening, hit.point, face, m.bounds, m.tower >= 0);
	for (const AABB &window : windows) {
		// Never fill a glazed bay with the ragged concrete edge. Only
		// detach the portion that actually overlaps the torn opening.
		AABB lost = window.intersection(opening.grow(.085f));
		if (lost.has_volume()) {
			m.parts = WallSection::subtract(m.parts, m.pose.affine_inverse().xform(lost));
		}
	}
	if (m.parts.is_empty() && m.tower < 0) {
		fail(id, hit.point);
		return;
	}
	changes.push_back({ id, opening, m.parts, false, hit.point, Vector3(), windows, face });
}
