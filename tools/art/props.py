from kit import *

def path_x(y): return 1.3 * math.sin(y * 0.22) + 0.8

def height(x, y):
    n = noise.noise(Vector((x * 0.16, y * 0.16, 0))) * 0.35
    road = max(0, 1 - abs(x - path_x(y)) / 2.2)
    return (n * (1 - road) - 0.07 * road) * 0.6

def ground():
    m = bpy.data.materials.new("ground"); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    b = N["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.95
    pos = N.new("ShaderNodeNewGeometry").outputs["Position"]
    def patches(colours, scale, stops):
        t = N.new("ShaderNodeTexNoise"); t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = 8; t.inputs["Roughness"].default_value = 0.68
        L.new(pos, t.inputs["Vector"])
        r = N.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
        while len(e) < len(colours): e.new(0.5)
        for el, p, c in zip(e, stops, colours): el.position = p; el.color = lin(c)
        L.new(t.outputs["Fac"], r.inputs["Fac"])
        return r.outputs["Color"], t.outputs["Fac"]
    grass, _ = patches(["35401f", "4d5628", "6b6a35", "857a45"], 0.55, [0.36, 0.48, 0.58, 0.68])
    dirt, fac = patches(["5e4a30", "85693f", "a58a5a"], 1.1, [0.38, 0.52, 0.66])
    attr = N.new("ShaderNodeAttribute"); attr.attribute_name = "road"
    add = N.new("ShaderNodeMath"); add.operation = "ADD"; L.new(attr.outputs["Fac"], add.inputs[0])
    wob = N.new("ShaderNodeMath"); wob.operation = "MULTIPLY_ADD"; L.new(fac, wob.inputs[0])
    wob.inputs[1].default_value = 2.6; wob.inputs[2].default_value = -1.3; L.new(wob.outputs[0], add.inputs[1])
    mix = N.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.clamp_factor = True
    L.new(add.outputs[0], mix.inputs[0]); L.new(grass, mix.inputs[6]); L.new(dirt, mix.inputs[7])
    L.new(mix.outputs[2], b.inputs["Base Color"])
    t = N.new("ShaderNodeTexNoise"); t.inputs["Scale"].default_value = 9; L.new(pos, t.inputs["Vector"])
    bp = N.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = 0.7; bp.inputs["Distance"].default_value = 0.08
    L.new(t.outputs["Fac"], bp.inputs["Height"]); L.new(bp.outputs["Normal"], b.inputs["Normal"])
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=240, y_segments=240, size=24)
    lay = bm.verts.layers.float.new("road")
    for v in bm.verts:
        x, y = v.co.x, v.co.y
        v.co.z = height(x, y)
        d = abs(x - path_x(y))
        rut = 0.035 * math.exp(-((d - 0.55) / 0.14) ** 2)
        v.co.z -= rut
        v[lay] = max(0.0, min(1.0, (1.75 - d) * 1.2))
    mesh_obj("ground", bm, m, smooth=True)

def scatter():
    """Grass tufts and pebbles; each kind shares a few meshes, so thousands cost little."""
    tufts = []
    for k, c in enumerate(("56602c", "737039", "414d22", "8d8049")):
        bm = bmesh.new()
        for i in range(16):
            a = R.uniform(0, 6.3); r = R.uniform(0, .09); h = R.uniform(.09, .24)
            base = Vector((math.cos(a) * r, math.sin(a) * r, 0))
            side = Vector((-math.sin(a), math.cos(a), 0)) * .009
            tip = base + Vector((math.cos(a) * h * .5, math.sin(a) * h * .5, h))
            bm.faces.new([bm.verts.new(base - side), bm.verts.new(base + side), bm.verts.new(tip)])
        me = bpy.data.meshes.new("tuft"); bm.to_mesh(me); bm.free(); me.materials.append(mat("g%d" % k, c, 5, .9)); tufts.append(me)
    for _ in range(3400):
        x, y = R.uniform(-15, 15), R.uniform(-15, 15)
        if abs(x - path_x(y)) < 1.6 + R.uniform(-.4, .4) or noise.noise(Vector((x * .5, y * .5, 3))) < -0.05: continue
        o = link(bpy.data.objects.new("t", R.choice(tufts))); o.location = (x, y, height(x, y))
        o.rotation_euler.z = R.uniform(0, 6.3); o.scale = (R.uniform(.7, 1.35),) * 3
    stone = mat("pebble", "857d6c", 3, .9, .4)
    for _ in range(420):
        y = R.uniform(-15, 15); x = path_x(y) + R.uniform(-2.2, 2.2)
        ball((x, y, height(x, y) - .005), R.uniform(.015, .055), stone, scale=(1.3, 1, .6), sub=1, rot=(0, 0, R.uniform(0, 6)))

