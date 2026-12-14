extends Node3D

const dark = "242333"
const steel = "464354"
const joint = "181926"
const gold = "d49a4c"
const trim = "ffce7f"
const ivory = "eee9f1"
const pearl = "c6c0d4"
const violet = "8c42ff"
var mats = {}
var tails=[]
var pose = 0.0
var wings
var hair_root

func mat(c):
	if c is Material: return c
	if mats.has(c): return mats[c]
	var m=StandardMaterial3D.new()
	m.albedo_color=Color(c)
	m.roughness=0.47
	m.metallic=0.25
	if c in [gold,trim,steel]:
		m.roughness=0.26
		m.metallic=0.68
	elif c in ["bab0cf","c6bcd5","e0d6eb","eae1f6","f7ebff","afa0c1","9487ad"]:
		m.diffuse_mode=BaseMaterial3D.DIFFUSE_TOON
		m.specular_mode=BaseMaterial3D.SPECULAR_TOON
		m.metallic=0.0
		m.roughness=.74
		m.rim_enabled=true
		m.rim=.18
		m.albedo_color=m.albedo_color.darkened(.088)
	elif c in [violet,"e9abff"]:
		m.emission_enabled=true
		m.emission=Color(c)
		m.emission_energy_multiplier=3.0
	mats[c]=m
	return m
func node(parent, pos):
	var n=Node3D.new()
	parent.add_child(n)
	n.position=pos
	return n
func mesh(p,m,c,v=Vector3.ZERO):
	var i=MeshInstance3D.new()
	i.mesh=m
	i.material_override=mat(c)
	p.add_child(i)
	i.position=v
	return i
func ell(p,v,r,c):
	var m=SphereMesh.new()
	m.height=2
	m.radius=1
	m.radial_segments=32
	m.rings=18
	var o=mesh(p,m,c,v)
	o.scale=r
	return o
func box(p,v,r,c):
	var m=BoxMesh.new()
	m.size=r
	return mesh(p,m,c,v)
func disc(p,v,r,h,c,axis=Vector3.BACK):
	var m=CylinderMesh.new()
	m.top_radius=r
	m.bottom_radius=r
	m.height=h
	m.radial_segments=24
	var n=mesh(p,m,c,v)
	n.quaternion=Quaternion(Vector3.UP,axis.normalized())
	return n
func line(p,a,b,r,c):
	disc(p,(a+b)/2,r,a.distance_to(b),c,b-a)
func skin(p,rows,c,segments=20,pleat=0.0):
	var st=SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rr=rows.duplicate()
	if rows[0][0]>rows[-1][0]: rr.reverse()
	var rings=[]
	for i in rr.size():
		var row=rr[i]
		var pts=[]
		for j in segments:
			var a=TAU*j/segments
			var f=1.0+pleat*cos(12*a)
			var o=Vector3(row[3] if row.size()>3 else 0,row[0],row[4] if row.size()>4 else 0)
			pts.append(o+Vector3(cos(a)*row[1]*f,0,sin(a)*row[2]*f))
		rings.append(pts)
	for i in rings.size():
		for j in segments:
			var a=rings[i][(j+1)%segments]-rings[i][posmod(j-1,segments)]
			var b=rings[min(i+1,rings.size()-1)][j]-rings[max(0,i-1)][j]
			st.set_normal(b.cross(a).normalized())
			st.add_vertex(rings[i][j])
	for i in rings.size()-1:
		for j in segments:
			var a=i*segments+j
			var b=i*segments+(j+1)%segments
			for v in [a,b,a+segments,b,b+segments,a+segments]: st.add_index(v)
	return mesh(p,st.commit(),c)
