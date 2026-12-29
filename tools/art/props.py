from kit import *

def height(x, y): return 0.0

def rock(at, r):
    o = ball(at, r, mat("rock", ["5d594e", "7a7466", "55533f"], 1.8, .92, .6), scale=(1.3, 1, .75), sub=4, rot=(0, 0, R.uniform(0, 6)))
    for v in o.data.vertices:
        v.co *= 1 + noise.noise(v.co * (1.8 / r) + Vector(at)) * .42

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