def rock(at, r):
    o = ball(at, r, mat("rock", ["5d594e", "7a7466", "55533f"], 1.8, .92, .6), scale=(1.3, 1, .75), sub=4, rot=(0, 0, R.uniform(0, 6)))
    for v in o.data.vertices:
        v.co *= 1 + noise.noise(v.co * (1.8 / r) + Vector(at)) * .42

def sandbags(points, rows=3):
    ms = [mat("bag%d" % i, c, 11, .98, .7) for i, c in enumerate(("8f7f58", "7f714e", "9b8a62"))]
    for (a, b) in zip(points, points[1:]):
        a, b = Vector((*a, 0)), Vector((*b, 0)); d = b - a; n = max(1, round(d.length / .43)); u = d / n
        yaw = math.atan2(d.y, d.x)
        for row in range(rows):
            for i in range(n - (row % 2)):
                p = a + u * (i + .5 + .5 * (row % 2))
                z = height(p.x, p.y) + .09 + row * .17
                g = empty((p.x, p.y, z), yaw + R.uniform(-.09, .09))
                o = flesh([(Vector((-.11, 0, 0)), Vector((.11, 0, 0)), .115, .115)], R.choice(ms), g, .018, .025)
                o.scale = (1, 1.05, .72)

def crate(at, size, yaw):
    g = empty((at[0], at[1], height(at[0], at[1]) + at[2]), yaw)
    wood = mat("crate", ["5b4426", "77592f", "6a4f2b"], 3, .8, .35); edge = mat("crate2", "46321c", 6, .8, .3)
    s = size
    box((s, s, s), (0, 0, s / 2), wood, g, bevel=.015)
    for x in (-1, 1):
        for y in (-1, 1): box((.08, .08, s + .03), (x * s / 2, y * s / 2, s / 2), edge, g)
    for z in (.03, s):
        for k in (-1, 1):
            box((s + .06, .09, .07), (0, k * s / 2, z), edge, g); box((.09, s + .06, .07), (k * s / 2, 0, z), edge, g)
    for k in (-1, 1):
        box((s * 1.25, .02, .07), (0, k * (s / 2 + .012), s / 2), edge, g, (0, .72, 0))

def barrel(at, m=None):
    m = m or mat("drum", ["3b4a33", "4c5a3c", "6b4a2a"], 3.5, .55, .2, 0.35, stops=[0.0, 0.45, 0.63])
    z = height(*at)
    cyl((*at, z), (*at, z + .92), .29, m, seg=28)
    for h in (.02, .31, .62, .91): cyl((*at, z + h - .018), (*at, z + h + .018), .308, m, seg=28)

def wall(a, b, heights):
    """A ruined wall laid brick by brick."""
    ms = [mat("br%d" % i, c, 14, .93, .6) for i, c in enumerate(("8a4a34", "7b3f2c", "9a5b3f", "6e4838"))]
    mortar = mat("mortar", "9d9484", 9, .95, .6)
    a, b = Vector((*a, 0)), Vector((*b, 0)); d = b - a; L = d.length; u = d / L; yaw = math.atan2(d.y, d.x)
    bw, bh, step = .36, .14, .148
    for row in range(int(max(heights) / step)):
        x = -bw / 2 if row % 2 else 0
        while x < L - .1:
            top = heights[min(len(heights) - 1, int(max(0, x) / L * len(heights)))] + R.uniform(-.2, .12)
            if row * step < top:
                lo, hi = max(x, 0), min(x + bw, L)
                p = a + u * ((lo + hi) / 2)
                box((hi - lo - .016, .30, bh - .012), (p.x, p.y, row * step + .07), R.choice(ms), rot=(0, 0, yaw + R.uniform(-.015, .015)), bevel=.012)
                box((hi - lo, .27, step), (p.x, p.y, row * step + .07), mortar, rot=(0, 0, yaw), bevel=0)
            x += bw
    for _ in range(70):
        p = a + u * R.uniform(0, L) + Vector((-u.y, u.x, 0)) * R.gauss(0, .55)
        box((R.uniform(.1, .34), .15, .11), (p.x, p.y, height(p.x, p.y) + .05), R.choice(ms),
            rot=(R.uniform(-.4, .4), R.uniform(-.4, .4), R.uniform(0, 6)), bevel=.015)

