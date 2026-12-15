#pragma once

#include "core/io/image.h"
#include "irradiance_trace.h"

// CPU fallback for a static city with changing daylight. Units are metres.
// The geometry volume spans the district, the irradiance clipmap follows the eye.
class AfterRainField : public RefCounted {
	GDCLASS(AfterRainField, RefCounted);

	static constexpr int HEIGHT = IrradianceTrace::HEIGHT;
	static constexpr int SIZE = 32;
	static constexpr int LAYERS = 6;
	static constexpr int STEP = IrradianceTrace::STEP;
	struct Probe {
		Vector3i cell;
		Vector3 light;
		bool initialized = false;
		bool open = false;
	};
	// Immutable voxel/palette storage is shared (COW). Each physical Y
	// slice has a private shading cache and disjoint probe/output ranges.
	IrradianceTrace slices[LAYERS];
	struct LayerJob {
		AfterRainField *field;
		Probe *cache;
		uint8_t *dst;
		bool relight;
		int updated[LAYERS] = {};
	};
	static void gather_layer(void *p_data, uint32_t p_y);
	Vector<Probe> probes;
	Vector3i anchor;
	bool ready = false;
	int refreshes = 0;
	int traced = 0;

protected:
	static void _bind_methods();

public:
	bool build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors);
	Ref<Image> update(const Vector3 &p_eye, const Vector3 &p_sun, const Vector3 &p_energy, const Vector3 &p_sky);
	Vector3 origin() const;
	Dictionary stats() const;
};
