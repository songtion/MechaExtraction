extends RefCounted

# Independent prism SAT. Reject overlaps using face normals plus the
# pairwise edge cross products, including tilted plates in the pile.
func prism(body:RigidBody3D) -> Dictionary:
	var shape:CollisionShape3D=body.get_child(0)
	var points:=PackedVector3Array()
	if shape.shape is BoxShape3D:
		var half:Vector3=shape.shape.size*.5
		for xy in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:
			for z in [-1,1]: points.append(Vector3(xy.x,xy.y,z)*half)
	else:
		points=shape.shape.points
	var bounds:=AABB(shape.global_transform*points[0],Vector3.ZERO)
	for i in points.size():
		points[i]=shape.global_transform*points[i]
		bounds=bounds.expand(points[i])
	var normals:=[body.global_basis.z]
	var edges:=[body.global_basis.z]
	for i in range(0,points.size(),2):
		var edge:Vector3=points[(i+2)%points.size()]-points[i]
		edges.append(edge.normalized())
		normals.append(edge.cross(body.global_basis.z).normalized())
	return {"points":points,"bounds":bounds,"normals":normals,"edges":edges}

func overlap(a:Dictionary,b:Dictionary) -> float:
	var axes:Array=a.normals+b.normals
	for u:Vector3 in a.edges:
		for v:Vector3 in b.edges:
			var axis:=u.cross(v)
			if axis.length_squared()>.000001: axes.append(axis.normalized())
	var depth:=INF
	for axis:Vector3 in axes:
		var min_a:=INF
		var min_b:=INF
		var max_a:=-INF
		var max_b:=-INF
		for p:Vector3 in a.points:
			var t:=axis.dot(p)
			min_a=minf(min_a,t)
			max_a=maxf(max_a,t)
		for p:Vector3 in b.points:
			var t:=axis.dot(p)
			min_b=minf(min_b,t)
			max_b=maxf(max_b,t)
		depth=minf(depth,minf(max_a-min_b,max_b-min_a))
		if depth<-.025: break
	return depth

func measure(bodies:Array) -> Dictionary:
	var measured:=[]
	var deepest:=0.
	var deep_pairs:=0
	var stacked:=0
	var through:=0
	var sleeping:=0
	var top:=0.
	var contacts:=0
	for body in bodies:
		var p:=prism(body)
		if p.bounds.position.y<-.035: through+=1
		if body.sleeping: sleeping+=1
		if p.bounds.position.y>.15: stacked+=1
		top=maxf(top,p.bounds.end.y)
		for other in measured:
			if not p.bounds.grow(.025).intersects(other.bounds): continue
			var depth:=overlap(p,other)
			deepest=maxf(deepest,depth)
			if depth>.02: deep_pairs+=1
			if depth>-.025: contacts+=1
		measured.append(p)
	print("RUBBLE_STACK bodies=",measured.size()," stacked=",stacked," top=",top," through=",through," sleeping=",sleeping," contacts=",contacts," deep_pairs=",deep_pairs," max_depth=",deepest)
	return {"max_depth":deepest,"max_height":top,"count":measured.size(),"through":through,"contacts":contacts,"stacked":stacked,"deep_pairs":deep_pairs,"sleeping":sleeping}
