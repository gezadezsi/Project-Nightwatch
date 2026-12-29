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

def toon(name, dark, mid, lit, haze=1.0, flat=False, sun=None):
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
    if sun:
        v = Vector(sun).normalized()
        light = math_("ADD", math_("ADD", math_("MULTIPLY", nor.outputs["X"], v.x), math_("MULTIPLY", nor.outputs["Y"], v.y)), math_("MULTIPLY", nor.outputs["Z"], v.z))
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

# A heavy armoured freighter, broken in the fall. Its own +X is forwards.
SUN = (-.25, -.55, .8)
plate_ = toon("plate", "342a3e", "6a6272", "bcaaa6", haze=.2, sun=SUN)
pale = toon("pale", "463a4c", "857a86", "e2c4ae", haze=.2, sun=SUN)
gun = toon("gun", "1a1220", "2e2434", "5c4856", haze=.2, sun=SUN)
trim = toon("trim", "521620", "952a24", "dc5630", haze=.25, sun=SUN)
hazard = toon("hazard", "a85a14", "e08a1c", "ffc040", haze=.25, sun=SUN)
char = toon("char", "150a12", "1c0e16", "28141c", haze=.15, flat=True)
glass = toon("glass", "1c5a70", "2e8ea0", "8ee8e0", haze=.15, sun=SUN)
fire = toon("fire", "ff7a18", "ff7a18", "ff7a18", haze=0, flat=True)
flame = toon("flame", "ffd24a", "ffd24a", "ffd24a", haze=0, flat=True)

def solid(sections, m):
    """Skins a row of cross-sections, each a list of the same number of points."""
    n = len(sections[0]); v = [p for s_ in sections for p in s_]
    f = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(len(sections) - 1) for i in range(n)]
    f += [tuple(range(n))[::-1], tuple(range((len(sections) - 1) * n, len(sections) * n))]
    ob = mesh("s", v, f, m)
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
    return ob

def oct_(x, w, top, bottom=-2.2, y=0.0):
    """An armoured cross-section: flat deck, bevelled shoulders, a belt along the side."""
    return [(x, y - w * .72, bottom), (x, y - w, bottom + .9), (x, y - w, top - .9), (x, y - w * .66, top),
            (x, y + w * .66, top), (x, y + w, top - .9), (x, y + w, bottom + .9), (x, y + w * .72, bottom)]

def quad(points, m): return mesh("q", points, [tuple(range(len(points)))], m)

def greeble(x0, x1, half, z, n, big=1.0):
    """Hatches, vents and armour plates on a deck."""
    for _ in range(n):
        sx_, sy_ = rng.uniform(.35, 1.4) * big, rng.uniform(.25, .9) * big
        x, y = rng.uniform(x0 + sx_ / 2, x1 - sx_ / 2), rng.uniform(-half + sy_ / 2, half - sy_ / 2)
        box(x, y, z, sx_, sy_, rng.uniform(.06, .22), rng.choice((pale, plate_, plate_, gun)))
        if rng.random() < .25:
            for k in range(4): box(x - sx_ * .3 + k * sx_ * .2, y, z + .2, sx_ * .08, sy_ * .7, .06, gun)

def scorch(x, y, z, r, m=None):
    n = 13
    quad([(x + math.cos(i * math.tau / n) * r * (1.0 if i % 2 else rng.uniform(.35, .65)) * 1.4,
           y + math.sin(i * math.tau / n) * r * (1.0 if i % 2 else rng.uniform(.35, .65)), z + rng.uniform(0, .01)) for i in range(n)], m or char)

def breach(x, z, y, rx, rz):
    """A hole torn in a flank: a black gap, bare frames, curled plate and fire inside."""
    n = 15
    edge = [(x + math.cos(i * math.tau / n) * rx * (rng.uniform(.95, 1.3) if i % 2 else rng.uniform(.55, .85)),
             z + math.sin(i * math.tau / n) * rz * (rng.uniform(.95, 1.3) if i % 2 else rng.uniform(.55, .85))) for i in range(n)]
    quad([(px, y, pz) for px, pz in edge], char)
    for k in range(-2, 3): rod((x + k * rx * .34, y - .05, z - rz * .7), (x + k * rx * .3 + rng.uniform(-.2, .2), y - .05, z + rz * .7), .09, gun, 5)
    rod((x - rx * .8, y - .08, z + rz * .15), (x + rx * .7, y - .08, z - rz * .1), .08, gun, 5)
    for i in range(0, n, 2):
        px, pz = edge[i]; qx, qz = edge[(i + 1) % n]
        quad([(px, y - .03, pz), (qx, y - .03, qz), ((px + qx) / 2 + (px - x) * .25, y - rng.uniform(.4, 1.0), (pz + qz) / 2 + (pz - z) * .25)], rng.choice((plate_, pale, gun)))
    for k in range(3):
        fx = x + rng.uniform(-rx, rx) * .5; fz = z - rz * .65
        for m, h, w, d in ((fire, rz * rng.uniform(.8, 1.5), .5, .12), (flame, rz * rng.uniform(.4, .7), .24, .16)):
            quad([(fx - w, y - d, fz), (fx + w, y - d, fz), (fx + w * .3, y - d, fz + h * .5), (fx + rng.uniform(-.3, .3), y - d, fz + h), (fx - w * .5, y - d, fz + h * .45)], m)
    for k in range(4):
        cx_ = x + rng.uniform(-rx, rx) * .8; top_ = z + rz * .8
        mid_ = (cx_ + rng.uniform(-.3, .3), y - .7, top_ - rng.uniform(.7, 1.3))
        rod((cx_, y, top_), mid_, .04, gun, 4); rod(mid_, (mid_[0] + rng.uniform(-.4, .4), y - .8, mid_[2] - rng.uniform(.5, 1.0)), .04, gun, 4)

