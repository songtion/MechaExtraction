"""Run in an empty background Blender. Pass -- --cargo for salvage and chassis."""
from pathlib import Path
import bpy, math, sys, time, json
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix

sys.dont_write_bytecode = True
BASE = Path(__file__).resolve().parent
QUICK = '--proof' in sys.argv
CARGO = '--cargo' in sys.argv
SALVAGE = '--salvage' in sys.argv
PACK = 'salvage' if SALVAGE else 'cargo' if CARGO else 'modules'
OUT = (BASE / 'proof') if QUICK else BASE.parent / 'assets/items'
OUT.mkdir(exist_ok=True, parents=True)
SIZE, SAMPLES = (224, 4) if QUICK else (512, 22)
START = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = 'AFTER RAIN  /  Field modules'
scene.unit_settings.system = 'METRIC'
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 4
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.film_transparent = True
scene.render.threads_mode = 'FIXED'
scene.render.threads = 8
scene.view_settings.view_transform = 'Khronos PBR Neutral'
scene.view_settings.exposure = -0.35
scene.world = bpy.data.worlds.new('Blue grey studio')
scene.world.color = (.36,.41,.55)
scene.frame_start = scene.frame_end = 1
scene.render.resolution_x = scene.render.resolution_y = SIZE
bpy.context.preferences.filepaths.save_version = 0

def finish(name,rgb,met=.32,rough=.28,power=0):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    v=(*rgb,1)
    m.diffuse_color=v
    bs=m.node_tree.nodes.get('Principled BSDF').inputs
    bs['Base Color'].default_value=v
    bs['Metallic'].default_value=met
    bs['Roughness'].default_value=rough
    bs['Coat Weight'].default_value=.11
    if power:
        bs['Emission Color'].default_value=v
        bs['Emission Strength'].default_value=power
    return m

