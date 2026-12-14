extends Node3D
## Millimetre drafting coordinates. The back face of the character points to +Z.
## Each binder is one rigid mesh with its origin at the rotary hinge.
var _m := {}
var _surfaces := {}
var _pivot := Vector3.ZERO
var _side := 1.0

func _finish(label: String) -> void:
	var mesh := ArrayMesh.new()
	for key in _surfaces:
		var st: SurfaceTool = _surfaces[key]
		st.commit(mesh)
	var instance := MeshInstance3D.new()
	instance.mesh = mesh
	instance.name = label
	instance.position = Vector3(_pivot.x * _side, _pivot.y + 1400, _pivot.z + 190) * 0.001
	add_child(instance)
	_surfaces.clear()

func _paint(code: String, hex: String, metal: float, rough: float, glow := 0.0) -> void:
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(hex)
	mat.metallic = metal
	mat.roughness = rough
	if glow > 0:
		mat.emission_enabled = true
		mat.emission = Color(hex)
		mat.emission_energy_multiplier = glow
	_m[code] = mat

func _tri(mat: String, a: Vector3, b: Vector3, c: Vector3, outside: Vector3) -> void:
	if not _surfaces.has(mat):
		var gen := SurfaceTool.new()
		gen.begin(Mesh.PRIMITIVE_TRIANGLES)
		gen.set_material(_m[mat])
		_surfaces[mat] = gen
	var st: SurfaceTool = _surfaces[mat]
	var n := (c - a).cross(b - a).normalized()
	if n.dot(outside) < 0.0:
		n = -n
		var t := b
		b = c
		c = t
	n.x *= _side
	var scale_mm := Vector3(_side, 1.0, 1.0) * 0.001
	st.set_normal(n)
	st.add_vertex((a - _pivot) * scale_mm)
	st.add_vertex(((b if _side > 0 else c) - _pivot) * scale_mm)
	st.add_vertex(((c if _side > 0 else b) - _pivot) * scale_mm)

func _quad(mat: String, a: Vector3, b: Vector3, c: Vector3, d: Vector3, n: Vector3) -> void:
	_tri(mat,a,b,c,n)
	_tri(mat,c,d,a,n)

# Doubly chamfered hull, with a low pyramidal crown for the polished facets.
func _plate(mat: String, p: Array, z: float, thick: float, chamfer := 3.0, crown := 0.0, flank := "") -> void:
	var center := Vector3(0,0,z)
	var count := p.size() >> 1
	var edge: Array[Vector3] = []
	var inner: Array[Vector3] = []
	for i in range(count):
		var point := Vector3(p[2*i],p[2*i+1],z)
		edge.append(point)
		center.x += point.x / count
		center.y += point.y / count
	var cut := minf(chamfer,thick * 0.36)
	for v in edge:
		inner.append(v.lerp(center,minf(0.32,cut / maxf(1.0,v.distance_to(center)))))
	var wall: String = mat if flank.is_empty() else flank
	var dz := Vector3.BACK
	for i in range(count):
		var j := (i+1)%count
		var a := edge[i]
		var b := edge[j]
		var outward := ((a+b)*0.5-center).normalized()
		var near_a := a - dz*cut
		var near_b := b - dz*cut
		var far_a := a - dz*(thick-cut)
		var far_b := b - dz*(thick-cut)
		_tri(mat,inner[i],inner[j],center+dz*crown,dz)
		_quad(mat,inner[i],inner[j],near_b,near_a,dz)
		_quad(wall,near_a,near_b,far_b,far_a,outward)
		_quad(wall,far_a,far_b,inner[j]-dz*thick,inner[i]-dz*thick,-dz)
		_tri(wall,inner[i]-dz*thick,inner[j]-dz*thick,center-dz*thick,-dz)

func _line(mat: String, x: float, y: float, u: float, v: float, width: float, z: float, depth := 4.0) -> void:
	var d := Vector2(v-y,x-u).normalized()*width*0.5
	_plate(mat,[x+d.x,y+d.y,u+d.x,v+d.y,u-d.x,v-d.y,x-d.x,y-d.y],z,depth,minf(width*0.22,1.6))

func _disc(mat: String, x: float, y: float, r: float, z: float, depth: float, steps := 24, crown := 0.0) -> void:
	var p := []
	for i in range(steps):
		var a := TAU * i / steps
		p.append(x + cos(a)*r)
		p.append(y + sin(a)*r)
	_plate(mat,p,z,depth,minf(r*0.14,2.8),crown)

func _bolt(x: float, y: float, r: float, z: float) -> void:
	_disc("dark",x,y,r,z,5,8)
	_disc("gold",x,y,r*0.75,z+2,4,6)
	_disc("steel",x,y,r*0.34,z+3,2,6)

