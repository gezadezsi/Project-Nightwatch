import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from stage import *
from figures import materials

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

FPS = 24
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

def face(M, hd):
    """A head with eyes, brows, nose, mouth, ears and chin."""
    white = mat("eyewhite", "d8d4c8", 3, .4)
    lip = mat("lip" + M["skin"].name, "8a4a40", 8, .6)
    out = [capsules("face", [(hd + V(0, 0, .015), hd + V(0, -.015, -.045), .10, .075)], M["skin"], .006)]
    out.append(capsules("nose", [(hd + V(0, -.096, .016), hd + V(0, -.114, -.014), .009, .016)], M["skin"], .004))
    for x in (-1, 1):
        out.append(ball(hd + V(x * .035, -.095, .012), .015, white, scale=(1.25, .55, .75)))
        out.append(ball(hd + V(x * .033, -.104, .012), .0075, M["boot"]))
        out.append(box((.038, .012, .009), hd + V(x * .037, -.102, .033), M["hair"], rot=(0, x * -.12, 0), bevel=.003))
        out.append(ball(hd + V(x * .098, .008, -.004), .023, M["skin"], scale=(.5, .85, 1.3)))
    out.append(box((.042, .012, .009), hd + V(0, -.092, -.046), lip, bevel=.003))
    out.append(ball(hd + V(0, -.062, -.078), .034, M["skin"], scale=(1.15, 1, .8)))
    return out

def build(M, J, hat="helmet", pack=True):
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
    for o in face(M, hd): rigid(o, "head")
    if hat == "helmet":
        rigid(ball(hd + V(0, .02, .092), .134, M["olive"], scale=(1, 1.1, .68), sub=4), "head")
        rigid(cyl(hd + V(0, .02, .058), hd + V(0, .02, .078), .146, M["olive"], r2=.134, seg=24), "head")
        rigid(cyl(hd + V(0, .02, .078), hd + V(0, .02, .102), .138, M["strap"], r2=.132, seg=24), "head")
        for x in (-1, 1):
            rigid(capsules("chinstrap", [(hd + V(x * .112, -.01, .06), hd + V(x * .092, -.045, -.04), .006, .006),
                                         (hd + V(x * .092, -.045, -.04), hd + V(x * .03, -.082, -.09), .006, .006)], M["strap"], .004), "head")
    elif hat == "beret":
        rigid(ball(hd + V(0, .036, .05), .11, M["hair"], scale=(1.02, 1.05, .9), sub=4), "head")
        rigid(ball(hd + V(-.025, .02, .105), .128, M["beret"], scale=(1.12, 1.1, .42), rot=(0, -.22, 0), sub=4), "head")
    else:
        rigid(ball(hd + V(0, .036, .058), .114, M["hair"], scale=(1.02, 1.07, .92), sub=4), "head")
    rigid(cyl(hip + V(0, 0, .03), hip + V(0, 0, .095), .168, M["web"]), "hips")
    brass = mat("buckle", "a8914f", 8, .35, 0, .8)
    rigid(box((.06, .025, .045), hip + V(0, -.17, .062), brass, bevel=.008), "hips")
    # Collar, pocket flaps with their buttons, patches, cuffs, knee pads and thigh pockets.
    rigid(cyl(ch + V(0, .005, .105), ch + V(0, .005, .165), .082, M["camo"], r2=.07, seg=20), "spine")
    for x in (-.055, .055):
        rigid(box((.075, .024, .075), ch + V(x, -.185, -.02), M["camo"], bevel=.008), "spine")
        rigid(box((.08, .03, .022), ch + V(x, -.188, .024), M["web"], bevel=.006), "spine")
        rigid(ball(ch + V(x, -.205, .022), .009, brass), "spine")
    for s, x in (("L", 1), ("R", -1)):
        el, ha, kn = J["el" + s], J["ha" + s], J["kn" + s]
        at = sh[s].lerp(el, .42)
        rigid(box((.018, .065, .075), at + V(x * .082, 0, 0), M["web"], bevel=.006), "arm" + s)
        rigid(box((.02, .035, .018), at + V(x * .09, 0, .008), brass, bevel=.004), "arm" + s)
        rigid(cyl(ha.lerp(el, .14), ha.lerp(el, .02), .055, M["web"], seg=14), "fore" + s)
        rigid(ball(kn + V(0, -.072, -.01), .056, M["strap"], scale=(1, .55, 1.15), sub=3), "shin" + s)
        rigid(box((.045, .1, .13), J["hp" + s].lerp(kn, .6) + V(x * .092, 0, 0), M["camo"], bevel=.016), "thigh" + s)
        rigid(capsules("thumb" + s, [(ha + V(0, -.028, 0), ha + (ha - el).normalized() * .05 + V(0, -.052, 0), .019, .014)], M["glove"], .006), "fore" + s)
    for x in (-.11, .11):
        rigid(capsules("brace", [(hip + V(x, -.14, .08), mid + V(x, -.162, .03), .017, .017),
              (mid + V(x, -.162, .03), ch + V(x, -.168, .12), .017, .017), (ch + V(x, -.168, .12), ch + V(x, 0, .19), .017, .017)], M["web"], .01), "spine")
    for x in (-.13, -.045, .045, .13): rigid(box((.075, .065, .11), hip + V(x, -.165, .09), M["web"], bevel=.02), "hips")
    rigid(box((.09, .12, .14), hip + V(.19, .02, .02), M["olive"], bevel=.025), "hips")
    back = mid.lerp(ch, .55) + V(0, .24, 0)
    if pack:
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
