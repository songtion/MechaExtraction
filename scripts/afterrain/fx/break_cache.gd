extends RefCounted

# Loaded once per district. Runtime slots reference immutable render and
# collision resources, including every office floor.
const PATH="res://scripts/afterrain/collapse.bin"
const RADII=[.08,.14,.21,.30,.39,.49,.60,.73,.87,1.02,1.16,1.28,1.46,1.66]
var modules:Dictionary={}
var sequence:PackedInt32Array
var chips:Array[ArrayMesh]=[]
var pits:Array=[]
var shards:Array=[]
var fractures:Array=[]
var rims:Array[ArrayMesh]=[]
var steel:=MultiMesh.new()

func surface(data:Array) -> ArrayMesh:
	var mesh:=ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,data)
	return mesh

func load_assets() -> bool:
	var f:=FileAccess.open(PATH,FileAccess.READ)
	if not f: return false
	var data=f.get_var(false)
	if not data is Dictionary or data.get("version")!=7: return false
	if not data.has_all(["modules","fractures","rims","contours","steel","office_sequence","pits","chips","shards"]): return false
	if data.modules.size()!=20 or data.office_sequence.size()!=648 or data.pits.size()!=4 or data.chips.is_empty() or data.shards.size()!=2: return false
	if data.fractures.size()!=12 or data.steel.size()!=18: return false
	if data.rims.size()!=data.fractures.size() or data.contours.size()!=256*data.rims.size(): return false
	for rim in data.rims: rims.append(surface(rim))
	for layout in data.fractures:
		var mass:=0.
		for piece in layout:
			piece.mesh=surface(piece.mesh)
			piece.skin=surface(piece.skin)
			var hull:=ConvexPolygonShape3D.new()
			hull.margin=.002
			hull.points=piece.hull
			piece.hull=hull
			mass+=piece.fraction
		if not is_equal_approx(mass,1.): return false
		fractures.append(layout)
	for key in data.modules:
		modules[key]=surface(data.modules[key])
	sequence=data.office_sequence
	for chip in data.chips: chips.append(surface(chip))
	for pit in data.pits:
		var shape:=ConcavePolygonShape3D.new()
		shape.set_faces(pit[1])
		pits.append([surface(pit[0]),shape])
	for set_data in data.shards:
		var pieces:=[]
		for item in set_data:
			var shapes:=[]
			for radius in RADII:
				var points:PackedVector3Array=item[1].duplicate()
				for j in points.size(): points[j]*=Vector3(radius,radius,1.)
				var hull:=ConvexPolygonShape3D.new()
				hull.margin=.001
				hull.points=points
				shapes.append(hull)
			pieces.append({"mesh":surface(item[0]),"shapes":shapes,"offset":item[2],"mass":item[3],"vertices":item[1]})
		shards.append(pieces)
	var bar:=CylinderMesh.new()
	bar.top_radius=.013
	bar.bottom_radius=.013
	bar.radial_segments=7
	bar.rings=0
	bar.height=1.
	steel.transform_format=MultiMesh.TRANSFORM_3D
	steel.mesh=bar
	steel.instance_count=18
	for i in 18: steel.set_instance_transform(i,data.steel[i])
	return true

func variant_for(id:int,level:int,corner:int,slab:bool) -> int:
	return sequence[(((id%9)*9+level%9)*4+corner)*2+int(slab)]
