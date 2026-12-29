"""The battle map's ground pictures, walls, trees, grass and furniture. Writes game/assets/military/.
python3 tools/art/street.py [ground wall table tree ...]"""
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from models import *
from rig import texture, baked_mesh, select
import props

OUT2 = os.path.join(HERE, "..", "..", "game", "assets", "military")
T = 2.0

# ---------------------------------------------------------------- ground pictures that repeat without a seam
# The game blends these by where each kind of ground lies, so any generated map gets paths and ragged edges.
GROUND_METRES = 8.0

def ground():
    import numpy as np
    S = 1024; ppm = S / GROUND_METRES
    rng = np.random.default_rng(3)
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    def noise_(metres):
        g = max(2, int(round(GROUND_METRES / metres)))
        a = rng.random((g, g)).astype(np.float32)
        fx = x / S * g; fy = y / S * g; ix = fx.astype(int) % g; iy = fy.astype(int) % g; jx = (ix + 1) % g; jy = (iy + 1) % g
        u = fx - np.floor(fx); v = fy - np.floor(fy); u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v)
        return a[iy, ix] * (1 - u) * (1 - v) + a[iy, jx] * u * (1 - v) + a[jy, ix] * (1 - u) * v + a[jy, jx] * u * v
    def rgb(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
    def base(h): return np.zeros((S, S, 3), np.float32) + rgb(h)
    def mix(img, colour, a): img += (rgb(colour) - img) * np.clip(a, 0, 1)[..., None]
    def grain(img, mid, small, fine, k=1.0): img += (((fine - .5) * 32 + (small - .5) * 15 + (mid - .5) * 8) * k)[..., None]
    def stroke(img, cx, cy, dx, dy, width, colour, alpha=1.0):
        length = max(2, int(math.hypot(dx, dy))); c = rgb(colour)
        for k in range(length):
            px = int(cx + dx * k / length); py = int(cy + dy * k / length); w = max(1, int(width * (1 - .7 * k / length)))
            ys = np.arange(py, py + w) % S; xs = np.arange(px, px + w) % S
            at = np.ix_(ys, xs); img[at] += (c - img[at]) * alpha
    def scatter(img, count, colours, reach, width, alpha=.85):
        for _ in range(count):
            px, py = rng.integers(0, S, 2)
            stroke(img, px, py, rng.normal(0, reach), rng.normal(0, reach), width, colours[rng.integers(len(colours))], alpha)
    def save(name, img):
        out = bpy.data.images.new(name, S, S, alpha=True)
        a = np.ones((S, S, 4), np.float32); a[..., :3] = np.clip(img, 0, 255) / 255
        out.pixels.foreach_set(a[::-1].ravel())
        out.filepath_raw = os.path.join(OUT2, "ground_" + name + ".jpg"); out.file_format = "JPEG"
        bpy.context.scene.render.image_settings.quality = 90; out.save(); print("ground", name, flush=True)
    mid, small, fine = noise_(1.6), noise_(.4), noise_(.07)

    img = base("56602f")
    mix(img, "77733a", (noise_(2.7) - .5) * 3); mix(img, "3d4a27", (mid - .55) * 3.2); mix(img, "7a7442", (small - .7) * 2.5)
    mix(img, "6b5638", (noise_(1.3) - .66) * 4 + (fine - .5)); grain(img, mid, small, fine)
    for _ in range(5200):
        px, py = rng.integers(0, S, 2)
        stroke(img, px, py, rng.normal(0, 7), -rng.uniform(6, 20), 3, ["6f7e36", "838040", "46542a", "92884e"][rng.integers(4)], .8)
    scatter(img, 260, ["9a6a2c", "7c4a24", "b08a38"], 7, 6); scatter(img, 500, ["b3aa94", "6e685c"], 2, 4)
    save("grass", img)

    img = base("7a6042")
    mix(img, "94795a", (noise_(2.0) - .5) * 3); mix(img, "5a4630", (mid - .55) * 3); grain(img, mid, small, fine, 1.2)
    scatter(img, 1700, ["b3aa94", "6e685c", "a08a64", "3e3224"], 3, 6); scatter(img, 250, ["96904a", "6a5a34"], 9, 3)
    save("soil", img)

    img = base("4a4a48"); grain(img, mid, small, fine, 1.25); mix(img, "535049", (noise_(1.3) - .6) * 2)
    mix(img, "3c3c3c", (noise_(.8) - .7) * 2)
    scatter(img, 1100, ["8d8370", "2e2c28", "6e685c"], 2, 4)
    for _ in range(34):
        px, py = rng.integers(0, S, 2); a = rng.uniform(0, 6.3)
        for _ in range(rng.integers(4, 12)):
            a += rng.normal(0, .7); L = rng.uniform(12, 34)
            stroke(img, px, py, math.cos(a) * L, math.sin(a) * L, 3, "1e1e1c", .7); px += math.cos(a) * L; py += math.sin(a) * L
    save("road", img)

    img = base("77786f"); grain(img, mid, small, fine); mix(img, "5f615a", (noise_(1.6) - .55) * 3); mix(img, "908e83", (noise_(1.0) - .6) * 3)
    gap = ((x % (S / 4)) < 4) | ((y % (S / 4)) < 4); img[gap] *= .72
    scatter(img, 500, ["a39d8c", "4c4a44"], 2, 4)
    save("concrete", img)

    boards = 28; bh = S / boards
    board = np.floor(y / bh).astype(int); shift = rng.integers(0, S, boards)[board]
    ends = ((x + shift) % (S / 3)) < 4; plank = ((x + shift) // (S / 3)).astype(int) % 3
    tone = rng.uniform(-17, 17, (boards, 3))[board, plank]
    img = base("6d4f33"); img += (tone + (fine - .5) * 18 + np.sin(x * 2 * math.pi * 12 / S + small * 9) * 5)[..., None]
    img[((y % bh) < 3) | ends] *= .55
    mix(img, "3c3226", (noise_(1.6) - .58) * 3); mix(img, "6a5e4c", (noise_(.8) - .72) * 2)
    scatter(img, 90, ["2a2016", "8f846a", "5a4028"], 14, 3, .7)
    save("planks", img)

# ---------------------------------------------------------------- pieces
def piece(name, fn, size=512, ao=True):
    setup(64, 64, 8); materials(); R.seed(hash_of(name))
    fn()
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.collection.objects if o.type == "MESH"]
    baked_mesh(objs)
    for o in [o for o in bpy.data.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o)
    select(objs)
    if len(objs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name
    texture(o, size, name, ao=ao, samples=12)
    select([o]); write(os.path.join(OUT2, name + ".glb"), export_attributes=False)
    print(name, flush=True)

def m(name, *colours, scale=3.0, bump=0.0, stops=None):
    return mat(name, list(colours) if len(colours) > 1 else colours[0], scale, .85, bump, stops=stops)

def bricks(length, heights, plaster=True, y=0.0):
    """A wall along x, built brick by brick, up to the given height in each column of bricks."""
    bm_ = [m("br%d" % i, c, shade(c, .7), scale=9) for i, c in enumerate(("8a4632", "9c5a3c", "7a3a2c", "96654a"))]
    mortar = m("mortar", "8f877a", "6f685d", scale=7)
    n = len(heights); col = length / n
    for i, h in enumerate(heights):
        cx = -length / 2 + col * (i + .5)
        box((col, .26, h), (cx, y, h / 2), mortar, bevel=0)
        for k in range(int(h / .14)):
            off = col / 2 if k % 2 else 0
            box((col - .03, .34, .115), (cx + off * (i < n - 1), y, k * .14 + .07), bm_[R.randrange(4)], bevel=.012)
    if plaster:   # what is left of the render: one ragged sheet, fallen away in places
        pl = m("plaster", "b9ad90", "968b72", "c4b99c", scale=1.6)
        steps = max(3, int(length / .12)); top = min(heights) * R.uniform(.5, .8)
        bm_ = bmesh.new(); front, back = [], []
        for k in range(steps + 1):
            x = -length / 2 + length * k / steps
            h = heights[min(n - 1, int((x + length / 2) / col))]
            top = max(.2, min(h * .92, top + R.uniform(-.2, .2)))
            for side, out in ((-.19, front), (.19, back)):
                out.append((bm_.verts.new((x, y + side, 0)), bm_.verts.new((x, y + side, top))))
        for k in range(steps):
            for row in (front, back):
                bm_.faces.new([row[k][0], row[k + 1][0], row[k + 1][1], row[k][1]])
            bm_.faces.new([front[k][1], front[k + 1][1], back[k + 1][1], back[k][1]])
        bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces); mesh_obj("render", bm_, pl)
        box((length, .41, .14), (0, y, .07), m("plinth", "55524a", "45433d", scale=4), bevel=.015)

def wall_full(): bricks(2.0, [2.2] * 6)
def wall_broken(): bricks(2.0, [2.2, 1.9, 1.5, 1.6, 1.0, .7])
def wall_low(): bricks(2.0, [.85, .85, .7, .85, .55, .85])
def wall_window():
    trim = m("trim", "6b4a2e", "4e3520", scale=8)
    for x, w in ((-.77, .46), (.77, .46)):
        sub = empty((x, 0, 0))
        before = set(bpy.data.objects); bricks(w, [2.2] * 2)
        bpy.context.view_layer.update()
        for o in set(bpy.data.objects) - before: o.parent = sub
    before = set(bpy.data.objects); bricks(1.08, [.85] * 4, plaster=True)
    box((1.08, .34, .35), (0, 0, 2.02), m("lintel", "8f877a", scale=5))
    for x in (-.54, 0, .54): box((.08, .42, .95), (x, 0, 1.38), trim)
    for z in (.9, 1.38, 1.85): box((1.16, .46, .08), (0, 0, z), trim)
    glass = m("glass", "58767c", "30464e", scale=3)
    for k in range(5): box((.16, .02, R.uniform(.1, .4)), (-.42 + k * .2, 0, 1.0 + R.uniform(0, .1)), glass, rot=(0, R.uniform(-.5, .5), 0), bevel=0)
    # Boarded up: a wall blocks sight in the rules, so it must not look open.
    for side in (-.2, .2):
        for k in range(5): box((1.14, .05, .185), (0, side, .97 + k * .2), trim, rot=(0, R.uniform(-.05, .05), 0), bevel=.008)
def post():
    bricks(.5, [2.3, 2.3]); box((.62, .52, .14), (0, 0, 2.36), m("cap", "8d877b", "6e685c", scale=5))
def door():
    wood = m("dwood", "6b4a2e", "54391f", "7a5836", scale=6, bump=.3)
    for x in (-.7, .7): box((.16, .42, 2.15), (x, 0, 1.07), wood)
    box((1.56, .42, .18), (0, 0, 2.2), wood)
    leaf = empty((-.62, 0, 0), math.radians(68))
    for k in range(5): box((.23, .07, 2.0), (.13 + k * .245, 0, 1.02), wood, leaf, bevel=.01)
    for z in (.45, 1.55): box((1.2, .11, .14), (.62, 0, z), wood, leaf)
    ball((1.1, -.09, 1.0), .045, m("knob", "c9a648", scale=2), leaf)
    for x in (-.95, .95): box((.34, .34, .7), (x, 0, .35), m("br0", "8a4632", "61311f", scale=9))

WOOD = lambda: m("fwood", "7a5432", "5d3e22", "8c6840", scale=5, bump=.3)
def table():
    w = WOOD(); box((1.3, .8, .09), (0, 0, .76), w)
    for x in (-.56, .56):
        for y in (-.31, .31): box((.09, .09, .72), (x, y, .36), w)
    cyl((.2, .1, .81), (.2, .1, .98), .06, m("mug", "c0392b", scale=2)); box((.34, .24, .012), (-.25, -.05, .812), m("paper", "ddd5bd", "c4bb9e", scale=9), rot=(0, 0, .4), bevel=0)
def chair():
    w = WOOD(); box((.48, .48, .07), (0, 0, .46), w)
    for x in (-.19, .19):
        for y in (-.19, .19): box((.06, .06, .45), (x, y, .23), w)
        box((.06, .06, .55), (x, .2, .75), w)
    box((.46, .05, .16), (0, .2, .93), w)
def bed():
    f = m("bframe", "4a3422", "35251a", scale=6); box((1.1, 2.0, .34), (0, 0, .24), f)
    box((1.0, 1.9, .2), (0, 0, .48), m("mattress", "c9c0a4", "a79e82", "b7ab8c", scale=4))
    box((1.05, 1.15, .1), (0, -.35, .6), m("blanket", "4f6b5a", "3d5547", "60795f", scale=3, bump=.6), bevel=.05)
    box((.62, .36, .14), (0, .7, .64), m("pillow", "ddd8c6", "bcb6a2", scale=5), bevel=.07)
    for y in (-1.0, 1.0): box((1.16, .09, .9 if y > 0 else .6), (0, y, .45 if y > 0 else .3), f)
def shelf():
    w = WOOD()
    for x in (-.62, .62): box((.07, .42, 1.7), (x, 0, .85), w)
    for z in (.1, .62, 1.14, 1.66): box((1.3, .44, .06), (0, 0, z), w)
    cols = ("a8443a", "3f6a86", "c9a648", "5a7a44", "d8d2c0", "6a4a7a")
    for z in (.13, .65, 1.17):
        x = -.54
        while x < .5:
            wd = R.uniform(.07, .17); h = R.uniform(.2, .4)
            if R.random() < .75: box((wd, .28, h), (x + wd / 2, 0, z + h / 2), m("bk%d" % R.randrange(6), cols[R.randrange(6)], scale=8), bevel=.012)
            x += wd + .015
def barrel():
    body = m("barrel", "3f6a63", "31544e", "8a5030", scale=3.5, bump=.4, stops=[0.0, .48, .6])
    cyl((0, 0, 0), (0, 0, .95), .34, body, seg=20)
    for z in (.04, .32, .64, .93): cyl((0, 0, z - .02), (0, 0, z + .02), .365, m("hoop", "3a3a36", "6a4028", scale=6), seg=20)
def crates():
    w = m("cwood", "9a7440", "7c5a30", "ad8a52", scale=4, bump=.3); edge = m("cedge", "5e4424", scale=6)
    for at, s, yaw in (((0, 0, .36), .72, .15), ((.78, .12, .27), .54, -.3), ((.05, .03, .98), .5, .55)):
        g = empty(at, yaw); box((s, s, s), (0, 0, 0), w, g)
        for x in (-s / 2, s / 2):
            for y in (-s / 2, s / 2): box((.08, .08, s + .03), (x, y, 0), edge, g)
        for z in (-s / 2, s / 2):
            box((s + .03, .08, .08), (0, -s / 2, z), edge, g); box((s + .03, .08, .08), (0, s / 2, z), edge, g)
            box((.08, s + .03, .08), (-s / 2, 0, z), edge, g); box((.08, s + .03, .08), (s / 2, 0, z), edge, g)
        box((s * 1.3, .03, .09), (0, -s / 2 - .01, 0), edge, g, rot=(0, .78, 0))
def debris():
    for i in range(34):
        kind = R.randrange(3)
        col = (("8a4632", "61311f"), ("a89d82", "8d877b"), ("6b4a2e", "4e3520"))[kind]
        size = (R.uniform(.14, .3), R.uniform(.09, .16), R.uniform(.07, .13)) if kind < 2 else (R.uniform(.5, 1.0), .09, .05)
        r = R.random() ** 1.6 * 1.0; a = R.uniform(0, 6.3)
        box(size, (math.cos(a) * r, math.sin(a) * r, .06 + (1 - r) * R.uniform(0, .3)), m("db%d" % kind, *col, scale=8),
            rot=(R.uniform(-.5, .5), R.uniform(-.5, .5), R.uniform(0, 6)))
def leaves(centre, radius, cols, count, leaf, squash=.8):
    ms = [mat("lf" + c, c, 9, .95) for c in cols]
    for k, mm in enumerate(ms):
        bm = bmesh.new()
        for _ in range(count // len(ms)):
            while True:
                v = V(R.uniform(-1, 1), R.uniform(-1, 1), R.uniform(-1, 1))
                if v.length <= 1: break
            p = V(*centre) + V(v.x * radius, v.y * radius, v.z * radius * squash)
            a = V(R.uniform(-1, 1), R.uniform(-1, 1), R.uniform(-.4, .6)).normalized(); b = a.orthogonal().normalized()
            q = [bm.verts.new(p + a * leaf), bm.verts.new(p + b * leaf * .5), bm.verts.new(p - a * leaf), bm.verts.new(p - b * leaf * .5)]
            bm.faces.new(q); bm.faces.new([bm.verts.new(v_.co) for v_ in reversed(q)])
        mesh_obj("leaves", bm, mm)

def flat(name, fn):
    """Foliage keeps one colour per leaf; a baked picture would smear thousands of tiny faces."""
    setup(64, 64, 8); materials(); R.seed(hash_of(name)); fn()
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.collection.objects if o.type == "MESH"]
    baked_mesh(objs)
    for o in objs:
        for mm in o.data.materials: plain(mm)
    select(objs); bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name
    write(os.path.join(OUT2, name + ".glb"), export_attributes=False); print(name, flush=True)

def tree(autumn):
    def fn():
        bark = mat("bark", "4e3a28", 12, .95)
        cyl((0, 0, 0), (.08, 0, 1.7), .2, bark, r2=.13, seg=10)
        for a, z, l in ((0, 1.4, .9), (2.3, 1.6, .8), (4.2, 1.5, .85)):
            cyl((.05, 0, z), (math.cos(a) * l, math.sin(a) * l, z + .9), .09, bark, r2=.03, seg=7)
        cols = ("6e6a28", "8a7a30", "a0662a", "564f22") if autumn else ("33502a", "486428", "5f7832", "263c22")
        for c, r in (((0, 0, 2.95), 1.15), ((.75, .2, 2.4), .72), ((-.7, .35, 2.5), .7), ((-.1, -.75, 2.35), .68)):
            leaves(c, r, cols, int(520 * r), .14)
    return fn
def bush(): leaves((0, 0, .38), .62, ("39552a", "4c6a2e", "68803a"), 620, .09, .75)
def grass(cols, h, n, flowers=False):
    def fn():
        for k, c in enumerate(cols):
            bm = bmesh.new()
            for _ in range(n):
                a = R.uniform(0, 6.3); r = R.random() ** .6 * .42; hh = h * R.uniform(.5, 1.2)
                base = V(math.cos(a) * r, math.sin(a) * r, 0); side = V(-math.sin(a), math.cos(a), 0) * .018
                tip = base + V(math.cos(a) * hh * .5, math.sin(a) * hh * .5, hh)
                q = [bm.verts.new(base - side), bm.verts.new(base + side), bm.verts.new(tip)]
                bm.faces.new(q); bm.faces.new([bm.verts.new(v.co) for v in reversed(q)])
            mesh_obj("blades", bm, mat("gr" + c, c, 5, .9))
        if flowers:
            for _ in range(7): ball((R.uniform(-.35, .35), R.uniform(-.35, .35), h * R.uniform(.7, 1.0)), .035, mat("petal", "d9c24a", 3, .6), sub=2)
    return fn

PIECES = {"wall": wall_full, "wall_broken": wall_broken, "wall_low": wall_low, "wall_window": wall_window, "post": post, "door": door,
          "table": table, "chair": chair, "bed": bed, "shelf": shelf, "barrel": barrel, "crates": crates,
          "debris": debris}
FLAT = {"tree": tree(False), "tree_autumn": tree(True), "bush": bush,
        "grass_a": grass(("6a7a30", "8c8a40"), .3, 40), "grass_b": grass(("8a7c3c", "a89a54", "5e6a2c"), .45, 28),
        "flowers": grass(("4e6a2c", "62803a"), .26, 30, True)}

if __name__ == "__main__":
    os.makedirs(OUT2, exist_ok=True)
    for name in sys.argv[1:] or ["ground", *PIECES, *FLAT]:
        if name == "ground": setup(64, 64, 8); ground()
        elif name in PIECES: piece(name, PIECES[name], 1024 if name in ("shelf", "crates", "debris") or name.startswith("wall") else 512)
        else: flat(name, FLAT[name])
