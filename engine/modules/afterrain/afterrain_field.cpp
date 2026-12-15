#include "afterrain_field.h"

#include "core/object/class_db.h"

void AfterRainField::_bind_methods() {
	ClassDB::bind_method(D_METHOD("build", "bounds", "colors"), &AfterRainField::build);
	ClassDB::bind_method(D_METHOD("update", "eye", "sun", "energy", "sky"), &AfterRainField::update);
	ClassDB::bind_method(D_METHOD("origin"), &AfterRainField::origin);
	ClassDB::bind_method(D_METHOD("stats"), &AfterRainField::stats);
}

// Ground is the plane immediately below layer zero. Index zero in the
// palette means free space. Out-of-district cells are open to the sky.
int AfterRainField::index(const Vector3i &p_cell) {
	int x = p_cell.x + SIDE / 2;
	int z = p_cell.z + SIDE / 2;
	if (x < 0 || z < 0 || x >= SIDE || z >= SIDE || p_cell.y < 0 || p_cell.y >= HEIGHT) {
		return -1;
	}
	return x + SIDE * (z + SIDE * p_cell.y);
}

bool AfterRainField::build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors) {
	if (!voxels.is_empty() || p_colors.is_empty() || p_colors.size() >= 65535 || p_bounds.size() != p_colors.size() * 2) {
		return false;
	}
	voxels.resize(SIDE * SIDE * HEIGHT);
	voxels.fill(0);
	probes.resize(SIZE * SIZE * LAYERS);
	palette.push_back(Vector3());
	const Vector3i low(-SIDE / 2, 0, -SIDE / 2);
	const Vector3i high(SIDE / 2, HEIGHT, SIDE / 2);
	for (int i = 0; i < p_colors.size(); ++i) {
		const Color color = p_colors[i].srgb_to_linear();
		palette.push_back(Vector3(color.r, color.g, color.b).clampf(0.04f, 0.82f));
		// Test voxel centres. A thin overhang must not fill a whole alley.
		Vector3i start = Vector3i((p_bounds[i * 2] / STEP - Vector3(0.5, 0.5, 0.5)).ceil()).clamp(low, high);
		Vector3i end = Vector3i((p_bounds[i * 2 + 1] / STEP - Vector3(0.5, 0.5, 0.5)).ceil()).clamp(low, high);
		for (int y = start.y; y < end.y; ++y) {
			for (int z = start.z; z < end.z; ++z) {
				for (int x = start.x; x < end.x; ++x) {
					voxels.write[index(Vector3i(x, y, z))] = uint16_t(i + 1);
				}
			}
		}
	}
	return true;
}

bool AfterRainField::blocked(const Vector3i &p_air) const {
	Vector3 point = Vector3(p_air) + Vector3(0.5, 0.5, 0.5);
	for (int step = 0; step < 24; ++step) {
		point += sun;
		int slot = index(Vector3i(point.floor()));
		if (slot < 0) {
			break;
		}
		if (voxels[slot]) {
			return true;
		}
	}
	return false;
}

Vector3 AfterRainField::shade(const Vector3i &p_hit, const Vector3i &p_air, int p_face) {
	const bool ground = p_hit.y < 0;
	int slot = index(ground ? p_air : p_hit);
	if (slot < 0) {
		return Vector3();
	}
	const uint64_t key = uint64_t(slot) * 16 + (ground ? 15 : p_face);
	const Vector3 *cached = surfaces.getptr(key);
	if (cached) {
		return *cached;
	}
	++shaded;
	Vector3 albedo = ground ? Vector3(0.17, 0.16, 0.14) : palette[voxels[slot]];
	Vector3 normal = ground ? Vector3(0, 1, 0) : Vector3(p_air - p_hit).normalized();
	real_t cosine = MAX(0.0f, normal.dot(sun));
	if (cosine > 0 && blocked(p_air)) {
		cosine = 0;
	}
	// Lambertian outgoing radiance at a visible surface. Direct illumination
	// of the receiver is handled separately by the regular PBR light loop.
	Vector3 radiance = albedo * (sky * (0.55f + 0.35f * normal.y) + energy * (cosine / Math::PI));
	surfaces.insert(key, radiance);
	return radiance;
}

