extends SceneTree

# Rebuild the five inspection meshes from the same Blender export as the UI icons.
# Run from the project root with --headless --script demos/hud-study/models/bake_bay.gd
const SOURCE := "res://demos/hud-study/models/modules.glb"
const DEST := "res://scripts/ui/items/"
const ITEMS := ["burst", "blade", "array", "shield", "pulse"]

func _init() -> void:
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var result := doc.append_from_file(SOURCE, state)
	if result != OK:
		quit(result)
		return
	var scene := doc.generate_scene(state)
	for item in ITEMS:
		var root := scene.get_node(NodePath(item))
		if root == null:
			result = ERR_DOES_NOT_EXIST
			break
		result = bake(root, item)
		if result != OK:
			break
	scene.free()
	quit(result)

# Ignore each display stand's rotation and translation. Join the pieces into
# one pickable surface per attachment. armour.gdshader reads finish from alpha.
func bake(root: Node, item: String) -> Error:
	var joined := SurfaceTool.new()
	joined.begin(Mesh.PRIMITIVE_TRIANGLES)
	var base := 0
	for piece: MeshInstance3D in root.get_children():
		var part := piece.mesh
		var transform := piece.transform
		var normal_basis := transform.basis.inverse().transposed()
		for surface in part.get_surface_count():
			var mat: StandardMaterial3D = part.surface_get_material(surface)
			var color := mat.albedo_color.srgb_to_linear()
			if mat.emission_enabled:
				# Leave room for highlights under the bay's bloom and exposure.
				color *= 0.26 if color.g > color.r else 0.78
				color.a = 0.0
			else:
				color.a = 0.8 if mat.metallic > 0.5 else 1.0
			var data := part.surface_get_arrays(surface)
			var positions: PackedVector3Array = data[Mesh.ARRAY_VERTEX]
			var normals: PackedVector3Array = data[Mesh.ARRAY_NORMAL]
			for i in positions.size():
				var p := transform * positions[i]
				var normal := (normal_basis * normals[i]).normalized()
				joined.set_color(color)
				joined.set_normal(normal)
				var axis := Vector3.UP if abs(normal.y) < 0.99 else Vector3.BACK
				joined.set_tangent(Plane(axis.cross(normal).normalized(), 1))
				joined.set_uv(Vector2(p.x + p.z * 0.25, p.y + p.z * 0.4) * 0.22 + Vector2(0.5, 0.5))
				joined.set_uv2(Vector2(0.86, 0.86))
				joined.add_vertex(p)
			for index in data[Mesh.ARRAY_INDEX]:
				joined.add_index(base + index)
			base += positions.size()
	var mesh := joined.commit()
	print(item, " ", base, " vertices ", mesh.get_aabb())
	return ResourceSaver.save(mesh, DEST + item + ".res", ResourceSaver.FLAG_COMPRESS)
