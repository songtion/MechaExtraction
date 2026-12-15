#include "building_solver.h"

// A bay owns its wall and the seats of the two adjacent decks. The
// lower seat belongs to the previous storey. Leave the posts intact.
void BuildingSolver::release_bay(int id, int wall, const Hit &hit, Vector3 face) {
	Member &m = members.write[id];
	const CollapseGeometry::Piece &panel = m.layout.pieces[wall];
	int count = 0;
	for (int slot : { wall, panel.above, panel.below }) {
		if (slot >= 0 && m.layout.pieces[slot].attached) {
			++count;
		}
	}
	int remaining = (m.parts.is_empty() ? m.layout.pieces.size() : m.parts.size()) - count;
	if (remaining == 0) {
		fail(id, hit.point, hit.indirect);
		return;
	}
	if (!reserve(m, remaining)) {
		return;
	}
	Change change{};
	change.id = id;
	change.slot = wall;
	change.detached = true;
	change.bay = true;
	change.indirect = hit.indirect;
	change.point = hit.point;
	change.normal = face;
	change.level = panel.floor;
	change.strength = m.storeys[panel.floor].state();
	change.void_space = m.pose.xform(panel.bounds.grow(-.085f));
	change.windows = facade.glazing(change.void_space, hit.point, face, m.bounds, m.tower >= 0);
	const Vector3 up = m.pose.basis.get_column(1);
	const Vector3 hinge = up.cross(face);
	PackedInt32Array indices;
	PackedVector3Array impulses;
	for (int slot : { wall, panel.above, panel.below }) {
		if (slot < 0 || !m.layout.pieces[slot].attached) {
			continue;
		}
		CollapseGeometry::Piece &p = m.layout.pieces.write[slot];
		p.attached = false;
		m.missing.push_back(p.bounds);
		indices.push_back(change.pieces.size());
		change.pieces.push_back(p.snapshot(slot, m.pose));
		if (slot == wall) {
			// Give the wall enough normal velocity to clear its own sill.
			impulses.push_back(face * CLAMP(1.82f + hit.power * 1.1f, 3.35f, 4.7f) + up * .13f);
			impulses.push_back(hinge * .82f);
		} else {
			// Open the lower floor before the ceiling reaches it.
			change.deck_cuts.push_back(m.pose.xform(p.bounds));
			const bool lower = slot == panel.below;
			impulses.push_back(face * .18f - up * (lower ? 1.55f : .32f));
			impulses.push_back(hinge * (lower ? .91f : .49f));
		}
	}
	change.motion["lower"] = indices;
	change.motion["upper"] = PackedInt32Array();
	change.motion["motion"] = impulses;
	m.parts.clear();
	for (const CollapseGeometry::Piece &p : m.layout.pieces) {
		if (p.attached) {
			m.parts.push_back(p.bounds);
		}
	}
	change.parts = m.parts;
	changes.push_back(change);
	// Opening an interior bay never invalidates the entire roof seat.
	// Only attachments sitting on the removed deck may lose support.
	for (const AABB &cut : change.deck_cuts) {
		if (cut.get_end().y >= m.bounds.get_end().y - .01f) {
			propagate(id, cut);
		}
	}
}
