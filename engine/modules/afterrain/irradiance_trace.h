#pragma once

#include "core/templates/hash_map.h"
#include "core/io/image.h"

class IrradianceTrace {
	static constexpr int SIDE = 544;
	static constexpr int RANGE = 12;
	bool blocked(const Vector3i &p_air) const;
	Vector3 shade(const Vector3i &p_hit, const Vector3i &p_air, int p_face);

public:
	static constexpr int HEIGHT = 32;
	static constexpr int STEP = 2;
	Vector<uint16_t> voxels;
	Vector<Vector3> palette;
	HashMap<uint64_t, Vector3> surfaces;
	Vector3 sun;
	Vector3 energy;
	Vector3 sky;
	int shaded = 0;
	static int index(const Vector3i &p_cell);
	bool build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors);
	Vector3 gather(const Vector3i &p_cell);
};
