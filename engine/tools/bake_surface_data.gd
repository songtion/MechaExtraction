extends SceneTree

# Numerical surface data for the existing atlas UVs. Source art stays intact.
# Remove broad lighting before estimating local height and tangent derivatives.
var failed := false

func _initialize():
	var folder := OS.get_cmdline_user_args()[0]
	for kind in ["road", "wall", "patina", "leaves"]:
		bake(folder, kind, 512 if kind == "patina" else 1024)
	quit(1 if failed else 0)

func bake(folder: String, kind: String, n: int):
	var src := Image.load_from_file(folder.path_join(kind + ".png"))
	if src == null or src.is_empty():
		failed = true
		return
	src.convert(Image.FORMAT_RGB8)
	src.resize(n, n, Image.INTERPOLATE_LANCZOS)
	var blurred := src.duplicate() as Image
	blurred.resize(n / 16, n / 16, Image.INTERPOLATE_LANCZOS)
	blurred.resize(n, n, Image.INTERPOLATE_CUBIC)
	var albedo := src.get_data()
	var broad := blurred.get_data()
	var height := PackedFloat32Array()
	var ao_rm := PackedByteArray()
	var normal := PackedByteArray()
	normal.resize(n*n*3)
	ao_rm.resize(n*n*3)
	height.resize(n*n)
	var leaf := kind == "leaves"
	var oxide := kind == "patina"
	var road := kind == "road"
	for i in n*n:
		var j := 3*i
		var y := (albedo[j]*.25 + albedo[j+1]*.65 + albedo[j+2]*.10)/255.
		var base := (broad[j]*.25 + broad[j+1]*.65 + broad[j+2]*.10)/255.
		var detail := clampf((y-base) / (.22+base), -.45, .45)
		var rust := smoothstep(.03, .28, (albedo[j]-albedo[j+2])/255.)
		var z := detail * (1.4 if road else 1.)
		var rough := (.71 if road else .76) - .22*detail + .08*(1.-y)
		var metal := 0.
		if oxide:
			z = detail*.95 + rust*.12
			metal = (1.-rust)*smoothstep(.16,.65,y)
			rough = .42+.33*rust+.13*(1.-y)
		elif leaf:
			# Leaves are cut from four cells. Silhouette and leaf ribs get
			# relief, with no metallic contribution from the black background.
			z = .19*smoothstep(.14,.65,y) + .22*detail
			rough = .76 - .23*y
		height[i] = z
		ao_rm[j+1] = roundi(clampf(rough,.18,.96)*255.)
		ao_rm[j+2] = roundi(metal*255.)
	var mask := n-1
	var half_mask := (n >> 1)-1
	for y in n:
		for x in n:
			var i := y*n+x
			var dx := 0.
			var dy := 0.
			var ao := 0.
			for r in [1, 3, 7]:
				var radius: int = r
				var left := (x-radius)&mask
				var right := (x+radius)&mask
				var above := (y-radius)&mask
				var below := (y+radius)&mask
				if leaf:
					left = maxi(x & ~half_mask, x-radius)
					right = mini(x | half_mask, x+radius)
					above = maxi(y & ~half_mask, y-radius)
					below = mini(y | half_mask, y+radius)
				var a := height[y*n+left]
				var b := height[y*n+right]
				var c := height[above*n+x]
				var d := height[below*n+x]
				dx += (a-b)/radius
				dy += (d-c)/radius
				ao += maxf(0., .25*(a+b+c+d)-height[i])/sqrt(float(radius))
			var v := Vector3(dx,dy,1.).normalized()
			normal[3*i] = roundi((v.x+1.)*127.5)
			normal[3*i+1] = roundi((v.y+1.)*127.5)
			normal[3*i+2] = roundi((v.z+1.)*127.5)
			ao_rm[3*i] = roundi(255.*(1.-minf(.44,ao*.93)))
	for pass_name in ["normal","orm"]:
		var data := normal if pass_name == "normal" else ao_rm
		var result := Image.create_from_data(n,n,false,Image.FORMAT_RGB8,data)
		var path := folder.path_join(kind + "_" + pass_name + ".png")
		if result.save_png(path) != OK:
			failed = true
		print(kind, " ", pass_name, " ", n, " bytes=", data.size())