def placed(parts, place):
    for ob in parts: ob.data.transform(place @ ob.matrix_basis); ob.matrix_basis.identity()

def built(make, place):
    before = set(scene.collection.objects); make()
    placed(set(scene.collection.objects) - before, place)

def hull_():
    # stern block, waist, fore hull, prow
    solid([oct_(-10, 3.3, 2.6), oct_(-9, 3.9, 3.0), oct_(-3.6, 3.9, 3.0), oct_(-2.4, 2.8, 2.5)], plate_)
    solid([oct_(-2.4, 2.1, 1.9, -1.8), oct_(3.0, 2.1, 1.9, -1.8)], gun)
    solid([oct_(-2.2, 1.1, 2.35, 1.0), oct_(3.4, 1.1, 2.35, 1.0)], pale)
    solid([oct_(3.0, 2.8, 2.3), oct_(4.2, 3.5, 2.55), oct_(8.6, 3.2, 2.35), oct_(9.6, 2.7, 2.15)], pale)
    solid([oct_(9.6, 2.7, 2.15), oct_(13.0, 1.7, .7, -1.4), oct_(14.4, .9, -.1, -1.0)], plate_)
    # cockpit: framed panes on the slope of the prow, two of them smashed
    slope = lambda x: 2.15 - (x - 9.6) * (1.45 / 3.4)
    for i, (x0, x1) in enumerate(((10.0, 11.1), (11.35, 12.45))):
        for j, y in enumerate((-.95, 0, .95)):
            broken = (i, j) in ((0, 0), (1, 2))
            quad([(x0, y - .4, slope(x0) + .04), (x0, y + .4, slope(x0) + .04), (x1, y + .32, slope(x1) + .04), (x1, y - .32, slope(x1) + .04)], char if broken else glass)
            if (i, j) == (1, 0):
                for dx, dy in ((.5, .3), (-.3, .32), (.2, -.3), (-.45, -.15)):
                    rod((x0 + .55, y, slope(x0 + .55) + .07), (x0 + .55 + dx, y + dy, slope(x0 + .55 + dx) + .07), .025, flame, 3)
    # flank armour, the belt of red lamps, portholes
    for side in (-1, 1):
        for x in (-8.6, -6.9, -5.2): box(x, side * 3.93, -.9, 1.45, .14, 2.4, pale if side < 0 else plate_)
        for x in (4.6, 6.0, 7.4): box(x, side * 3.42, -.7, 1.2, .18, 1.5, plate_)
        for k in range(9): box(4.4 + k * .52, side * 3.38, 1.1, .28, .08, .2, glow if k % 4 else gun)
        for k in range(8): box(-8.8 + k * .75, side * 3.95, 1.75, .36, .08, .22, lamp if k in (1, 5) else gun)
        box(-6.2, side * 3.96, 1.5, 5.6, .06, .14, trim)
        # cheek sponsons beside the cockpit, a long gun under each
        solid([oct_(6.2, .75, .7, -1.6, side * 3.7), oct_(9.8, .8, .8, -1.5, side * 3.4), oct_(11.2, .35, .2, -1.0, side * 2.9)], plate_)
        box(8.0, side * 3.9, .8, 1.4, .9, .35, pale)
        rod((9.5, side * 3.55, -.55), (14.2, side * 3.0, -.55), .22, gun, 10); rod((14.2, side * 3.0, -.55), (15.4, side * 2.86, -.55), .1, gun, 8)
    # superstructure aft, turrets, and a mast
    solid([oct_(-9.2, 1.7, 4.3, 3.0), oct_(-6.0, 2.2, 4.6, 3.0), oct_(-4.2, 1.6, 3.9, 3.0)], gun)
    greeble(-8.8, -6.0, 1.3, 4.45, 16, .8)
    greeble(-5.8, -3.0, 3.0, 3.0, 26)
    greeble(4.2, 8.8, 2.0, 2.45, 26)
    greeble(-2.0, 3.0, .7, 2.36, 9, .7)
    for x, y, z in ((-3.4, -2.2, 3.0), (-3.4, 2.2, 3.0), (7.6, -.2, 2.45)):
        box(x, y, z, 1.3, 1.1, .45, plate_); box(x - .1, y, z + .45, .9, .8, .4, gun)
        for dy in (-.24, .24): rod((x, y + dy, z + .68), (x + 1.7, y + dy, z + .72), .11, gun, 8)
    rod((-5.0, .9, 4.4), (-5.6, 1.6, 6.6), .07, gun, 6); rod((-5.6, 1.6, 6.6), (-4.7, 1.9, 6.1), .06, gun, 5)
    # two engine blocks each side of the stern, burnt nozzles, finned shrouds
    for side in (-1, 1):
        for y, z, top in ((side * 2.2, .9, 3.6), (side * 4.9, -.4, 2.0)):
            solid([oct_(-13.0, 1.15, top, z - 1.3, y), oct_(-11.6, 1.35, top + .15, z - 1.4, y), oct_(-8.6, 1.2, top - .2, z - 1.3, y)], plate_ if abs(y) > 3 else gun)
            box(-11.0, y, top + .12, 2.0, 1.3, .22, pale)
            for k in range(5): box(-12.5 + k * .3, y, top + .1, .12, 1.5, .18, gun)
            rod((-13.55, y, z), (-13.0, y, z), .82, gun, 14); rod((-13.62, y, z), (-13.55, y, z), .55, char, 14)
    # fins: the far one stands, the near one has snapped
    def fin(side, outline):
        solid([[(x, side * (3.3 + z * .28), z) for x, z in outline], [(x, side * (3.5 + z * .28), z) for x, z in outline]], gun)
    fin(1, [(-12.6, 3.0), (-9.6, 3.0), (-11.4, 6.6), (-13.4, 6.6)])
    fin(-1, [(-12.6, 3.0), (-9.6, 3.0), (-10.4, 4.5), (-11.1, 4.0), (-11.4, 4.8), (-12.2, 4.1), (-12.9, 4.4)])
    rod((-12.2, -3.45, 4.2), (-12.0, -4.6, 3.0), .05, gun, 4)
    # wounds
    breach(.6, .35, -2.3, 2.5, 1.7)
    breach(-6.3, .5, -4.12, 1.6, 1.15)
    breach(6.4, .35, -3.75, 1.15, .95)
    for x, y, z, r in ((5.6, -1.2, 2.72, .95), (-4.6, -1.6, 3.26, 1.1), (.4, -.4, 2.42, .7), (8.6, .9, 2.66, .6), (-11.2, -2.3, 3.98, .8), (-7.4, .6, 4.72, .7)):
        scorch(x, y, z, r)
    for x0, x1, z in ((3.6, 5.6, .9), (8.0, 9.4, -.4), (-9.4, -7.8, -.6)):
        # gouges raked along the plating
        y = -4.15 if x0 < 0 else -3.55
        for k in range(3): quad([(x0 + k * .25, y, z - k * .28), (x1 + k * .25, y, z + .35 - k * .28), (x1 + k * .25, y, z + .25 - k * .28)], char)

