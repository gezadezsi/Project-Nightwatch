"""The three armour suits: a dark undersuit with angular, layered plates and a close helmet."""
from stage import *
from figures import materials
from rig import *

def hull(points, m, bevel=.008):
    """A faceted plate: the smallest solid around the points."""
    bm = bmesh.new()
    verts = [bm.verts.new(p) for p in points]
    made = bmesh.ops.convex_hull(bm, input=verts)
    loose = {v for v in made["geom_interior"] + made["geom_unused"] if isinstance(v, bmesh.types.BMVert) and v.is_valid}
    if loose: bmesh.ops.delete(bm, geom=list(loose), context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = mesh_obj("plate", bm, m)
    if bevel:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 1
    return o

def mirrored(points):
    """A shape that is the same left and right, from its left half."""
    return points + [V(-p.x, p.y, p.z) for p in points if abs(p.x) > 1e-4]

def along(a, b, sections, m, front=V(0, -1, 0)):
    """A plate down a limb. Each section is (how far along, half width, how far out, depth)."""
    d = (b - a).normalized()
    out = (front - d * front.dot(d)).normalized(); side = d.cross(out)
    points = []
    for t, w, r, depth in sections:
        c = a.lerp(b, t)
        for s in (-1, 1):
            points.append(c + side * s * w + out * (r - depth))
            points.append(c + side * s * w * .55 + out * r)
    return hull(points, m)

LOOKS = {
    # plate, its lighter face, undersuit, the light of the visor and lamps
    "personal": (["66755f", "71816a", "5a6854"], "94a58a", "2c3032", "66d9e8"),
    "power": (["555c66", "606874", "4a515a"], "8d97a6", "222529", "ff9a2e"),
    "flight": (["53647c", "5d6f89", "49586e"], "7f93ac", "232832", "58c8ff"),
}

def suit(M, J, kind):
    plates, face_colour, under_colour, light_colour = LOOKS[kind]
    plate = mat("arm_" + kind, plates, 4, .38, .04, .65)
    trim = mat("armt_" + kind, face_colour, 7, .3, .03, .7)
    under = mat("armu_" + kind, under_colour, 30, .75, .25)
    glow = mat("armg_" + kind, light_colour, 2, .12, 0, .5)
    heavy = kind != "personal"
    k = 1.14 if heavy else 1.0

    # The soldier underneath, all in the undersuit; his head is replaced by the helmet.
    M = dict(M, camo=under, trousers=under, web=under, glove=under, boot=plate, olive=under, strap=under)
    # His own head and rifle go, and so do the buttons and pads the plates replace.
    out = []
    for o, w in build(M, J, "none", False):
        if w in ("gun", "head") or o.name.startswith(("ball", "brace")): bpy.data.objects.remove(o)
        else: out.append((o, w))
    def add(o, w): out.append((o, w)); return o

    hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
    def at(base, x, y, z): return base + V(x, y, z)

    # ---- helmet: a narrow faceted shell, a brow, one thin visor slit and a breather
    add(cyl(ch + V(0, .005, .11), hd - V(0, 0, .06), .066, under, seg=12), "head")
    shell = [at(hd, x, y, z) for x, y, z in (
        (.055, -.045, .135), (.06, .06, .14), (.098, -.06, .06), (.104, .06, .065), (.096, -.07, -.02), (.102, .07, -.03),
        (.062, -.065, -.092), (.075, .075, -.075), (0, -.06, .15), (0, .08, .138), (0, .122, .03), (0, .105, -.07))]
    add(hull(mirrored(shell), plate, .012), "head")
    add(hull(mirrored([at(hd, x, y, z) for x, y, z in (
        (.1, -.07, .052), (.082, -.115, .052), (0, -.13, .06), (.075, -.085, .085), (0, -.105, .098))]), trim, .004), "head")
    add(hull(mirrored([at(hd, x, y, z) for x, y, z in (
        (.094, -.075, .045), (.078, -.116, .042), (0, -.133, .044), (.074, -.11, .012), (0, -.127, .004), (.09, -.07, .016))]), glow, .002), "head")
    add(hull(mirrored([at(hd, x, y, z) for x, y, z in (
        (.088, -.07, .004), (.062, -.108, 0), (0, -.128, -.008), (.05, -.098, -.072), (0, -.112, -.098), (.078, -.06, -.07))]), trim, .006), "head")
    for x in (-1, 1):
        add(cyl(hd + V(x * .093, .01, .0), hd + V(x * .122, .01, 0), .036, trim, seg=8), "head")
        if heavy: add(box((.012, .018, .09), hd + V(x * .112, .045, .085), plate, rot=(-.35, 0, 0), bevel=.003), "head")
    add(box((.02, .11, .022), hd + V(0, .02, .15), trim, bevel=.005), "head")

    # ---- chest: two angled slabs meeting on a ridge, a gorget and a segmented belly
    chest = [at(ch, x, y, z) for x, y, z in (
        (.085, -.13, .1), (.19 * k, -.1, .055), (.178 * k, -.15, -.03), (.1, -.185, -.14), (0, -.2, .075), (0, -.238 - .02 * heavy, -.05),
        (0, -.205, -.16), (.17 * k, -.02, .06), (.14, -.03, -.16))]
    add(hull(mirrored(chest), plate, .012), "spine")
    for s in (-1, 1):
        add(hull([at(ch, s * x, y, z) for x, y, z in (
            (.018, -.232, .035), (.135, -.17, .045), (.14, -.18, -.035), (.022, -.246, -.07), (.018, -.2, .03), (.13, -.15, -.03))], trim, .004), "spine")
    add(box((.05, .02, .016), ch + V(0, -.245 - .02 * heavy, -.115), glow, bevel=.004), "spine")
    add(hull(mirrored([at(ch, x, y, z) for x, y, z in (
        (.1, -.07, .12), (.1, .08, .14), (0, -.15, .08), (0, .11, .17), (.16, 0, .09), (.06, -.05, .165))]), plate, .008), "spine")
    for i, (dz, w) in enumerate(((.105, .118), (.055, .106), (.008, .112))):
        c = hip + V(0, 0, dz)
        add(hull(mirrored([at(c, x, y, z) for x, y, z in (
            (w, -.125, .022), (0, -.185, .024), (w, -.115, -.02), (0, -.17, -.02), (w * 1.25, -.02, .02), (w * 1.25, -.02, -.02))]), trim if i == 1 else plate, .005), "spine")

    # ---- back: a shaped shell with a power unit
    add(hull(mirrored([at(ch, x, y, z) for x, y, z in (
        (.17 * k, .09, .08), (.15, .17, .02), (.11, .16, -.2), (0, .2, .1), (0, .215, -.17), (.17, .02, -.1))]), plate, .012), "spine")
    add(hull(mirrored([at(ch, x, y, z) for x, y, z in (
        (.095 * k, .17, .06), (.085 * k, .255 + .02 * heavy, .02), (.07, .25, -.15), (.085, .17, -.17))]), trim, .01), "spine")
    for x in (-.045, .045):
        add(box((.018, .012, .1), ch + V(x, .262 + .02 * heavy, -.06), glow, bevel=.003), "spine")

    # ---- hips: belt, a front guard and one plate on each side
    add(cyl(hip + V(0, 0, -.025), hip + V(0, 0, .02), .162, plate, seg=10), "hips")
    add(hull(mirrored([at(hip, x, y, z) for x, y, z in (
        (.08, -.15, .01), (0, -.19, .015), (.05, -.16, -.11), (0, -.18, -.14), (.07, -.11, -.01))]), plate, .008), "hips")
    for x in (-1, 1):
        add(hull([at(hip, x * px, py, pz) for px, py, pz in (
            (.15, -.08, .015), (.15, .08, .015), (.205, -.07, -.1), (.205, .07, -.1), (.17, -.05, -.15), (.17, .05, -.15))], plate, .008), "hips")

    for s, x in (("L", 1), ("R", -1)):
        sh, el, ha, kn, ft, hp = (J[n + s] for n in ("sh", "el", "ha", "kn", "ft", "hp"))
        # Shoulder: two overlapping wedges that slope down and away.
        for i, (out_, down, w) in enumerate(((.0, .0, .092), (.028, -.062, .08))):
            c = sh + V(x * out_, 0, down)
            add(hull([at(c, x * px * k, py * k, pz * k) for px, py, pz in (
                (-.055, -w, .072), (-.055, w, .072), (.045, -w * .85, .062), (.045, w * .85, .062),
                (.098, -w * .6, -.02), (.098, w * .6, -.02), (.03, -w, -.005), (.03, w, -.005), (-.05, -w * .7, .03), (-.05, w * .7, .03))],
                plate if i == 0 else trim, .009), "spine")
        away = V(x, -.25, 0)
        add(along(sh, el, [(.42, .036, .083 * k, .04), (.6, .046, .09 * k, .045), (.86, .034, .078 * k, .04)], plate, away), "arm" + s)
        add(along(el, ha, [(.12, .044, .078 * k, .05), (.4, .056 * k, .09 * k, .06), (.9, .034, .062 * k, .04)], plate, away), "fore" + s)
        add(along(el, ha, [(.3, .018, .096 * k, .02), (.75, .014, .08 * k, .02)], glow if heavy and s == "L" else trim, away), "fore" + s)
        add(box((.075, .07, .045), ha + (ha - el).normalized() * .03 + V(0, -.02, .012), plate, bevel=.012), "fore" + s)
        add(along(hp, kn, [(.14, .062 * k, .118 * k, .06), (.45, .072 * k, .128 * k, .07), (.84, .046, .098 * k, .045)], plate), "thigh" + s)
        add(along(hp, kn, [(.22, .022, .134 * k, .02), (.7, .018, .122 * k, .02)], trim), "thigh" + s)
        add(hull([kn + V(px, py, pz) for px, py, pz in (
            (-.052, -.06, .045), (.052, -.06, .045), (0, -.12 * k, .03), (-.048, -.075, -.045), (.048, -.075, -.045), (0, -.115 * k, -.055), (0, -.07, .085))], trim, .007), "shin" + s)
        ankle = ft + V(0, 0, .09)
        add(along(kn, ankle, [(.16, .05, .09 * k, .05), (.42, .066 * k, .112 * k, .07), (.95, .048, .09 * k, .05)], plate), "shin" + s)
        add(along(kn, ankle, [(.28, .012, .122 * k, .015), (.82, .01, .098 * k, .015)], glow if heavy else trim), "shin" + s)
        add(hull([ft + V(px * k, py, pz) for px, py, pz in (
            (-.066, .07, .12), (.066, .07, .12), (-.06, -.09, .11), (.06, -.09, .11), (-.078, .08, -.015), (.078, .08, -.015),
            (-.07, -.19, -.015), (.07, -.19, -.015), (-.045, -.18, .045), (.045, -.18, .045))], plate, .012), "foot" + s)

    if kind == "flight":
        for x in (-1, 1):
            add(cyl(ch + V(x * .14, .27, -.24), ch + V(x * .14, .27, .1), .066, plate, seg=10), "spine")
            add(cyl(ch + V(x * .14, .27, .1), ch + V(x * .14, .27, .16), .066, trim, r2=.025, seg=10), "spine")
            add(cyl(ch + V(x * .14, .27, -.3), ch + V(x * .14, .27, -.24), .046, glow, r2=.058, seg=10), "spine")
            # A swept fin.
            add(hull([ch + V(x * px, py, pz) for px, py, pz in (
                (.19, .25, .06), (.19, .29, .06), (.19, .27, -.1), (.46, .3, .2), (.46, .315, .2), (.4, .3, .07))], trim, .003), "spine")
    return out

def armoured(M, J): return suit(M, J, "personal")
def power(M, J): return suit(M, J, "power")
def flight(M, J): return suit(M, J, "flight")