Vector3 AfterRainField::gather(const Vector3i &p_cell) {
	static const Vector3i directions[] = {
		{ 1, 0, 0 }, { -1, 0, 0 }, { 0, 0, 1 }, { 0, 0, -1 }, { 0, 1, 0 }, { 0, -1, 0 },
		{ 1, 1, 1 }, { -1, 1, 1 }, { 1, 1, -1 }, { -1, 1, -1 },
		{ 1, -1, 1 }, { -1, -1, 1 }, { 1, -1, -1 }, { -1, -1, -1 }
	};
	Vector3 sum;
	for (int i = 0; i < 14; ++i) {
		Vector3i hit = p_cell;
		for (int step = 0; step < RANGE; ++step) {
			Vector3i air = hit;
			hit += directions[i];
			int slot = index(hit);
			if (hit.y < 0 || (slot >= 0 && voxels[slot])) {
				sum += shade(hit, air, i);
				break;
			}
			if (slot < 0) {
				break;
			}
		}
	}
	return sum / 14.0f;
}

Ref<Image> AfterRainField::update(const Vector3 &p_eye, const Vector3 &p_sun, const Vector3 &p_energy, const Vector3 &p_sky) {
	if (voxels.is_empty() || p_sun.is_zero_approx() || !p_eye.is_finite() || !p_sun.is_finite()) {
		return Ref<Image>();
	}
	Vector3i next = Vector3i((p_eye / STEP).floor()) - Vector3i(SIZE / 2, 2, SIZE / 2);
	next.y = CLAMP(next.y, 0, HEIGHT - LAYERS);
	const Vector3 direction = p_sun.normalized();
	bool relight = !ready || direction.distance_squared_to(sun) > 0.00001f ||
			energy.distance_squared_to(p_energy) > 0.0001f || sky.distance_squared_to(p_sky) > 0.0001f;
	if (!relight && next == anchor) {
		return Ref<Image>();
	}
	if (relight || surfaces.size() > 32768) {
		surfaces.clear();
	}
	if (relight) {
		sun = direction;
		energy = p_energy;
		sky = p_sky;
	}
	anchor = next;
	ready = true;
	++refreshes;
	traced = 0;
	shaded = 0;
	PackedByteArray atlas;
	atlas.resize(SIZE * SIZE * LAYERS * 4);
	uint8_t *dst = atlas.ptrw();
	Probe *cache = probes.ptrw();
	for (int y = 0; y < LAYERS; ++y) {
		for (int z = 0; z < SIZE; ++z) {
			for (int x = 0; x < SIZE; ++x) {
				Vector3i cell = anchor + Vector3i(x, y, z);
				// A toroidal cache retains overlapping slices on camera motion.
				Probe &probe = cache[(cell.x & (SIZE - 1)) + SIZE * ((cell.z & (SIZE - 1)) + SIZE * (cell.y % LAYERS))];
				if (relight || !probe.initialized || probe.cell != cell) {
					int slot = index(cell);
					probe.initialized = true;
					probe.cell = cell;
					probe.open = slot >= 0 && !voxels[slot];
					probe.light = probe.open ? gather(cell) : Vector3();
					++traced;
				}
				// Premultiply by validity. Shaders renormalize after interpolation
				// so probes inside a wall cannot introduce a dark fringe.
				for (int k = 0; k < 3; ++k) {
					*dst++ = uint8_t(CLAMP(probe.light[k] * 510.0f + 0.5f, 0.0f, 255.0f));
				}
				*dst++ = probe.open ? 255 : 0;
			}
		}
	}
	return Image::create_from_data(SIZE, SIZE * LAYERS, false, Image::FORMAT_RGBA8, atlas);
}

Vector3 AfterRainField::origin() const {
	return Vector3(anchor) * STEP + Vector3(1, 1, 1);
}

Dictionary AfterRainField::stats() const {
	Dictionary result;
	result["solids"] = int(palette.size()) - 1;
	result["grid_bytes"] = int(voxels.size()) * 2;
	result["refreshes"] = refreshes;
	result["updated_probes"] = traced;
	result["shaded_surfaces"] = shaded;
	result["cached_surfaces"] = int(surfaces.size());
	return result;
}
