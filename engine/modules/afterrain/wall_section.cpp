#include "wall_section.h"
#include "fracture_patterns.h"

namespace WallSection {
static int span(float width) {
	if (width < 3.f) {
		return 0;
	}
	for (int i = 1; i < N - 2; ++i) {
		if (width <= 2.35f * COUNTS[i]) {
			return i;
		}
	}
	return N - 2;
}

const Vector<Cell> &Library::select(Vector3 size, bool office) const {
	bool shell = size.y >= 3.2f && MIN(size.x, size.z) >= 5.f;
	int x = office ? N - 1 : span(size.x);
	int z = office ? N - 1 : span(size.z);
	if (!shell && x > 6 && z > 6) {
		x = z = 6; // broad solid foundations and roads
	}
	return layouts[(shell * N + x) * N + z];
}

#ifdef TOOLS_ENABLED
// The exporter enumerates the five support paths (whole floor and
// four corners). The middle bay straddles the centre of a normal wall.
static int region(float t, int count) {
	if (count == 1) {
		return 3;
	}
	float edge = count == 2 ? .5f : float(CLAMP(count / 3, 1, 3)) / count;
	return t < edge ? 1 : (t > 1.f - edge ? 2 : 0);
}

static PackedVector3Array floor_plan(int nx, int nz, bool shell) {
	PackedVector3Array plan;
	auto emit = [&](Vector3 a, Vector3 b, Vector3 da, Vector3 db) {
		const Vector3 mid = (a + b) * .5f;
		const int x = region(mid.x, nx), z = region(mid.z, nz);
		int mask = 0;
		if ((x & 2) && (z & 2)) mask |= 1;
		if ((x & 2) && (z & 1)) mask |= 2;
		if ((x & 1) && (z & 1)) mask |= 4;
		if ((x & 1) && (z & 2)) mask |= 8;
		plan.push_back(a);
		plan.push_back(b);
		plan.push_back(da);
		plan.push_back(db);
		plan.push_back(Vector3(mask, 0, 0));
	};
	auto inset = [](float u) { return u == 0.f ? 1.f : (u == 1.f ? -1.f : 0.f); };
	// Perimeter and deck meet at exactly the same baked seams. Corner
	// returns belong to the side wall, never to both adjoining panels.
	if (shell) {
		for (int side = 0; side <= 1; ++side) {
			for (int i = 0; i < nx; ++i) {
				float l = float(i) / nx, r = float(i + 1) / nx;
				emit({l, 0, float(side)}, {r, 1, float(side)}, {inset(l), 0, float(-side)}, {inset(r), 0, float(1-side)});
			}
			for (int i = 0; i < nz; ++i) {
				float l = float(i) / nz, r = float(i + 1) / nz;
				emit({float(side), 0, l}, {float(side), 1, r}, {float(-side), 0, 0}, {float(1-side), 0, 0});
			}
		}
	}
	// Give every perimeter wall one matching deck seat. Adjacent
	// returns share a corner tile. Keep large interior slabs batched.
	if (shell) {
		auto seat = [&](int x, int z, int wall, int other) {
			const int index = plan.size() / 5;
			plan.write[wall * 5 + 4].y = index + 1;
			if (other >= 0) {
				plan.write[other * 5 + 4].y = index + 1;
			}
			Vector3 a(float(x) / nx, 1, float(z) / nz);
			Vector3 b(float(x + 1) / nx, 1, float(z + 1) / nz);
			emit(a, b, { inset(a.x), -1, inset(a.z) }, { inset(b.x), 0, inset(b.z) });
		};
		for (int side = 0; side < 2; ++side) {
			const int base = side * (nx + nz);
			const int z = side * (nz - 1);
			for (int x = 0; x < nx; ++x) {
				int other = x == 0 ? nx + z : (x == nx - 1 ? nx * 2 + nz + z : -1);
				seat(x, z, base + x, other);
			}
			for (int j = 1; j < nz - 1; ++j) {
				seat(side * (nx - 1), j, base + nx + j, -1);
			}
		}
	}
	auto seams = [&](int count) {
		Vector<float> points;
		for (int i = int(shell); i <= count - int(shell); ++i) {
			if (!shell || (count > 17 && i % 7 == 0) || i == 1 || i == count - 1 || region((i - .5f) / count, count) != region((i + .5f) / count, count)) {
				points.push_back(float(i) / count);
			}
		}
		return points;
	};
	Vector<float> x = seams(nx), z = seams(nz);
	for (int i = 1; i < x.size(); ++i) {
		for (int j = 1; j < z.size(); ++j) {
			Vector3 a(x[i-1], shell ? 1 : 0, z[j-1]), b(x[i], 1, z[j]);
			emit(a, b, shell ? Vector3(inset(a.x), -1, inset(a.z)) : Vector3(),
					shell ? Vector3(inset(b.x), 0, inset(b.z)) : Vector3());
		}
	}
	return plan;
}

Dictionary bake() {
	Array plans;
	for (int hollow = 0; hollow < 2; ++hollow) {
		for (int nx : COUNTS) {
			for (int nz : COUNTS) {
				plans.push_back(!hollow && nx > 17 && nz > 17 ? floor_plan(17, 17, false) : floor_plan(MAX(nx, 2 * hollow), MAX(nz, 2 * hollow), hollow));
			}
		}
	}
	Dictionary data;
	data["version"] = VERSION;
	FracturePatterns::bake(data);
	data["plans"] = plans;
	// Stable, repeatable perimeter and slab failures for the office kit.
	PackedInt32Array sequence;
	for (int seed = 0; seed < 9; ++seed) {
		for (int floor = 0; floor < 9; ++floor) {
			for (int corner = 0; corner < 4; ++corner) {
				sequence.push_back((floor * 5 + corner * 3 + seed) % 9);
				sequence.push_back((floor * 5 + corner * 2 + seed) % 9);
			}
		}
	}
	data["office_sequence"] = sequence;
	return data;
}
#endif

bool Library::load(const Dictionary &data) {
	if (int(data.get("version", 0)) != VERSION || data.get("plans", Variant()).get_type() != Variant::ARRAY) {
		return false;
	}
	const Array plans = data["plans"];
	if (plans.size() != 2 * N * N) {
		return false;
	}
	for (int i = 0; i < plans.size(); ++i) {
		if (plans[i].get_type() != Variant::PACKED_VECTOR3_ARRAY) {
			return false;
		}
		const PackedVector3Array plan = plans[i];
		if (plan.is_empty() || plan.size() % 5 != 0 || plan.size() > 5 * 2300) {
			return false;
		}
		layouts[i].clear();
		for (int j = 0; j < plan.size(); j += 5) {
			for (int k = 0; k < 5; ++k) {
				if (!plan[j+k].is_finite() || (k < 4 && plan[j+k].length_squared() > 3.f)) {
					return false;
				}
			}
			const Vector3 &tags = plan[j + 4];
			if (tags.x < 0 || tags.x > 15 || tags.y < 0 || tags.y > plan.size() / 5 || tags.y != Math::floor(tags.y)) {
				return false;
			}
			layouts[i].push_back({ plan[j], plan[j+1], plan[j+2], plan[j+3], int(tags.x), int(tags.y) - 1 });
		}
	}
	return true;
}
}
