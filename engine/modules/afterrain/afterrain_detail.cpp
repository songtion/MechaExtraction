#include "afterrain_detail.h"

#include "core/object/worker_thread_pool.h"
#include "core/templates/local_vector.h"
#include "core/object/class_db.h"

void AfterRainDetail::_bind_methods() {
	ClassDB::bind_method(D_METHOD("forest", "cells"), &AfterRainDetail::forest);
	ClassDB::bind_method(D_METHOD("sprig"), &AfterRainDetail::sprig);
	ClassDB::bind_method(D_METHOD("ground_contacts", "shapes"), &AfterRainDetail::ground_contacts);
	ClassDB::bind_method(D_METHOD("prop", "surface", "boxes", "reduced"), &AfterRainDetail::prop);
}

namespace {
struct TreeCell {
	PackedVector4Array controls;
	PackedVector3Array points, normals;
	PackedVector2Array uv;
	PackedColorArray colors;
	PackedInt32Array triangles, distant;

	static Vector3 xyz(const Vector4 &p) { return Vector3(p.x, p.y, p.z); }

	// Length-limited Hermite tangents preserve a branch junction even when
	// the artist has placed two knots very close to one another.
	static Vector3 tangent(const Vector4 *p, int count, int i) {
		Vector3 a = xyz(p[i]) - xyz(p[MAX(0, i - 1)]);
		Vector3 b = xyz(p[MIN(count - 1, i + 1)]) - xyz(p[i]);
		return (a.normalized() + b.normalized()).normalized();
	}

	static void connect(PackedInt32Array &indices, int a, int b, int sides, int step) {
		for (int i = 0; i < sides; i += step) {
			indices.push_back(a + i);
			indices.push_back(b + i);
			indices.push_back(a + i + step);
			indices.push_back(a + i + step);
			indices.push_back(b + i);
			indices.push_back(b + i + step);
		}
	}

	void sweep(const Vector4 *p, int count, int profile, float twist) {
		bool shoot = profile == 0;
		int sides = shoot ? 4 : (profile >= 10 ? 20 : (profile >= 5 ? 10 : 6));
		int steps = shoot ? 1 : (profile >= 10 ? 4 : 2);
		float seed = p[0].x * .71f + p[0].z * 1.12f;
		Vector3 u(1, 0, 0), last = xyz(p[0]);
		float path = 0.f;
		int coarse = -1;
		for (int i = 0; i < count - 1; ++i) {
			Vector3 a = xyz(p[i]), b = xyz(p[i + 1]);
			float length = a.distance_to(b);
			if (length < .00001f) {
				continue;
			}
			Vector3 start = tangent(p, count, i) * length;
			Vector3 end = tangent(p, count, i + 1) * length;
			for (int j = coarse < 0 ? 0 : 1; j <= steps; ++j) {
				float t = float(j) / steps;
				float s = 1.f - t;
				Vector3 center = a.lerp(b, t * t * (3.f - 2.f * t)) + (start * s - end * t) * t * s;
				Vector3 axis = ((b - a) * (6.f * t * s) + start * (s * (1.f - 3.f * t)) + end * (t * (3.f * t - 2.f))).normalized();
				if (axis.is_zero_approx()) {
					axis = (b - a).normalized();
				}
				// Transport the previous ring. A fixed world-up basis flips at vertical forks.
				if (Math::abs(u.dot(axis)) > .99f) {
					u = Math::abs(axis.z) < .9f ? Vector3(0, 0, 1) : Vector3(0, 1, 0);
				}
				Vector3 v = axis.cross(u).normalized();
				u = v.cross(axis);
				float station = i + t;
				path += center.distance_to(last);
				last = center;
				float r = Math::lerp(p[i].w, p[i + 1].w, t);
				float collar = shoot ? 0.f : .14f * MAX(0.f, 1.f - station);
				float taper = CLAMP((p[i].w - p[i + 1].w) / length, -.42f, .55f);
				int ring = points.size();
				for (int k = 0; k <= sides; ++k) {
					float angle = Math::TAU * (k % sides) / sides + station * twist;
					Vector3 n = u * Math::cos(angle) + v * Math::sin(angle);
					float lobes = .075f * Math::sin(3.f * angle + seed) + .039f * Math::cos(5.f * angle + .51f * station);
					float grain = shoot ? 1.f : 1.f + lobes + collar;
					points.push_back(center + n * (r * grain));
					normals.push_back((n + axis * taper).normalized());
					uv.push_back(Vector2(float(k) / sides, path + seed));
					colors.push_back(Color(grain * (.49f + .28f * MIN(station, 1.f)), MIN(1.f, r * 3.3f), n.y * .5f + .5f));
				}
				if (coarse >= 0) {
					connect(triangles, ring - sides - 1, ring, sides, 1);
					if (j == steps && !shoot) {
						connect(distant, coarse, ring, sides, 2);
					}
				}
				if (j == 0 || j == steps) {
					coarse = ring;
				}
			}
		}
	}

