import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise

R = random.Random(11)

def lin(h):
    def c(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return tuple(c(int(h[i:i+2], 16)) for i in (0, 2, 4)) + (1.0,)

MATS = {}
def mat(name, colours, scale=4.0, rough=0.85, bump=0.0, metal=0.0, stops=None, coords="Object"):
    """One colour, or several mixed in noisy patches (camouflage, dirt, wood)."""
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    b = N["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if isinstance(colours, str): colours = [colours]
    tc = N.new("ShaderNodeTexCoord")
    geo = N.new("ShaderNodeNewGeometry")
    src = geo.outputs["Position"] if coords == "World" else tc.outputs["Object"]
    nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = 5; nz.inputs["Roughness"].default_value = 0.6
    L.new(src, nz.inputs["Vector"])
    ramp = N.new("ShaderNodeValToRGB"); cr = ramp.color_ramp
    if len(colours) == 1:
        colours = [shade(colours[0], 0.82), colours[0], shade(colours[0], 1.15)]
    else:
        cr.interpolation = "CONSTANT" if stops else "LINEAR"
    n = len(colours)
    pos = stops or [0.34 + 0.32 * i / (n - 1) for i in range(n)]
    while len(cr.elements) < n: cr.elements.new(0.5)
    for e, p, c in zip(cr.elements, pos, colours):
        e.position = p; e.color = lin(c)
    L.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], b.inputs["Base Color"])
    if bump:
        nz2 = N.new("ShaderNodeTexNoise"); nz2.inputs["Scale"].default_value = scale * 7
        L.new(src, nz2.inputs["Vector"])
        bp = N.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.05
        L.new(nz2.outputs["Fac"], bp.inputs["Height"]); L.new(bp.outputs["Normal"], b.inputs["Normal"])
    MATS[name] = m
    return m

def shade(h, f):
    return "".join("%02x" % max(0, min(255, int(int(h[i:i+2], 16) * f))) for i in (0, 2, 4))

def link(o, parent=None):
    bpy.context.scene.collection.objects.link(o)
    if parent: o.parent = parent
    return o

def mesh_obj(name, bm, m, parent=None, smooth=False):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    if smooth:
        for p in me.polygons: p.use_smooth = True
    me.materials.append(m)
    return link(bpy.data.objects.new(name, me), parent)

def box(size, at, m, parent=None, rot=(0, 0, 0), bevel=0.02):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    o = mesh_obj("box", bm, m, parent)
    o.location = at; o.rotation_euler = rot
    if bevel:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 2
    return o

def cyl(a, b, r1, m, parent=None, r2=None, seg=16):
    a, b = Vector(a), Vector(b); d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r1, radius2=r1 if r2 is None else r2, depth=d.length)
    o = mesh_obj("cyl", bm, m, parent)
    o.location = (a + b) / 2; o.rotation_mode = "QUATERNION"; o.rotation_quaternion = d.to_track_quat("Z", "Y")
    return o

def ball(at, r, m, parent=None, scale=(1, 1, 1), sub=3, rot=(0, 0, 0)):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    o = mesh_obj("ball", bm, m, parent, smooth=True)
    o.location = at; o.scale = scale; o.rotation_euler = rot
    return o

def _capsule(bm, a, b, r1, r2):
    a, b = Vector(a), Vector(b); d = b - a
    for p, r in ((a, r1), (b, r2)):
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r, matrix=Matrix.Translation(p))
    if d.length > 1e-4:
        M = Matrix.Translation((a + b) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=16, radius1=r1, radius2=r2, depth=d.length, matrix=M)

def flesh(parts, m, parent=None, voxel=0.018, wrinkle=0.0):
    """Melts overlapping capsules into one smooth form, like clay."""
    bm = bmesh.new()
    for a, b, r1, r2 in parts: _capsule(bm, a, b, r1, r2)
    o = mesh_obj("flesh", bm, m, parent)
    md = o.modifiers.new("r", "REMESH"); md.mode = "VOXEL"; md.voxel_size = voxel; md.use_smooth_shade = True
    s = o.modifiers.new("s", "SMOOTH"); s.iterations = 3; s.factor = 0.6
    if wrinkle:
        t = bpy.data.textures.new("w", "CLOUDS"); t.noise_scale = 0.09
        d = o.modifiers.new("d", "DISPLACE"); d.texture = t; d.strength = wrinkle; d.mid_level = 0.5
    return o

def empty(at=(0, 0, 0), yaw=0.0):
    e = link(bpy.data.objects.new("grp", None)); e.location = at; e.rotation_euler = (0, 0, yaw)
    return e