func build():
	# Compact torso and fluted armor
	skin(self,[[.79,.09,.058],[.88,.136,.092],[.95,.12,.088],[1.03,.092,.063],[1.09,.089,.064],[1.21,.128,.094],[1.29,.145,.075],[1.322,.078,.064],[1.34,.056,.053]],dark)
	disc(self,Vector3(0,1.36,0),.05,.118,"f9d1bb",Vector3.UP)
	disc(self,Vector3(0,1.338,0),.066,.052,joint,Vector3.UP)
	disc(self,Vector3(0,1.363,0),.067,.005,gold,Vector3.UP)
	for s in [-1,1]:
		line(self,Vector3(.045*s,1.32,.054),Vector3(.114*s,1.258,.061),.013,ivory)
		line(self,Vector3(.046*s,1.11,.058),Vector3(.025*s,1.04,.066),.006,gold)
		line(self,Vector3(.064*s,1.12,.043),Vector3(.069*s,1.02,.055),.014,steel)
		box(self,Vector3(.059*s,1.236,.081),Vector3(.055,.13,.053),steel).rotation.z=s*-.28
	skin(self,[[.724,.258,.192],[.735,.259,.192],[.797,.221,.169],[.906,.154,.117],[.976,.112,.085]],"272439",72,.052)
	skin(self,[[.731,.265,.197],[.74,.265,.197],[.749,.255,.193]],gold,72,.051)
	skin(self,[[.761,.249,.19],[.767,.246,.19]],trim,72,.051)
	skin(self,[[.948,.13,.104],[.999,.112,.09]],joint)
	skin(self,[[.984,.121,.098],[.994,.118,.096]],gold)
	for i in range(9):
		var a=TAU*i/9
		box(self,Vector3(.123*sin(a),.965,.097*cos(a)),Vector3(.038,.048,.014),gold if i%3==0 else steel).rotation.y=a
	for s in [-1,1]:
		var hip=node(self,Vector3(s*.145,.931,.008))
		hip.rotation.z=s*.37
		skin(hip,[[-.16,.009,.012],[-.125,.044,.07],[-.03,.05,.085],[.012,.032,.059],[.025,0,0]],ivory,8)
		disc(hip,Vector3(.046*s,-.05,0),.028,.012,gold,Vector3.RIGHT)
		disc(hip,Vector3(.054*s,-.05,0),.017,.008,dark,Vector3.RIGHT)
		box(hip,Vector3(0,-.055,.075),Vector3(.019,.044,.014),gold)
		limbs(s)
		train(s)
	head()
	if FileAccess.file_exists("res://demos/afterrain/wings.gd"):
		var scr=load("res://demos/afterrain/wings.gd")
		if scr.can_instantiate():
			wings=scr.new()
			add_child(wings)
			wings.build()
