"""The picture behind the title: a dead machine city in the desert at dusk, flat colour and ink lines.

python3 tools/art/backdrop.py [--draft]   writes game/assets/ui/title.jpg
"""
import math, pathlib, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

OUT = pathlib.Path(__file__).resolve().parents[2] / "game" / "assets" / "ui" / "title.jpg"
DRAFT = "--draft" in sys.argv
W, H = (960, 540) if DRAFT else (2560, 1440)
FINAL = (960, 540) if DRAFT else (1920, 1080)
LENS, SHIFT, EYE = 28.0, 0.115, 4.2
HAZE = (0.99, 0.50, 0.27)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
rng = random.Random(1994)
MATS = []          # (material, emission node, colour socket, mask socket)

def hexc(s): return [int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)]
def linear(c): return [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c]

def toon(name, dark, mid, lit, haze=1.0, flat=False):
    """Three flat tones picked by which way a face looks, fading into the dusk with distance."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    N = nt.nodes.new
    def math_(op, a, b=None):
        n = N("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: nt.links.new(v, n.inputs[i])
        return n.outputs[0]
    geo = N("ShaderNodeNewGeometry")
    nor = N("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["True Normal"], nor.inputs[0])
    pos = N("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], pos.inputs[0])
    # Lit from the gap in the middle: faces turned inwards and upwards catch the sun.
    inward = math_("MULTIPLY", nor.outputs["X"], math_("MULTIPLY", math_("SIGN", pos.outputs["X"]), -1))
    light = math_("MAXIMUM", inward, math_("MULTIPLY", nor.outputs["Z"], .9))
    ramp = N("ShaderNodeValToRGB"); ramp.color_ramp.interpolation = "CONSTANT"
    el = ramp.color_ramp.elements
    el[0].position = 0; el[0].color = linear(hexc(dark)) + [1]
    el[1].position = .35; el[1].color = linear(hexc(mid if not flat else dark)) + [1]
    e = el.new(.75); e.color = linear(hexc(lit if not flat else dark)) + [1]
    nt.links.new(light, ramp.inputs[0])
    dist = N("ShaderNodeCameraData")
    far = math_("MINIMUM", math_("MAXIMUM", math_("DIVIDE", math_("SUBTRACT", dist.outputs["View Distance"], 45), 330), 0), 1)
    far = math_("MULTIPLY", math_("POWER", far, .65), haze)
    mix = N("ShaderNodeMix"); mix.data_type = "RGBA"
    nt.links.new(far, mix.inputs["Factor"]); nt.links.new(ramp.outputs[0], mix.inputs["A"])
    mix.inputs["B"].default_value = linear(HAZE) + [1]
    em = N("ShaderNodeEmission"); out = N("ShaderNodeOutputMaterial")
    nt.links.new(mix.outputs["Result"], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    # For the ink lines: the way the face looks, and a shade of its own for every object.
    info = N("ShaderNodeObjectInfo")
    half = N("ShaderNodeVectorMath"); half.operation = "MULTIPLY_ADD"
    nt.links.new(geo.outputs["True Normal"], half.inputs[0])
    half.inputs[1].default_value = (.35, .35, .35); half.inputs[2].default_value = (.4, .4, .4)
    jitter = N("ShaderNodeVectorMath"); jitter.operation = "ADD"
    spread = N("ShaderNodeCombineXYZ")
    for i in range(3): nt.links.new(math_("MULTIPLY", math_("FRACT", math_("MULTIPLY", info.outputs["Random"], 7 + i * 6)), .25), spread.inputs[i])
    nt.links.new(half.outputs[0], jitter.inputs[0]); nt.links.new(spread.outputs[0], jitter.inputs[1])
    MATS.append((m, em, mix.outputs["Result"], jitter.outputs[0]))
    return m

rust = toon("rust", "3b1420", "8a2e22", "e8692c")
brick = toon("brick", "4a1a22", "a33c22", "f58a35")
iron = toon("iron", "240e1c", "521d26", "a8422a")
sand = toon("sand", "8e2f22", "c9502a", "f4833a", haze=.9)
dune = toon("dune", "a23a26", "d85f2c", "ff9a45")
shade = toon("shade", "5c1c24", "5c1c24", "5c1c24", haze=.9, flat=True)
rock = toon("rock", "3a1220", "7a2a22", "c85a2c")
scrub = toon("scrub", "3a121a", "5a2218", "9a4a20")
glow = toon("glow", "4ff0e6", "4ff0e6", "4ff0e6", haze=.2, flat=True)
lamp = toon("lamp", "ffd870", "ffd870", "ffd870", haze=.2, flat=True)
hull = toon("hull", "2a1426", "6a3040", "f0a060")

def mesh(name, verts, faces, m):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); me.materials.append(m)
    return ob

def box(x, y, z, sx, sy, sz, m, taper=1.0, turn=0.0):
    """Centred on x and y, standing on z."""
    c, s = math.cos(turn), math.sin(turn)
    v = []
    for dz, k in ((0, 1.0), (sz, taper)):
        for ax, ay in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            px, py = ax * sx / 2 * k, ay * sy / 2 * k
            v.append((x + px * c - py * s, y + px * s + py * c, z + dz))
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return mesh("b", v, f, m)

def rod(a, b, r, m, sides=8):
    a, b = Vector(a), Vector(b); d = (b - a).normalized()
    u = d.orthogonal().normalized(); w = d.cross(u)
    v = [p + (u * math.cos(i * math.tau / sides) + w * math.sin(i * math.tau / sides)) * r for p in (a, b) for i in range(sides)]
    f = [(i, (i + 1) % sides, sides + (i + 1) % sides, sides + i) for i in range(sides)]
    f += [tuple(range(sides))[::-1], tuple(range(sides, 2 * sides))]
    return mesh("r", v, f, m)

def antennas(x, y, z, spread, count, height, r=.09):
    for _ in range(count):
        ax, ay, h = x + rng.uniform(-spread, spread), y + rng.uniform(-spread, spread) * .4, rng.uniform(.4, 1) * height
        rod((ax, ay, z), (ax, ay, z + h), r, iron, 5)
        if rng.random() < .5: box(ax, ay, z + h * rng.uniform(.5, .85), r * 7, r * 3, r * 2, iron)

def rail(x, y, z, sx, sy):
    for side in (-1, 1):
        rod((x - sx / 2, y + side * sy / 2, z + .9), (x + sx / 2, y + side * sy / 2, z + .9), .06, iron, 5)
        rod((x + side * sx / 2, y - sy / 2, z + .9), (x + side * sx / 2, y + sy / 2, z + .9), .06, iron, 5)
    for i in range(int(sx / 1.1) + 1): rod((x - sx / 2 + i * 1.1, y - sy / 2, z), (x - sx / 2 + i * 1.1, y - sy / 2, z + .9), .05, iron, 4)
    for i in range(int(sy / 1.1) + 1):
        for side in (-1, 1): rod((x + side * sx / 2, y - sy / 2 + i * 1.1, z), (x + side * sx / 2, y - sy / 2 + i * 1.1, z + .9), .05, iron, 4)

def detail(x, y, z, sx, sy, sz, lights):
    """Plates, vents, ribs and windows on the faces the camera can see."""
    front = y - sy / 2
    inner = x - math.copysign(sx / 2, x)
    out = -math.copysign(1, x)
    for _ in range(int(sx * sz / 5) + 1):
        w, h = rng.uniform(.6, sx * .4 + .6), rng.uniform(.3, min(2.2, sz * .7))
        w = min(w, sx * .9)
        px, pz = x + rng.uniform(-(sx - w) / 2, (sx - w) / 2), z + rng.uniform(0, max(.01, sz - h))
        box(px, front - .08, pz, w, .16 + rng.random() * .2, h, rng.choice((rust, brick, iron, rust)))
    for _ in range(int(sy * sz / 6) + 1):
        d, h = min(rng.uniform(.6, sy * .5 + .6), sy * .9), rng.uniform(.3, min(2.2, sz * .7))
        box(inner + out * .1, y + rng.uniform(-(sy - d) / 2, (sy - d) / 2), z + rng.uniform(0, max(.01, sz - h)), .2 + rng.random() * .25, d, h, rng.choice((rust, brick, iron)))
    for k in range(int(sx / 1.6)):
        if rng.random() < .45: box(x - sx / 2 + .8 + k * 1.6, front - .28, z, .28, .4, sz, iron)
    if lights and sz > 1.4:
        lz = z + sz * rng.uniform(.35, .65)
        if rng.random() < .55:
            box(inner + out * .42, y, lz - .1, .1, sy * .62, .75, iron)
            for k in range(int(sy * .6 / .85)): box(inner + out * .5, y - sy * .28 + k * .85, lz, .06, .6, .5, glow)
        else:
            box(x, front - .42, lz - .1, sx * .55, .1, .6, iron)
            for k in range(int(sx * .5 / .7)): box(x - sx * .24 + k * .7, front - .5, lz, .45, .06, .36, glow if rng.random() < .8 else lamp)

def tower(x, y, base, floors, depth, lean=0.0, lights=.5, legs=False, top=True):
    """A stack of uneven decks."""
    z = 0.0
    if legs:
        h = 6.5
        for sx_ in (-1, 1):
            for sy_ in (-1, 1):
                box(x + sx_ * base * .32, y + sy_ * depth * .3, 0, 1.3, 1.3, h, iron, taper=.8)
                box(x + sx_ * base * .32, y + sy_ * depth * .3, 0, 2.1, 2.1, .9, rust, taper=.8)
                box(x + sx_ * base * .32, y + sy_ * depth * .3, h - 1.2, 2.0, 2.0, 1.2, rust, taper=1.2)
        z = h
    cx = x
    for i in range(floors):
        sz = rng.uniform(2.2, 4.4)
        k = 1 - .45 * i / floors
        sx, sy = base * k * rng.uniform(.72, 1.05), depth * k * rng.uniform(.75, 1.05)
        cx += lean * rng.uniform(.4, 1.4)
        box(cx, y, z, sx, sy, sz, rng.choice((rust, brick, rust)), taper=rng.choice((1.0, 1.0, .9)))
        detail(cx, y, z, sx, sy, sz, rng.random() < lights)
        z += sz
        if rng.random() < .7:
            ex, ey = sx + rng.uniform(1.0, 3.2), sy + rng.uniform(.8, 2.2)
            box(cx, y, z, ex, ey, .55, brick)
            box(cx, y, z - .45, ex * .86, ey * .86, .45, iron, taper=1.14)
            z += .55
            if rng.random() < .6: rail(cx, y, z, ex - .2, ey - .2)
        else:
            box(cx, y, z, sx * .7, sy * .7, .6, iron); z += .6
    if top:
        box(cx, y, z, base * .28, depth * .3, 1.8, iron, taper=.7)
        antennas(cx, y, z + 1.0, base * .24, 6, 7.5)
    return z

def stairs(x, y, rise, run, width, side):
    for i in range(12):
        box(x + side * i * run / 12, y, 0, run / 12 + .05, width, rise * (i + 1) / 12, iron)
    rod((x, y - width / 2, 1.1), (x + side * run, y - width / 2, rise + 1.1), .09, rust, 5)

def pipe(points, r):
    for a, b in zip(points, points[1:]):
        rod(a, b, r, rust, 14)
        d = (Vector(b) - Vector(a)).normalized()
        for p in (Vector(a) + d * .2, Vector(b) - d * .7): rod(p, p + d * .5, r * 1.25, iron, 14)

# ---- the city --------------------------------------------------------------------------------
# Left: a near gantry, then taller blocks behind.
tower(-23, 40, 11, 6, 9, lights=.5, legs=True)
tower(-31, 33, 9, 7, 8, lights=.3)
tower(-24, 62, 9, 8, 9, lights=.5)
box(-14.5, 40, 6.6, 9, 4.5, 1.5, brick); box(-14.5, 40, 5.9, 8.4, 3.8, .7, iron); rail(-14.5, 40, 8.1, 9, 4.3)
detail(-14.5, 40, 6.6, 9, 4.5, 1.5, True)
rod((-10.6, 38.2, 0), (-10.6, 38.2, 6), .35, iron); rod((-10.6, 41.8, 0), (-10.6, 41.8, 6), .35, iron)
stairs(-14, 36, 4.0, -6.5, 2.6, 1)
# Right: the biggest block, with a great pipe and a deck over the sand.
tower(24, 44, 12, 7, 10, lights=.6)
tower(29, 33, 9, 5, 9, lights=.35)
tower(20, 66, 8, 7, 8, lights=.5)
box(19, 35, 7.2, 13, 5, 2.0, brick); box(19, 35, 6.3, 12, 4.2, .9, iron); rail(19, 35, 9.2, 13, 4.8)
detail(19, 35, 7.2, 13, 5, 2.0, False)
for px in (14.5, 22): box(px, 35, 0, 1.4, 2.4, 6.3, iron, taper=.8); box(px, 35, 5.2, 2.2, 3.2, 1.1, rust, taper=1.2)
pipe([(27.5, 27, 40), (27.5, 27, 17), (24.8, 27, 14.5), (24.8, 27, 8)], .85)
stairs(12.5, 42, 3.6, 6, 2.6, 1)
# The middle: a tall spire well back, with smaller towers about it.
def spire(x, y, s):
    z = 0
    for w, h in ((17, 7), (13, 9), (9, 11), (10.5, 3), (7, 12), (8.5, 2), (5, 10), (3.2, 9)):
        box(x, y, z, w * s, w * s * .7, h * s, rust, taper=.9)
        for k in (-1, 1): box(x + k * w * s * .5, y - 1, z, w * s * .12, w * s * .2, h * s * 1.25, brick, taper=.5)
        for i in range(int(h / 2.6)):
            box(x, y - w * s * .37, z + (i * 2.6 + 1) * s, w * s * 1.08, .5, .45 * s, iron)
            if rng.random() < .5: box(x + rng.uniform(-.25, .25) * w * s, y - w * s * .4, z + (i * 2.6 + 2) * s, .5 * s, .2, 1.1 * s, glow)
        z += h * s
    box(x, y, z, 1.6 * s, 1.6 * s, 9 * s, iron, taper=.15)
    antennas(x, y, z - 6 * s, 2.5 * s, 8, 15 * s, .18)
spire(27, 190, 1.35)
for x, y, s in ((3, 230, .7), (45, 225, .6), (-20, 260, .75), (44, 250, .8)): spire(x, y, s)
# Far ruins and mesas, nearly lost in the haze.
for _ in range(46):
    x, y = rng.uniform(-230, 260), rng.uniform(300, 430)
    h = rng.uniform(8, 55) if abs(x - 40) > 28 else rng.uniform(4, 16)
    w = rng.uniform(5, 14)
    box(x, y, 0, w, w, h * .6, rock, taper=.75); box(x + w * .1, y, h * .6, w * .5, w * .5, h * .4, rock, taper=.5)

# A downed starfighter: long nose dug into the sand, engines in the air. Its own +X is forwards.
plate_ = toon("plate", "4c3044", "96707a", "ffd2a0", haze=.3)
trim = toon("trim", "5a1420", "a82a24", "ee5a30", haze=.5)
dark = toon("dark", "1e0c18", "3a1a2a", "6a3040", haze=.5)

def solid(sections, m):
    """Skins a row of cross-sections, each a list of the same number of points."""
    n = len(sections[0]); v = [p for s_ in sections for p in s_]
    f = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(len(sections) - 1) for i in range(n)]
    f += [tuple(range(n))[::-1], tuple(range((len(sections) - 1) * n, len(sections) * n))]
    ob = mesh("s", v, f, m)
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
    return ob

def hexagon(x, w, h, z=0.0):
    return [(x, -w, z), (x, -w * .55, z + h), (x, w * .55, z + h), (x, w, z), (x, w * .6, z - h * .65), (x, -w * .6, z - h * .65)]

def slab(outline, z, thick, m, rise=0.0):
    """A wing or fin from its outline seen from above; rise lifts the points that are far out."""
    low = [(x, y, z + abs(y) * rise) for x, y in outline]
    return solid([low, [(x, y, h + thick) for x, y, h in low]], m)

def hold(x, w, top, bottom=-2.6):
    """A cross-section of the cargo hull: flat sides, bevelled shoulders."""
    return [(x, -w, bottom), (x, -w, top - 1.1), (x, -w * .62, top), (x, w * .62, top), (x, w, top - 1.1), (x, w, bottom)]

def transport(at, yaw, pitch, roll):
    """A heavy freight ship. Its own +X is forwards; whatever ends up under the sand is lost."""
    before = set(scene.collection.objects)
    solid([hold(-8.5, 3.0, 2.5), hold(-7, 3.4, 3.0), hold(5.5, 3.4, 3.0), hold(7, 2.7, 2.4)], plate_)
    # A neck, then the blunt cockpit block with its windows.
    solid([hold(7, 2.0, 1.6), hold(8.6, 2.0, 1.6)], dark)
    solid([hold(8.6, 2.6, 2.3), hold(10.6, 2.6, 2.3), hold(12.6, 1.7, .9)], plate_)
    for side in (-1, 1):
        for k in range(3): box(9.0 + k * .7, side * 2.62, .55, .5, .08, .5, glow)
    solid([[(10.95, -1.5, 2.12), (10.95, 1.5, 2.12), (12.1, 1.15, 1.35), (12.1, -1.15, 1.35)],
           [(11.05, -1.5, 2.22), (11.05, 1.5, 2.22), (12.2, 1.15, 1.45), (12.2, -1.15, 1.45)]], dark)
    # Freight containers clamped along the back, one torn loose.
    for x, m in ((-5.2, trim), (-1.9, plate_), (1.4, trim)):
        box(x, 0, 3.0, 3.0, 4.4, 1.25, m)
        for k in (-1.0, 0, 1.0): box(x + k, 0, 3.0, .18, 4.55, 1.35, dark)
    box(4.5, 0, 3.0, 1.8, 2.6, .6, dark)
    rod((4.5, 1.0, 3.6), (4.2, 1.6, 6.4), .09, dark, 6); box(4.2, 1.6, 6.1, .9, .2, .3, dark)
    for side in (-1, 1):
        # Ribs, a red stripe and portholes down each flank.
        for k in range(6): box(-6.4 + k * 2.4, side * 3.45, -2.6, .42, .3, 4.5, dark)
        box(-.7, side * 3.43, .55, 13.4, .12, .7, trim)
        for k in range(5):
            if k != 2: box(-5.2 + k * 2.4, side * 3.45, 1.45, .8, .1, .38, glow if k != 3 else lamp)
        # Stubby wing roots carrying the lift engines.
        solid([[(-7.6, side * 3.3, .2), (-3.0, side * 3.3, .2), (-4.2, side * 5.0, .2), (-7.6, side * 5.0, .2)],
               [(-7.6, side * 3.3, .9), (-3.0, side * 3.3, .9), (-4.2, side * 5.0, .9), (-7.6, side * 5.0, .9)]], plate_)
        e = side * 5.9
        rod((-9.2, e, .55), (-3.6, e, .55), 1.35, plate_, 16)
        rod((-3.6, e, .55), (-2.8, e, .55), 1.05, dark, 16)
        for x in (-8.7, -6.2, -4.2): rod((x, e, .55), (x + .5, e, .55), 1.5, trim, 16)
        rod((-9.9, e, .55), (-9.2, e, .55), 1.15, dark, 16)
    # Main drives across the stern and a tall tail.
    for y in (-1.6, 1.6):
        rod((-9.5, y, .9), (-8.4, y, .9), 1.25, dark, 16); rod((-9.56, y, .9), (-9.5, y, .9), .75, glow, 16)
    solid([[(-8.4, -.2, 3.0), (-5.6, -.2, 3.0), (-5.6, .2, 3.0), (-8.4, .2, 3.0)],
           [(-9.4, -.15, 6.4), (-8.0, -.15, 6.4), (-8.0, .15, 6.4), (-9.4, .15, 6.4)]], trim)
    place = Matrix.Translation(Vector(at)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(pitch, 4, "Y") @ Matrix.Rotation(roll, 4, "X") @ Matrix.Scale(1.3, 4)
    for ob in set(scene.collection.objects) - before:
        ob.data.transform(place @ ob.matrix_basis); ob.matrix_basis.identity()
    return place

def drift(x, y, rx, ry, h, turn=0.0):
    """Sand heaped against whatever lies in it."""
    n, rings = 32, 7
    c, s_ = math.cos(turn), math.sin(turn)
    v = []
    for k in range(rings):
        f = 1 - k / rings
        for i in range(n):
            a = i * math.tau / n
            wob = 1 + .14 * math.sin(a * 3 + x) + .08 * math.sin(a * 7 + y)
            px, py = math.cos(a) * rx * f * wob, math.sin(a) * ry * f * wob
            v.append((x + px * c - py * s_, y + px * s_ + py * c, -.1 + h * (1 - f * f)))
    v.append((x, y, h - .1))
    faces = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(rings - 1) for i in range(n)]
    faces += [((rings - 1) * n + i, (rings - 1) * n + (i + 1) % n, rings * n) for i in range(n)]
    mesh("drift", v, faces, dune)

place = transport((3.6, 57, .15), math.radians(22), math.radians(2), math.radians(11))
def on_ship(x, y): p = place @ Vector((x, y, 0)); return p.x, p.y
drift(*on_ship(13.8, -3.4), 4.6, 3.0, 1.15, .45)
drift(*on_ship(6.0, -4.6), 7.0, 3.2, 1.75, .42)
drift(*on_ship(-.5, -4.6), 6.5, 3.0, 1.55, .4)
drift(*on_ship(-8.0, -7.4), 6.0, 3.2, 1.35, .6)
drift(*on_ship(-4.0, -6.0), 5.0, 2.6, 1.0, .5)
# Wreckage thrown off as it came down.
for x, y, sx_, t in ((-8, 49, 1.7, .6), (10.5, 52, 1.3, -.5), (-5, 44, .8, 1.3), (8, 61, 1.0, .2), (12, 46, .6, .9)):
    box(x, y, -.1, sx_, sx_ * .6, .3, plate_, taper=.7, turn=t)
    box(x + .2, y, .15, sx_ * .5, sx_ * .25, .25, trim, turn=t + .4)

# ---- the ground --------------------------------------------------------------------------------
def height(x, y):
    flat = max(0.0, min(1.0, (abs(x - 2) - 10) / 30))
    far = max(0.0, min(1.0, (y - 80) / 90))
    d = max(flat, far)
    return d * (2.2 * math.sin(x * .07 + y * .021) ** 2 + 3.0 * math.sin(y * .033 - x * .018) ** 4)
ys = [2 + 1.035 ** i * 3 - 3 for i in range(150)]
ys = [y for y in ys if y < 520]
nx = 300
verts = [(-280 + 560 * i / nx, y, height(-280 + 560 * i / nx, y)) for y in ys for i in range(nx + 1)]
faces = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(len(ys) - 1) for i in range(nx)]
ground = mesh("ground", verts, faces, dune)
def patch(points, m, z=.03): mesh("p", [(x, y, height(x, y) + z) for x, y in points], [tuple(range(len(points)))], m)
# Long shadows thrown in from the sides.
patch([(-60, 3), (-4.5, 3), (-2.5, 13), (-7, 19), (-3.5, 26), (-8, 33), (-12, 52), (-60, 60)], shade)
patch([(60, 3), (13, 3), (15, 14), (9.5, 24), (12, 34), (9, 40), (16, 56), (60, 60)], sand, z=.025)
patch([(60, 20), (17, 22), (12.5, 31), (18, 36), (14, 48), (60, 55)], shade)
patch([(-11, 34), (-7.5, 33), (-2.5, 47), (-5.5, 50.5)], shade, z=.05)
patch([(-13, 38), (-11.5, 37.5), (-7, 48), (-8, 49)], shade, z=.05)
for _ in range(110):
    y = rng.uniform(9, 60); x = rng.uniform(-y * .7, y * .7)
    s = rng.uniform(.08, .5) * (1.8 if abs(x) > 9 else 1)
    box(x, y, -.05, s * 2, s * 1.4, s * rng.uniform(.5, 1.1), rock, taper=rng.uniform(.25, .6), turn=rng.random() * 3)
    patch([(x + s, y - s * .5), (x + s * 3.6, y - s * 1.3), (x + s * 3.0, y - s * .1)], shade, z=.04)
for _ in range(46):
    y = rng.uniform(9, 46); x = rng.uniform(-y * .65, y * .65)
    for k in range(14):
        a = rng.uniform(-1.2, 1.2); h = rng.uniform(.25, .75)
        rod((x, y, 0), (x + math.sin(a) * h, y + rng.uniform(-.2, .2), math.cos(a) * h), .022, scrub, 3)
# Broken slabs and a fallen mast in the foreground.
for x, y, s, t in ((-8.5, 17, 2.6, .5), (10.5, 16, 3.0, -.4), (8, 23, 1.6, 1.1), (-6.5, 29, 1.8, -.8)):
    box(x, y, -.3, s, s * .7, s * .42, iron, taper=.7, turn=t); box(x + .2, y, s * .42 - .3, s * .6, s * .4, .18, rust, turn=t + .2)
rod((5, 14, .1), (14, 19, 1.4), .14, iron); rod((7.5, 15.4, .4), (7.2, 16.6, 1.9), .08, iron, 5)

# Sand is all one surface to the ink: no lines where a drift meets the flat.
_, em_, _, mask_ = next(entry for entry in MATS if entry[0] == dune)
flat_ = dune.node_tree.nodes.new("ShaderNodeCombineXYZ")
for i, value in enumerate((.4, .4, .75)): flat_.inputs[i].default_value = value
MATS[next(i for i, entry in enumerate(MATS) if entry[0] == dune)] = (dune, em_, MATS[[e[0] for e in MATS].index(dune)][2], flat_.outputs[0])

# ---- render ------------------------------------------------------------------------------------
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
cam.location = (0, 0, EYE); cam.rotation_euler = (math.radians(90), 0, 0)
cam.data.lens, cam.data.sensor_width, cam.data.shift_y, cam.data.clip_end = LENS, 36, SHIFT, 1500
r = scene.render
r.engine = "CYCLES"; scene.cycles.samples = 4; scene.cycles.use_denoising = False; scene.cycles.filter_width = 1.0
scene.cycles.max_bounces = 0
r.resolution_x, r.resolution_y, r.resolution_percentage, r.film_transparent = W, H, 100, True
r.image_settings.file_format = "PNG"; r.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"

def shoot(path):
    r.filepath = path; bpy.ops.render.render(write_still=True)
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
colour = shoot("/tmp/backdrop_colour.png")
for m, em, _, mask in MATS: m.node_tree.links.new(mask, em.inputs[0])
scene.view_settings.view_transform = "Raw"
mask = shoot("/tmp/backdrop_mask.png")

# ---- sky, ink and light ------------------------------------------------------------------------
def rgb(s): return np.array(hexc(s), np.float32)
horizon = int(H / 2 + SHIFT * W)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
stops = [(0, "4a2a55"), (.16, "9a2f45"), (.36, "e14a35"), (.60, "ff7a3c"), (.82, "ffb057"), (1.0, "ffd98a")]
t = np.clip(yy / horizon, 0, 1)
sky = np.stack([np.interp(t, [a for a, _ in stops], [hexc(c)[i] for _, c in stops]) for i in range(3)], -1).astype(np.float32)
sx, sy, sr = W * .485, horizon - H * .19, H * .155
d = np.hypot(xx - sx, yy - sy)
sky += (rgb("ffcf80") - sky) * (np.exp(-np.maximum(d - sr, 0) / (H * .13)) * .75)[..., None]
disc = np.clip(sr - d + .5, 0, 1)
sun = rgb("fff0bd") + (rgb("ffc266") - rgb("fff0bd")) * np.clip((yy - sy) / sr * .5 + .5, 0, 1)[..., None]
sky += (sun - sky) * disc[..., None]

def clouds(base, count, colour_, ys_, lengths, thick, seed, strength):
    cr = random.Random(seed)
    layer = Image.new("L", (W, H), 0); draw = ImageDraw.Draw(layer)
    for _ in range(count):
        cx, cy = cr.uniform(0, W), cr.uniform(*ys_) * horizon
        length, th = cr.uniform(*lengths) * W, cr.uniform(*thick) * H
        for _k in range(5):
            ox, oy, l = cr.uniform(-.3, .3) * length, cr.uniform(-1.6, 1.6) * th, length * cr.uniform(.35, .9)
            draw.polygon([(cx + ox - l / 2, cy + oy), (cx + ox - l * .1, cy + oy - th * cr.uniform(.5, 1)), (cx + ox + l / 2, cy + oy - th * .1), (cx + ox + l * .1, cy + oy + th * .35)], fill=255)
    a = np.asarray(layer).astype(np.float32)[..., None] / 255 * strength
    return base + (rgb(colour_) - base) * a

sky = clouds(sky, 9, "7c2c4e", (.02, .2), (.12, .3), (.006, .016), 3, .75)
sky = clouds(sky, 11, "c93c3a", (.16, .42), (.1, .26), (.004, .012), 5, .7)
sky = clouds(sky, 12, "ffb566", (.3, .6), (.06, .2), (.002, .007), 8, .85)
sky = clouds(sky, 7, "e8603a", (.55, .75), (.08, .2), (.002, .005), 11, .7)
# A few birds, far off.
birds = Image.new("L", (W, H), 0); bd = ImageDraw.Draw(birds); br = random.Random(12)
for _ in range(11):
    bx, by, s = br.uniform(.34, .48) * W, br.uniform(.22, .33) * H, br.uniform(.004, .008) * W
    bd.line([(bx - s, by - s * .35), (bx, by), (bx + s, by - s * .45)], fill=255, width=max(1, W // 1100))
sky += (rgb("6a2236") - sky) * (np.asarray(birds).astype(np.float32) / 255)[..., None]

alpha = colour[..., 3:4]
image = sky * (1 - alpha) + colour[..., :3] * alpha

def steps(a):
    e = np.zeros(a.shape[:2], np.float32)
    dx = np.abs(np.diff(a, axis=1)).max(-1); dy = np.abs(np.diff(a, axis=0)).max(-1)
    e[:, 1:] = np.maximum(e[:, 1:], dx); e[1:, :] = np.maximum(e[1:, :], dy)
    return e
ink = np.clip((np.maximum(steps(mask[..., :3] * mask[..., 3:4]), steps(mask[..., 3:4])) - .045) * 14, 0, 1)
ink = np.asarray(Image.fromarray((ink * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))).astype(np.float32) / 255
# Lines thin out with distance, where the haze has paled the colours.
pale = np.clip((image[..., 1] - .25) / .3, 0, 1)
near = np.clip((yy - horizon) / (H * .1), 0, 1)
ink *= .92 - .55 * pale * (1 - near) - .25 * pale * near
image = image * (1 - ink[..., None]) + image * rgb("3a1420") * ink[..., None]

# Smoke from the broken hull, leaning with the wind.
smoke = Image.new("L", (W, H), 0); sd = ImageDraw.Draw(smoke); sm = random.Random(6)
for k in range(46):
    f = k / 45
    px = W * (.53 + .075 * f ** 1.6) + sm.uniform(-1, 1) * W * .004
    py = horizon - H * (.01 + .33 * f) + sm.uniform(-1, 1) * H * .006
    rad = H * (.008 + .028 * f) * sm.uniform(.7, 1.15)
    sd.ellipse([px - rad * 1.2, py - rad, px + rad * 1.2, py + rad], fill=int(235 * (1 - f) ** .7))
a = np.asarray(smoke.filter(ImageFilter.GaussianBlur(H / 700))).astype(np.float32)[..., None] / 255 * .7
image = image * (1 - a) + rgb("5a2636") * a

# Ripples in the sand, then the glow of the dusk over everything near the horizon.
ripple = Image.new("L", (W, H), 0); rd = ImageDraw.Draw(ripple); rr_ = random.Random(21)
for _ in range(520):
    f = rr_.random() ** 1.6
    y = horizon + 6 + f * (H - horizon - 8); x = rr_.uniform(0, W); l = (8 + 90 * f) * W / 2560
    rd.line([(x - l, y), (x - l * .3, y - 2 * f - 1), (x + l * .4, y), (x + l, y - 1)], fill=255, width=max(1, int(1 + 2 * f)))
sandy = (np.abs(colour[..., 0] - hexc("ff9a45")[0]) < .06) & (np.abs(colour[..., 1] - hexc("ff9a45")[1]) < .09)
a = np.asarray(ripple).astype(np.float32) / 255 * sandy * .45
image = image * (1 - a[..., None]) + rgb("c9502a") * a[..., None]
# The sand darkens towards the viewer.
image *= 1 - .22 * (np.clip((yy - horizon) / (H - horizon), 0, 1) ** 1.5)[..., None] * alpha
band = np.exp(-((yy - horizon) / (H * .09)) ** 2) * np.exp(-((xx - sx) / (W * .3)) ** 2)
image += (rgb("ffc070") - image) * (band * .34)[..., None]
grain = np.random.default_rng(4).normal(0, .012, (H, W, 1)).astype(np.float32)
vignette = 1 - .34 * np.clip(np.hypot((xx - W / 2) / (W * .62), (yy - H / 2) / (H * .72)) - .55, 0, 1)[..., None]
image = np.clip(image * vignette + grain, 0, 1)
Image.fromarray((image * 255).astype(np.uint8)).resize(FINAL, Image.LANCZOS).save("/tmp/backdrop.png" if DRAFT else OUT, quality=93)
