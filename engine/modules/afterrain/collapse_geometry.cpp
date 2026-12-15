#include "collapse_geometry.h"

// Only called while binding a map. The same indexed piece supplies
// the static shell, moving geometry and collision at every later stage.
void CollapseGeometry::Layout::bind(const Vector<WallSection::Cell> &cells, Vector3 size, int floors, const Transform3D &pose, const FacadeLayout &facade) {
	const Vector3 scale(size.x, size.y / floors, size.z);
	const bool aligned = pose.basis.is_equal_approx(Basis());
	pieces.resize(cells.size() * floors);
	Piece *dst = pieces.ptrw();
	for (int level = 0; level < floors; ++level) {
		const Vector3 base = Vector3(0, level * scale.y, 0) - size * .5f;
		const Vector3 gauge(.44f, level == floors - 1 ? .32f : .23f, .44f);
		for (const WallSection::Cell &cell : cells) {
			const Vector3 lo = base + cell.low * scale + cell.inset_low * gauge;
			const Vector3 hi = base + cell.high * scale + cell.inset_high * gauge;
			Piece &p = *dst++;
			p.bounds = AABB(lo, hi - lo);
			p.floor = level;
			p.zones = cell.zones;
			if (cell.seat >= 0) {
				p.above = level * cells.size() + cell.seat;
				p.below = level > 0 ? p.above - cells.size() : -1;
			}
			if (aligned && p.bounds.size.y > .35f) {
				facade.exterior(pose.xform(p.bounds), p.faces);
			}
			for (int i = 0; i < 5; ++i) {
				if (!i || (cell.zones & (1 << (i-1)))) {
					paths[i] = paths[i].has_volume() ? paths[i].merge(p.bounds) : p.bounds;
				}
			}
		}
	}
}

int CollapseGeometry::Layout::nearest(Vector3 point) const {
	int index = -1;
	float best = .35f * .35f;
	for (int i = 0; i < pieces.size(); ++i) {
		const Piece &p = pieces[i];
		if (!p.attached) {
			continue;
		}
		const float d = point.distance_squared_to(point.clamp(p.bounds.position, p.bounds.get_end()));
		if (d < best) {
			best = d;
			index = i;
		}
	}
	return index;
}

Dictionary CollapseGeometry::Piece::snapshot(int index, const Transform3D &pose) const {
	Dictionary item;
	item["slot"] = index;
	item["level"] = floor;
	item["wall"] = above >= 0;
	item["bounds"] = bounds;
	item["volume"] = bounds.get_volume();
	PackedVector3Array boxes;
	boxes.push_back(Vector3());
	boxes.push_back(bounds.size);
	item["boxes"] = boxes;
	// Facade nodes share a unit quad. UVs and window spacing are immutable
	// instance data from map binding. No vertex or index uploads on impact.
	Array skin;
	for (const FacadeLayout::Face &f : faces) {
		const Vector3 up(0, 1, 0);
		const Vector3 center = f.origin + (f.right * f.size.x + up * f.size.y) * .5f;
		Transform3D frame(Basis(f.right * f.size.x, up * f.size.y, f.right.cross(up)), center - pose.xform(bounds.get_center()));
		skin.push_back(frame);
		skin.push_back(Vector4(f.uv.x, f.uv.y, f.size.x, f.size.y));
		skin.push_back(f.layout);
		skin.push_back(Vector3(f.code.r, f.code.g, f.code.b));
	}
	item["skin"] = skin;
	return item;
}