func limbs(s):
	var arm=node(self,Vector3(s*.171,1.252,0))
	arm.rotation.z=s*.286
	arm.rotation.x=-.47 if s>0 else .28
	ell(arm,Vector3.ZERO,Vector3(.058,.065,.062),joint)
	skin(arm,[[.066,.024,.031],[.042,.063,.06],[.001,.079,.078],[-.035,.078,.07],[-.062,.06,.065]],ivory,10)
	skin(arm,[[-.06,.062,.066],[-.047,.075,.07]],gold,10)
	skin(arm,[[-.025,.046,.048],[-.102,.044,.046],[-.21,.036,.037],[-.25,.032,.035]],dark)
	disc(arm,Vector3(0,-.104,0),.048,.019,steel,Vector3.UP)
	var fore=node(arm,Vector3(0,-.251,0))
	fore.rotation.x=.29 if s>0 else .57
	fore.rotation.z=s*-.08
	disc(fore,Vector3.ZERO,.048,.115,steel,Vector3.RIGHT)
	disc(fore,Vector3(s*.059,0,0),.026,.008,gold,Vector3.RIGHT)
	skin(fore,[[.024,.029,.03],[-.031,.075,.078],[-.12,.071,.073],[-.208,.046,.05],[-.24,.043,.042]],joint,10)
	skin(fore,[[.041,.01,.012,s*.04,.034],[.001,.067,.063,s*.021,.024],[-.054,.074,.082,s*.011,.009],[-.148,.062,.069],[-.187,.044,.048]],pearl,7)
	box(fore,Vector3(s*.015,-.074,.085),Vector3(.047,.138,.018),ivory).rotation.x=-.13
	box(fore,Vector3(s*.017,-.068,.094),Vector3(.01,.079,.008),violet).rotation.x=-.13
	disc(fore,Vector3(0,-.194,0),.053,.014,gold,Vector3.UP)
	ell(fore,Vector3(0,-.265,0),Vector3(.043,.061,.047),dark)
	for k in 4: ell(fore,Vector3(-s*.012,-.284,(k-1.5)*.02),Vector3(.037,.033,.013),steel)
	var leg=node(self,Vector3(s*.081,.842,0))
	leg.rotation.z=.075*s
	leg.rotation.x=-.27 if s<0 else .27
	skin(leg,[[0,.064,.08],[-.098,.081,.083],[-.26,.059,.065],[-.34,.05,.052],[-.38,.047,.048]],"363444")
	skin(leg,[[-.248,.062,.068],[-.262,.061,.067]],joint)
	skin(leg,[[-.25,.063,.069],[-.254,.062,.068]],gold)
	var calf=node(leg,Vector3(0,-.368,0))
	calf.rotation.x=-.49 if s<0 else -.16
	disc(calf,Vector3.ZERO,.058,.116,steel,Vector3.RIGHT)
	disc(calf,Vector3(s*.059,0,0),.032,.017,gold,Vector3.RIGHT)
	skin(calf,[[.011,.043,.055],[-.081,.075,.09],[-.243,.054,.061],[-.315,.041,.043]],joint,10)
	skin(calf,[[.046,.01,.015,0,-.06],[.001,.061,.069,0,-.02],[-.068,.091,.104,0,.01],[-.142,.085,.09,0,.012],[-.27,.043,.056]],ivory,10)
	skin(calf,[[-.094,.095,.108,0,.012],[-.112,.095,.104,0,.014]],steel,10)
	for x in [-1,1]:
		var b=box(calf,Vector3(x*.06,-.148,.041),Vector3(.034,.19,.068),pearl)
		b.rotation.z=-x*.16
	box(calf,Vector3(0,-.114,.108),Vector3(.063,.145,.04),dark).rotation.x=-.18
	box(calf,Vector3(0,-.113,.13),Vector3(.02,.102,.008),violet).rotation.x=-.18
	for i in 3: box(calf,Vector3(0,-.186-i*.015,.086-i*.005),Vector3(.055,.007,.012),gold)
	var foot=node(calf,Vector3(0,-.309,0))
	foot.rotation.x=.33 if s<0 else -.11
	foot.rotation.z=-.075*s
	skin(foot,[[.084,.032,.052],[.049,.078,.087],[-.017,.075,.083]],pearl,8)
	disc(foot,Vector3.ZERO,.047,.16,steel,Vector3.RIGHT)
	disc(foot,Vector3(s*.083,0,0),.032,.009,gold,Vector3.RIGHT)
	skin(foot,[[.036,.045,.059],[-.03,.076,.116,0,-.032],[-.084,.085,.148,0,-.068],[-.111,.079,.15,0,-.068]],ivory,10)
	skin(foot,[[-.084,.088,.154,0,-.068],[-.124,.084,.153,0,-.068],[-.13,.078,.144,0,-.068],[-.13,0,0,0,-.068]],joint,10)
	box(foot,Vector3(0,-.046,.076),Vector3(.09,.073,.024),steel)
	box(foot,Vector3(0,-.035,.09),Vector3(.073,.012,.005),violet)
	for i in 6: box(foot,Vector3(0,-.13,-.18+i*.043),Vector3(.103,.008,.018),steel)

func train(s):
	var n=node(self,Vector3(s*.069,.96,.115))
	var rows=[]
	for j in 26:
		var t=j/25.0
		var w=.043+.024*t
		var x=s*(.008+.21*t)-.124*pow(t,2)
		var z=.19*sin(t*1.7)+.132*t
		rows.append([-.49*t,w,.007,x,z])
		if j>0:
			var r=rows[-2]
			for d in [-1,1]:
				line(n,Vector3(r[3]+d*r[1],r[0],r[4]),Vector3(x+d*w,-.49*t,z),.0027,trim)
	skin(n,rows,"302a44",12)
	for pair in [[17,20],[20,23]]:
		var a=rows[pair[0]]
		var b=rows[pair[1]]
		for d in [-1,1]:
			line(n,Vector3(a[3]+(.04*d if pair[0]==20 else 0),a[0],a[4]+.008),Vector3(b[3]+(.04*d if pair[1]==20 else 0),b[0],b[4]+.008),.0028,trim)
