"""Renders the pictures the menus use into game/assets/ui. Run after models.py:
python3 tools/art/pictures.py [icons portraits facilities craft title skin]"""
import os, sys, subprocess
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from models import *
from rig import frame_of, BONES
import rig as R_

UI = os.path.join(HERE, "..", "..", "game", "assets", "ui")

def studio(w, h, samples=32, film=True, sky="9aa4b4", strength=.75):
    setup(w, h, samples, sky, strength)
    bpy.context.scene.render.film_transparent = film
    return materials()

def light(elev=40, az=-35, energy=3.6, colour="ffe6c0"):
    l = bpy.data.lights.new("sun", "SUN"); l.energy = energy; l.color = lin(colour)[:3]; l.angle = math.radians(3)
    o = link(bpy.data.objects.new("sun", l)); o.rotation_euler = (math.radians(90 - elev), 0, math.radians(az))

def view(target, elev, az, scale=None, lens=None, dist=40):
    c = bpy.data.cameras.new("c")
    if scale: c.type = "ORTHO"; c.ortho_scale = scale
    else: c.lens = lens
    o = link(bpy.data.objects.new("c", c)); bpy.context.scene.camera = o
    e, a = math.radians(elev), math.radians(az)
    d = V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))
    o.location = V(*target) + d * dist
    o.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()

