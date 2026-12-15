#include "building_solver.h"
#include "wall_section.h"
#include "collapse_motion.h"
#include "core/object/worker_thread_pool.h"

Vector2i BuildingSolver::cell(const Vector3 &at) {
	return Vector2i(Math::floor(at.x / 16.f), Math::floor(at.z / 16.f));
}

static int floor_count(const BuildingSolver::Member &m);
struct BindJob {
	BuildingSolver::Member *members;
	const WallSection::Library &library;
	const FacadeLayout &facade;
};

void BuildingSolver::prepare(void *data, uint32_t i) {
	const BindJob &self = *static_cast<BindJob *>(data);
	Member &m = self.members[i];
	m.bounds = m.pose.xform(AABB(-m.size * .5f, m.size));
	m.layout.bind(self.library.select(m.size, m.tower >= 0), m.size, floor_count(m), m.pose, self.facade);
}

void BuildingSolver::index_members() {
	if (members.is_empty()) {
		return;
	}
	WorkerThreadPool *pool = WorkerThreadPool::get_singleton();
	BindJob job{ members.ptrw(), library, facade };
	auto group = pool->add_native_group_task(prepare, &job, members.size(), -1, false, "AfterRain structural bounds");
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
					if (s.missing.is_empty()) {
						return true;
					}
					for (const AABB &part : s.parts) {
						if (s.pose.xform(part).intersects(base)) {
							return true;
						}
					}
				}
			}
		}
	}
	return false;
}

static int floor_count(const BuildingSolver::Member &m) {
	if (m.tower < 0 && (m.size.y < 5.f || MIN(m.size.x, m.size.z) < .8f)) {
		return 1;
	}
	return MAX(1, int(Math::round(m.size.y / (m.tower >= 0 ? 3.47f : 3.7f))));
}

void BuildingSolver::fail(int id, Vector3 at, bool indirect) {
	detach(id, at, 0, -1, indirect);
}

// Reserve the entire replacement before retiring the source collision.
// A saturated district keeps the previous wall intact. No partial swaps.
bool BuildingSolver::reserve(const Member &m, int remaining) {
	int next = occupied + remaining - m.parts.size();
	int shells = active + int(remaining > 0) - int(!m.parts.is_empty());
	if (next > COLLIDERS || shells > SHELLS) {
		return false;
	}
	occupied = next;
	active = shells;
	return true;
}

void BuildingSolver::detach(int id, Vector3 at, int floor, int corner, bool indirect) {
	Member &m = members.write[id];
	if (m.removed) {
		return;
	}
	AABB lost = m.layout.paths[corner + 1];
	const float offset = floor * (m.size.y / floor_count(m));
	lost.position.y += offset;
	lost.size.y -= offset;
	Change change{};
	change.id = id;
	change.detached = true;
	change.level = floor;
	change.corner = corner;
	change.indirect = indirect;
	change.point = at;
	change.void_space = m.pose.xform(lost);
	if (floor < m.storeys.size()) {
		change.lean = m.storeys[floor].eccentricity;
		change.strength = m.storeys[floor].state();
	}
	int survivors = 0;
	for (const CollapseGeometry::Piece &p : m.layout.pieces) {
		if (p.attached && (p.floor < floor || (corner >= 0 && !(p.zones & (1 << corner))))) {
			++survivors;
		}
	}
	if (!reserve(m, survivors)) {
		return;
	}
	bool released = false;
	m.parts.clear();
	for (int i = 0; i < m.layout.pieces.size(); ++i) {
		CollapseGeometry::Piece &p = m.layout.pieces.write[i];
		if (!p.attached) {
			continue;
		}
		if (p.floor < floor || (corner >= 0 && !(p.zones & (1 << corner)))) {
			m.parts.push_back(p.bounds);
			continue;
		}
		p.attached = false;
		released = true;
		if (m.tower < 0) {
			Dictionary piece = p.snapshot(i, m.pose);
			// At a missing corner only the edge adjoining a surviving bay
			// has a broken return. Never line the other three open sides.
			if (corner >= 0 && p.above >= 0 && m.pose.basis.is_equal_approx(Basis())) {
				const int axis = p.bounds.size.x < p.bounds.size.z ? 0 : 2;
				const int along = 2-axis;
				const bool positive = lost.get_center()[along] > 0;
				const float seam = positive ? lost.position[along] : lost.get_end()[along];
				const float end = positive ? p.bounds.position[along] : p.bounds.get_end()[along];
				if (Math::abs(seam-end) < .01f) {
					Vector3 face;
					face[axis] = p.bounds.get_center()[axis] > 0 ? 1.f : -1.f;
					const Vector3 right = Vector3(0,1,0).cross(face);
					piece["return_side"] = right[along]*(positive ? -1.f : 1.f);
					piece["normal"] = face;
					Array windows;
					const AABB box = m.pose.xform(p.bounds);
					for (const AABB &pane : facade.glazing(box,box.get_center()+face*.22f,face,m.bounds,false)) {
						windows.push_back(pane);
					}
					piece["windows"] = windows;
				}
			}
			change.pieces.push_back(piece);
		}
	}
	if (!released) {
		return;
	}
	if (m.tower < 0) {
		change.motion = AfterRainCollapse::release(change.pieces, m.pose, change.lean, at, gravity);
	}
	m.removed = m.parts.is_empty();
	m.missing.push_back(lost);
	change.parts = m.parts;
	change.gone = m.removed;
	changes.push_back(change);
	propagate(id, change.void_space);
}

