import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "game", "assets", "military")
sys.path.insert(0, HERE)
from stage import *
from figures import materials, alien

V = lambda x, y, z: Vector((x, y, z))
UA, FA, TH, SN = .31, .30, .45, .45     # limb lengths

def ik(a, target, l1, l2, pole):
    """Middle and end joint of a two-part limb reaching from a toward target."""
    d = target - a; n = d.length
    n = max(abs(l1 - l2) + .02, min(l1 + l2 - .004, n)); u = d.normalized()
    x = (l1 * l1 - l2 * l2 + n * n) / (2 * n); h = math.sqrt(max(0, l1 * l1 - x * x))
    p = pole - u * pole.dot(u); p.normalize()
    return a + u * x + p * h, a + u * n

def pose(hip, chest, head, ftL, ftR, haL, haR, gun, elbows=(V(.8, .3, -.6), V(-.9, .4, -.5)), knees=(V(0, -1, 0), V(0, -1, 0))):
    """All joints from a few targets. The figure faces -Y; L is +x."""
    chest = hip + (chest - hip).normalized() * .45
    head = chest + (head - chest).normalized() * .31
    J = dict(hip=hip, chest=chest, head=head, gunA=gun[0], gunB=gun[0] + (gun[1] - gun[0]).normalized())
    for s, x, ft, ha, ep, kp in (("L", 1, ftL, haL, elbows[0], knees[0]), ("R", -1, ftR, haR, elbows[1], knees[1])):
        J["sh" + s] = chest + V(x * .215, 0, .065); J["hp" + s] = hip + V(x * .11, 0, 0)
        J["el" + s], J["ha" + s] = ik(J["sh" + s], ha, UA, FA, ep)
        ankle = ft + V(0, 0, .09)
        J["kn" + s], an = ik(J["hp" + s], ankle, TH, SN, kp)
        J["ft" + s] = an - V(0, 0, .09)
    return J

def smooth(x): x = max(0, min(1, x)); return x * x * (3 - 2 * x)
def blend(a, b, t): return {k: a[k].lerp(b[k], t) for k in a}

def carry(dz=0.0, sway=0.0):
    gun = (V(-.22, -.03, 1.02 + dz), V(.55, -.75, 1.33 + dz))
    d = (gun[1] - gun[0]).normalized()
    return gun, gun[0] + d * .62 + V(0, 0, -.02), gun[0] + d * .24 + V(0, 0, -.05)

def stand(dz=0.0):
    gun, hl, hr = carry(dz)
    return pose(V(0, .01, .93 + dz * .5), V(0, -.01, 1.38 + dz), V(0, -.04, 1.69 + dz),
                V(.15, -.06, 0), V(-.15, .08, 0), hl, hr, gun)

def walk(p):
    """p runs 0..1 over two steps."""
    feet = []
    for off in (0.0, .5):
        q = (p + off) % 1
        if q < .6: y, z = -.33 + .66 * (q / .6), 0.0           # on the ground, moving back
        else: r = (q - .6) / .4; y, z = .33 - .66 * smooth(r), .15 * math.sin(math.pi * r)
        feet.append((y, z))
    bob = .025 * math.cos(p * 4 * math.pi)
    gun, hl, hr = carry(bob - .04)
    return pose(V(0, .02, .88 + bob), V(.015 * math.sin(p * 6.28), -.08, 1.32 + bob), V(0, -.14, 1.62 + bob),
                V(.13, feet[0][0], feet[0][1]), V(-.13, feet[1][0], feet[1][1]), hl, hr, gun)

def aim(kneel, kick=0.0):
    k = V(0, kick, kick * .5)
    if kneel:
        gun = (V(-.09, -.02, 1.04) + k, V(-.05, -.96, 1.09) + k * 2.2)
        args = (V(0, .06, .54), V(0, -.02 + kick, .98), V(-.035, -.10, 1.27), V(.17, -.36, 0), V(-.17, .44, .0))
        knees = (V(0, -1, .3), V(0, -.15, -1))
    else:
        gun = (V(-.09, -.03, 1.43) + k, V(-.05, -.97, 1.48) + k * 2.2)
        args = (V(0, .02, .92), V(0, -.06 + kick, 1.37), V(-.035, -.13, 1.66), V(.19, -.34, 0), V(-.22, .27, 0))
        knees = (V(0, -1, 0), V(0, -1, 0))
    d = (gun[1] - gun[0]).normalized()
    return pose(*args, gun[0] + d * .52 + V(.03, 0, -.04), gun[0] + d * .24 + V(-.02, 0, -.06), gun,
                (V(.5, 0, -1), V(-1, .2, -.3)), knees)

