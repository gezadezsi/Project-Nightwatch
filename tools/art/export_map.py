import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "game", "assets", "military")
sys.path.insert(0, HERE)
from stage import *
from figures import *
from props import *
from rig import baked_mesh, texture, select

setup(64, 64, 16); M = materials()
groups = {}
def grab(name, fn):
    before = set(bpy.data.objects); fn(); groups.setdefault(name, []).extend(o for o in bpy.data.objects if o not in before)

grab("ground", ground)
grab("tufts", scatter)
grab("saucer", lambda: saucer((-1.6, 5.2), 2.1))
grab("wall", lambda: (wall((-6.8, -.6), (-3.4, -.6), [2.0, 1.9, 1.3, 1.6, .7, .4]), wall((-6.8, -.6), (-6.8, 3.0), [2.0, 2.0, 1.4, .8, .5])))
grab("truck", lambda: truck((5.2, 2.6), math.radians(112)))
grab("sandbags", lambda: (sandbags([(-1.6, -3.0), (.1, -2.5), (1.2, -2.5)]), sandbags([(2.9, -2.3), (4.2, -2.9)])))
def stores():
    for at, s, y in (((-3.6, -2.2, 0), .7, .3), ((-4.35, -2.0, 0), .65, -.2), ((-3.95, -2.1, .7), .55, .6), ((3.9, -.4, 0), .6, .9)): crate(at, s, y)
    for p in ((-4.9, -1.5), (-4.6, -2.9), (3.2, .5)): barrel(p)
grab("stores", stores)
grab("wire", lambda: wire([(-8.5, -4.4), (-6.3, -4.2), (-4.2, -4.5)]))
def pines():
    for p, s in (((-7.6, 6.5), 4.6), ((-5.6, 8.4), 5.2), ((-9.6, 3.6), 4.1), ((2.8, 9.2), 4.8), ((5.6, 8.0), 4.0), ((-9.0, -2.2), 3.4), ((8.6, 5.6), 4.4), ((.2, 9.6), 4.3), ((-3, 8.6), 5), ((-8.6, .6), 3.8), ((9.3, -.6), 3.6), ((-8, -5.6), 3.0)): pine(p, s)
grab("pines", pines)
def rocks():
    for p, r in (((-7.8, 1.2), .55), ((4.3, 5.8), .7), ((5.0, 6.4), .35), ((-4.4, 4.2), .4), ((6.6, -3.6), .5), ((6.1, -4.1), .25), ((-2.6, -5.2), .3)): rock((p[0], p[1], height(*p) + r * .2), r)
grab("rocks", rocks)

everything = [o for g in groups.values() for o in g if o.type == "MESH"]
baked_mesh(everything)
groups = {k: [o for o in g if o.type == "MESH"] for k, g in groups.items()}
for o in [o for o in bpy.data.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o)

def flat(name, colour, glow=0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = lin(colour); b.inputs["Roughness"].default_value = .9
    return m
FLAT = {"g0": "56602c", "g1": "737039", "g2": "414d22", "g3": "8d8049", "needle0": "2b3d22", "needle1": "35492a", "needle2": "243420", "bark": "4a3626", "wire": "55504a", "post": "4c3a27", "pebble": "857d6c"}

joined = {}
DETAIL = {"ground": (2048, None), "wall": (1024, None), "sandbags": (1024, .16), "stores": (1024, None), "rocks": (512, .3), "truck": (1024, None), "saucer": (1024, None)}
for name, objs in groups.items():
    objs = [o for o in objs if o.type == "MESH"]
    select(objs); bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; joined[name] = o
    if name in DETAIL:
        size, ratio = DETAIL[name]
        if ratio:
            md = o.modifiers.new("d", "DECIMATE"); md.ratio = ratio; baked_mesh([o])
    else:
        for slot in o.material_slots: slot.material = flat(slot.material.name + "f", FLAT.get(slot.material.name.split(".")[0], "666055"))
for name, (size, _) in DETAIL.items():
    texture(joined[name], size, name)
    print("baked", name, sum(len(p.vertices) - 2 for p in joined[name].data.polygons), flush=True)
select(list(joined.values()))
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "map.glb"), use_selection=True, export_image_format="JPEG", export_image_quality=88, export_attributes=False)

# The alien, standing still, facing the same way as the soldier.
setup(64, 64, 16); M = materials()
before = set(bpy.data.objects); alien((0, 0, 0), 0)
objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
eyes = [o for o in objs if o.data.materials[0].name.startswith("aeye")]
body = [o for o in objs if o not in eyes]
baked_mesh(objs)
for o in body:
    if len(o.data.polygons) > 1500:
        md = o.modifiers.new("d", "DECIMATE"); md.ratio = .12
baked_mesh(body)
select(body); bpy.ops.object.join(); a = bpy.context.view_layer.objects.active; a.name = "alien"
texture(a, 512, "alien")
select([a] + eyes)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "alien.glb"), use_selection=True, export_image_format="JPEG")
print("done")