W=finish("Field ivory",(.58,.575,.48),.32,.39)
B=finish("Carbon",(.012,.016,.018),.38,.41)
N=finish("Graphite",(.065,.074,.076),.69,.31)
S=finish("Titanium",(.27,.29,.29),.81,.28)
O=finish("Oxide orange",(.7,.136,.024),.32,.365)
Y=finish("Satin brass",(.57,.276,.043),.72,.29)
R=finish("Rescue red",(.44,.031,.015),.16,.37)
C=finish("Reactor mint",(.19,.77,.679),.12,.21,.62)
V=finish("Pulse glass",(.16,.325,.313),.52,.23,.16)
L=finish("Standby",(.67,.91,.27),.12,.18,.6)
A=finish("Amber light",(.93,.29,.03),.1,.18,.57)
ICE=finish("Ice light",(.57,1,.91),.1,.15,1.4)
BLUE=finish("Slate",(.074,.144,.164),.56,.345)
models=[]
def module(name,angle=0):
    global root, group
    group=bpy.data.collections.new(name.upper())
    scene.collection.children.link(group)
    root=bpy.data.objects.new(name,None)
    root.empty_display_size=.2
    group.objects.link(root)
    i=len(models)
    root.location=((i%4-1.5)*3.45,0,(.5-i//4)*3.45)
    root.rotation_euler.y=radians(-angle)
    models.append(root)

def piece(name,vs,fs,mat,p=(0,0,0),bevel=.02,rot=(0,0,0)):
    mesh=bpy.data.meshes.new(root.name+' / '+name)
    mesh.from_pydata(vs,[],fs)
    mesh.update()
    mesh.materials.append(mat)
    o=bpy.data.objects.new(mesh.name,mesh)
    group.objects.link(o)
    o.parent=root
    o.location=p
    o.rotation_euler=rot
    if bevel:
        b=o.modifiers.new('Edge fillet','BEVEL')
        b.width=bevel
        b.segments=3
        b.harden_normals=True
        b.limit_method='ANGLE'
        b.angle_limit=.4
        o.modifiers.new('Face normals','WEIGHTED_NORMAL').keep_sharp=True
    return o

def panel(name,poly,y,d,mat,b=.025,p=(0,0),ang=0):
    n=len(poly)
    if sum(x*poly[(i+1)%n][1]-z*poly[(i+1)%n][0] for i,(x,z) in enumerate(poly))<0:
        poly=poly[::-1]
    vs=[(x,a,z) for a in [-d/2,d/2] for x,z in poly]
    fs=[list(range(n)),list(range(2*n-1,n-1,-1))]
    fs += [(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
    return piece(name,vs,fs,mat,(p[0],y,p[1]),min(b,d*.39),(0,-radians(ang),0))

def box(name,x,y,z,w,d,h,mat,b=.028,c=0,ang=0):
    u,v=w/2,h/2
    c=min(c,u*.64,v*.64)
    b=min(b,w*.32,h*.32)
    pts=[(-u,-v),(u,-v),(u,v),(-u,v)] if not c else [
        (-u+c,-v),(u-c,-v),(u,-v+c),(u,v-c),(u-c,v),(-u+c,v),(-u,v-c),(-u,-v+c)]
    return panel(name,pts,y,d,mat,b,(x,z),ang)

def disc(name,x,y,z,r,d,mat,b=.01,n=48,axis='Y'):
    turn=Matrix.Rotation(pi/2,3,'X') if axis=='Z' else Matrix.Identity(3)
    vs=[turn@Vector((r*cos(i*2*pi/n),q,r*sin(i*2*pi/n))) for q in [-d/2,d/2] for i in range(n)]
    fs=[list(range(n)),list(range(2*n-1,n-1,-1))]
    fs += [(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
    obj=piece(name,vs,fs,mat,(x,y,z),min(b,d*.39))
    if n>20:
        for f in list(obj.data.polygons)[2:]: f.use_smooth=True
    return obj

def bolt(x,y,z,r=.055):
    disc("Countersink",x,y,z,r,.022,B,.005,16)
    disc("Hex stud",x,y-.014,z,r*.64,.018,S,.003,6)

def stencil(x,y,z,w,col):
    # Raised ID bars on the visible outer plates
    for i,k in enumerate([2,1,1,3,1,2,1,2]):
        box("ID bar",x+(i-3.5)*w*.125,y,z,w*.032*k,.009,w*.214,col,.001)

def ring(name,r1,r2,y,d,mat,start=0,end=360):
    n=max(4,math.ceil((end-start)/5))
    vs=[]; fs=[]
    full=(end-start)==360
    for i in range(n+int(not full)):
        a=radians(start+i*(end-start)/n)
        for r,t in [(r1,-1),(r2,-1),(r2,1),(r1,1)]:
            vs.append((r*cos(a),t*d/2,r*sin(a)))
    for i in range(n):
        p=i*4; q=(i+1)*4 % len(vs)
        for k in range(4):
            j=(k+1)%4
            fs.append((p+k,p+j,q+j,q+k))
    if not full: fs += [(3,2,1,0),(len(vs)-4,len(vs)-3,len(vs)-2,len(vs)-1)]
    return piece(name,vs,fs,mat,(0,y,0),min(.012,d*.36,(r2-r1)*.32))

if CARGO or SALVAGE:
    sys.path.insert(0, str(BASE))
    if SALVAGE:
        from salvage import populate
    else:
        from cargo import populate
    populate(module, box, panel, disc, bolt, ring, stencil, W, B, N, S, O, Y, R, C, V, L, A, ICE, BLUE)
else:
    # Sculpted skill insignia, based on a streak of light crossing the HUD.
    module('burst',33)
    panel('Trace',[(-1.38,.08),(-.85,.42),(.94,.42),(1.53,.12),(.95,-.05),(-.82,-.3)],0,.52,B,.055)
    panel('Upper wing',[(-1.44,.08),(-.88,.51),(-.05,.51),(.14,.35),(.72,.35),(.38,.12),(-.7,.12),(-.96,-.06)],-.22,.25,W,.03)
    panel('Lower wing',[(-.84,-.22),(.52,-.07),(.95,.11),(.75,-.21),(-.55,-.42)],-.24,.23,S)
    panel('Flare',[(.16,.44),(.86,.44),(1.54,.14),(.64,.14)],-.25,.28,O)
    panel('Highlight',[(.83,.366),(.89,.315),(1.29,.202),(1.06,.302)],-.397,.018,Y,.004)
    panel('Flight',[(-1.62,-.16),(-1.1,.07),(-.78,.1),(-1.04,-.13)],-.09,.22,O,.014)
    panel('Back fin',[(-1.58,-.61),(-.99,-.34),(-.84,-.52),(-1.13,-.645)],-.153,.16,N,.014)
    panel('Tail light',[(-1.45,-.603),(-1.05,-.46),(-.99,-.53),(-1.17,-.595)],-.244,.026,A,.007)
    panel('Slash',[(-.72,-.11),(1.24,.075),(.32,-.084),(-.91,-.18)],-.362,.055,A,.008)
    panel('Compression',[(-1.28,-.26),(-.78,-.34),(-.52,-.43),(-.94,-.61),(-1.4,-.58)],0,.33,W)
    box('Bridge',-.95,0,-.23,.23,.27,.59,N,ang=-16)
    for i in range(3): box('Chevrons',-.58+i*.17,-.36,.295,.085,.04,.24,B,.01,ang=-25)
    box('Emitter',-.15,0,.52,.62,.32,.18,N,.035,.06)
    box('Strip',-.18,-.175,.53,.37,.025,.055,A,.008)
    bolt(.73,-.4,.29)
    bolt(-.943,-.354,.203,.062)
    stencil(-.847,-.35,.278,.225,N)
    box('Backlight',-.45,-.357,.16,.446,.023,.027,C,.005)

    module('blade',42)
    panel('Prism',[(-.52,-.2),(.6,-.16),(1.67,.28),(-.45,.21)],0,.165,C,.024)
    panel('Edge',[(-.46,-.21),(.61,-.17),(1.6,.265),(.36,-.05),(-.51,-.095)],-.067,.05,ICE,.009)
    panel('Fin',[(-.76,.03),(-.38,.29),(.77,.265),(.4,.13),(-.39,.05)],0,.29,W)
    box('Coupler',-1.085,0,0,1.04,.26,.26,B,.04,.095)
    for i in range(5): box('Band',-1.48+.13*i,0,0,.044,.292,.296,S,.012)
    box('Cap',-1.565,0,0,.18,.33,.34,O,.026,.05)
    panel('Guard',[(-.99,-.38),(-.63,-.61),(-.52,-.3),(-.23,.02),(-.76,.61),(-.92,.5),(-.77,.05)],0,.43,N,.042)
    panel('Brace',[(-.93,-.36),(-.67,-.52),(-.57,-.27),(-.39,-.05),(-.63,.13)],-.216,.115,W)
    disc('Seal',-.595,-.253,.047,.206,.106,B)
    disc('Gem',-.595,-.311,.047,.145,.05,C)
    disc('Hub',-.595,-.34,.047,.075,.02,ICE)
    panel('Spine',[(-.219,.231),(.63,.24),(.335,.152),(-.235,.15)],-.149,.018,N,.004)
    for i in range(3): box('Trace',-.217+i*.082,-.163,.201,.039,.013,.071,Y,.002,ang=-30)

    module('array',-12)
    box('Cassette',0,0,0,1.98,1.32,1.95,N,.096,.28)
    box('Back plate',0,.53,0,2.04,.44,2.02,W,.064,.3)
    box('Mantle',0,-.27,0,2.13,.67,2.11,O,.056,.28)
    box('Face',0,-.656,0,2.03,.27,2.02,W,.055,.24)
    box('Inner',0,-.785,0,1.76,.12,1.75,B,.03,.205)
    for f in [-1,1]:
        for k in [-1,1]:
            x=.43*f; z=.423*k
            disc('Socket',x,-.855,z,.393,.092,S,.018,12)
            disc('Seal',x,-.91,z,.337,.086,N,.012)
            disc('Reflector',x,-.964,z,.265,.068,Y,.017)
            disc('Light',x,-1.019,z,.195,.072,O,.03)
            disc('Glint',x,-1.054,z,.105,.018,A,.008)
            bolt(f*.85,-.797,k*.844,.042)
        box('Spine',f*1.045,-.25,0,.11,.58,.99,N,.032,.052)
        for i in range(4): box('Rib',f*1.1,-.222,-.345+i*.23,.046,.39,.094,S,.012)
    for j in range(5): box('Vent',-.5+.25*j,-.24,1.061,.139,.385,.033,B,.009)
    bolt(0,-.862,0,.085)
    stencil(0,-.793,-.935,.406,N)
    for i in range(3): box('Hazard',-.227+.158*i,-.793,.94,.069,.016,.1,N,.003,ang=-28)

    module('shield',-12)
    face=[(-1,.81),(0,1.19),(1,.81),(.85,-.37),(.0,-1.29),(-.85,-.37)]
    for n,k,y,d,m in [('Backing',1,0,.43,N),('Rim',.996,-.202,.205,W),('Light',.867,-.308,.085,C),('Field',.808,-.358,.105,BLUE),('Inset',.68,-.416,.054,N)]:
        panel(n,[(x*k,z*k) for x,z in face],y,d,m,.035)
    for f in [-1,1]:
        panel('Wing',[(f*x,z) for x,z in [(.05,.37),(.58,.54),(.5,.055),(.08,-.38)]],-.464,.08,W)
        panel('Cheek',[(f*x,z) for x,z in [(.05,-.46),(.49,-.05),(.44,-.23),(.042,-.7)]],-.46,.07,C,.01)
        bolt(.883*f,-.303,.723,.042)
    panel('Diamond',[(0,.78),(.17,.33),(0,-.33),(-.17,.33)],-.531,.098,Y)
    box('Boss',0,.3,0,.77,.36,1.21,B,.07,.18)
    for f in [-1,1]:
        for i in range(3): box('Insignia',.406*f,-.508,.211-i*.072,.171,.018,.029,N,.004,ang=16*f)
        box('Plate break',.917*f,-.31,.285,.129,.026,.031,N,.005,ang=-24*f)
    stencil(0,-.309,1.036,.354,B)

    module('pulse',3)
    disc('Flywheel',0,0,0,1.01,.49,N,.064,64)
    disc('Rotor',0,-.25,0,.852,.17,B,.03)
    ring('Coil',.66,.878,-.36,.066,V)
    for i in range(3):
        a=120*i-10
        ring('Crest',.804,1.132,-.28,.32,W,a,a+92)
        ring('Copper',.827,1.084,-.28,.32,Y,a+96,a+112)
        ring('Channel',.916,.974,-.445,.032,N,a+9,a+69)
        ring('Streak',.924,.967,-.464,.019,C,a+10,a+49)
        bolt(.967*cos(radians(a+80)),-.448,.967*sin(radians(a+80)),.077)
        ring('Inner',.512,.628,-.374,.12,S,a+14,a+103)
    disc('Well',0,-.333,0,.54,.08,N)
    disc('Capacitor',0,-.429,0,.447,.15,V,.06,64)
    disc('Spark',0,-.54,0,.294,.104,ICE,.048,6)
    disc('Stud',0,.27,0,.684,.161,S)
    for j in range(12):
        ring('Pulse tick',.384,.441,-.504,.012,C,9+30*j,26+30*j)
        ring('Vent',.7,.767,-.398,.022,B,5+30*j,19+30*j)

    module('repair',-8)
    box('Carry',0,0,.998,1.13,.31,.22,B,.054,.087)
    for k in [-1,1]: box('Strap',k*.494,0,.818,.171,.295,.454,N,.033)
    box('Hard case',0,0,-.12,2.28,.91,1.64,B,.103,.19)
    box('Housing',0,0,-.12,2.32,.724,1.71,S,.072,.191)
    box('Lid',0,-.4,-.12,2.205,.288,1.57,W,.06,.155)
    box('Seal',0,-.532,-.12,1.292,.096,1.312,B,.04,.17)
    box('Medallion',0,-.584,-.12,1.176,.056,1.19,R,.025,.138)
    cross=[(-.155,.438),(.155,.438),(.155,.155),(.45,.155),(.45,-.155),(.155,-.155),(.155,-.438),(-.155,-.438),(-.155,-.155),(-.45,-.155),(-.45,.155),(-.155,.155)]
    panel('Rescue cross',cross,-.634,.094,W,.017,(0,-.12))
    for k in [-1,1]:
        for j in [-1,1]:
            box('Lock',k*.834,-.392,-.12+j*.633,.277,.381,.423,N,.036,.064)
            box('Pad',k*.834,-.586,-.12+j*.638,.19,.061,.245,S,.021,.038)
            bolt(k*.834,-.62,-.12+j*.638,.048)
        for i in range(3): box('Status',k*.87,-.554,-.27+i*.15,.211,.027,.066,L if i==2 else B,.009)
        box('Handle collar',k*.384,0,.997,.099,.333,.232,Y,.021,.043)
        box('Seam',k*.992,-.546,-.119,.021,.018,.74,S,.005)
    stencil(0,-.615,-.593,.423,W)

    module('cell',-26)
    disc('Cylinder',0,0,0,.584,1.66,BLUE,.028,64,'Z')
    disc('Charge',0,0,0,.6,1.36,V,.016,64,'Z')
    for i in range(4):
        a=i*pi/2
        for f in [-1,1]:
            t=a+.479*f
            q=box('Light pipe',.606*sin(t),-.606*cos(t),0,.112,.036,1.25,C,.012)
            q.rotation_euler.z=t
    for f in [-1,1]:
        for r,z,d,m in [(.704,.703,.182,B),(.687,.901,.284,W),(.611,1.106,.147,S),(.525,1.21,.106,N),(.391,1.285,.085,Y),(.692,.836,.056,O)]:
            disc('End ring',0,0,f*z,r,d,m,.016,48,'Z')
        for i in range(8):
            a=i*pi/4
            q=box('End slot',.683*sin(a),-.683*cos(a),f*.95,.125,.031,.106,N,.009)
            q.rotation_euler.z=a
    for i in range(4):
        a=pi/4+i*pi/2
        for m,r,w in [(B,.6,.195),(S,.642,.105)]:
            q=box('Rail',r*sin(a),-r*cos(a),0,w,.086,1.307,m,.014)
            q.rotation_euler.z=a
    box('Plaque',0,-.602,0,.525,.076,.925,N,.036,.105)
    panel('Flux',[(-.012,.338),(-.162,-.037),(-.018,-.037),(-.08,-.341),(.178,.09),(.038,.09),(.143,.338)],-.65,.043,ICE,.007)
    stencil(0,-.69,.951,.392,B)

    module('drive',-23)
    box('Module',0,0,.065,1.71,.503,2.057,N,.079,.196)
    box('Carrier',0,-.226,.08,1.594,.188,1.909,W,.044,.172)
    box('Inlay',0,-.319,.209,1.319,.085,1.446,B,.024,.117)
    box('Chip',0,-.375,.26,1.073,.061,1.107,S,.024,.103)
    box('Memory',0,-.415,.26,.929,.073,.959,BLUE,.025,.092)
    for k in range(3):
        panel('Data',[(-.342,.123),(0,.295),(.342,.123),(.342,.011),(0,.149),(-.342,.011)],-.459,.033,C if k==2 else W,.007,(0,-.066+.21*k))
    for i in range(7):
        box('Contact',-.524+i*.175,0,-1.124,.112,.22,.38,Y,.014)
        box('Notch',-.49+i*.166,-.34,-.675,.087,.079,.174,N,.008)
    box('Slot',0,.019,-1.068,1.328,.216,.407,B,.033,.066)
    for k in [-1,1]:
        box('Buffer',k*.805,0,.136,.162,.591,1.314,BLUE,.036,.047)
        bolt(k*.674,-.33,-.694)
        bolt(k*.683,-.33,.86)
    box('Link',0,-.336,-.492,.819,.079,.067,L,.009)
    stencil(0,-.33,-.835,.354,N)

bpy.context.view_layer.update()
def aim(o,p):
    o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.objects.new('Plate camera',bpy.data.cameras.new('Ortho'))
scene.collection.objects.link(cam)
scene.camera=cam
cam.data.type='ORTHO'
lights=[]
for name,pos,power,size,color in [
    ('Key',(-4,-4.6,5),650,4.2,(1,.92,.86)),
    ('Fill',(3,-4,.4),310,3.5,(.66,.82,1)),
    ('Rim',(1.5,2,3.8),940,3,(.76,.9,1)),
    ('Bounce',(-3,0,-3),225,3,(.6,.72,1))]:
    data=bpy.data.lights.new(name,'AREA')
    data.energy=power
    data.shape='DISK'
    data.size=size
    data.color=color
    light=bpy.data.objects.new(name,data)
    scene.collection.objects.link(light)
    lights.append((light,Vector(pos)))
def studio(pos,factor):
    for light,offset in lights:
        light.location=pos+offset*factor
        aim(light,pos)
def render(path):
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)
for item in models:
    for o in models:
        for child in o.children: child.hide_render = item!=o
    target=item.location
    cam.location=target+Vector((3.6,-9,3.75))
    aim(cam,target)
    studio(target,1)
    bpy.context.view_layer.update()
    rot=cam.rotation_euler.to_matrix()
    pts=[rot.transposed() @ (child.matrix_world@v.co-target) for child in item.children for v in child.data.vertices]
    hi,lo=[Vector([fn(v[j] for v in pts) for j in range(3)]) for fn in (max,min)]
    cam.location += rot@((hi+lo)/2)
    cam.data.ortho_scale=max((hi-lo)[:2])*1.103
    render(OUT/(item.name+'.png'))
for item in models:
    for child in item.children: child.hide_render=False
if not QUICK:
    scene.render.resolution_x,scene.render.resolution_y=2048,1060
    cam.location=(2.5,-26,4)
    aim(cam,Vector((0,0,0)))
    cam.data.ortho_scale=14.5
    studio(Vector((0,0,0)),3)
    for ob,off in lights:
        ob.data.energy*=9
        ob.data.size*=3
    scene.render.filepath='//studio.png'
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.color_type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/(PACK+'.blend')), compress=True)
    bpy.ops.export_scene.gltf(filepath=str(BASE/(PACK+'.glb')),export_format='GLB',export_apply=True,export_cameras=False,export_lights=False)
print('MODULES_RENDERED',len(models),'in',round(time.time()-START,1),'s')