def dead():
    y = .62
    return pose(V(0, .25, .17), V(0, .70, .15), V(.06, 1.0, .12), V(.26, -.55, .02), V(-.2, -.62, .02),
                V(.66, .55, .06), V(-.62, .30, .06), (V(-.75, -.05, .05), V(.1, -.6, .05)),
                (V(.3, .2, -1), V(-.3, .2, -1)), (V(.2, 0, 1), V(-.2, 0, 1)))

FPS = 24
def clips():
    rest = pose(V(0, 0, .93), V(0, 0, 1.38), V(0, -.01, 1.69), V(.15, 0, 0), V(-.15, 0, 0),
                V(.55, -.02, .93), V(-.55, -.02, .93), (V(-.6, 0, .9), V(-.6, -1, .9)))
    def seq(n, f): return [f(i / (n - 1)) for i in range(n)]
    shot = lambda kneel: seq(12, lambda t: aim(kneel, .045 * max(0, 1 - ((t * 11) % 4) / 2) if t < .7 else 0))
    return rest, {
        "idle": seq(49, lambda t: stand(.008 * math.sin(t * 6.283))),
        "walk": seq(25, walk),
        "raise": seq(9, lambda t: blend(stand(), aim(False), smooth(t))),
        "kneel": seq(13, lambda t: blend(stand(), aim(True), smooth(t))),
        "fire": shot(False), "fire_kneel": shot(True),
        "die": seq(19, lambda t: blend(stand(), blend(aim(True), dead(), smooth(t * 2 - 1)), smooth(t * 2)) if t < .5 else blend(aim(True), dead(), smooth(t * 2 - 1))),
    }

BONES = {"spine": ("hip", "chest"), "hips": ("hip", None), "head": ("chest", "head"), "gun": ("gunA", "gunB")}
for s in "LR":
    BONES.update({"arm" + s: ("sh" + s, "el" + s), "fore" + s: ("el" + s, "ha" + s),
                  "thigh" + s: ("hp" + s, "kn" + s), "shin" + s: ("kn" + s, "ft+" + s), "foot" + s: ("ft" + s, None)})

def joint(J, n):
    return J["ft" + n[-1]] + V(0, 0, .09) if n.startswith("ft+") else J[n]

def frame_of(J, bone):
    """Where a bone is in a pose: Y runs along it, X stays level with the body."""
    a, b = BONES[bone]
    head = joint(J, a)
    if bone == "hips": return Matrix.Translation(head)
    if bone.startswith("foot"): return Matrix.Translation(head)
    y = (joint(J, b) - head).normalized()
    side = V(1, 0, 0)
    if bone == "gun": side = y.cross(V(0, 0, 1))
    x = side - y * side.dot(y)
    if x.length < .1: x = V(0, 0, 1) - y * y.z
    x.normalize(); z = x.cross(y)
    M = Matrix((x, y, z)).transposed().to_4x4(); M.translation = head
    return M

# ---------------------------------------------------------------- model
def capsules(name, parts, m, voxel, wrinkle=0.0):
    o = flesh(parts, m, None, voxel, wrinkle); o.name = name; return o