def shoot(name):
    bpy.context.scene.render.filepath = os.path.join(UI, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("picture", name, flush=True)

def load(name, place=Matrix()):
    """A gear model, turned back to lie along +Y with +Z up, then moved by place."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(OUT, name + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    for o in new:
        if o.parent is None: o.matrix_world = place @ Matrix.Rotation(-math.pi / 2, 4, "X") @ o.matrix_world
    bpy.context.view_layer.update()
    return [o for o in new if o.type == "MESH"]

# ---------------------------------------------------------------- items
def icons():
    for name in ["rifle", "pistol", "plasma_pistol", "laser_pistol", "laser_rifle", *GEAR]:
        studio(320, 160, 32)
        objs = load(name)
        pts = [o.matrix_world @ V(*c) for o in objs for c in o.bound_box]
        lo = V(*[min(p[i] for p in pts) for i in range(3)]); hi = V(*[max(p[i] for p in pts) for i in range(3)])
        size = hi - lo
        view((lo + hi) / 2, 12, 78, scale=max(size.y * 1.12, size.z * 2.2, .2))
        light(35, 55, 4); light(20, 130, 1.6, "a8c4ff")
        shoot("item_" + name)
    suits()
    vehicle_icons()

def suits():
    # Armour is shown as the suit's chest and helmet.
    for name, make in (("personal_armour", armoured), ("power_suit", power), ("flight_suit", flight)):
        M = studio(320, 160, 32); make(M, stand("none"))
        view((0, 0, 1.45), 6, 15, scale=1.3 if name == "personal_armour" else 1.6); light(); light(20, 130, 1.6, "a8c4ff")
        shoot("item_" + name)

def vehicle_icons():
    for name in TANKS:
        studio(320, 200, 32)
        bpy.ops.import_scene.gltf(filepath=os.path.join(OUT, name + ".glb"))
        view((0, -.1, .6), 24, 48, scale=3.0); light(45, -20, 4); light(20, 150, 2.0, "a8c4ff")
        shoot("item_" + name)

# ---------------------------------------------------------------- portraits
def portraits():
    figures = {**SOLDIERS, "soldier_armoured": armoured, "soldier_power": power, "soldier_flight": flight, "wisp": wisp, "wisp_leader": wisp_leader, "wisp_commander": wisp_commander,
               "carapace": carapace, "carapace_leader": carapace_leader,
               "civilian_a": civilian("8c9aa8", "4a4236", "3a2a1a"), "civilian_b": civilian("a8574a", "3c4658", "8a6a34", True)}
    for name, make in figures.items():
        M = studio(256, 256, 48)
        make(M, stand("none"))
        if name.startswith("carapace"): view((0, -.05, 1.5), 2, 22, scale=1.15)
        elif name.startswith("wisp"): view((0, -.05, 1.6), 4, 22, scale=.84 if "_" in name else .72)
        elif name == "soldier_armoured": view((0, -.05, 1.54), 0, 22, scale=.78)
        elif name in ("soldier_power", "soldier_flight"): view((0, -.05, 1.52), 2, 22, scale=.92)
        else: view((0, -.05, 1.56), -7, 22, scale=.66)
        light(32, 20, 3.4); light(25, 140, 2.4, "7fb0ff")
        shoot("face_" + name)
    studio(256, 256, 48)
    rest, _ = skitter_clips(); skitter_parts(bug())
    view((0, -.3, .55), 18, 28, scale=1.3); light(32, 20, 3.4); light(25, 140, 2.4, "7fb0ff")
    shoot("face_skitter")

# ---------------------------------------------------------------- base facilities
def facilities():
    def mats():
        return dict(slab=mat("slab", "6e7068", 6, .9, .3), wall=mat("fwall", "8b8a72", 5, .85, .2), roof=mat("roof", "4c5a40", 4, .7, .2, .2),
                    steel=mat("fsteel", "79828a", 5, .4, .1, .7), dark=mat("fdark", "2b2f33", 6, .6), yellow=mat("fyellow", "d0a32a", 4, .6),
                    red=mat("fred", "b03a2c", 4, .5), white=mat("fwhite", "dcdccf", 4, .5), glass=mat("fglass", "3a7f96", 2, .1, 0, .5),
                    crate=mat("fcrate", "7a5a30", 5, .8), green=mat("fgreen", "58ff6a", 3, .4), violet=mat("fviolet", "9a5cff", 3, .3))
    def house(m, x, y, w, d, h, roof="roof"):
        box((w, d, h), (x, y, h / 2), m["wall"], bevel=.05); box((w + .12, d + .12, .14), (x, y, h + .07), m[roof], bevel=.04)
        for k in range(int(w / .45)): box((.2, .03, .2), (x - w / 2 + .32 + k * .45, y - d / 2 - .01, h * .6), m["glass"], bevel=.01)
    def dish(m, x, y, r, h):
        cyl((x, y, 0), (x, y, h), r * .16, m["steel"]); ball((x, y, h + r * .35), r, m["white"], scale=(1, 1, .28), sub=4, rot=(.75, 0, .5))
        cyl((x, y, h + r * .3), (x + r * .35, y - r * .55, h + r * .95), .03, m["dark"])
    def lift(m):
        cyl((0, 0, .05), (0, 0, .2), 1.15, m["steel"], seg=32)
        for k in range(12):
            a = k * .524; box((.34, .16, .03), (math.cos(a) * .98, math.sin(a) * .98, .215), m["yellow" if k % 2 else "dark"], rot=(0, 0, a + 1.57))
        box((1.0, 1.0, .06), (0, 0, .22), m["dark"]); house(m, .9, .95, .8, .6, .7)
    def quarters(m):
        for y in (-.65, .65): house(m, 0, y, 2.4, .8, .75)
    def lab(m):
        house(m, -.35, .2, 1.7, 1.5, .8, "white"); ball((.85, -.5, .2), .6, m["glass"], scale=(1, 1, .8), sub=4)
        for x in (-.8, -.3): cyl((x, .5, .8), (x, .5, 1.5), .11, m["steel"])
    def workshop(m):
        house(m, -.2, .3, 2.1, 1.4, .9); cyl((.7, .6, .9), (.7, .6, 1.8), .14, m["dark"])
        for k in range(3): box((.45, .45, .4), (-.9 + k * .55, -.85, .2), m["crate"])
        box((.9, .1, .5), (-.3, -.42, .25), m["yellow"])
    def stores(m):
        for i in range(4):
            for j in range(3):
                for k in range(1 + (i * 3 + j) % 3):
                    box((.46, .46, .4), (-.85 + i * .56, -.65 + j * .62, .2 + k * .41), m["crate"], bevel=.03)
    def hangar(m):
        for k in range(8):
            y = -1.0 + k * .28
            for i in range(14):
                a, b = math.pi * i / 14, math.pi * (i + 1) / 14
                p = (math.cos(a) * 1.15, y, math.sin(a) * .95); q = (math.cos(b) * 1.15, y, math.sin(b) * .95)
                cyl(p, q, .15, m["roof" if k % 2 else "steel"], seg=8)
        box((1.7, .08, .7), (0, -1.0, .35), m["dark"]); box((.9, .7, .03), (0, -1.35, .12), m["yellow"])
    def small_radar(m): house(m, .7, .7, .8, .7, .55); dish(m, -.3, -.2, .75, .9)
    def large_radar(m): house(m, .9, .9, .7, .6, .5); dish(m, -.15, -.1, 1.15, 1.1)
    def containment(m):
        for x in (-.65, .65):
            cyl((x, 0, 0), (x, 0, .22), .5, m["steel"], seg=24); cyl((x, 0, .22), (x, 0, 1.2), .4, m["glass"], seg=24)
            cyl((x, 0, 1.2), (x, 0, 1.38), .48, m["steel"], seg=24); ball((x, -.4, .7), .12, m["green"])
        house(m, 0, .95, 1.6, .45, .5)
    def psi_lab(m):
        cyl((0, 0, 0), (0, 0, .5), 1.0, m["wall"], seg=8); cyl((0, 0, .5), (0, 0, .65), 1.08, m["roof"], seg=8)
        ball((0, 0, .65), .7, m["violet"], scale=(1, 1, .75), sub=4)
        for k in range(4):
            a = k * 1.571 + .785; cyl((math.cos(a) * .95, math.sin(a) * .95, .65), (math.cos(a) * .95, math.sin(a) * .95, 1.4), .05, m["steel"])
    def battery(m, colour, big):
        cyl((0, 0, 0), (0, 0, .35), 1.05, m["wall"], seg=8)
        for x in (-.5, .5):
            cyl((x, 0, .35), (x, 0, .8), .3, m["steel"], seg=16)
            cyl((x, -.1, .8), (x, -.9, 1.45), .09 + big, m["dark"], seg=10); ball((x, -.92, 1.47), .12 + big, m[colour], sub=3)
        house(m, 0, .95, 1.1, .4, .45)
    def missile_defence(m): battery(m, "red", 0)
    def laser_defence(m): battery(m, "red", .03)
    def plasma_defence(m): battery(m, "green", .06)
    def sunfire_defence(m): battery(m, "yellow", .1)
    def shield(m, colour):
        cyl((0, 0, 0), (0, 0, .3), 1.1, m["steel"], seg=32)
        for k in range(6):
            a = k * 1.047; cyl((math.cos(a) * .9, math.sin(a) * .9, .3), (math.cos(a) * .55, math.sin(a) * .55, 1.3), .08, m["dark"])
        ball((0, 0, 1.0), .38, m[colour], sub=4); cyl((0, 0, .3), (0, 0, .8), .14, m["steel"])
    def grav_shield(m): shield(m, "green")
    def mind_shield(m): shield(m, "violet")
    def deep_decoder(m):
        house(m, .85, .85, .8, .7, .6); dish(m, -.45, -.35, .7, .8); dish(m, .6, -.5, .45, .5); dish(m, -.55, .65, .45, .6)
    for name, fn in [(f.__name__, f) for f in (missile_defence, laser_defence, plasma_defence, sunfire_defence, grav_shield, mind_shield, deep_decoder, lift, quarters, lab, workshop, stores, hangar, small_radar, large_radar, containment, psi_lab)]:
        studio(192, 192, 24); m = mats()
        box((3, 3, .16), (0, 0, -.08), m["slab"], bevel=.03)
        fn(m)
        view((0, 0, .45), 48, 35, scale=4.3); light(45, -30, 3.8)
        shoot("facility_" + name)

# ---------------------------------------------------------------- aircraft and saucers
def craft():
    def aircraft(big):
        body = mat("plane", ["6b7360", "7d8470", "5c6354"], 2.5, .5, .1, .3); dark = mat("pdark", "22262a", 5, .4, 0, .5)
        glass = mat("pglass", "2b5668", 2, .06, 0, .6); mark = mat("pmark", "d0a32a", 4, .6)
        def slab_(pts, z, t, m):
            bm = bmesh.new()
            lo = [bm.verts.new((x, y, z)) for x, y in pts]; hi = [bm.verts.new((x, y, z + t)) for x, y in pts]
            bm.faces.new(lo); bm.faces.new(hi)
            for i in range(len(pts)): bm.faces.new([lo[i], lo[(i + 1) % len(pts)], hi[(i + 1) % len(pts)], hi[i]])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces); mesh_obj("wing", bm, m)
        r = .5 if big else .28
        flesh([(V(0, -2.0, 0), V(0, 1.3, 0), r, r), (V(0, 1.3, 0), V(0, 2.3, 0), r, .06), (V(0, -2.0, 0), V(0, -2.3, .05), r, r * .7)], body, None, .04)
        if big: wing = [(0, .5), (3.0, -.2), (3.0, -.7), (0, -.5)]
        else: wing = [(0, .7), (2.0, -1.1), (2.0, -1.45), (0, -1.0)]
        for s in (1, -1):
            slab_([(s * x, y) for x, y in wing], -.04, .09, body)
            slab_([(s * x, y - 1.65) for x, y in [(0, .35), (1.1, -.25), (1.1, -.55), (0, -.4)]], 0, .07, body)
            slab_([(s * x, y) for x, y in [(1.35, -.15), (1.7, -.25), (1.7, -.5), (1.35, -.5)]], .06, .02, mark)
            if big:
                for x in (1.0, 1.9): cyl((s * x, -.55, -.2), (s * x, .35, -.2), .17, dark)
            else: cyl((s * .9, -.9, -.18), (s * .9, .5, -.18), .08, mat("missile", "d8d8d0", 5, .4))
        bm = bmesh.new()
        tail = [(0, -1.3, r * .8), (0, -2.2, r * .8), (0, -2.45, r + .75), (0, -2.05, r + .75)]
        bm.faces.new([bm.verts.new(p) for p in tail]); o = mesh_obj("fin", bm, body); o.modifiers.new("s", "SOLIDIFY").thickness = .07
        ball((0, 1.35, r * .75), r * .62, glass, scale=(.85, 1.9, .75), sub=4)
        cyl((0, -2.34, .05), (0, -2.2, .05), r * .55, dark)
    def saucer_(r, tall, glow_colour, spikes=0):
        hull = mat("uhull", ["5f6670", "737b85", "4a4d55"], 1.6, .3, .1, .85, stops=[0.0, 0.47, 0.64])
        dark = mat("udark", "22262d", 4, .4, .1, .8)
        glow = mat("uglow" + glow_colour, glow_colour, 2, .3)
        b = glow.node_tree.nodes["Principled BSDF"]; b.inputs["Emission Color"].default_value = lin(glow_colour); b.inputs["Emission Strength"].default_value = 4
        ball((0, 0, 0), r, hull, scale=(1, 1, tall), sub=5)
        cyl((0, 0, -.02 * r), (0, 0, .05 * r), r * 1.04, dark, seg=40)
        ball((0, 0, r * tall * .85), r * .36, dark, scale=(1, 1, .7), sub=4)
        for k in range(16):
            a = k * .3927; ball((math.cos(a) * r * 1.03, math.sin(a) * r * 1.03, .015 * r), .075 * r, glow)
        for k in range(spikes):
            a = k * 6.283 / spikes
            cyl((math.cos(a) * r * .8, math.sin(a) * r * .8, 0), (math.cos(a) * r * 1.45, math.sin(a) * r * 1.45, -.12 * r), .1 * r, dark, r2=.01)
    def hybrid(kind):
        # Our own builds: earthly hulls grown around alien drives.
        body = mat("hplane", ["55527a", "67638c", "45425f"], 2.5, .35, .1, .7); dark = mat("hdark", "1d2026", 5, .4, 0, .6)
        glass = mat("hglass", "2b5668", 2, .06, 0, .6)
        glow = mat("hglow", "ffb030", 2, .3)
        b = glow.node_tree.nodes["Principled BSDF"]; b.inputs["Emission Color"].default_value = lin("ff9020"); b.inputs["Emission Strength"].default_value = 4
        def slab_(pts, z, t, m):
            bm = bmesh.new()
            lo = [bm.verts.new((x, y, z)) for x, y in pts]; hi = [bm.verts.new((x, y, z + t)) for x, y in pts]
            bm.faces.new(lo); bm.faces.new(hi)
            for i in range(len(pts)): bm.faces.new([lo[i], lo[(i + 1) % len(pts)], hi[(i + 1) % len(pts)], hi[i]])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces); mesh_obj("wing", bm, m)
        if kind == 0:
            slab_([(0, 2.3), (1.6, -1.6), (.5, -1.2), (0, -1.7), (-.5, -1.2), (-1.6, -1.6)], -.08, .2, body)
            jets = (-.45, .45); ball((0, .7, .12), .25, glass, scale=(.9, 2.2, .8), sub=4)
        elif kind == 1:
            slab_([(0, 2.4), (.8, .9), (2.5, -1.0), (2.3, -1.7), (.8, -1.4), (-.8, -1.4), (-2.3, -1.7), (-2.5, -1.0), (-.8, .9)], -.15, .36, body)
            jets = (-.7, 0, .7); ball((0, 1.2, .18), .38, glass, scale=(1, 1.6, .7), sub=4)
        else:
            slab_([(.5, 2.6), (1.1, 1.0), (3.0, -.4), (3.0, -1.6), (1.4, -2.0), (-1.4, -2.0), (-3.0, -1.6), (-3.0, -.4), (-1.1, 1.0), (-.5, 2.6)], -.22, .5, body)
            for x in (-2.55, 2.55): cyl((x, -1.9, .06), (x, .5, .06), .34, dark)
            jets = (-1.0, -.35, .35, 1.0); ball((0, 1.3, .26), .55, glass, scale=(1.1, 1.5, .6), sub=4)
        for x in jets:
            cyl((x, -1.9, .05), (x, -1.2, .05), .2, dark); cyl((x, -1.98, .05), (x, -1.9, .05), .14, glow)
    jobs = {"shrike": lambda: hybrid(0), "petrel": lambda: hybrid(1), "albatross": lambda: hybrid(2),
            "interceptor": lambda: aircraft(False), "transport": lambda: aircraft(True),
            "scout": lambda: saucer_(1.5, .26, "30ffb0"), "harvester": lambda: saucer_(2.0, .4, "ffb030", 5),
            "destroyer": lambda: saucer_(2.4, .3, "ff4050", 8)}
    for name, fn in jobs.items():
        studio(320, 200, 32); fn()
        view((0, 0, 0), 34, 48, scale=6.4); light(45, -20, 4); light(20, 150, 2.5, "7fb0ff")
        shoot("craft_" + name)

# ---------------------------------------------------------------- the picture behind the title
def title():
    M = studio(1600, 900, 96, film=False, sky="394a66", strength=.9)
    R.seed(23)
    ground = mat("tground", ["2c351d", "46492a", "5c5234", "6e6040"], .5, .97, .7, coords="World")
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=120, y_segments=120, size=40)
    for v in bm.verts: v.co.z = noise.noise(v.co * .22) * .25 - .06
    mesh_obj("ground", bm, ground, smooth=True)
    blade = [mat("tg%d" % i, c, 5, .9) for i, c in enumerate(("4d5a2a", "6e6c38", "39461f"))]
    meshes = []
    for m in blade:
        bm = bmesh.new()
        for i in range(14):
            a = R.uniform(0, 6.3); r = R.uniform(0, .1); h = R.uniform(.08, .22)
            base = V(math.cos(a) * r, math.sin(a) * r, 0); side = V(-math.sin(a), math.cos(a), 0) * .01
            bm.faces.new([bm.verts.new(base - side), bm.verts.new(base + side), bm.verts.new(base + V(math.cos(a) * h * .5, math.sin(a) * h * .5, h))])
        me = bpy.data.meshes.new("tuft"); bm.to_mesh(me); bm.free(); me.materials.append(m); meshes.append(me)
    for _ in range(3000):
        o = link(bpy.data.objects.new("t", R.choice(meshes))); o.location = (R.uniform(-10, 9), R.uniform(-9, 9), -.03)
        o.rotation_euler.z = R.uniform(0, 6.3); o.scale = (R.uniform(.7, 1.4),) * 3
    def figure(make, J, at, yaw, weapon=None):
        before = set(bpy.data.objects)
        make(M, J)
        if weapon: load(weapon, frame_of(J, "gun"))
        place = Matrix.Translation(V(*at)) @ Matrix.Rotation(yaw, 4, "Z")
        bpy.context.view_layer.update()
        for o in [o for o in bpy.data.objects if o not in before and o.parent is None]:
            o.matrix_world = place @ o.matrix_world
    # Yaw turns the figure from facing the camera (-Y); the squad looks right and into the distance.
    figure(SOLDIERS["soldier"], aim("rifle", True), (-1.0, -1.3, 0), 2.1, "rifle")
    figure(SOLDIERS["soldier_b"], aim("rifle", False), (-2.5, -.2, 0), 1.95, "rifle")
    figure(SOLDIERS["soldier_d"], stand("rifle"), (-3.7, 1.5, 0), 1.4, "rifle")
    figure(armoured, walk("rifle", .2), (-.9, 1.3, 0), 2.2, "laser_rifle")
    figure(wisp_commander, stand("pistol"), (3.0, 3.2, 0), -.75, "plasma_pistol")
    figure(carapace_leader, aim("pistol", False), (4.15, 2.5, 0), -1.1, "plasma_pistol")
    figure(wisp, walk("pistol", .7), (1.7, 4.4, 0), -.5, "plasma_pistol")
    before = set(bpy.data.objects); skitter_parts(bug(.55, .1))
    for o in [o for o in bpy.data.objects if o not in before]:
        o.matrix_world = Matrix.Translation(V(2.6, .5, 0)) @ Matrix.Rotation(-1.0, 4, "Z") @ o.matrix_world
    # The downed saucer they came in.
    g = empty((2.6, 9.5, .5), 0); g.rotation_euler = (math.radians(12), math.radians(-10), 0)
    hull = mat("uhull", ["5f6670", "737b85", "454649"], 1.3, .32, .15, .85, stops=[0.0, 0.47, 0.64])
    glow = mat("tglow", "39ffc0", 2, .3)
    b = glow.node_tree.nodes["Principled BSDF"]; b.inputs["Emission Color"].default_value = lin("20ffb0"); b.inputs["Emission Strength"].default_value = 9
    ball((0, 0, .2), 3.6, hull, g, (1, 1, .28), 6); ball((0, 0, 1.15), 1.25, mat("udark", "22262d", 4, .3, .1, .8), g, (1, 1, .65), 5)
    for k in range(20):
        a = k * .314; ball((math.cos(a) * 3.62, math.sin(a) * 3.62, .2), .17, glow, g)
    lamp = bpy.data.lights.new("under", "POINT"); lamp.energy = 500; lamp.color = lin("20ffb0")[:3]
    link(bpy.data.objects.new("under", lamp)).location = (2.6, 7.0, .7)
    fire = bpy.data.lights.new("fire", "POINT"); fire.energy = 260; fire.color = lin("ff8a30")[:3]
    link(bpy.data.objects.new("fire", fire)).location = (-4.5, 5.0, 1.2)
    for p, s in (((-8.5, 8), 5.2), ((-6, 11), 6), ((-10, 4), 4.6), ((8.5, 10), 5.4), ((9.5, 5), 4.4), ((-2.5, 14), 6), ((5, 15), 5.5), ((-12, 12), 5), ((12, 13), 6), ((-7, 1.5), 3.6)):
        props.pine(p, s)
    for p, r in (((-4.8, -1.5), .5), ((5.6, -.8), .6), ((.6, 3.0), .25)): props.rock((p[0], p[1], r * .2), r)
    light(16, -58, 3.4, "ffb878"); light(35, 140, 1.8, "6f98ff")
    view((-.95, 2.2, 1.0), 13, -4, lens=42, dist=13)
    # A photograph is far smaller as JPEG.
    r = bpy.context.scene.render
    r.image_settings.file_format = "JPEG"; r.image_settings.quality = 90
    r.filepath = os.path.join(UI, "title.jpg"); bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- panels and buttons
def skin():
    """Nine-patch pictures: a painted metal plate with a bevelled edge and a screw in each corner."""
    import numpy as np
    rng = np.random.default_rng(9)
    def plate(name, size, base, edge_light, edge_dark, screws=False, grain=7, border=3, rim="14160f"):
        S = size
        def rgb(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float)
        a = np.zeros((S, S, 4)); a[..., :3] = rgb(base); a[..., 3] = 255
        coarse = rng.standard_normal((S // 4, S // 4)).repeat(4, 0).repeat(4, 1)
        a[..., :3] += (rng.standard_normal((S, S)) * grain * .7 + coarse * grain * .5)[..., None]
        y, x = np.mgrid[0:S, 0:S]
        for k in range(1, border + 1):
            a[(y == k) | (x == k), :3] = rgb(edge_light)
            a[(y == S - 1 - k) | (x == S - 1 - k), :3] = rgb(edge_dark)
        a[(y == 0) | (x == 0) | (y == S - 1) | (x == S - 1), :3] = rgb(rim)
        if screws:
            for cx in (11, S - 12):
                for cy in (11, S - 12):
                    d = (x - cx) ** 2 + (y - cy) ** 2
                    a[d <= 20, :3] = rgb("22241c"); a[d <= 11, :3] = rgb("8d8a6a")
                    a[(d <= 11) & (abs((x - cx) - (y - cy)) < 1.5), :3] = rgb("33352a")
        img = bpy.data.images.new(name, S, S, alpha=True)
        img.pixels.foreach_set((np.clip(a, 0, 255) / 255).astype(np.float32)[::-1].ravel())
        img.filepath_raw = os.path.join(UI, name + ".png"); img.file_format = "PNG"; img.save()
    plate("panel", 96, "2e3224", "5d6248", "191b12", True)
    plate("panel_light", 96, "c9bb92", "e8ddb8", "8d8160", True, 9, rim="3a3222")
    plate("button", 48, "4a5036", "7b825a", "282b1c")
    plate("button_hover", 48, "5d6443", "98a06c", "30341f")
    plate("button_pressed", 48, "a8862f", "5a4718", "e0bd5c", grain=6)
    plate("button_disabled", 48, "33362b", "44473a", "24261d", grain=4)
    plate("slot", 48, "1b1e15", "10120c", "4a4f38", grain=5, border=2)

if __name__ == "__main__":
    os.makedirs(UI, exist_ok=True)
    jobs = {"icons": icons, "portraits": portraits, "facilities": facilities, "craft": craft, "title": title, "skin": skin}
    for name in sys.argv[1:] or jobs:
        jobs[name]()
