#include "afterrain_page.h"

#include "core/object/class_db.h"
#include "scene/resources/mesh.h"

void AfterRainPage::_bind_methods() {
	ClassDB::bind_method(D_METHOD("build", "arrays"), &AfterRainPage::build);
	ClassDB::bind_method(D_METHOD("refresh", "instance", "eye", "planes", "focal"), &AfterRainPage::refresh);
	ClassDB::bind_method(D_METHOD("stats"), &AfterRainPage::stats);
}

bool AfterRainPage::build(const Array &p_arrays) {
	if (!clusters.faces.is_empty() || p_arrays.size() != Mesh::ARRAY_MAX) {
		return false;
	}
	const PackedVector3Array vertices = p_arrays[Mesh::ARRAY_VERTEX];
	const PackedVector3Array normals = p_arrays[Mesh::ARRAY_NORMAL];
	const PackedFloat32Array tangents = p_arrays[Mesh::ARRAY_TANGENT];
	const PackedColorArray colors = p_arrays[Mesh::ARRAY_COLOR];
	int count = vertices.size();
	if (!count || count % 4 || normals.size() != count || colors.size() != count || tangents.size() != count * 4) {
		return false;
	}
	// The trim producer emits independent quads with constant attributes.
	// Keep one copy per face on the CPU. Only selected leaves become GPU data.
	clusters.faces.resize(count / 4);
	for (int i = 0; i < count; i += 4) {
		GeometryClusters::Face &face = clusters.faces.write[i / 4];
		for (int j = 0; j < 4; ++j) {
			face.corners[j] = vertices[i + j];
			face.tangent[j] = tangents[i * 4 + j];
		}
		face.normal = normals[i];
		face.color = colors[i];
		const real_t width = MIN(vertices[i].distance_to(vertices[i + 1]), vertices[i].distance_to(vertices[i + 3]));
		face.last_level = width < 0.06 ? 0 : (width < 0.155 ? 1 : 2);
	}
	clusters.split(0, clusters.faces.size());
	return true;
}

bool AfterRainPage::refresh(MeshInstance3D *p_instance, const Vector3 &p_eye, const TypedArray<Plane> &p_planes, float p_focal) {
	if (!p_instance || clusters.tree.is_empty() || p_planes.size() != 6 || p_focal <= 0) {
		return false;
	}
	// The city uses rigid, metre-scale page transforms.
	const Transform3D pose = p_instance->get_global_transform();
	Plane local[6];
	for (int i = 0; i < 6; ++i) {
		Plane plane = p_planes[i];
		local[i] = pose.xform_inv(plane);
	}
	if (!clusters.select(0, pose.xform_inv(p_eye), local, p_focal, false)) {
		return false;
	}
	upload(p_instance);
	return true;
}

void AfterRainPage::upload(MeshInstance3D *p_instance) {
	Vector<int> selected;
	for (const GeometryClusters::Cluster &c : clusters.tree) {
		if (c.right >= 0 || c.level == 3) {
			continue;
		}
		for (int i = c.first; i < c.first + c.count; ++i) {
			if (clusters.faces[i].last_level >= c.level) {
				selected.push_back(i);
			}
		}
	}
	int count = selected.size();
	triangles = count * 2;
	if (!count) {
		p_instance->set_mesh(Ref<Mesh>());
		return;
	}
	++uploads;
	PackedVector3Array vertices, normals;
	PackedFloat32Array tangents;
	PackedColorArray colors;
	PackedInt32Array indices;
	vertices.resize(count * 4);
	normals.resize(count * 4);
	colors.resize(count * 4);
	tangents.resize(count * 16);
	indices.resize(count * 6);
	constexpr int winding[] = { 0, 1, 2, 0, 2, 3 };
	for (int i = 0; i < count; ++i) {
		const GeometryClusters::Face &face = clusters.faces[selected[i]];
		for (int j = 0; j < 4; ++j) {
			int v = i * 4 + j;
			vertices.write[v] = face.corners[j];
			normals.write[v] = face.normal;
			colors.write[v] = face.color;
			for (int k = 0; k < 4; ++k) {
				tangents.write[v * 4 + k] = face.tangent[k];
			}
		}
		for (int j = 0; j < 6; ++j) {
			indices.write[i * 6 + j] = i * 4 + winding[j];
		}
	}
	Array arrays;
	arrays.resize(Mesh::ARRAY_MAX);
	arrays[Mesh::ARRAY_VERTEX] = vertices;
	arrays[Mesh::ARRAY_NORMAL] = normals;
	arrays[Mesh::ARRAY_TANGENT] = tangents;
	arrays[Mesh::ARRAY_COLOR] = colors;
	arrays[Mesh::ARRAY_INDEX] = indices;
	Ref<ArrayMesh> mesh;
	mesh.instantiate();
	mesh->add_surface_from_arrays(Mesh::PRIMITIVE_TRIANGLES, arrays);
	p_instance->set_mesh(mesh);
}

Dictionary AfterRainPage::stats() const {
	Dictionary result;
	result["clusters"] = clusters.leaves;
	result["source_triangles"] = int(clusters.faces.size()) * 2;
	result["resident_triangles"] = triangles;
	result["uploads"] = uploads;
	result["resident_pages"] = int(triangles > 0);
	return result;
}
