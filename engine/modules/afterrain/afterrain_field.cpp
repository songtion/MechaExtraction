#include "afterrain_field.h"

#include "core/object/class_db.h"
#include "core/object/worker_thread_pool.h"

void AfterRainField::_bind_methods() {
	ClassDB::bind_method(D_METHOD("build", "bounds", "colors"), &AfterRainField::build);
	ClassDB::bind_method(D_METHOD("update", "eye", "sun", "energy", "sky"), &AfterRainField::update);
	ClassDB::bind_method(D_METHOD("origin"), &AfterRainField::origin);
	ClassDB::bind_method(D_METHOD("stats"), &AfterRainField::stats);
}

// Ground is the plane immediately below layer zero. Index zero in the
// palette means free space. Out-of-district cells are open to the sky.
bool AfterRainField::build(const PackedVector3Array &p_bounds, const PackedColorArray &p_colors) {
	if (!slices[0].build(p_bounds, p_colors)) {
		return false;
	}
	for (int i = 1; i < LAYERS; ++i) {
		slices[i].voxels = slices[0].voxels;
		slices[i].palette = slices[0].palette;
	}
	probes.resize(SIZE * SIZE * LAYERS);
	return true;
}

void AfterRainField::gather_layer(void *p_data, uint32_t p_y) {
	LayerJob &job = *static_cast<LayerJob *>(p_data);
	const Vector3i anchor = job.field->anchor;
	const int y = p_y;
	IrradianceTrace &trace = job.field->slices[(anchor.y + y) % LAYERS];
	const bool relight = job.relight;
	Probe *cache = job.cache;
	uint8_t *dst = job.dst + y * SIZE * SIZE * 4;
	int updated = 0;
	for (int z = 0; z < SIZE; ++z) {
		for (int x = 0; x < SIZE; ++x) {
			Vector3i cell = anchor + Vector3i(x, y, z);
			// A toroidal cache retains overlapping slices on camera motion.
			Probe &probe = cache[(cell.x & (SIZE - 1)) + SIZE * ((cell.z & (SIZE - 1)) + SIZE * (cell.y % LAYERS))];
			if (relight || !probe.initialized || probe.cell != cell) {
				int slot = trace.index(cell);
				probe.initialized = true;
				probe.cell = cell;
				probe.open = slot >= 0 && !trace.voxels[slot];
				probe.light = probe.open ? trace.gather(cell) : Vector3();
				++updated;
			}
			// Premultiply by validity. Shaders renormalize after interpolation
			// so probes inside a wall cannot introduce a dark fringe.
			for (int k = 0; k < 3; ++k) {
				*dst++ = uint8_t(CLAMP(probe.light[k] * 510.0f + 0.5f, 0.0f, 255.0f));
			}
			*dst++ = probe.open ? 255 : 0;
		}
	}
	job.updated[y] = updated;
}

Ref<Image> AfterRainField::update(const Vector3 &p_eye, const Vector3 &p_sun, const Vector3 &p_energy, const Vector3 &p_sky) {
	const IrradianceTrace &trace = slices[0];
	if (trace.voxels.is_empty() || p_sun.is_zero_approx() || !p_eye.is_finite() || !p_sun.is_finite()) {
		return Ref<Image>();
	}
	Vector3i next = Vector3i((p_eye / STEP).floor()) - Vector3i(SIZE / 2, 2, SIZE / 2);
	next.y = CLAMP(next.y, 0, HEIGHT - LAYERS);
	const Vector3 direction = p_sun.normalized();
	bool relight = !ready || direction.distance_squared_to(trace.sun) > 0.00001f ||
			trace.energy.distance_squared_to(p_energy) > 0.0001f || trace.sky.distance_squared_to(p_sky) > 0.0001f;
	if (!relight && next == anchor) {
		return Ref<Image>();
	}
	for (IrradianceTrace &slice : slices) {
		if (relight || slice.surfaces.size() > 32768 / LAYERS) {
			slice.surfaces.clear();
		}
		if (relight) {
			slice.sun = direction;
			slice.energy = p_energy;
			slice.sky = p_sky;
		}
		slice.shaded = 0;
	}
	const Vector3i scroll = (next - anchor).abs();
	anchor = next;
	ready = true;
	++refreshes;
	traced = 0;
	PackedByteArray atlas;
	atlas.resize(SIZE * SIZE * LAYERS * 4);
	LayerJob job{ this, probes.ptrw(), atlas.ptrw(), relight };
	// For a small horizontal scroll the cached single slab is cheaper
	// than dispatching six tasks. Relighting updates up to 6144 probes.
	if (relight || scroll.y || scroll.x + scroll.z >= 4) {
		WorkerThreadPool *pool = WorkerThreadPool::get_singleton();
		auto group = pool->add_native_group_task(gather_layer, &job, LAYERS, LAYERS, true, "AfterRain indirect lighting");
		pool->wait_for_group_task_completion(group);
	} else {
		for (int i = 0; i < LAYERS; ++i) {
			gather_layer(&job, i);
		}
	}
	for (int n : job.updated) {
		traced += n;
	}
	return Image::create_from_data(SIZE, SIZE * LAYERS, false, Image::FORMAT_RGBA8, atlas);
}

Vector3 AfterRainField::origin() const {
	return Vector3(anchor) * STEP + Vector3(1, 1, 1);
}

Dictionary AfterRainField::stats() const {
	const IrradianceTrace &trace = slices[0];
	int cached = 0;
	int shaded = 0;
	for (const IrradianceTrace &slice : slices) {
		cached += slice.surfaces.size();
		shaded += slice.shaded;
	}
	Dictionary result;
	result["solids"] = int(trace.palette.size()) - 1;
	result["grid_bytes"] = int(trace.voxels.size()) * 2;
	result["refreshes"] = refreshes;
	result["updated_probes"] = traced;
	result["shaded_surfaces"] = shaded;
	result["cached_surfaces"] = cached;
	return result;
}
