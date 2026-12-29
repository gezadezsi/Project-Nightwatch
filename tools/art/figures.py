from kit import *

def materials():
    return dict(
        camo=mat("camo", ["3d4228", "5c5f37", "6e5a39", "2b2d20"], 5.5, 0.95, 0.25, stops=[0.0, 0.44, 0.53, 0.6]),
        trousers=mat("trousers", ["4a4a2e", "5e5c3a", "3a3b27"], 6, 0.95, 0.3),
        olive=mat("olive", "4c5130", 9, 0.9, 0.3), web=mat("web", "5f5636", 14, 0.95, 0.4),
        boot=mat("boot", "231b14", 8, 0.55, 0.2), skin=mat("skin", "b98563", 12, 0.6, 0.05),
        hair=mat("hair", "2e2117", 20, 0.7), gun=mat("gun", "1d1f20", 10, 0.38, 0.0, 0.7),
        wood=mat("stockw", "4a2f1b", 9, 0.5, 0.1), glove=mat("glove", "2c2a22", 9, 0.8, 0.2),
        beret=mat("beret", "2f4a2c", 30, 0.9, 0.3), lens=mat("lens", "3a5f6f", 3, 0.08, 0.0, 0.8),
        strap=mat("strap", "3c3a25", 14, 0.9))

# Joint positions for each pose. The figure faces -Y; sides are L (+x) and R (-x).
POSES = {
    "aim": dict(hip=(0, 0.02, .93), chest=(0, -.04, 1.37), head=(-.02, -.12, 1.66),
        knL=(.16, -.24, .52), ftL=(.19, -.34, .09), knR=(-.17, .12, .50), ftR=(-.22, .27, .09),
        elL=(.19, -.40, 1.24), haL=(.0, -.56, 1.40), elR=(-.37, -.02, 1.30), haR=(-.10, -.24, 1.40),
        gun=((-.08, -.04, 1.43), (-.05, -.98, 1.48))),
    "kneel": dict(hip=(0, .06, .55), chest=(0, -.02, .98), head=(-.02, -.10, 1.27),
        knL=(.17, -.34, .52), ftL=(.19, -.36, .09), knR=(-.16, -.02, .10), ftR=(-.19, .42, .10),
        elL=(.19, -.36, .78), haL=(.0, -.52, .99), elR=(-.36, .02, .90), haR=(-.10, -.20, 1.00),
        gun=((-.08, .0, 1.03), (-.05, -.94, 1.09))),
    "patrol": dict(hip=(0, 0, .94), chest=(0, -.02, 1.38), head=(0, -.05, 1.68),
        knL=(.14, -.14, .52), ftL=(.15, -.25, .10), knR=(-.14, .12, .52), ftR=(-.15, .25, .14),
        elL=(.33, -.10, 1.12), haL=(.10, -.30, 1.13), elR=(-.33, .06, 1.10), haR=(-.17, -.14, 1.00),
        gun=((-.24, -.02, .96), (.30, -.50, 1.24))),
    "crouch": dict(hip=(0, .14, .62), chest=(0, -.18, .97), head=(0, -.38, 1.17),
        knL=(.17, -.24, .42), ftL=(.18, -.08, .09), knR=(-.17, .12, .28), ftR=(-.18, .42, .11),
        elL=(.28, -.40, .72), haL=(.06, -.54, .74), elR=(-.36, -.10, .72), haR=(-.14, -.28, .68),
        gun=((-.18, -.12, .66), (.10, -.86, .82))),
}

def rifle(g, M, a, b, scope=False):
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); up = Vector((0, 0, 1))
    u = (up - d * up.dot(d)).normalized(); s = d.cross(u)
    q = Matrix((s, d, u)).transposed().to_euler()
    at = lambda along, lift=0.0: a + d * along + u * lift
    box((.05, .26, .11), at(.02, -.03), M["wood"], g, q, .015)        # stock
    box((.06, .34, .09), at(.30), M["gun"], g, q, .012)               # receiver
    box((.065, .24, .07), at(.58), M["wood"], g, q, .02)              # fore grip
    cyl(at(.68, .01), at(1.06, .01), .016, M["gun"], g)               # barrel
    cyl(at(1.02, .01), at(1.10, .01), .025, M["gun"], g)
    box((.045, .08, .19), at(.37, -.12), M["gun"], g, q, .012)        # magazine
    box((.015, .03, .06), at(.95, .05), M["gun"], g, q, .004)
    if scope:
        cyl(at(.16, .09), at(.48, .09), .032, M["gun"], g)
        ball(at(.485, .09), .028, M["lens"], g, (1, .35, 1))