def pine(at, h):
    z = height(*at)
    cyl((*at, z), (*at, z + h * .75), h * .035, mat("bark", "4a3626", 12, .95, .8), r2=h * .012)
    ms = [mat("needle%d" % i, c, 6, .9) for i, c in enumerate(("2b3d22", "35492a", "243420"))]
    sprigs = []
    for m in ms:
        bm = bmesh.new()
        for i in range(70):
            t = R.random(); base = Vector((t, 0, -t * .12)); side = R.choice((-1, 1))
            tip = base + Vector((R.uniform(.1, .2), side * R.uniform(.08, .2) * (1.15 - t), R.uniform(-.09, .03)))
            bm.faces.new([bm.verts.new(base + Vector((-.035, 0, 0))), bm.verts.new(base + Vector((.035, 0, .02))), bm.verts.new(tip)])
        me = bpy.data.meshes.new("sprig"); bm.to_mesh(me); bm.free(); me.materials.append(m); sprigs.append(me)
    tiers = 13
    for k in range(tiers):
        f = k / tiers; reach = h * .34 * (1 - f) + .14
        for i in range(11):
            a = i / 11 * 6.283 + k * .7 + R.uniform(-.2, .2)
            o = link(bpy.data.objects.new("s", R.choice(sprigs)))
            o.location = (at[0], at[1], z + h * .2 + f * h * .8); o.rotation_euler = (R.uniform(-.3, .3), R.uniform(-.05, .2), a)
            o.scale = (reach * R.uniform(.8, 1.15),) * 3

def truck(at, yaw):
    g = empty((at[0], at[1], height(*at)), yaw)
    paint = mat("tpaint", ["47492f", "54553a", "6a583a"], 2.2, .6, .15, .15, stops=[0.0, 0.46, 0.66])
    canvas = mat("canvas", ["6b6444", "787050", "5d5a3e"], 2.5, .97, .7)
    rubber = mat("rubber", "17171a", 9, .8, .5); steel = mat("steel", "3a3c38", 6, .45, .1, .7)
    glass = mat("glass", "263238", 2, .06, 0, .6)
    box((3.9, 1.5, .2), (0, 0, .72), steel, g)
    box((1.05, 1.75, .95), (1.05, 0, 1.33), paint, g, bevel=.11)
    box((.85, 1.45, .55), (1.95, 0, 1.12), paint, g, bevel=.13)
    for y in (-.4, .4): box((.04, .68, .36), (1.585, y, 1.54), glass, g)
    for y in (-.882, .882): box((.66, .02, .36), (1.05, y, 1.54), glass, g)
    box((.06, .95, .36), (2.385, 0, 1.08), steel, g)
    for k in range(7): box((.03, .05, .34), (2.42, -.36 + k * .12, 1.08), paint, g, bevel=.006)
    for y in (-.56, .56): ball((2.38, y, 1.2), .09, glass, g)
    box((.14, 1.9, .16), (2.45, 0, .72), steel, g)
    box((2.35, 1.85, .5), (-.75, 0, 1.08), paint, g, bevel=.035)
    for k in range(5):
        x = -1.85 + k * .55
        for y in (-.94, .94): box((.07, .05, .52), (x, y, 1.09), steel, g, bevel=.008)
    bm = bmesh.new(); arc = [(math.cos(math.pi * i / 16) * .92, 1.32 + math.sin(math.pi * i / 16) ** .6 * .85 if 0 < i < 16 else 1.32) for i in range(17)]
    rings = []
    for k in range(17):
        x = -1.9 + k * 2.3 / 16; sag = 1 - .035 * (k % 4 == 2)
        rings.append([bm.verts.new((x, y, 1.32 + (z - 1.32) * sag)) for y, z in arc])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(16): bm.faces.new([r0[i], r0[i + 1], r1[i + 1], r1[i]])
    mesh_obj("tilt", bm, canvas, g, smooth=True)
    for x in (-1.45, -.55, 1.8):
        for y in (-.92, .92):
            s = 1 if y > 0 else -1
            cyl((x, y - s * .15, .46), (x, y + s * .17, .46), .46, rubber, g, seg=28)
            cyl((x, y + s * .17, .46), (x, y + s * .2, .46), .2, paint, g, seg=20)
            for t in range(18):
                a = t / 18 * 6.283
                box((.07, .3, .05), (x + math.cos(a) * .462, y, .46 + math.sin(a) * .462), rubber, g, (0, -a + math.pi / 2, 0), .008)
    ball((1.95, 0, 1.42), .12, mat("star", "b9b29a", 5, .7), g, (1, 1, .06), 3)