	static void generate(void *data, uint32_t index) {
		TreeCell &cell = static_cast<TreeCell *>(data)[index];
		const Vector4 *input = cell.controls.ptr();
		for (int i = 0; i < cell.controls.size();) {
			Vector4 header = input[i++];
			int count = int(header.x);
			cell.sweep(input + i, count, int(header.y), header.z);
			i += count;
		}
	}

	Ref<ArrayMesh> upload() const {
		Ref<ArrayMesh> mesh;
		if (triangles.is_empty()) {
			return mesh;
		}
		Array data;
		data.resize(Mesh::ARRAY_MAX);
		data[Mesh::ARRAY_VERTEX] = points;
		data[Mesh::ARRAY_NORMAL] = normals;
		data[Mesh::ARRAY_COLOR] = colors;
		data[Mesh::ARRAY_TEX_UV] = uv;
		data[Mesh::ARRAY_INDEX] = triangles;
		Dictionary lod;
		if (!distant.is_empty()) {
			lod[.085f] = distant;
		}
		mesh.instantiate();
		mesh->add_surface_from_arrays(Mesh::PRIMITIVE_TRIANGLES, data, TypedArray<Array>(), lod);
		return mesh;
	}
};
} // namespace

Array AfterRainDetail::forest(const Array &p_cells) const {
	// Header (knot count, original profile sides, twist, unused) followed by
	// local XYZ + radius knots. Profile zero denotes fine terminal shoots.
	Array meshes;
	if (p_cells.is_empty()) {
		return meshes;
	}
	LocalVector<TreeCell> jobs;
	jobs.resize(p_cells.size());
	for (int c = 0; c < p_cells.size(); ++c) {
		ERR_FAIL_COND_V(p_cells[c].get_type() != Variant::PACKED_VECTOR4_ARRAY, Array());
		TreeCell &job = jobs[c];
		job.controls = p_cells[c];
		const Vector4 *p = job.controls.ptr();
		for (int i = 0; i < job.controls.size();) {
			const Vector4 &header = p[i++];
			ERR_FAIL_COND_V(!header.is_finite() || header.x < 2 || header.x > job.controls.size() - i || header.x != Math::floor(header.x) ||
					header.y < 0 || header.y > 64 || Math::abs(header.z) > Math::TAU, Array());
			for (int k = 0; k < int(header.x); k++, i++) {
				ERR_FAIL_COND_V(!p[i].is_finite() || p[i].w <= 0, Array());
			}
		}
	}
	WorkerThreadPool *pool = WorkerThreadPool::get_singleton();
	auto group = pool->add_native_group_task(TreeCell::generate, jobs.ptr(), jobs.size(), -1, false, "AfterRain tree sweeps");
	pool->wait_for_group_task_completion(group);
	for (TreeCell &cell : jobs) {
		meshes.push_back(cell.upload());
		cell = TreeCell();
	}
	return meshes;
}
