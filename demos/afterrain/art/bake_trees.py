"""Run with blender --background --factory-startup --python bake_trees.py."""
from pathlib import Path
from math import cos, sin, pi
from random import Random
import json
import bpy
from mathutils import Vector as V

rnd = Random(1802)
rr = rnd.uniform
def packed(p):
    return [round(x,4) for x in (p.x,p.z,-p.y)]

# Bake three species as tapered trunk sections and a stippled crown shell.
def bake(seed):
    bark, clumps = [], []
    def limb(p, q, w, end, bow, steps=5):
        last = p
        for j in range(steps):
            t = (j+1)/steps
            x = p.lerp(q,t) + bow*sin(pi*t)
            bark.append(packed(last)+packed(x)+[round(w+(end-w)*j/steps,4),round(w+(end-w)*t,4)])
            last = x
    root = V((0,0,-.05))
    elbow = V((rr(-.32,.26),rr(-.26,.35),2.32))
    heart = V((rr(-.37,.35),rr(-.29,.37),4.63))
    limb(root,elbow,.33,.185,V((.18,.16,0)),8)
    limb(elbow,heart,.196,.107,V((-.26,.17,0)),7)
    for i in range(8):
        ang = i*pi/4
        limb(V((0,0,.65)),V((.98*cos(ang),.94*sin(ang),-.08)),.124,.044,V((0,0,-.22)),4)
    for i in range(13):
        a = i*2.4 + seed
        d = V((cos(a),sin(a),0))
        side = V((-sin(a),cos(a),0))
        hub = elbow.lerp(heart,i/13) + V((-.26,.17,0))*sin(pi*i/13)
        pivot = hub+d*rr(.57,1.14)+V((0,0,rr(.69,1.39)))
        limb(hub,pivot,rr(.082,.128),.054,side*rr(-.23,.23),5)
        for j in (-1,1):
            tip = d*rr(1.46,2.68)*(1.0-.026*i)+V((0,0,rr(4.12,5.15)+.175*i))+side*j*rr(.39,.86)
            limb(pivot,tip,.055,.011,side*j*.22+V((0,0,-.25)),5)
            clumps.append((tip,V((rr(.82,1.38),rr(.82,1.32),rr(.61,.98)))))
    clumps.append((V((0,0,6.92)),V((1.58,1.63,1.08))))
    verts, faces = [], []
    for p, scale in clumps:
        # Contiguous rings of a deliberately uneven crown lobe.
        base = len(verts)
        for row in range(9):
            lat = -.5*pi+pi*row/8
            for j in range(16):
                a = j*pi/8
                q = V((cos(a)*cos(lat),sin(a)*cos(lat),sin(lat)))
                verts.append(p+scale*q*rr(.88,1.13))
                if row:
                    m = base+16*(row-1)
                    faces.append((m+j,m+(j+1)%16,m+16+(j+1)%16,m+j+16))
    mesh = bpy.data.meshes.new("Crown")
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    tree = bpy.data.objects.new("Crown",mesh)
    bpy.context.collection.objects.link(tree)
    mod = tree.modifiers.new("Scatter terminal sprays","NODES")
    group = bpy.data.node_groups.new("Scatter crown leaves","GeometryNodeTree")
    mod.node_group = group
    for mode in ('INPUT','OUTPUT'):
        group.interface.new_socket(name="Geometry",in_out=mode,socket_type="NodeSocketGeometry")
    g_in, scatter, convert, g_out = [group.nodes.new(x) for x in (
        'NodeGroupInput','GeometryNodeDistributePointsOnFaces','GeometryNodePointsToVertices','NodeGroupOutput')]
    scatter.inputs['Density'].default_value=17.0
    scatter.inputs['Seed'].default_value=seed
    group.links.new(g_in.outputs[0],scatter.inputs['Mesh'])
    group.links.new(scatter.outputs['Points'],convert.inputs['Points'])
    group.links.new(convert.outputs['Mesh'],g_out.inputs[0])
    deps = bpy.context.evaluated_depsgraph_get()
    obj = tree.evaluated_get(deps)
    leaves=[]
    for v in obj.data.vertices:
        p = v.co
        delta = [(p-c)*V((1/s.x,1/s.y,1/s.z)) for c,s in clumps]
        if min(x.length_squared for x in delta)<.61:
            continue
        nearest = min(delta,key=lambda x:abs(x.length-1))
        leaves.append(packed(p)+packed(nearest.normalized()))
    print('Crown',seed,len(leaves))
    assert leaves
    return dict(limbs=bark,leaves=leaves,clumps=[packed(p)+packed(s) for p,s in clumps])

output=Path(__file__).with_name('crowns.json')
output.write_text(json.dumps([bake(i) for i in (2,5,9)],separators=(',',':')))
