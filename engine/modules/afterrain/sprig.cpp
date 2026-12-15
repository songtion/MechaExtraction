#include "afterrain_detail.h"

// A single instanced shoot, in branch-local coordinates. Leaves are folded
// about the midrib and curve down towards the tips. UVs follow each blade.
Ref<ArrayMesh> AfterRainDetail::sprig() const {
	PackedVector3Array positions, normals;
	PackedVector2Array uv;
	PackedColorArray tint;
	PackedInt32Array indices;
	auto point = [&](Vector3 p, Vector3 n, Vector2 coord, Color color) {
		positions.push_back(p);
		normals.push_back(n.normalized());
		uv.push_back(coord);
		tint.push_back(color);
	};
	auto quad = [&](int a, int b, int c, int d) {
		for (int k : { a, b, c, a, c, d }) {
			indices.push_back(k);
		}
	};
	auto stem = [](float t) { return Vector3(.074f * t * t, t, .137f * t * (1.f - t)); };
	for (int j = 0; j <= 4; ++j) {
		float t = .25f * j;
		for (int s : { -1, 1 }) {
			point(stem(t) + Vector3(s * (.007f - t * .005f), 0, 0), Vector3(0, 0, 1), Vector2((s + 1) * .5f, t), Color(.15, 0, 0));
		}
		if (j > 0) {
			int k = j * 2;
			quad(k - 2, k, k + 1, k - 1);
		}
	}
	for (int i = 0; i < 11; ++i) {
		float t = .09f + i * .091f;
		float spin = i * 2.39996f;
		Vector3 along(Math::cos(spin), .39f + .47f * t, Math::sin(spin));
		along.normalize();
		Vector3 side = Vector3(0, 1, 0).cross(along).normalized();
		Vector3 normal = along.cross(side);
		Vector3 base = stem(t);
		float size = .291f - .126f * t + .036f * Math::sin(5.1f * i);
		Color pigment(.68f + .22f * t, 1, .5f + .49f * Math::cos(spin));
		float curl = .14f + .068f * Math::sin(i * 1.73f);
		float skew = .083f * Math::cos(i * 2.11f);
		float width = .208f + .041f * Math::cos(3.42f * i);
		for (int j = 0; j <= 6; ++j) {
			float f = j / 6.f;
			float profile = Math::pow(MAX(.001f, Math::sin(f * float(Math::PI))), .72f) * (1.22f - .54f * f);
			Vector3 rib = base + size * (along * f + normal * (f * (.081f - f * curl)) + side * (f * f * skew));
			int k = positions.size();
			for (int s = -1; s <= 1; ++s) {
				float wing = width * s * profile;
				float twist = .12f * Math::sin(spin + 4.f * f);
				Vector3 p = rib + size * (side * wing + normal * (wing * twist - Math::abs(wing) * .17f));
				point(p, normal + side * (s * .33f - twist) + along * (2.f * f * curl - .081f), Vector2(.5f + s * .5f, f), pigment);
			}
			if (j > 0) {
				quad(k - 3, k, k + 1, k - 2);
				quad(k - 2, k + 1, k + 2, k - 1);
			}
		}
	}
	Array data;
	data.resize(Mesh::ARRAY_MAX);
	data[Mesh::ARRAY_VERTEX] = positions;
	data[Mesh::ARRAY_NORMAL] = normals;
	data[Mesh::ARRAY_TEX_UV] = uv;
	data[Mesh::ARRAY_COLOR] = tint;
	data[Mesh::ARRAY_INDEX] = indices;
	Ref<ArrayMesh> mesh;
	mesh.instantiate();
	mesh->add_surface_from_arrays(Mesh::PRIMITIVE_TRIANGLES, data);
	return mesh;
}