def pod_(side):
    """An outrigger hold with a raked nose and warning stripes."""
    y = side * 6.3
    solid([oct_(-4.8, 1.0, .9, -1.2, y), oct_(-3.8, 1.35, 1.2, -1.4, y), oct_(2.4, 1.35, 1.1, -1.4, y), oct_(4.8, .75, .25, -.9, y)], gun)
    box(-.8, y, 1.18, 4.6, 1.5, .16, plate_); greeble_y = [(-2.4, .3), (-.9, -.35), (.6, .25)]
    for x, dy in greeble_y: box(x, y + dy, 1.32, 1.0, .65, .14, pale)
    for k in range(3):
        x = 2.2 + k * .55
        quad([(x, y - .85, 1.2), (x + .28, y - .85, 1.2), (x + 1.0, y + .85, 1.0), (x + .72, y + .85, 1.0)], hazard)
        quad([(x - .2, y - 1.37, -.7), (x + .08, y - 1.37, -.7), (x + .5, y - 1.37, .2), (x + .22, y - 1.37, .2)], hazard)
    for k in range(6): box(-3.4 + k * .8, y - side * 0 - 1.36, .35, .34, .08, .2, glow if k % 3 == 0 else plate_)
    rod((3.8, y, -.3), (6.4, y, -.3), .13, gun, 8)