def build(M, J, hat="helmet"):
    """The figure in its rest pose, as (object, weights) pairs."""
    out = []
    def add(o, w): out.append((o, w)); return o
    def rigid(o, bone): return add(o, bone)
    hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
    sh = {s: J["sh" + s] for s in "LR"}
    rigid(capsules("torso", [(hip, mid, .155, .15), (mid, ch, .155, .195), (sh["L"], sh["R"], .10, .10)], M["camo"], .02, .02), "spine")
    rigid(capsules("pelvis", [(J["hpL"], J["hpR"], .125, .125), (hip, hip, .15, .15)], M["trousers"], .02, .015), "hips")
    for s in "LR":
        el, ha, kn, ft = J["el" + s], J["ha" + s], J["kn" + s], J["ft" + s]
        add(capsules("arm" + s, [(sh[s], el, .092, .07), (el, ha, .07, .046)], M["camo"], .018, .018),
            ("limb", "spine", "arm" + s, "fore" + s, sh[s], el))
        add(capsules("leg" + s, [(J["hp" + s], kn, .115, .083), (kn, ft + V(0, 0, .15), .083, .066)], M["trousers"], .018, .018),
            ("limb", "hips", "thigh" + s, "shin" + s, J["hp" + s], kn))
        rigid(capsules("boot" + s, [(ft + V(0, 0, .17), ft + V(0, 0, .01), .075, .068), (ft + V(0, .02, -.015), ft + V(0, -.15, -.025), .07, .058)], M["boot"], .012), "foot" + s)
        rigid(capsules("glove" + s, [(ha, ha + (ha - el).normalized() * .055, .048, .04)], M["glove"], .01), "fore" + s)
    rigid(cyl(ch + V(0, 0, .12), hd - V(0, 0, .06), .058, M["skin"]), "head")
    rigid(capsules("face", [(hd + V(0, 0, .015), hd + V(0, -.015, -.045), .10, .075)], M["skin"], .008), "head")
    rigid(ball(hd + V(0, -.10, -.015), .022, M["skin"], scale=(.8, 1.2, 1.1)), "head")
    for x in (-.035, .035): rigid(ball(hd + V(x, -.093, .015), .012, M["hair"], scale=(1.5, .6, .8)), "head")
    rigid(ball(hd + V(0, .012, .045), .138, M["olive"], scale=(1, 1.1, .82), sub=4), "head")
    rigid(cyl(hd + V(0, .01, .030), hd + V(0, .01, .056), .148, M["olive"], r2=.134, seg=24), "head")
    rigid(cyl(hd + V(0, .01, .056), hd + V(0, .01, .082), .140, M["strap"], r2=.132, seg=24), "head")
    rigid(cyl(hip + V(0, 0, .03), hip + V(0, 0, .095), .168, M["web"]), "hips")
    for x in (-.11, .11):
        rigid(capsules("brace", [(hip + V(x, -.14, .08), mid + V(x, -.162, .03), .017, .017),
              (mid + V(x, -.162, .03), ch + V(x, -.168, .12), .017, .017), (ch + V(x, -.168, .12), ch + V(x, 0, .19), .017, .017)], M["web"], .01), "spine")
    for x in (-.13, -.045, .045, .13): rigid(box((.075, .065, .11), hip + V(x, -.165, .09), M["web"], bevel=.02), "hips")
    rigid(box((.09, .12, .14), hip + V(.19, .02, .02), M["olive"], bevel=.025), "hips")
    back = mid.lerp(ch, .55) + V(0, .24, 0)
    rigid(box((.30, .17, .34), back, M["olive"], bevel=.06), "spine")
    rigid(box((.22, .06, .15), back + V(0, .10, -.06), M["web"], bevel=.025), "spine")
    rigid(cyl(back + V(-.18, .01, .22), back + V(.18, .01, .22), .065, M["strap"]), "spine")
    # rifle, along the gun bone
    a, d = J["gunA"], (J["gunB"] - J["gunA"]).normalized(); up = V(0, 0, 1)
    u = (up - d * up.dot(d)).normalized(); s = d.cross(u); q = Matrix((s, d, u)).transposed().to_euler()
    at = lambda y, l=0.0: a + d * y + u * l
    for size, p, m in (((.05, .26, .11), at(.02, -.03), "wood"), ((.06, .34, .09), at(.30), "gun"), ((.065, .24, .07), at(.58), "wood"),
                       ((.045, .08, .19), at(.37, -.12), "gun"), ((.015, .03, .06), at(.95, .05), "gun")):
        rigid(box(size, p, M[m], rot=q, bevel=.01), "gun")
    rigid(cyl(at(.68, .01), at(1.06, .01), .017, M["gun"]), "gun")
    rigid(cyl(at(1.02, .01), at(1.10, .01), .026, M["gun"]), "gun")
    return out

def baked_mesh(objs):
    """Applies modifiers and transforms, so that each object is plain geometry."""
    dg = bpy.context.evaluated_depsgraph_get(); bpy.context.view_layer.update()
    for o in objs:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
        me.transform(o.matrix_world)
        o.modifiers.clear(); o.parent = None; o.data = me; o.matrix_world = Matrix()