def soldier(M, pose, at, yaw, hat="helmet", pack=True, scope=False):
    P = {k: (Vector(v) if k != "gun" else v) for k, v in POSES[pose].items()}
    g = empty(at, yaw)
    hip, ch, hd = P["hip"], P["chest"], P["head"]
    v = lambda x, y, z: Vector((x, y, z))
    sh = {s: ch + v(x * .22, 0, .07) for s, x in (("L", 1), ("R", -1))}
    hp = {s: hip + v(x * .11, 0, 0) for s, x in (("L", 1), ("R", -1))}
    mid = hip.lerp(ch, .45)
    torso = [(hip, mid, .16, .155), (mid, ch, .16, .20), (sh["L"], sh["R"], .11, .11)]
    arms, legs = [], []
    for s in "LR":
        arms += [(sh[s], P["el" + s], .095, .072), (P["el" + s], P["ha" + s], .072, .048)]
        legs += [(hp[s], P["kn" + s], .12, .088), (P["kn" + s], P["ft" + s] + v(0, 0, .14), .088, .068)]
    flesh(torso + arms, M["camo"], g, wrinkle=.022)
    flesh(legs + [(hp["L"], hp["R"], .12, .12)], M["trousers"], g, wrinkle=.02)
    for s in "LR":
        ft = P["ft" + s]
        flesh([(ft + v(0, 0, .16), ft, .075, .068), (ft + v(0, .02, -.015), ft + v(0, -.15, -.025), .07, .058)], M["boot"], g, .012)
        ha, el = P["ha" + s], P["el" + s]
        flesh([(ha, ha + (ha - el).normalized() * .055, .047, .04)], M["glove"], g, .01)
        cyl(ha.lerp(el, .2), ha.lerp(el, .08), .056, M["strap"], g)
    # head
    cyl(ch + v(0, 0, .12), hd - v(0, 0, .06), .058, M["skin"], g)
    flesh([(hd + v(0, 0, .015), hd + v(0, -.015, -.045), .10, .075)], M["skin"], g, .008)
    ball(hd + v(0, -.10, -.015), .022, M["skin"], g, (.8, 1.2, 1.1))
    for x in (-.035, .035): ball(hd + v(x, -.093, .015), .011, M["hair"], g, (1.5, .6, .8))
    if hat == "helmet":
        ball(hd + v(0, .012, .045), .138, M["olive"], g, (1, 1.1, .82), 4)
        cyl(hd + v(0, .01, .030), hd + v(0, .01, .055), .148, M["olive"], g, .134, 24)
        cyl(hd + v(0, .01, .056), hd + v(0, .01, .082), .140, M["strap"], g, .132, 24)
    elif hat == "beret":
        ball(hd + v(-.025, .005, .085), .125, M["beret"], g, (1.12, 1.1, .42), 4, (0, -.22, 0))
        cyl(hd + v(0, 0, .055), hd + v(0, 0, .08), .104, M["strap"], g)
    else:
        ball(hd + v(0, .02, .04), .108, M["hair"], g, (1, 1.05, .9))
    # webbing: belt, braces, pouches
    for z, r in ((.06, .168),):
        cyl(hip + v(0, 0, z - .03), hip + v(0, 0, z + .035), r, M["web"], g)
    for x in (-.11, .11):
        flesh([(hip + v(x, -.14, .08), mid + v(x, -.165, .03), .017, .017),
               (mid + v(x, -.165, .03), ch + v(x, -.17, .12), .017, .017),
               (ch + v(x, -.17, .12), ch + v(x, .0, .2), .017, .017)], M["web"], g, .01)
    for x in (-.13, -.045, .045, .13):
        box((.075, .065, .11), hip + v(x, -.165, .09), M["web"], g, bevel=.02)
    box((.09, .12, .14), hip + v(.19, .02, .02), M["olive"], g, bevel=.025)
    cyl(hip + v(-.18, .10, -.08), hip + v(-.18, .10, .08), .05, M["strap"], g)
    if pack:
        back = mid.lerp(ch, .55) + v(0, .24, 0)
        box((.30, .17, .34), back, M["olive"], g, bevel=.06)
        box((.22, .06, .15), back + v(0, .10, -.06), M["web"], g, bevel=.025)
        cyl(back + v(-.18, .01, .22), back + v(.18, .01, .22), .065, M["strap"], g)
    rifle(g, M, *P["gun"], scope=scope)
    return g

def alien(at, yaw):
    """Our own design: tall, hunched, plated head with four eyes, long forearms."""
    skin = mat("ahide", ["5d6e63", "41504a", "77836f"], 7, 0.5, 0.35)
    plate = mat("aplate", "2a2f36", 9, 0.35, 0.2, 0.4)
    eye = mat("aeye", "ffb020", 3, 0.3)
    b = eye.node_tree.nodes["Principled BSDF"]
    b.inputs["Emission Color"].default_value = lin("ffa010"); b.inputs["Emission Strength"].default_value = 3
    g = empty(at, yaw); v = lambda *a: Vector(a)
    hip, ch, hd = v(0, .14, .98), v(0, -.05, 1.46), v(0, -.33, 1.68)
    parts = [(hip, ch, .11, .21), (ch, hd, .09, .09)]
    for x in (1, -1):
        sh = ch + v(x * .27, 0, .06); el = v(x * .48, -.08, 1.05); ha = v(x * .40, -.38, .66)
        parts += [(ch, sh, .13, .10), (sh, el, .085, .055), (el, ha, .07, .042)]
        kn = v(x * .20, -.20, .66); an = v(x * .19, .22, .34); ft = v(x * .20, .02, .05)
        parts += [(hip, kn, .10, .062), (kn, an, .062, .042), (an, ft, .042, .04)]
        for dx in (-.05, 0, .05):
            flesh([(ha, ha + v(dx * 1.6, -.10, -.15), .024, .008)], skin, g, .007)
            flesh([(ft, ft + v(dx * 1.8, -.17, -.035), .032, .012)], skin, g, .008)
        for k in range(3):
            ball(sh + v(x * .02 * k, .02 + .05 * k, .06 - .03 * k), .085 - .015 * k, plate, g, (1.3, 1, .6))
    flesh(parts, skin, g, .014, .016)
    flesh([(hd, hd + v(0, .24, .12), .125, .07), (hd, hd + v(0, -.09, -.05), .11, .07)], skin, g, .01)
    ball(hd + v(0, .05, .07), .135, plate, g, (.95, 1.5, .6))
    for x, z, r in ((.055, .012, .026), (-.055, .012, .026), (.095, -.028, .017), (-.095, -.028, .017)):
        ball(hd + v(x, -.125, z), r, eye, g)
    for k in range(6):
        p = hip.lerp(ch, k / 5)
        ball(p + v(0, .16 + .02 * math.sin(k), .02), .04, plate, g, (.8, 1.2, 1))
    return g