SHIP = (Matrix.Translation(Vector((3.2, 49, 1.55))) @ Matrix.Rotation(math.radians(-27), 4, "Z") @ Matrix.Rotation(math.radians(3.5), 4, "Y")
        @ Matrix.Rotation(math.radians(19), 4, "X") @ Matrix.Scale(1.12, 4))
built(hull_, SHIP)
def far_pod():
    pod_(1)
    for x in (-2.8, 1.2): box(x, 4.6, -.2, 1.2, 2.2, .7, gun)
built(far_pod, SHIP)
# the near hold has been torn away and lies ahead of its stumps
def stumps():
    for x in (-2.8, 1.2):
        box(x, -2.9, -.2, 1.2, 1.5, .7, gun)
        for k in range(4):
            px = x + rng.uniform(-.5, .5)
            rod((px, -3.6, rng.uniform(-.1, .4)), (px + rng.uniform(-.4, .4), -4.6, rng.uniform(-.9, .2)), .06, rng.choice((gun, plate_)), 4)
built(stumps, SHIP)
def loose_pod():
    pod_(0)
    scorch(-2.2, 0, 1.45, .8)
    for k in range(5): quad([(-4.8, -1 + k * .45, .9), (-4.8, -.55 + k * .45, .9), (-5.4 - rng.random(), -.8 + k * .45, .4 + rng.random())], plate_)
built(loose_pod, Matrix.Translation(Vector((7.0, 28.5, -.05))) @ Matrix.Rotation(math.radians(-8), 4, "Z") @ Matrix.Rotation(math.radians(-6), 4, "Y") @ Matrix.Rotation(math.radians(19), 4, "X") @ Matrix.Scale(.62, 4))
# the broken tip of the fin, stuck in the sand
solid([[(-9.6, 44.0, -.3), (-7.9, 44.3, -.3), (-8.9, 44.2, 2.3), (-9.5, 44.1, 2.0)],
       [(-9.6, 44.25, -.3), (-7.9, 44.55, -.3), (-8.9, 44.45, 2.3), (-9.5, 44.35, 2.0)]], gun)

def drift(x, y, rx, ry, h, turn=0.0):
    """Sand heaped against whatever lies in it."""
    n, rings = 40, 9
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

def on_ship(x, y): q = SHIP @ Vector((x, y, 0)); return q.x, q.y
drift(*on_ship(12.6, -3.0), 4.6, 2.8, 1.2, -.47)
drift(*on_ship(3.8, -5.6), 3.0, 1.8, .7, -.47)
drift(*on_ship(-9.5, -7.0), 4.6, 2.6, .9, -.4)
drift(7.2, 27.6, 3.0, 1.3, .45, -.15)

# Wreckage thrown off as it came down.
for x, y, sx_, t in ((-8, 49, 1.7, .6), (10.5, 52, 1.3, -.5), (-9, 36, .8, 1.3), (8, 61, 1.0, .2), (12, 46, .6, .9)):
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

# Smoke from the wounds, leaning with the wind.
def on_screen(point):
    k = LENS / 36 * W
    return W / 2 + point[0] / point[1] * k, horizon - (point[2] - EYE) / point[1] * k
smoke = Image.new("L", (W, H), 0); sd = ImageDraw.Draw(smoke); sm = random.Random(6)
for source, rise, thick in (((.6, -1.6, 2.4), .36, 1.0), ((-6.3, -3.2, 3.2), .44, 1.25), ((6.4, -2.6, 2.3), .2, .6)):
    px0, py0 = on_screen(SHIP @ Vector(source))
    for k in range(60):
        f = k / 59
        px = px0 + W * .075 * f ** 1.6 + sm.uniform(-1, 1) * W * .004
        py = py0 - H * rise * f + sm.uniform(-1, 1) * H * .006
        rad = H * (.006 + .024 * f) * sm.uniform(.7, 1.15) * thick
        sd.ellipse([px - rad * 1.2, py - rad, px + rad * 1.2, py + rad], fill=int(235 * (1 - f) ** .7))
a = np.asarray(smoke.filter(ImageFilter.GaussianBlur(H / 700))).astype(np.float32)[..., None] / 255 * .6
image = image * (1 - a) + rgb("3c1a2a") * a
# the fires light the air about them
for source in ((.6, -2.8, -.2), (-6.3, -4.6, 0), (6.4, -4.2, 0)):
    px, py = on_screen(SHIP @ Vector(source))
    image += rgb("ff8a20") * (np.exp(-((xx - px) ** 2 + (yy - py) ** 2) / (H * .03) ** 2) * .28)[..., None]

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
