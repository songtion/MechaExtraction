@tool
extends RefCounted

# World-space fracture template shared with split_lite in damage.gdshaderinc.
# A repeated hit detaches the annulus between the previous and new cuts.
const SPOKES=19
const GAUGE=.008

static func spoke(i:int,phase:float,count:int) -> Vector2:
	var a:=TAU*float(i%count)/count
	var length:=.545+.096*sin(5.*a+.6)+.084*cos(7.*a+.32)+.045*cos(11.*a)
	return Vector2.from_angle(a+phase)*length

static func fragments(origin:Vector3,bounds:Rect2,previous:float,radius:float,coarse:bool) -> Array[PackedVector2Array]:
	var result:Array[PackedVector2Array]=[]
	if previous>=radius: return result
	var count:=7 if coarse else SPOKES
	var phase:float=(origin*8.+Vector3.ONE*.5).floor().dot(Vector3(.065,.275,.045))
	var clip:=PackedVector2Array([bounds.position,Vector2(bounds.end.x,bounds.position.y),bounds.end,Vector2(bounds.position.x,bounds.end.y)])
	var scale_mid:=radius*.36
	var rings:=[previous,radius]
	if not coarse and previous<scale_mid: rings.insert(1,scale_mid)
	for i in count:
		var a:=spoke(i,phase,count)
		var b:=spoke(i+1,phase,count)
		for j in range(1,rings.size()):
			var low:float=rings[j-1]
			var high:float=rings[j]
			var polygon:=PackedVector2Array([a*low,a*high,b*high])
			if low>0.: polygon.append(b*low)
			if coarse and not bounds.has_area():
				result.append(polygon)
			else:
				for cut in Geometry2D.intersect_polygons(polygon,clip):
					if cut.size()>=3: result.append(cut)
	return result

static func triangle(st:SurfaceTool,a:Vector3,b:Vector3,c:Vector3,edge:bool):
	var normal:=(c-a).cross(b-a).normalized()
	for vertex in [a,b,c]:
		st.set_normal(normal)
		st.set_color(Color.WHITE if edge else Color.BLACK)
		st.add_vertex(vertex)

static func piece(poly:PackedVector2Array,material:ShaderMaterial) -> RigidBody3D:
	if Geometry2D.is_polygon_clockwise(poly): poly.reverse()
	var area:=0.
	var center:=Vector2.ZERO
	for i in poly.size():
		var next:=poly[(i+1)%poly.size()]
		var weight:=poly[i].cross(next)
		area+=weight*.5
		center+=(poly[i]+next)*weight
	if area<.00036: return null
	center/=6.*area
	var st:=SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	st.set_material(material)
	var rim:=PackedVector3Array()
	var vertices:=PackedVector3Array()
	var z:=Vector3.BACK*GAUGE*.5
	for p in poly:
		var v:=Vector3(p.x-center.x,p.y-center.y,0.)
		rim.append(v)
		vertices.append(v+z)
		vertices.append(v-z)
	for i in rim.size():
		var a:=rim[i]
		var b:=rim[(i+1)%rim.size()]
		triangle(st,z,b+z,a+z,false)
		triangle(st,-z,a-z,b-z,false)
		triangle(st,a+z,b+z,b-z,true)
		triangle(st,a+z,b-z,a-z,true)
	var mesh:=MeshInstance3D.new()
	mesh.mesh=st.commit()
	mesh.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var shape:=ConvexPolygonShape3D.new()
	shape.margin=.001
	shape.points=vertices
	var collider:=CollisionShape3D.new()
	collider.shape=shape
	var body:=RigidBody3D.new()
	body.position=Vector3(center.x,center.y,0.)
	body.mass=area*GAUGE*2480.
	body.add_child(mesh)
	body.add_child(collider)
	return body