def saucer(at, r):
    g = empty((at[0], at[1], height(*at) + .25), 0); g.rotation_euler = (math.radians(9), math.radians(-13), .5)
    hull = mat("uhull", ["5f6670", "6e757f", "454649"], 1.6, .38, .12, .85, stops=[0.0, 0.47, 0.64])
    dark = mat("udark", "22262d", 4, .4, .1, .8)
    glow = mat("uglow", "39ffc0", 2, .3)
    b = glow.node_tree.nodes["Principled BSDF"]; b.inputs["Emission Color"].default_value = lin("20ffb0"); b.inputs["Emission Strength"].default_value = 5
    n = 24
    for k in range(n):
        if k in (4, 5, 6): continue        # torn open
        bm = bmesh.new()
        prof = [(.32 * r, .62), (.55 * r, .48), (r, .12), (r * .96, -.04), (.5 * r, -.3)]
        a0, a1 = k / n * 6.283 + .006, (k + 1) / n * 6.283 - .006
        cols = [[bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)) for rr, z in prof] for a in (a0, (a0 + a1) / 2, a1)]
        for c0, c1 in zip(cols, cols[1:]):
            for i in range(len(prof) - 1): bm.faces.new([c0[i], c1[i], c1[i + 1], c0[i + 1]])
        o = mesh_obj("plate", bm, hull, g)
        o.modifiers.new("s", "SOLIDIFY").thickness = .05
        a = (a0 + a1) / 2
        if k % 2 == 0: ball((math.cos(a) * r * .985, math.sin(a) * r * .985, .06), .07, glow, g)
    ball((0, 0, .5), r * .34, dark, g, (1, 1, .62), 4)
    cyl((0, 0, -.2), (0, 0, .35), r * .55, dark, g, seg=24)
    for k in range(14):
        a = R.uniform(.9, 2.0); d = R.uniform(.9, 1.5) * r
        x, y = at[0] + math.cos(a + .5) * d, at[1] + math.sin(a + .5) * d
        box((R.uniform(.15, .55), R.uniform(.1, .35), .035), (x, y, height(x, y) + .07), R.choice((hull, dark)),
            rot=(R.uniform(-.5, .5), R.uniform(-.5, .5), R.uniform(0, 6)), bevel=.008)
    scorch = mat("scorch", ["17130e", "2a2218", "3b3020"], 2.5, 1, .8)
    bm = bmesh.new(); ring = []
    for i in range(48):
        a = i / 48 * 6.283; rr = r * R.uniform(1.05, 1.45)
        x, y = at[0] + math.cos(a) * rr, at[1] + math.sin(a) * rr
        ring.append(bm.verts.new((x, y, height(x, y) + .02)))
    bm.faces.new(ring); mesh_obj("scorch", bm, scorch)

def wire(points):
    steel = mat("wire", "55504a", 8, .5, 0, .8); post = mat("post", "4c3a27", 8, .9, .6)
    for a, b in zip(points, points[1:]):
        a, b = Vector((*a, 0)), Vector((*b, 0))
        for p in (a, b): cyl((p.x, p.y, height(p.x, p.y)), (p.x + .03, p.y, height(p.x, p.y) + .95), .045, post)
        for h in (.35, .62, .88):
            pts = [a.lerp(b, i / 24) + Vector((0, 0, h - .07 * math.sin(math.pi * i / 24))) for i in range(25)]
            for i, (p, q) in enumerate(zip(pts, pts[1:])):
                cyl(p, q, .009, steel, seg=6)
                if i % 3 == 1: cyl(p + Vector((0, 0, -.04)), p + Vector((.02, .02, .04)), .007, steel, seg=4)

def cone(at, yaw, length, spread):
    """The see-through fan showing where an enemy is looking."""
    m = bpy.data.materials.new("cone"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); mix = nt.nodes.new("ShaderNodeMixShader")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent"); em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = lin("7dff5a"); em.inputs["Strength"].default_value = .7
    mix.inputs[0].default_value = .2
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
    bm = bmesh.new(); steps, rings = 24, 24
    grid = []
    for j in range(rings + 1):
        row = []
        for i in range(steps + 1):
            a = yaw - spread / 2 + spread * i / steps; d = .5 + (length - .5) * j / rings
            x, y = at[0] + math.sin(a) * d, at[1] - math.cos(a) * d
            row.append(bm.verts.new((x, y, max(0, height(x, y)) + .08)))
        grid.append(row)
    for a, b in zip(grid, grid[1:]):
        for i in range(steps): bm.faces.new([a[i], a[i + 1], b[i + 1], b[i]])
    o = mesh_obj("cone", bm, m); o.visible_shadow = False
