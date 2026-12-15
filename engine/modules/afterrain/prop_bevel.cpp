#include "afterrain_detail.h"

// Box records refer to six consecutive quads in (-X,+X,-Y,+Y,-Z,+Z)
// order. Their existing winding, material channels and UVs stay intact.
Ref<ArrayMesh> AfterRainDetail::prop(const Array &surface, const PackedInt32Array &boxes, const PackedInt32Array &reduced) const {
	ERR_FAIL_COND_V(surface.size() != Mesh::ARRAY_MAX, Ref<ArrayMesh>());
	PackedVector3Array vertices = surface[Mesh::ARRAY_VERTEX];
	PackedVector3Array normals = surface[Mesh::ARRAY_NORMAL];
	PackedVector2Array uv = surface[Mesh::ARRAY_TEX_UV];
	PackedVector2Array ids = surface[Mesh::ARRAY_TEX_UV2];
	PackedColorArray colors = surface[Mesh::ARRAY_COLOR];
	PackedInt32Array indices = surface[Mesh::ARRAY_INDEX];
	int count = vertices.size();
	ERR_FAIL_COND_V(!count || normals.size() != count || uv.size() != count || ids.size() != count || colors.size() != count, Ref<ArrayMesh>());
	PackedInt32Array lod_indices = reduced;
	PackedInt32Array remap;
	remap.resize(count);
	for (int k = 0; k < count; ++k) {
		remap.write[k] = k;
	}
	auto triangle = [&](int a, int b, int c) {
		Vector3 cross = (vertices[b] - vertices[a]).cross(vertices[c] - vertices[a]);
		if (cross.dot(normals[a] + normals[b] + normals[c]) > 0) {
			SWAP(b, c);
		}
		indices.push_back(a);
		indices.push_back(b);
		indices.push_back(c);
	};
	for (int first : boxes) {
		ERR_FAIL_COND_V(first < 0 || first > count - 24, Ref<ArrayMesh>());
		Vector3 axes[3], center;
		float radius = .026f;
		for (int axis = 0; axis < 3; ++axis) {
			int base = first + axis * 8;
			Vector3 half = (vertices[base + 4] - vertices[base]) * .5f;
			radius = MIN(radius, half.length() * .32f);
			axes[axis] = half.normalized();
		}
		if (radius < .003f) {
			continue;
		}
		center = (vertices[first] + vertices[first + 6]) * .5f;
		int corner[8][3] = {};
		for (int i = first; i < first + 24; ++i) {
			int face = (i - first) / 8;
			Vector3 v = vertices[i];
			// Preserve the unsplit box for the existing coarse index buffer.
			remap.write[i] = vertices.size();
			vertices.push_back(v);
			normals.push_back(Vector3(normals[i]));
			uv.push_back(Vector2(uv[i]));
			ids.push_back(Vector2(ids[i]));
			colors.push_back(Color(colors[i]));
			int key = 0;
			for (int j = 0; j < 3; ++j) {
				bool positive = (v - center).dot(axes[j]) > 0;
				key |= int(positive) << j;
				if (j != face) {
					vertices.write[i] += axes[j] * (positive ? -radius : radius);
				}
			}
			corner[key][face] = i;
		}
		for (int i = 0; i < 8; ++i) {
			triangle(corner[i][0], corner[i][1], corner[i][2]);
			for (int j = 0; j < 3; ++j) {
				int other = i | (1 << j);
				if (i == other) {
					continue;
				}
				int u = (j + 1) % 3, v = (j + 2) % 3;
				triangle(corner[i][u], corner[i][v], corner[other][v]);
				triangle(corner[i][u], corner[other][v], corner[other][u]);
			}
		}
	}
	for (int i = 0; i < reduced.size(); ++i) {
		ERR_FAIL_INDEX_V(reduced[i], count, Ref<ArrayMesh>());
		lod_indices.write[i] = remap[reduced[i]];
	}
	Dictionary lod;
	if (!lod_indices.is_empty() && lod_indices.size() < indices.size()) {
		lod[.059f] = lod_indices;
	}
	Array data;
	data.resize(Mesh::ARRAY_MAX);
	data[Mesh::ARRAY_VERTEX] = vertices;
	data[Mesh::ARRAY_NORMAL] = normals;
	data[Mesh::ARRAY_TEX_UV] = uv;
	data[Mesh::ARRAY_TEX_UV2] = ids;
	data[Mesh::ARRAY_COLOR] = colors;
	data[Mesh::ARRAY_INDEX] = indices;
	Ref<ArrayMesh> mesh;
	mesh.instantiate();
	mesh->add_surface_from_arrays(Mesh::PRIMITIVE_TRIANGLES, data, TypedArray<Array>(), lod);
	return mesh;
}