func _reactor() -> void:
	_plate("black",[-100,-170,-65,-103,0,-73,65,-103,100,-170,51,-247,0,-285,-51,-247],-23,65,9,0,"steel")
	_plate("gold",[-16,-220,0,-329,16,-220],-3,28)
	_plate("dark",[-9,-229,0,-300,9,-229],1,10)
	_line("violet",0,-245,0,-282,3,4)
	_disc("steel",0,-170,91,-11,60,12)
	_disc("gold",0,-170,83,-5,16,36)
	_disc("black",0,-170,78,0,14,36)
	_disc("steel",0,-170,69,3,11,32)
	_disc("gold",0,-170,62,6,10,36)
	_disc("plum",0,-170,57,8,8,36)
	_disc("violet",0,-170,51,9,6,36)
	_disc("dark",0,-170,47,11,7,36)
	for i in range(32):
		var a := float(i)*TAU/32
		var c := cos(a)
		var s := sin(a)
		_line("light" if i%4==0 else "violet",c*32,-170+s*32,cos(a+0.095)*49,-170+sin(a+0.095)*49,3.8,14,5)
		if i%4==0:
			_bolt(72*c,-170+72*s,5,6)
	_disc("gold",0,-170,35,16,8)
	_disc("plum",0,-170,30,19,8)
	_disc("violet",0,-170,26,21,8,20,6)
	_disc("light",0,-170,17,29,9,16,6)

func _brace() -> void:
	# A pair of dogleg linkages and a telescoping ram.
	_plate("dark",[48,-176,91,-124,285,-61,427,12,441,-30,317,-125,102,-204],-1,51,5,0,"black")
	_plate("steel",[78,-143,128,-96,268,-47,315,-59,250,-109,95,-175],8,26,5,4)
	_plate("white",[87,-141,143,-97,253,-60,241,-90,176,-124,91,-164],17,20,4,4,"steel")
	_plate("gold",[125,-166,213,-108,299,-82,278,-111,211,-133],12,20,3)
	_plate("ivory",[129,-159,221,-105,288,-81,305,-93,269,-125,182,-146],23,20,4,4)
	_line("gold",89,-171,198,-144,5,26)
	_line("black",202,-91,244,-74,5,24)
	_line("light",214,-86,241,-75,2,26)
	_line("gold",251,-61,416,14,14,4,19)
	_line("steel",274,-50,364,-8,23,8,19)
	_line("dark",301,-126,426,-30,34,-5,28)
	_line("gold",296,-129,410,-41,10,5,20)
	_disc("dark",294,-110,34,16,54,12)
	_disc("gold",294,-110,26,19,10)
	_disc("black",294,-110,20,21,7)
	_disc("steel",294,-110,14,25,8,8)
	_plate("dark",[242,-72,258,-24,397,26,430,-16,349,-86,292,-97],20,55,4)
	_plate("white",[259,-65,273,-24,388,14,411,-9,338,-61,289,-81],29,17,5,5,"ivory")
	_plate("ivory",[263,-76,304,-77,377,-45,403,-18,420,-40,372,-74,314,-96],27,17,4,4)
	_bolt(278,-53,5,35)
	_bolt(370,-7,6,35)
	_disc("black",429,0,67,10,74,14)

