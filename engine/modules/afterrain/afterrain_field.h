#pragma once

#include "core/io/image.h"
#include "core/templates/hash_map.h"

// CPU fallback for a static city with changing daylight. Units are metres.
// The geometry volume spans the district, the irradiance clipmap follows the eye.
class AfterRainField : public RefCounted {
	GDCLASS(AfterRainField, RefCounted);

	static constexpr int SIDE = 544;
	static constexpr int HEIGHT = 32;
	static constexpr int SIZE = 32;
	static constexpr int LAYERS = 6;
	static constexpr int STEP = 2;
	static constexpr int RANGE = 12;
	struct Probe {
		Vector3i cell;
		Vector3 light;
		bool initialized = false;
		bool open = false;
	};
	Vector<uint16_t> voxels;
	Vector<Vector3> palette;
	Vector<Probe> probes;
	HashMap<uint64_t, Vector3> surfaces;
	Vector3 sun;
	Vector3 energy;
	Vector3 sky;
	Vector3i anchor;
	bool ready = false;
	int refreshes = 0;
	int shaded = 0;
	int traced = 0;

	static int index(const Vector3i &p_cell);
	bool blocked(const Vector3i &p_air) const;
	Vector3 shade(const Vector3i &p_hit, const Vector3i &p_air, int p_face);
	Vector3 gather(const Vector3i &p_cell);

protected:
	static void _bind_methods();

public:
	bool build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors);
	Ref<Image> update(const Vector3 &p_eye, const Vector3 &p_sun, const Vector3 &p_energy, const Vector3 &p_sky);
	Vector3 origin() const;
	Dictionary stats() const;
};