// A tilted slab may start at street level. Test the two corners of
// its high edge against the actual roof seat, not the bottom of its AABB.
static bool lost_landing(const BuildingSolver::Member &ramp, const AABB &lost) {
	const Vector3 run = ramp.pose.basis.get_column(2);
	if (ramp.size.y > 1.f || ramp.size.z < 3.f || Math::abs(run.y) < .08f || Math::abs(run.y) > .9f) {
		return false;
	}
	Vector3 end(0, ramp.size.y * .5f, ramp.size.z * (run.y < 0.f ? -.5f : .5f));
	const AABB seat = lost.grow(.16f);
	for (int side : { -1, 1 }) {
		end.x = side * ramp.size.x * .5f;
		const Vector3 point = ramp.pose.xform(end);
		if (Math::abs(point.y - lost.get_end().y) <= .16f && seat.has_point(point)) {
			return true;
		}
	}
	return false;
}

void BuildingSolver::propagate(int id, const AABB &affected) {
	const Member &m = members[id];
	// Remove directly carried parts only when no other contact still
	// supports them. This keeps bridges and shared roofs from cascading
	// just because a nearby, unrelated building was removed.
	if (m.tower >= 0) {
		return;
	}
	const AABB top = affected.grow(.12f);
	Vector2i lo = cell(top.position), hi = cell(top.get_end());
	for (int x = lo.x; x <= hi.x; x++) {
		for (int z = lo.y; z <= hi.y; z++) {
			const Vector<int> *bucket = cells.getptr(Vector2i(x, z));
			if (!bucket) {
				continue;
			}
			for (int j : *bucket) {
				const Member &child = members[j];
				if (j == id || child.removed || child.tower >= 0 || !top.intersects(child.bounds)) {
					continue;
				}
				if (m.size.y >= 3.f && lost_landing(child, affected)) {
					fail(j, child.pose.origin);
					continue;
				}
				if (child.bounds.position.y <= m.bounds.position.y + .2f) {
					continue;
				}
				bool carried = Math::abs(child.bounds.position.y - m.bounds.get_end().y) <= .16f;
				// Mounted equipment and projecting ledges attach to the side,
				// often with an air gap. Only release a short fixture when
				// its whole attachment line is within the lost wall.
				if (!carried && m.size.y >= 3.f && child.size.y < 1.5f &&
						child.bounds.position.y >= top.position.y && child.bounds.get_end().y <= top.get_end().y) {
					for (int axis : { 0, 2 }) {
						const int along = 2 - axis;
						if (child.bounds.size[axis] > 2.5f || child.bounds.position[along] < top.position[along] ||
								child.bounds.get_end()[along] > top.get_end()[along]) {
							continue;
						}
						const float gap = Math::abs(child.bounds.get_center()[axis] - m.bounds.get_center()[axis]) -
								.5f * (m.bounds.size[axis] + child.bounds.size[axis]);
						if (Math::abs(gap) <= .12f) {
							carried = true;
						}
					}
				}
				if (carried && !supported(child)) {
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
		bool absent = false;
		for (const AABB &void_box : m.missing) {
			if (void_box.grow(.015f).has_point(p)) {
				absent = true;
				break;
			}
		}
		if (absent) {
			continue;
		}
		const float dist = hit.tower >= 0 && hit.indirect ? 0.f : p.distance_to(p.clamp(-r, r)) + Math::abs(Math::abs(p[face]) - r[face]);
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
	const int count = floor_count(m);
	const float rise = m.size.y / count;
	Vector3 local = point + Vector3(0, m.size.y * .5f, 0);
	int floor = CLAMP(int(Math::floor(local.y / rise)), 0, count - 1);
	local.y -= floor * rise;
	// A descending load on a beam is carried by the posts beneath it.
	// A manifold just above the seam otherwise removes the upper floor
	// and shields its supporting storey from the same contact.
	if (hit.indirect && m.tower >= 0 && floor > 0 && local.y <= .44f) {
		--floor;
		local.y = rise;
	}
	if (m.storeys.is_empty()) {
		m.storeys.resize(count);
	}
	const float factor = m.tower >= 0 ? (hit.blast ? .78f : .105f) : (hit.blast ? .86f : .17f);
	StructuralSupport &bearing = m.storeys.write[floor];
	if (bearing.apply(local, m.size, hit.indirect ? hit.power : hit.power * factor)) {
		detach(id, hit.point, floor, -1, hit.indirect);
		return;
	}
	// Loss of a corner post opens a local load path. Keep the other
	// three columns and lower storeys intact. A panel hit away from
	// the post still only tears the panel.
	if (bearing.lost_corner >= 0 && m.size.y >= 3.f && MAX(m.size.x, m.size.z) >= 5.f &&
			Math::abs(point.x) > .32f * m.size.x && Math::abs(point.z) > .32f * m.size.z) {
		detach(id, hit.point, floor, bearing.lost_corner, hit.indirect);
		return;
	}
	if (m.tower >= 0 && hit.indirect) {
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
	// A direct hit at the support joint can drop a bay in one
	// impact. Elsewhere wear must accumulate on this section.
	const bool joint = !narrow && axis != 1 && floor > 0 && hit.blast &&
			hit.power >= 1.5f && MIN(local.y, rise - local.y) <= .45f;
	if (!joint && patch.wear < (narrow ? 1.92f : 2.76f)) {
		return;
	}
	patch.wear = 0.f;
	const int slot = m.layout.nearest(point);
	if (slot < 0) {
		return;
	}
	CollapseGeometry::Piece &panel = m.layout.pieces.write[slot];
	if (axis != 1 && panel.above >= 0 && (panel.floor > 0 || m.tower >= 0 || hit.blast)) {
		release_bay(id, slot, hit, m.pose.basis.get_column(axis) * (normal[axis] < 0 ? -1.f : 1.f));
		return;
	}
	if (m.layout.pieces.size() == 1) {
		fail(id, hit.point, hit.indirect);
		return;
	}
	int remaining = (m.parts.is_empty() ? m.layout.pieces.size() : m.parts.size()) - 1;
	if (!reserve(m, remaining)) {
		return;
	}
	panel.attached = false;
	m.parts.clear();
	for (const CollapseGeometry::Piece &p : m.layout.pieces) {
		if (p.attached) {
			m.parts.push_back(p.bounds);
		}
	}
	if (m.parts.is_empty()) {
		panel.attached = true;
		fail(id, hit.point, hit.indirect);
		return;
	}
	m.missing.push_back(panel.bounds);
	// The facade mask adds .085 m of trim clearance. Keep this inside
	// the actual bay so an adjacent intact panel never overlaps the cut.
	const AABB opening = m.pose.xform(panel.bounds.grow(-MIN(.085f, panel.bounds.get_shortest_axis_size() * .2f)));
	const Vector3 face = m.pose.basis.get_column(axis) * (normal[axis] < 0 ? -1.f : 1.f);
	Vector<AABB> windows = facade.glazing(opening, hit.point, face, m.bounds, m.tower >= 0);
	Change change{};
	change.id = id;
	change.void_space = opening;
	change.slot = slot;
	change.parts = m.parts;
	change.point = hit.point;
	change.windows = windows;
	change.normal = face;
	change.strength = bearing.state();
	changes.push_back(change);
}
