#include "facade_layout.h"

Vector2i FacadeLayout::key(Vector3 p) {
	return Vector2i(Math::floor(p.x / 32.f), Math::floor(p.z / 32.f));
}

void FacadeLayout::build(const PackedVector3Array &source, const PackedColorArray &codes) {
	for (int i = 0; i + 2 < source.size(); i += 3) {
		Vector3 corner = source[i], run = source[i + 1], layout = source[i + 2];
		if (layout.x <= 0 || run.is_zero_approx()) {
			continue;
		}
		Vector3 along = run.normalized();
		int id = strips.size();
		strips.push_back({ corner, along, along.cross(Vector3(0, 1, 0)), layout.x, layout.y, layout.z, int(Math::round(run.length() / layout.x)),
				i / 3 < codes.size() ? codes[i / 3] : Color(0, layout.z, .5f, 1), i / 3 < codes.size() && codes[i / 3].a > .5f });
		const AABB area = AABB(corner, run).abs().grow(.5f);
		Vector2i low = key(area.position), high = key(area.get_end());
		for (int x = low.x; x <= high.x; ++x) {
			for (int z = low.y; z <= high.y; ++z) {
				cells[Vector2i(x,z)].push_back(id);
			}
		}
	}
}

Vector<AABB> FacadeLayout::glazing(const AABB &opening, Vector3 point, Vector3 normal, const AABB &member, bool tower) const {
	Vector<AABB> panes;
	if (Math::abs(normal.y) > .05f) {
		return panes;
	}
	const Vector3 up(0, 1, 0);
	const Vector3 right = up.cross(normal);
	// Penetrate the full replacement wall. Projected trim, glass and the
	// backing shell must agree even at a shallow viewing angle.
	auto reserve = [&](Vector3 corner, float width, float height) {
		AABB window = AABB(corner + normal * .5f, right * width + up * height - normal * 2.f).abs();
		if (window.intersects(opening.grow(.42f))) {
			panes.push_back(window);
		}
	};
	if (tower) {
		const float scale = member.size.x / 10.76f;
		Vector3 base = member.get_center() + normal * (5.38f * scale) - up * (member.size.y * .5f);
		for (float y = 1.20f; y + 1.61f <= member.size.y; y += 3.47f) {
			reserve(base + up * y - right * (5.165f * scale), 4.95f * scale, 1.61f);
			reserve(base + up * y + right * (.215f * scale), 4.95f * scale, 1.61f);
		}
		return panes;
	}
	const Vector<int> *bucket = cells.getptr(key(point));
	if (!bucket) {
		return panes;
	}
	for (int id : *bucket) {
		const Strip &s = strips[id];
		if (normal.dot(s.normal) < .99f || Math::abs((s.corner - point).dot(normal)) > .3f) {
			continue;
		}
		const float jamb = s.style >= .68f ? .576f : .286f;
		const float low = s.style >= .48f ? 1.5f : 1.35f;
		const float width = s.pitch - 2 * jamb;
		if (width <= 0.f) {
			continue;
		}
		for (float y = 0; y + 2.76f <= s.height; y += 3.7f) {
			const float top = MIN(s.style >= .68f ? 3.16f : 3.28f, s.height - y - .36f);
			if (s.corner.y + y + low > opening.get_end().y + .42f || s.corner.y + y + top < opening.position.y - .42f) {
				continue;
			}
			for (int i = 0; i < s.columns; ++i) {
				reserve(s.corner + right * (i * s.pitch + jamb) + up * (y + low), width, top - low);
			}
		}
	}
	return panes;
}

void FacadeLayout::exterior(const AABB &piece, Vector<Face> &out) const {
	const Vector3 up(0, 1, 0);
	// A quad can span several buckets. The midpoint of the clipped
	// segment determines its owner so we never emit the same quad twice.
	const AABB search = piece.grow(.06f);
	const Vector2i low = key(search.position), high = key(search.get_end());
	for (int x = low.x; x <= high.x; ++x) {
		for (int z = low.y; z <= high.y; ++z) {
			const Vector<int> *bucket = cells.getptr(Vector2i(x, z));
			if (!bucket) {
				continue;
			}
			for (int i : *bucket) {
				const Strip &s = strips[i];
				const Vector3 delta = piece.get_center() - s.corner;
				if (Math::abs(delta.dot(s.normal) + piece.size.dot(s.normal.abs()) * .5f) > .02f) {
					continue;
				}
				const float mid = delta.dot(s.along);
				const float half = piece.size.dot(s.along.abs()) * .5f;
				const float left = MAX(0.f, mid - half), right = MIN(s.pitch * s.columns, mid + half);
				const float bottom = MAX(0.f, piece.position.y - s.corner.y);
				const float top = MIN(s.height, piece.get_end().y - s.corner.y);
				if (right <= left + .001f || top <= bottom + .001f ||
						key(s.corner + s.along * ((left + right) * .5f)) != Vector2i(x,z)) {
					continue;
				}
				const Vector3 origin = s.corner + s.along * left + up * bottom + s.normal * .027f;
				out.push_back({ origin, s.along, Vector2(left,bottom), Vector2(right-left,top-bottom),
						Vector2(s.pitch,s.framed ? -s.height : s.height), s.code });
			}
		}
	}
}
