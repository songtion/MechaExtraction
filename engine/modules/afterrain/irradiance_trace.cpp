#include "irradiance_trace.h"

int IrradianceTrace::index(const Vector3i &p_cell) {
	int x = p_cell.x + SIDE / 2;
	int z = p_cell.z + SIDE / 2;
	if (x < 0 || z < 0 || x >= SIDE || z >= SIDE || p_cell.y < 0 || p_cell.y >= HEIGHT) {
		return -1;
	}
	return x + SIDE * (z + SIDE * p_cell.y);
}

bool IrradianceTrace::build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors) {
	if (!voxels.is_empty() || p_colors.is_empty() || p_colors.size() >= 65535 || p_bounds.size() != p_colors.size() * 2) {
		return false;
	}
	voxels.resize(SIDE * SIDE * HEIGHT);
	voxels.fill(0);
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

bool IrradianceTrace::blocked(const Vector3i &p_air) const {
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

Vector3 IrradianceTrace::shade(const Vector3i &p_hit, const Vector3i &p_air, int p_face) {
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

Vector3 IrradianceTrace::gather(const Vector3i &p_cell) {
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