func strand(parent,rows,col,count):
	var st=SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var path=[]
	for row in rows: path.append(Vector3(row[3],row[0],row[4]))
	for i in path.size():
		var tangent=(path[min(path.size()-1,i+1)]-path[max(0,i-1)]).normalized()
		var ax=Vector3.BACK.cross(tangent).normalized()
		var az=tangent.cross(ax).normalized()
		for j in count:
			var ang=TAU*j/count
			var normal=(ax*cos(ang)+az*sin(ang)).normalized()
			st.set_normal(normal)
			st.add_vertex(path[i]+normal*rows[i][1])
	for i in path.size()-1:
		for j in count:
			var a=i*count+j
			var b=i*count+(j+1)%count
			for idx in [a,a+count,b,b,a+count,b+count]: st.add_index(idx)
	mesh(parent,st.commit(),col)
func head():
	var n=node(self,Vector3(0,1.53,0))
	hair_root=n
	n.rotation.y=.102
	n.rotation.x=-.07
	ell(n,Vector3(0,-.016,-.018),Vector3(.121,.128,.117),"ffdbc2")
	ell(n,Vector3(0,.013,.013),Vector3(.143,.144,.142),"bab0cf")
	for k in 24:
		var a=k*TAU/24
		var rr=[]
		var col=["e0d6eb","c6bcd5","e0d6eb","bab0cf"][k%4]
		for j in 12:
			var t=j/11.0
			var th=t*(2.39+.21*sin(4.0*a)+.08*cos(9*a))
			var x=sin(a+.23*t)*sin(th)*.136
			var z=cos(a+.23*t)*sin(th)*.14+.009
			var w=sin(PI*t)*.034+.0003
			rr.append([.165*cos(th),w,w,x,z])
		skin(n,rr,col,10)
	for s in [-1,1]:
		var e=node(n,Vector3(.135*s,.022,.035))
		disc(e,Vector3.ZERO,.057,.061,dark,Vector3.RIGHT)
		disc(e,Vector3(s*.032,0,0),.044,.013,gold,Vector3.RIGHT)
		disc(e,Vector3(s*.042,0,0),.033,.007,joint,Vector3.RIGHT)
		disc(e,Vector3(s*.048,0,0),.021,.008,violet,Vector3.RIGHT)
		skin(e,[[0,.025,.034],[.067,.024,.026,s*.014,0],[.16,.0005,.001,s*.059,-.02]],gold,5)
		var pony=node(n,Vector3(s*.111,.056,.087))
		tails.append(pony)
		for k in 11:
			var a=k*TAU/11.0
			var rr=[]
			var length=.52+.077*sin(a*3)+.067*cos(a*2)
			var shift=sin(a)*.04
			for i in 32:
				var t=i/31.0
				var x=s*(.006+.131*(1-exp(-6*t))+.024*sin(t*5.5+a*.1)+.11*t*t+.054*t+cos(a)*(.012+.026*sin(PI*t)+.024*t)) - .038*t*t
				var y=-length*pow(t,1.31)+.022*sin(6*t)+.017+cos(a)*.019*(1-t)
				var z=.043+.286*t+.043*sin(t*5)+shift*(.34+.70*sin(t*PI))
				var w=.002+.035*pow(max(0.0,sin(PI*(.114+.885*t))),.75)*(1.0-t*.48)
				rr.append([y,w,w*.77,x,z])
			strand(pony,rr,["e0d6eb","c6bcd5","eae1f6","bab0cf","e0d6eb","afa0c1"][k%6],10)
		ell(n,Vector3(.112*s,.068,.111),Vector3(.031,.055,.039),gold)
		box(n,Vector3(.116*s,.077,.151),Vector3(.021,.057,.012),dark).rotation.z=s*.14
		box(n,Vector3(.116*s,.079,.158),Vector3(.008,.035,.005),violet)
func _process(dt):
	pose+=dt
	for i in tails.size():
		tails[i].rotation.z=.055*sin(2.1*pose+i)
		tails[i].rotation.x=.055*cos(2.5*pose+i)