func _binder() -> void:
	# Understructure, armoured claw and the split energy channel.
	_plate("black",[343,-349,353,-100,388,24,491,198,604,168,571,12,474,-173],-6,82,9,0,"steel")
	_plate("dark",[454,45,453,222,535,471,596,550,659,323,638,179,547,35],3,95,9,7,"steel")
	_plate("gold",[482,216,461,311,505,446,559,554,599,483,586,364],15,47,5)
	_plate("plum",[489,229,469,309,516,449,557,539,588,480,575,367],21,32,5)
	_plate("violet",[485,309,513,425,554,520,569,448,524,338],27,17,4,12)
	_plate("amethyst",[485,309,524,338,569,448,551,367,496,249],27,16,3,8)
	_plate("light",[499,355,512,411,550,501,519,409],34,6,1)
	_plate("dark",[464,152,451,238,484,351,549,401,570,308,524,189],35,45,4)
	_plate("plum",[469,159,458,235,484,339,520,363,531,276,518,214],42,14,3)
	_plate("amethyst",[471,175,466,231,484,316,505,341,514,263],48,13,3,6)
	_plate("violet",[471,175,514,263,505,341,523,277,510,217],48,13,2,6)
	_line("light",474,224,488,299,2.7,55,7)
	_plate("black",[521,150,538,354,574,486,602,567,654,456,666,342,623,237],30,82,8,5)
	_plate("white",[543,351,561,450,600,580,640,489,659,399,588,317],48,38,5,11,"ivory")
	_plate("ivory",[564,468,600,580,613,548,593,483],54,22,5,7)
	_line("gold",547,351,573,455,6,54)
	_plate("black",[569,284,660,394,704,243,679,97,594,-22,559,154],27,65,6)
	_plate("white",[577,285,658,391,699,248,678,122,632,45,585,149],47,44,6,13,"ivory")
	_line("gold",585,289,657,383,6,56)
	_plate("gold",[640,76,656,210,692,256,682,147,617,-22],53,32,3)
	_plate("ivory",[647,82,661,202,692,245,676,141,622,-7],58,18,4,5)
	_plate("dark",[535,165,525,275,541,364,566,401,584,324,575,216],56,41,4,5)
	_line("gold",537,225,544,324,5,63)
	_bolt(558,332,12,65)
	_bolt(566,388,5,65)
	_bolt(671,192,6,66)
	# Lower aperture and nozzle lip.
	_plate("gold",[394,-288,460,6,533,158,638,110,602,-29,519,-153],24,61,5)
	_plate("plum",[404,-266,464,-2,544,139,631,105,595,-32,515,-148],32,37,5)
	_plate("amethyst",[416,-244,496,-13,563,112,612,87,561,-31,504,-150],39,22,4,10)
	_plate("violet",[498,-163,559,-34,612,87,623,87,583,-39],37,14,3,6)
	_plate("light",[496,-148,552,-19,582,69,556,-35],49,10,2)
	_plate("black",[488,83,527,165,569,258,615,187,629,93,524,51],66,52,6,6)
	_plate("gold",[495,89,566,241,612,183,622,98,524,58],71,18,4)
	_plate("white",[503,93,564,239,605,183,616,103,525,67],77,23,4,11,"ivory")
	_plate("dark",[334,-370,338,-117,377,-31,449,-9,508,-90,460,-181],27,59,5)
	_plate("ivory",[340,-358,344,-125,373,-49,405,-46,380,-201],39,28,4,6,"steel")
	_plate("steel",[347,-324,389,-51,450,-39,434,-146],44,22,4,4)
	_plate("black",[353,-314,398,-61,441,-56,409,-200],51,18,5)
	_plate("white",[343,-363,433,-98,483,-65,469,-172],57,26,4,8,"ivory")
	_line("gold",345,-353,406,-228,5,62)
	_plate("dark",[393,11,405,132,436,217,483,180,512,86,473,17],48,54,6)
	_plate("white",[398,27,412,134,436,211,472,181,504,90,465,32],57,24,5,8,"ivory")
	_plate("white",[453,3,466,71,507,107,532,60,512,-27,472,-94],74,37,5,9,"ivory")
	_bolt(439,158,5,68)
	_bolt(477,-61,6,79)
	_bolt(560,113,5,89)
	# Identification stripes and recessed indexing marks.
	for i in range(3):
		_line("gold" if i==0 else "steel",619+i*5,286-i*8,638+i*5,310-i*8,4,62,9)
		_line("steel",378+i*2,-116+i*14,418+i*3,-106+i*14,5,53,12)
	_disc("dark",430,0,56,53,72,12)
	_disc("gold",430,0,41,62,19)
	_disc("black",430,0,36,68,16)
	_disc("gold",430,0,29,72,14)
	_disc("steel",430,0,22,75,9,8)
	_disc("gold",430,0,17,78,8,8,4)
	_disc("light",430,0,6,83,5,12)

func build() -> void:
	_paint("white","f5f3f4",0.17,0.27)
	_paint("ivory","d0cbd4",0.32,0.34)
	_paint("steel","605c6b",0.72,0.33)
	_paint("dark","383440",0.63,0.32)
	_paint("black","1a1822",0.48,0.4)
	_paint("gold","e6b262",0.77,0.25)
	_paint("plum","552671",0.3,0.23,0.24)
	_paint("amethyst","9132d7",0.28,0.19,0.66)
	_paint("violet","c154ff",0.2,0.19,1.35)
	_paint("light","f6bcff",0.14,0.19,2.7)
	_pivot = Vector3(0,-170,-43)
	_reactor()
	_finish("Reactor")
	for sign_x in [-1.0,1.0]:
		_side = sign_x
		var suffix := "Right" if _side > 0 else "Left"
		_pivot = Vector3(88,-170,-24)
		_brace()
		_finish("Linkage"+suffix)
		_pivot = Vector3(430,0,0)
		_binder()
		_finish("Binder"+suffix)