def select(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

def texture(o, size, name, ao=True, samples=16):
    """Paints the procedural colours, and the shade in creases, into one picture."""
    import numpy as np
    select([o])
    for uv in list(o.data.uv_layers): o.data.uv_layers.remove(uv)
    o.data.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode="OBJECT")
    mats = [m for m in o.data.materials]
    for m in mats: m.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0
    def bake(kind):
        img = bpy.data.images.new(name + kind, size, size, alpha=False)
        for m in mats:
            n = m.node_tree.nodes.get("bake") or m.node_tree.nodes.new("ShaderNodeTexImage")
            n.name = "bake"; n.image = img; m.node_tree.nodes.active = n
        sc = bpy.context.scene; sc.cycles.samples = samples if kind == "AO" else 1
        if kind == "DIFFUSE": bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=4)
        else: bpy.ops.object.bake(type="AO", margin=4)
        px = np.empty(size * size * 4, dtype=np.float32); img.pixels.foreach_get(px); return img, px
    img, col = bake("DIFFUSE")
    if ao:
        _, occ = bake("AO")
        col[0::4] *= .45 + .55 * occ[0::4]; col[1::4] *= .45 + .55 * occ[0::4]; col[2::4] *= .45 + .55 * occ[0::4]
    out = bpy.data.images.new(name, size, size, alpha=False); out.pixels.foreach_set(col); out.pack()
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = nt.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = .85
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = out
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    o.data.materials.clear(); o.data.materials.append(m)
    for p in o.data.polygons: p.material_index = 0

def seg_dist(p, a, b):
    d = b - a; t = max(0, min(1, (p - a).dot(d) / d.length_squared)); return t

def weigh(o, rule):
    n = len(o.data.vertices)
    groups = {}
    def give(bone, i, w):
        if w > 1e-3:
            g = groups.get(bone) or o.vertex_groups.new(name=bone); groups[bone] = g
            g.add([i], w, "REPLACE")
    if isinstance(rule, str):
        for i in range(n): give(rule, i, 1.0)
        return
    _, root, upper, lower, start, middle = rule
    for i, v in enumerate(o.data.vertices):
        p = v.co; du = (middle - start).normalized()
        along = (p - start).dot(du); L = (middle - start).length
        low = smooth((along - L + .07) / .14)                   # elbow or knee
        top = 1 - smooth((along + .02) / .14)                   # shoulder or hip
        give(root, i, top); give(upper, i, (1 - top) * (1 - low)); give(lower, i, (1 - top) * low)

def soldier_glb(path):
    setup(64, 64, 8); M = materials()
    rest, anims = clips()
    parts = build(M, rest)
    baked_mesh([o for o, _ in parts])
    for o, rule in parts:
        if len(o.data.polygons) > 600:
            md = o.modifiers.new("d", "DECIMATE"); md.ratio = .22
    baked_mesh([o for o, _ in parts])
    for o, rule in parts: weigh(o, rule)
    select([o for o, _ in parts]); bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active; body.name = "body"
    texture(body, 1024, "soldier")
    arm = bpy.data.armatures.new("rig"); rig = link(bpy.data.objects.new("rig", arm)); select([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    for name in BONES:
        e = arm.edit_bones.new(name); e.head = (0, 0, 0); e.tail = (0, .2, 0); e.matrix = frame_of(rest, name); e.length = .2
    bpy.ops.object.mode_set(mode="OBJECT")
    body.parent = rig; body.modifiers.new("a", "ARMATURE").object = rig
    rig.animation_data_create()
    bpy.context.scene.render.fps = FPS
    for pb in rig.pose.bones: pb.rotation_mode = "QUATERNION"
    for clip, poses in anims.items():
        act = bpy.data.actions.new(clip); rig.animation_data.action = act
        prev = {}
        for f, J in enumerate(poses):
            for pb in rig.pose.bones:
                basis = pb.bone.matrix_local.inverted() @ frame_of(J, pb.name)
                loc, q, _ = basis.decompose()
                if pb.name in prev: q.make_compatible(prev[pb.name])
                prev[pb.name] = q
                pb.location = loc; pb.rotation_quaternion = q
                pb.keyframe_insert("location", frame=f); pb.keyframe_insert("rotation_quaternion", frame=f)
        t = rig.animation_data.nla_tracks.new(); t.name = clip
        st = t.strips.new(clip, 0, act); st.name = clip
        rig.animation_data.action = None
    select([rig, body])
    bpy.ops.export_scene.gltf(filepath=path, use_selection=True, export_animation_mode="NLA_TRACKS", export_force_sampling=True, export_image_format="JPEG")
    print("soldier tris", sum(len(p.vertices) - 2 for p in body.data.polygons))

if __name__ == "__main__":
    soldier_glb(os.path.join(OUT, "soldier.glb"))
