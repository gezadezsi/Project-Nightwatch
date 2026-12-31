"""Writes every model the battles use into game/assets/military. Run: python3 tools/art/models.py [name...]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "game", "assets", "military")
sys.path.insert(0, HERE)
from stage import *
from figures import materials
from rig import *
import props

# ---------------------------------------------------------------- humanoid poses
# A "hold" says what the hands are doing: a rifle, a pistol, or nothing.
def hands(hold, gun):
    d = (gun[1] - gun[0]).normalized()
    front, back = (.57, .24) if hold == "rifle" else (.27, .23)
    return gun[0] + d * front + V(.02, 0, -.04), gun[0] + d * back + V(-.02, 0, -.06)

def carried(hold, dz, swing=0.0):
    """Gun and hand targets while not aiming."""
    if hold == "none":
        gun = (V(-.3, .02, .9), V(-.3, -.9, .9))
        return gun, V(.30, -.02 + swing, .86 + dz), V(-.30, -.02 - swing, .86 + dz)
    if hold == "rifle": gun = (V(-.22, -.03, 1.02 + dz), V(.55, -.75, 1.33 + dz))
    else: gun = (V(-.08, -.08, .90 + dz), V(-.05, -1.0, .80 + dz))
    return (gun,) + hands(hold, gun)

def stand(hold, dz=0.0, lean=0.0):
    gun, hl, hr = carried(hold, dz)
    return pose(V(0, .01, .93 + dz * .5), V(0, -.01 - lean, 1.38 + dz), V(0, -.04 - lean * 1.6, 1.69 + dz),
                V(.15, -.06, 0), V(-.15, .08, 0), hl, hr, gun)

def gait(hold, p, stride, lift, duty, hip_z, lean, bob_size):
    """p runs 0..1 over two steps; duty is the part of the time a foot is on the ground."""
    feet = []
    for off in (0.0, .5):
        q = (p + off) % 1
        if q < duty: y, z = -stride / 2 + stride * (q / duty), 0.0
        else: r = (q - duty) / (1 - duty); y, z = stride / 2 - stride * smooth(r), lift * math.sin(math.pi * r)
        feet.append((y, z))
    bob = bob_size * math.cos(p * 4 * math.pi)
    gun, hl, hr = carried(hold, bob - .06 - lean * .2, .24 * math.sin(p * 6.283) * (stride / .66))
    if hold != "none":
        shift = V(0, -lean * .7, 0); gun = (gun[0] + shift, gun[1] + shift); hl, hr = hl + shift, hr + shift
    return pose(V(0, .02, hip_z + bob), V(.02 * math.sin(p * 6.283), -.08 - lean, hip_z + .43 + bob),
                V(0, -.14 - lean * 1.5, hip_z + .73 + bob),
                V(.13, feet[0][0], feet[0][1]), V(-.13, feet[1][0], feet[1][1]), hl, hr, gun)

def walk(hold, p): return gait(hold, p, .66, .15, .6, .88, 0.0, .025)
def run(hold, p): return gait(hold, p, .90, .30, .36, .86, .16, -.045)

def aim(hold, kneel, kick=0.0):
    k = V(0, kick, kick * .5)
    ahead = V(0, 0, 0) if hold == "rifle" else V(.05, -.28, .08)
    if kneel:
        base = V(-.09, -.02, 1.04) + ahead
        args = (V(0, .06, .54), V(0, -.02 + kick, .98), V(-.035, -.10, 1.27), V(.17, -.36, 0), V(-.17, .44, 0))
        knees = (V(0, -1, .3), V(0, -.15, -1))
    else:
        base = V(-.09, -.03, 1.43) + ahead
        args = (V(0, .02, .92), V(0, -.06 + kick, 1.37), V(-.035, -.13, 1.66), V(.19, -.34, 0), V(-.22, .27, 0))
        knees = (V(0, -1, 0), V(0, -1, 0))
    gun = (base + k, base + V(.04, -.94, .05) + k * 2.2)
    if hold == "none":                       # fists up
        chest = args[1]
        return pose(*args, chest + V(.14, -.32, .02), chest + V(-.14, -.26, -.02), gun, (V(.6, 0, -1), V(-.6, 0, -1)), knees)
    hl, hr = hands(hold, gun)
    return pose(*args, hl, hr, gun, (V(.5, 0, -1), V(-1, .2, -.3)), knees)

def hit(hold, kneel, t):
    """Knocked back and doubling over, then upright again."""
    base = aim(hold, True) if kneel else stand(hold)
    s = math.sin(math.pi * min(1, t * 1.15)) ** .7 * (1 - t * .25)
    moved = dict(base)
    for k in base:
        if k.startswith(("chest", "head", "sh", "el", "ha", "gun")):
            h = max(0, base[k].z - base["hip"].z)
            moved[k] = base[k] + V(.05 * h, .34 * h, -.10 * h) * s
    moved["hip"] = base["hip"] + V(0, .05 * s, -.06 * s)
    return moved

def throw(hold, t):
    """The right arm draws back and swings over; the weapon hangs from the left."""
    base = stand(hold)
    keys = [(0.0, V(-.3, 0, .95), 0.0), (.38, V(-.34, .38, 1.66), .14), (.6, V(-.22, -.42, 1.82), -.16), (.8, V(-.14, -.46, 1.05), -.2), (1.0, V(-.3, 0, .95), 0.0)]
    for (a, pa, la), (b, pb, lb) in zip(keys, keys[1:]):
        if t <= b:
            f = smooth((t - a) / (b - a)); hand = pa.lerp(pb, f); lean = la + (lb - la) * f; break
    gun = (V(.12, -.12, .98), V(.3, -.85, .5)) if hold != "none" else base["gunA"] and (base["gunA"], base["gunB"])
    d = (gun[1] - gun[0]).normalized()
    left = gun[0] + d * .24 if hold != "none" else V(.28, -.2 - lean, 1.05)
    return pose(V(0, .0, .92), V(0, .0 + lean, 1.37), V(0, -.04 + lean * 1.4, 1.67),
                V(.17, -.30, 0), V(-.18, .26, 0), left, hand, gun)

def strike(hold, t):
    """A lunge with the right arm."""
    reach = math.sin(math.pi * t) ** 1.5
    base = stand(hold)
    gun = (base["gunA"] + V(.1, 0, -.05), base["gunB"] + V(.1, 0, -.05))
    left = base["haL"]
    return pose(V(0, -.14 * reach, .92 - .06 * reach), V(0, -.36 * reach, 1.35), V(0, -.50 * reach, 1.63),
                V(.16, -.36 * reach - .06, 0), V(-.17, .20, 0),
                left, V(-.28, -.02, 1.3).lerp(V(-.02, -1.0, 1.25), reach), gun)

def dead_back(hold):
    return pose(V(0, .25, .17), V(0, .70, .15), V(.06, 1.0, .12), V(.26, -.55, .02), V(-.2, -.62, .02),
                V(.66, .55, .06), V(-.62, .30, .06), (V(-.75, -.05, .05), V(.1, -.6, .05)),
                (V(.3, .2, -1), V(-.3, .2, -1)), (V(.2, 0, 1), V(-.2, 0, 1)))

def dead_front(hold):
    return pose(V(0, -.25, .17), V(0, -.70, .15), V(.07, -1.0, .12), V(.22, .50, -.04), V(-.24, .60, -.04),
                V(.50, -1.05, .05), V(-.55, -.40, .05), (V(-.55, -.85, .04), V(-.35, -1.75, .04)),
                (V(1, 0, 0), V(-1, 0, 0)), (V(.2, 0, -1), V(-.2, 0, -1)))

def fall(hold, end, mid, t):
    if t < .45: return blend(stand(hold), mid, smooth(t / .45))
    return blend(mid, end, smooth((t - .45) / .55) if t < 1 else 1)

def seq(n, f): return [f(i / (n - 1)) for i in range(n)]

def humanoid_clips(holds):
    rest = pose(V(0, 0, .93), V(0, 0, 1.38), V(0, -.01, 1.69), V(.15, 0, 0), V(-.15, 0, 0),
                V(.55, -.02, .93), V(-.55, -.02, .93), (V(-.6, 0, .9), V(-.6, -1, .9)))
    out = {}
    for h in holds:
        kick = lambda kneel: seq(10, lambda t: aim(h, kneel, .05 * max(0, 1 - t * 2.2)))
        c = {
            "idle": seq(73, lambda t: stand(h, .007 * math.sin(t * 6.283 * 2), .012 * math.sin(t * 6.283))),
            "walk": seq(25, lambda t: walk(h, t)),
            "run": seq(17, lambda t: run(h, t)),
            "kneel": seq(11, lambda t: blend(stand(h), aim(h, True), smooth(t))),
            "kneelidle": seq(49, lambda t: aim(h, True, .006 * math.sin(t * 6.283))),
            "raise": seq(7, lambda t: blend(stand(h), aim(h, False), smooth(t))),
            "fire": kick(False), "firekneel": kick(True),
            "hit": seq(13, lambda t: hit(h, False, t)), "hitkneel": seq(13, lambda t: hit(h, True, t)),
            "throw": seq(22, lambda t: throw(h, t)),
            "strike": seq(15, lambda t: strike(h, t)),
            "die": seq(21, lambda t: fall(h, dead_back(h), hit(h, False, .45), t)),
            "diefront": seq(21, lambda t: fall(h, dead_front(h), aim(h, True), t)),
        }
        out.update({f"{h}_{k}": v for k, v in c.items()})
    return rest, out

# ---------------------------------------------------------------- civilians: they do not stand like soldiers
def civilian_idle(t):
    """Shifts from foot to foot, tilts the head about and shades the eyes to peer at the sky."""
    sway = math.sin(t * 6.283 * 2)
    peer = smooth((t - .5) / .1) * smooth((.82 - t) / .1)
    hip = V(.05 * sway, .01, .93 - .008 * abs(sway))
    chest = V(.025 * sway, -.01, 1.38)
    head = chest + V(.07 * math.sin(t * 6.283 * 3), -.03 + .07 * peer, .31)
    hl = V(.30, -.02, .86).lerp(V(.20, .05, 1.02), .5 + .5 * sway)
    hr = V(-.30, -.02, .86).lerp(V(-.08, -.24, 1.76), peer)
    return pose(hip, chest, head, V(.15, -.06, 0), V(-.15, .08, 0), hl, hr, carried("none", 0.0)[0])

def civilian_cower(t):
    """Down on one knee, bent over, arms over the head, shaking."""
    shake = .016 * math.sin(t * 6.283 * 6)
    bend = .03 * math.sin(t * 6.283)
    hip = V(0, .10, .46)
    chest = V(shake, -.17, .82 - bend)
    head = V(shake * 1.6, -.40, .97 - bend * 1.5)
    hl = head + V(.10 + shake, .02, .14); hr = head + V(-.10 + shake, .02, .14)
    return pose(hip, chest, head, V(.17, -.30, 0), V(-.17, .42, 0), hl, hr, carried("none", 0.0)[0],
                (V(1, -.6, 0), V(-1, -.6, 0)), (V(0, -1, .3), V(0, -.15, -1)))

def civilian_flee(p):
    """A headlong run with both arms waving overhead."""
    J = run("none", p)
    wave = math.sin(p * 6.283)
    for s, x in (("L", 1), ("R", -1)):
        hand = J["chest"] + V(x * .34 + .09 * wave, -.02, .40 + .12 * x * wave)
        J["el" + s], J["ha" + s] = ik(J["sh" + s], hand, UA, FA, V(x, .2, -.5))
    return J

def civilian_clips():
    rest, out = humanoid_clips(("none",))
    out["none_idle"] = seq(145, civilian_idle)
    out["none_cower"] = seq(49, civilian_cower)
    out["none_flee"] = seq(17, civilian_flee)
    return rest, out

# ---------------------------------------------------------------- humanoid bodies
def soldier(M, J, hat="helmet", pack=True, skin=None, hair=None):
    M = dict(M)
    if skin: M["skin"] = mat("skin" + skin, skin, 12, .6, .05)
    if hair: M["hair"] = mat("hair" + hair, hair, 20, .7)
    return [(o, w) for o, w in build(M, J, hat, pack) if w != "gun"]

def armoured(M, J):
    """Personal armour: grey-green plates over the fatigues and a closed helmet."""
    M = dict(M)
    out = soldier(M, J, "none", False)
    plate = mat("armour", ["4d5a58", "5b6a66", "3f4a49"], 5, .42, .2, .45)
    dark = mat("armourdk", "252b2c", 9, .5, .2, .3)
    visor = mat("visor", "c7862e", 3, .1, 0, .7)
    hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
    out.append((ball(ch + V(0, -.1, -.04), .2, plate, scale=(1.15, .68, .95), sub=4), "spine"))
    out.append((ball(ch + V(0, .1, -.03), .2, plate, scale=(1.15, .66, 1.05), sub=4), "spine"))
    out.append((cyl(mid + V(0, 0, -.07), mid + V(0, 0, .04), .175, dark, seg=20), "spine"))
    out.append((box((.3, .13, .26), mid.lerp(ch, .6) + V(0, .24, 0), dark, bevel=.05), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        out.append((ball(J["sh" + s] + V(x * .035, 0, .035), .115, plate, scale=(1.1, 1.05, .8)), "spine"))
        out.append((ball(J["el" + s].lerp(J["ha" + s], .5), .075, plate, scale=(1, 1, 1.25)), "fore" + s))
        out.append((ball(J["hp" + s].lerp(J["kn" + s], .5) + V(0, -.04, 0), .105, plate, scale=(1, .9, 1.5)), "thigh" + s))
        out.append((ball(J["kn" + s] + V(0, -.06, 0), .08, dark), "shin" + s))
        out.append((ball(J["kn" + s].lerp(J["ft" + s], .55) + V(0, -.03, 0), .082, plate, scale=(1, .95, 1.5)), "shin" + s))
    out.append((ball(hd + V(0, .005, .02), .155, plate, scale=(1, 1.08, .98), sub=4), "head"))
    out.append((ball(hd + V(0, -.105, .012), .088, visor, scale=(1.25, .75, .6), sub=4), "head"))
    out.append((box((.1, .06, .05), hd + V(0, -.12, -.075), dark, bevel=.015), "head"))
    return out

def limbs(out, J, M_arm, M_leg, M_hand, M_boot, arm, leg, wrinkle=.018):
    hip = J["hip"]
    for s in "LR":
        sh, el, ha, kn, ft, hp = (J[n + s] for n in ("sh", "el", "ha", "kn", "ft", "hp"))
        out.append((capsules("arm" + s, [(sh, el, arm[0], arm[1]), (el, ha, arm[1], arm[2])], M_arm, .018, wrinkle),
                    ("limb", "spine", "arm" + s, "fore" + s, sh, el)))
        out.append((capsules("leg" + s, [(hp, kn, leg[0], leg[1]), (kn, ft + V(0, 0, .12), leg[1], leg[2])], M_leg, .018, wrinkle),
                    ("limb", "hips", "thigh" + s, "shin" + s, hp, kn)))
        out.append((capsules("boot" + s, [(ft + V(0, 0, .14), ft + V(0, 0, .01), leg[2], leg[2]), (ft + V(0, .02, -.015), ft + V(0, -.15, -.025), leg[2], .055)], M_boot, .012), "foot" + s))
        out.append((capsules("hand" + s, [(ha, ha + (ha - el).normalized() * .06, arm[2], arm[2] * .8)], M_hand, .01), "fore" + s))

def civilian(shirt, trousers, hair, long_hair=False):
    def make(M, J):
        out = []
        hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
        sm, tm, hm = mat("shirt" + shirt, shirt, 8, .95, .3), mat("tr" + trousers, trousers, 8, .95, .3), mat("hr" + hair, hair, 20, .8)
        shoe = mat("shoe", "2a1f18", 8, .6)
        out.append((capsules("torso", [(hip, mid, .14, .13), (mid, ch, .13, .17), (J["shL"], J["shR"], .085, .085)], sm, .02, .012), "spine"))
        out.append((capsules("pelvis", [(J["hpL"], J["hpR"], .12, .12), (hip, hip, .14, .14)], tm, .02), "hips"))
        limbs(out, J, sm, tm, M["skin"], shoe, (.078, .058, .04), (.105, .075, .055))
        out.append((cyl(ch + V(0, 0, .12), hd - V(0, 0, .06), .052, M["skin"]), "head"))
        for o in face(dict(M, hair=hm), hd): out.append((o, "head"))
        out.append((ball(hd + V(0, .022, .045), .118, hm, scale=(1.02, 1.05, .9), sub=4), "head"))
        if long_hair: out.append((capsules("mane", [(hd + V(0, .07, .02), hd + V(0, .09, -.17), .085, .06)], hm, .012), "head"))
        out.append((cyl(hip + V(0, 0, .03), hip + V(0, 0, .07), .15, mat("belt", "2c2018", 9)), "hips"))
        return out
    return make

def wisp(M, J):
    """Slight and pale, with a swollen head and large dark eyes."""
    skin = mat("wskin", ["8fa79a", "a9bcab", "748f88"], 8, .55, .25)
    suit = mat("wsuit", ["3c3150", "4a3c62", "2e2740"], 6, .5, .2, .2)
    eye = mat("weye", "0b0b12", 3, .08, 0, .6)
    out = []
    hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
    out.append((capsules("torso", [(hip, mid, .085, .075), (mid, ch, .075, .125), (J["shL"], J["shR"], .055, .055)], suit, .016), "spine"))
    out.append((capsules("pelvis", [(J["hpL"], J["hpR"], .08, .08), (hip, hip, .095, .095)], suit, .016), "hips"))
    limbs(out, J, suit, suit, skin, suit, (.052, .036, .028), (.072, .048, .036), .006)
    out.append((cyl(ch + V(0, 0, .1), hd - V(0, 0, .06), .033, skin), "head"))
    out.append((capsules("skull", [(hd + V(0, .03, .085), hd + V(0, -.02, -.055), .185, .05)], skin, .012), "head"))
    for x in (-1, 1): out.append((ball(hd + V(x * .075, -.155, .035), .055, eye, scale=(1.15, .55, .72), rot=(0, x * .35, 0)), "head"))
    dark = mat("wmouth", "26302c", 6, .6)
    for x in (-1, 1):
        out.append((ball(hd + V(x * .014, -.172, -.02), .007, dark, scale=(.7, .6, 1.5)), "head"))
        out.append((ball(hd + V(x * .095, -.178, .055), .009, mat("glint", "e8f4ff", 3, .1)), "head"))
    out.append((box((.05, .014, .007), hd + V(0, -.115, -.078), dark, bevel=.002), "head"))
    seam = mat("wseam", "7d6aa8", 6, .35, 0, .5)
    out.append((capsules("seam", [(hip + V(0, -.094, .06), mid + V(0, -.082, 0), .008, .008), (mid + V(0, -.082, 0), ch + V(0, -.13, 0), .008, .008)], seam, .005), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        ha, el = J["ha" + s], J["el" + s]; along = (ha - el).normalized()
        for k in (-1, 0, 1):
            out.append((capsules("finger", [(ha + along * .035, ha + along * (.13 - abs(k) * .015) + V(k * .032, 0, 0), .011, .006)], skin, .004), "fore" + s))
    out.append((cyl(hip + V(0, 0, .03), hip + V(0, 0, .065), .097, mat("wbelt", "c7a54a", 5, .35, 0, .8)), "hips"))
    # A fitted carapace over the suit, so it reads as a soldier from above: pads, bracers, greaves, a lit core.
    armour = mat("warmour", ["57607a", "6c7690", "454c63"], 4, .3, .15, .7)
    trim = mat("wtrim", "b9c0d6", 5, .25, 0, .8)
    core = mat("wcore", "58ff9a", 3, .2)
    out.append((box((.21, .07, .17), ch + V(0, -.1, -.01), armour, bevel=.035), "spine"))
    out.append((box((.13, .05, .09), ch + V(0, -.095, -.14), armour, bevel=.02), "spine"))
    out.append((ball(ch + V(0, -.14, -.01), .024, core, scale=(1, .5, 1.3)), "spine"))
    out.append((box((.17, .09, .24), ch + V(0, .13, -.03), armour, bevel=.04), "spine"))
    for k in range(3): out.append((box((.05, .02, .03), ch + V(0, .178, .04 - .06 * k), core, bevel=.006), "spine"))
    out.append((cyl(ch + V(0, 0, .075), ch + V(0, 0, .135), .085, armour, r2=.055, seg=16), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        out.append((ball(J["sh" + s] + V(x * .04, 0, .042), .078, armour, scale=(1.25, 1.1, .55), sub=4), "spine"))
        out.append((cyl(J["sh" + s] + V(x * .06, 0, .06), J["sh" + s] + V(x * .17, .02, .13), .022, trim, r2=.003, seg=8), "spine"))
        out.append((cyl(J["el" + s].lerp(J["ha" + s], .3), J["el" + s].lerp(J["ha" + s], .9), .048, armour, r2=.04, seg=12), "fore" + s))
        out.append((cyl(J["el" + s].lerp(J["ha" + s], .82), J["el" + s].lerp(J["ha" + s], .9), .05, trim, seg=12), "fore" + s))
        out.append((cyl(J["kn" + s].lerp(J["ft" + s], .1), J["kn" + s].lerp(J["ft" + s], .85), .058, armour, r2=.05, seg=12), "shin" + s))
        out.append((ball(J["kn" + s] + V(0, -.045, 0), .048, trim), "shin" + s))
        out.append((ball(J["hp" + s].lerp(J["kn" + s], .45) + V(x * .03, -.02, 0), .058, armour, scale=(.9, .9, 1.6)), "thigh" + s))
    # A heavier brow and a ridge over the skull.
    for x in (-1, 1): out.append((capsules("brow", [(hd + V(x * .02, -.168, .085), hd + V(x * .13, -.135, .075), .022, .014)], skin, .005), "head"))
    for k in range(5): out.append((ball(hd + V(0, -.1 + .055 * k, .235 - .006 * (k - 2) ** 2), .022, armour, scale=(.7, 1.5, .8)), "head"))
    return out

def carapace(M, J):
    """Broad and armoured in overlapping red-brown plates, head sunk between the shoulders."""
    hide = mat("chide", ["4a3a34", "5c473b", "3a2e2b"], 7, .7, .5)
    plate = mat("cplate", ["5e2a22", "74362a", "45201b"], 5, .38, .3, .35)
    eye = mat("ceye", "ffd23f", 3, .3, 0, .4)
    out = []
    hip, ch, hd = J["hip"], J["chest"], J["head"]; mid = hip.lerp(ch, .45)
    head = ch.lerp(hd, .6) + V(0, -.05, 0)
    out.append((capsules("torso", [(hip, mid, .17, .19), (mid, ch, .19, .27), (J["shL"], J["shR"], .15, .15)], hide, .022, .02), "spine"))
    out.append((capsules("pelvis", [(J["hpL"], J["hpR"], .15, .15), (hip, hip, .18, .18)], hide, .022), "hips"))
    limbs(out, J, hide, hide, plate, plate, (.125, .10, .07), (.15, .11, .085))
    # A breastplate, two belly bands and a humped back shell.
    out.append((ball(ch + V(0, -.13, -.03), .25, plate, scale=(1.15, .6, .85), sub=4), "spine"))
    for k in range(2):
        out.append((cyl(mid + V(0, -.01, -.02 - .11 * k), mid + V(0, -.01, .06 - .11 * k), .212 - .012 * k, plate, seg=20), "spine"))
    out.append((ball(ch + V(0, .14, -.05), .3, plate, scale=(1.05, .7, 1.05), sub=4), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        out.append((ball(J["sh" + s] + V(x * .05, 0, .06), .155, plate, scale=(1.1, 1, .75)), "spine"))
        out.append((ball(J["el" + s].lerp(J["ha" + s], .55), .095, plate, scale=(1, 1, 1.2)), "fore" + s))
        out.append((ball(J["kn" + s] + V(0, -.07, 0), .085, plate), "shin" + s))
    out.append((capsules("skull", [(head, head + V(0, -.06, -.03), .12, .095)], plate, .012), "head"))
    edge = mat("cedge", "a8583a", 6, .35, .2, .4)
    claw = mat("claw", "d9c9a3", 8, .45, .2)
    for x in (-1, 1): out.append((box((.085, .04, .028), head + V(x * .055, -.14, .04), edge, rot=(0, x * .3, 0), bevel=.008), "head"))
    for k in range(3): out.append((ball(head + V(0, -.02 - .045 * k, .115 - .012 * k), .026, edge, scale=(.9, 1.3, .8)), "head"))
    for k in range(4): out.append((ball(ch + V(0, -.272 + .012 * k, .07 - .07 * k), .03, edge, scale=(2.4, .5, .5)), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        ha, el = J["ha" + s], J["el" + s]; along = (ha - el).normalized()
        for k in (-1, 0, 1):
            out.append((cyl(ha + along * .05 + V(k * .045, 0, 0), ha + along * .16 + V(k * .06, -.02, 0), .02, claw, r2=.002, seg=8), "fore" + s))
        for k in range(3):
            out.append((cyl(J["ft" + s] + V((k - 1) * .045, -.17, 0), J["ft" + s] + V((k - 1) * .06, -.26, -.03), .018, claw, r2=.002, seg=8), "foot" + s))
    for x in (-.05, .05): out.append((ball(head + V(x, -.155, .0), .022, eye), "head"))
    for x in (-1, 1): out.append((cyl(head + V(x * .06, -.1, -.07), head + V(x * .02, -.19, -.13), .022, hide, r2=.004), "head"))
    return out

def wisp_leader(M, J):
    """A silver collar and breastplate mark the one giving orders."""
    out = wisp(M, J)
    silver = mat("silver", "c9d2dc", 6, .25, .1, .85)
    ch, hd = J["chest"], J["head"]
    out.append((cyl(ch + V(0, 0, .09), ch + V(0, 0, .2), .13, silver, r2=.075, seg=20), "spine"))
    out.append((ball(ch + V(0, -.1, -.06), .085, silver, scale=(1.2, .45, 1.1)), "spine"))
    for s, x in (("L", 1), ("R", -1)): out.append((ball(J["sh" + s] + V(x * .02, 0, .03), .07, silver, scale=(1.2, 1, .7)), "spine"))
    return out

def wisp_commander(M, J):
    """Gold crest, high collar and a long red robe."""
    out = wisp(M, J)
    gold = mat("gold", "d9a83c", 6, .28, .1, .85)
    robe = mat("robe", ["7a1c2c", "901f34", "5e1422"], 6, .75, .3)
    hip, ch, hd = J["hip"], J["chest"], J["head"]
    out.append((cyl(ch + V(0, .02, .08), ch + V(0, .06, .26), .11, gold, r2=.17, seg=20), "spine"))
    out.append((cyl(hip + V(0, .01, -.42), hip + V(0, .01, .06), .21, robe, r2=.11, seg=20), "hips"))
    out.append((capsules("cape", [(ch + V(0, .12, .08), hip + V(0, .2, -.05), .1, .16)], robe, .016), "spine"))
    for k in range(5):
        a = (k - 2) * .42
        base = hd + V(math.sin(a) * .15, .05, .17 + math.cos(a) * .03)
        out.append((cyl(base, base + V(math.sin(a) * .09, .06, .14 - abs(k - 2) * .02), .026, gold, r2=.003, seg=8), "head"))
    return out

def carapace_leader(M, J):
    """Silver-edged shell and a pair of horns."""
    out = carapace(M, J)
    silver = mat("silver", "c9d2dc", 6, .25, .1, .85)
    horn = mat("horn", "d9c9a3", 8, .5, .3)
    ch, hd = J["chest"], J["head"]
    head = ch.lerp(hd, .6) + V(0, -.05, 0)
    for s, x in (("L", 1), ("R", -1)):
        out.append((cyl(head + V(x * .08, 0, .08), head + V(x * .24, -.04, .30), .05, horn, r2=.004, seg=10), "head"))
        out.append((ball(J["sh" + s] + V(x * .08, 0, .17), .07, silver), "spine"))
    out.append((ball(ch + V(0, -.27, -.02), .09, silver, scale=(1, .4, 1.2)), "spine"))
    return out

def export(name, parts, rest, anims, bones, size=1024):
    """Bakes the parts into one skinned mesh, poses the rig for every clip and writes the file."""
    import rig as R
    R.BONES = bones
    baked_mesh([o for o, _ in parts])
    for o, _ in parts:
        if len(o.data.polygons) > 500:
            md = o.modifiers.new("d", "DECIMATE"); md.ratio = .24
    baked_mesh([o for o, _ in parts])
    for o, rule in parts: weigh(o, rule)
    select([o for o, _ in parts]); bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active; body.name = "body"
    texture(body, size, name, samples=12)
    arm = bpy.data.armatures.new("rig"); rig = link(bpy.data.objects.new("rig", arm)); select([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    for b in bones:
        e = arm.edit_bones.new(b); e.head = (0, 0, 0); e.tail = (0, .2, 0); e.matrix = frame_of(rest, b); e.length = .2
    bpy.ops.object.mode_set(mode="OBJECT")
    body.parent = rig; body.modifiers.new("a", "ARMATURE").object = rig
    rig.animation_data_create()
    bpy.context.scene.render.fps = FPS
    for pb in rig.pose.bones: pb.rotation_mode = "QUATERNION"
    for clip, poses in anims.items():
        act = bpy.data.actions.new(clip); rig.animation_data.action = act
        prev = {}
        for f, J in enumerate(poses):
            for pb in rig.pose.bones:
                basis = pb.bone.matrix_local.inverted() @ frame_of(J, pb.name)
                loc, q, _ = basis.decompose()
                if pb.name in prev: q.make_compatible(prev[pb.name])
                prev[pb.name] = q
                pb.location = loc; pb.rotation_quaternion = q
                pb.keyframe_insert("location", frame=f); pb.keyframe_insert("rotation_quaternion", frame=f)
        t = rig.animation_data.nla_tracks.new(); t.name = clip
        st = t.strips.new(clip, 0, act); st.name = clip
        rig.animation_data.action = None
    select([rig, body])
    write(os.path.join(OUT, name + ".glb"), export_animation_mode="NLA_TRACKS", export_force_sampling=True)
    print(name, "tris", sum(len(p.vertices) - 2 for p in body.data.polygons), flush=True)

def write(path, **more):
    bpy.ops.export_scene.gltf(filepath=path, use_selection=True, export_image_format="JPEG", export_image_quality=85, **more)

def humanoid(name, make, holds, clips=None):
    setup(64, 64, 12); M = materials()
    rest, anims = clips() if clips else humanoid_clips(holds)
    export(name, make(M, rest), rest, anims, dict(BONES_HUMAN))

BONES_HUMAN = dict(BONES)

# ---------------------------------------------------------------- the skitter: low, fast, four legs
SKIT = {"body": ("rear", "front"), "head": ("neck", "nose")}
for k in range(4):
    SKIT.update({f"up{k}": (f"root{k}", f"knee{k}"), f"low{k}": (f"knee{k}", f"toe{k}")})
ROOTS = [V(.17, -.22, 0), V(-.17, -.22, 0), V(.18, .24, 0), V(-.18, .24, 0)]
TOES = [V(.55, -.55, .03), V(-.55, -.55, .03), V(.58, .50, .03), V(-.58, .50, .03)]

def bug(z=.55, pitch=0.0, toes=None, head=0.0, roll=0.0, flat=False):
    toes = toes or TOES
    J = dict(rear=V(0, .32, z - pitch), front=V(0, -.30, z + pitch))
    J["neck"] = J["front"] + V(0, -.04, .03); J["nose"] = J["neck"] + V(0, -.30, -.06 + head)
    for k, (r, t) in enumerate(zip(ROOTS, toes)):
        J[f"root{k}"] = V(r.x * math.cos(roll), r.y, z + r.x * math.sin(roll) + (pitch if r.y < 0 else -pitch))
        pole = V(t.x * .5, t.y * .2, -1 if flat else 1)
        J[f"knee{k}"], J[f"toe{k}"] = ik(J[f"root{k}"], t, .45, .52, pole)
    return J

def scuttle(p, stride, lift, duty, z):
    toes = []
    for k, t in enumerate(TOES):
        q = (p + (0 if k in (0, 3) else .5)) % 1
        if q < duty: y, h = -stride / 2 + stride * q / duty, 0
        else: r = (q - duty) / (1 - duty); y, h = stride / 2 - stride * smooth(r), lift * math.sin(math.pi * r)
        toes.append(t + V(0, y, h))
    return bug(z + .025 * math.cos(p * 12.566), 0, toes)

def skitter_clips():
    def strike_at(t):
        s = math.sin(math.pi * t)
        toes = [TOES[0] + V(-.3, -.45, .7) * s, TOES[1] + V(.3, -.45, .7) * s, TOES[2], TOES[3]]
        return bug(.55 + .05 * s, .2 * s, [a for a in toes], .12 * s)
    splay = [V(.8, -.6, .03), V(-.8, -.45, .03), V(.75, .65, .03), V(-.85, .4, .03)]
    dead = bug(.17, -.02, splay, -.08, .12, True)
    die = seq(19, lambda t: blend(bug(), dead, smooth(t)))
    clips = {
        "idle": seq(49, lambda t: bug(.55 + .015 * math.sin(t * 6.283), 0, None, .05 * math.sin(t * 12.566))),
        "walk": seq(19, lambda t: scuttle(t, .5, .14, .6, .55)),
        "run": seq(13, lambda t: scuttle(t, .7, .2, .45, .52)),
        "hit": seq(11, lambda t: bug(.55 - .12 * math.sin(math.pi * t), -.1 * math.sin(math.pi * t))),
        "strike": seq(15, strike_at), "die": die, "diefront": die,
    }
    return bug(), {f"none_{k}": v for k, v in clips.items()}

def skitter_parts(J):
    hide = mat("shide", ["b8641f", "d9772b", "8f4a18"], 8, .5, .4)
    dark = mat("sdark", "35190e", 9, .35, .2, .3)
    eye = mat("seye", "c8ff3a", 3, .2, 0, .5)
    out = []
    a, b, n, nose = J["rear"], J["front"], J["neck"], J["nose"]
    out.append((capsules("body", [(a + V(0, .02, .03), a + V(0, -.2, .03), .24, .2), (a + V(0, -.2, .02), b, .17, .19)], hide, .02, .02), "body"))
    for k in range(4):
        out.append((ball(a.lerp(b, k / 3.4) + V(0, 0, .17 - .012 * k), .14 - .012 * k, dark, scale=(1.35, .8, .5)), "body"))
    out.append((capsules("head", [(n, nose, .12, .065)], dark, .012), "head"))
    for x in (-1, 1):
        out.append((ball(nose + V(x * .07, .07, .055), .028, eye), "head"))
        out.append((cyl(nose + V(x * .05, 0, -.01), nose + V(x * .015, -.17, -.06), .025, dark, r2=.004), "head"))
    for k in range(4):
        r, kn, toe = J[f"root{k}"], J[f"knee{k}"], J[f"toe{k}"]
        out.append((capsules(f"up{k}", [(r, kn, .085, .055)], hide, .016), f"up{k}"))
        out.append((capsules(f"low{k}", [(kn, toe, .055, .018)], dark, .012), f"low{k}"))
    return out

def skitter():
    setup(64, 64, 12)
    rest, anims = skitter_clips()
    export("skitter", skitter_parts(rest), rest, anims, SKIT)

# ---------------------------------------------------------------- weapons, in the frame of the gun bone
def gun(name, boxes, rods, mats):
    """boxes: (size x/along/up, along, up, material); rods: (from, to, up, radius, material)."""
    setup(64, 64, 8); M = materials()
    M.update({k: v() for k, v in mats.items()})
    objs = [box((w, l, h), (0, y, z), M[m], bevel=.008) for (w, l, h), y, z, m in boxes]
    objs += [cyl((0, a, z), (0, b, z), r, M[m], seg=10) for a, b, z, r, m in rods]
    baked_mesh(objs); select(objs); bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name
    for m in o.data.materials:
        ramp = next((n for n in m.node_tree.nodes if n.type == "VALTORGB"), None)
        b = m.node_tree.nodes["Principled BSDF"]
        for link_ in list(b.inputs["Base Color"].links): m.node_tree.links.remove(link_)
        b.inputs["Base Color"].default_value = tuple(ramp.color_ramp.elements[1].color)
        for link_ in list(b.inputs["Normal"].links): m.node_tree.links.remove(link_)
    select([o]); write(os.path.join(OUT, name + ".glb"), export_yup=False)

def weapons():
    alloy = dict(alloy=lambda: mat("alloy", "4b4470", 9, .25, 0, .8), glow=lambda: mat("pglow", "58ff6a", 3, .3))
    white = dict(shell=lambda: mat("shell", "9aa0a8", 9, .35, 0, .5), lens=lambda: mat("llens", "ff4438", 3, .2))
    steel = lambda: mat("gsteel", "6c7276", 9, .3, 0, .8)
    black = lambda: mat("gblack", "16181a", 9, .5, 0, .3)
    gun("rifle", [((.05, .2, .1), -.01, -.035, "wood"), ((.052, .09, .14), -.11, -.045, "wood"), ((.056, .018, .15), -.163, -.045, "black"),
                  ((.04, .12, .045), .11, -.01, "wood"), ((.062, .34, .085), .30, 0, "gun"), ((.066, .2, .022), .27, .048, "steel"),
                  ((.068, .09, .03), .33, .012, "black"), ((.02, .025, .025), .38, .02, "steel"),
                  ((.066, .24, .065), .58, 0, "wood"), ((.07, .02, .075), .47, 0, "steel"), ((.07, .02, .07), .70, 0, "steel"),
                  ((.044, .085, .09), .385, -.08, "gun"), ((.044, .085, .07), .40, -.145, "gun"), ((.044, .085, .05), .425, -.19, "gun"),
                  ((.04, .055, .11), .21, -.085, "wood"), ((.012, .1, .01), .29, -.1, "gun"), ((.012, .01, .05), .335, -.075, "gun"), ((.01, .014, .035), .27, -.06, "steel"),
                  ((.014, .02, .07), .95, .045, "gun"), ((.032, .02, .016), .95, .082, "gun"), ((.02, .1, .028), .2, .07, "gun"), ((.008, .02, .022), .16, .095, "steel")],
        [(.68, 1.06, .01, .016, "gun"), (1.02, 1.12, .01, .025, "black"), (1.045, 1.06, .01, .029, "steel"), (1.08, 1.095, .01, .029, "steel"), (.62, .93, .045, .012, "steel")],
        dict(steel=steel, black=black))
    gun("pistol", [((.046, .24, .055), .32, .035, "gun"), ((.042, .2, .03), .31, -.008, "steel"), ((.042, .062, .13), .24, -.07, "wood"),
                   ((.048, .045, .085), .24, -.075, "black"), ((.044, .075, .018), .238, -.142, "steel"),
                   ((.012, .085, .01), .31, -.064, "steel"), ((.012, .01, .042), .352, -.042, "steel"), ((.008, .012, .03), .3, -.036, "black"),
                   ((.012, .022, .02), .425, .072, "black"), ((.03, .018, .02), .215, .072, "black"), ((.048, .05, .022), .36, .045, "black"),
                   *[((.049, .006, .044), .205 + .013 * k, .038, "black") for k in range(4)]],
        [(.42, .475, .035, .016, "steel"), (.47, .48, .035, .01, "black")], dict(steel=steel, black=black))
    gun("plasma_pistol", [((.085, .24, .09), .32, .02, "alloy"), ((.05, .07, .15), .23, -.08, "alloy"), ((.1, .07, .035), .34, .085, "glow"),
                          ((.02, .2, .04), .34, .095, "alloy"), ((.11, .05, .11), .44, .015, "trim"), ((.035, .14, .04), .42, -.05, "trim"),
                          ((.018, .08, .07), .2, .075, "trim"), ((.012, .1, .012), .3, -.085, "trim"),
                          *[((.092, .012, .06), .25 + .03 * k, .02, "trim") for k in range(3)],
                          *[((.014, .05, .05), .62, .02 + z, "trim") for z in (-.055, .055)]],
        [(.44, .66, .02, .034, "alloy"), (.5, .53, .02, .052, "glow"), (.57, .60, .02, .046, "glow"), (.64, .69, .02, .05, "trim"), (.685, .70, .02, .03, "glow"),
         (.16, .2, .02, .03, "glow"), (.4, .62, .075, .01, "trim")],
        dict(trim=lambda: mat("atrim", "8f8ac0", 9, .2, 0, .9), **alloy))
    gun("laser_pistol", [((.06, .24, .075), .32, .03, "shell"), ((.045, .2, .03), .31, -.02, "gun"), ((.042, .065, .14), .24, -.075, "gun"),
                         ((.064, .1, .018), .31, .075, "lens"), ((.012, .085, .01), .31, -.072, "gun"), ((.012, .01, .042), .352, -.05, "gun"),
                         ((.05, .05, .02), .238, -.142, "shell"), ((.01, .025, .025), .43, .08, "gun"), ((.066, .016, .06), .22, .03, "gun"),
                         *[((.063, .008, .04), .37 + .018 * k, .025, "gun") for k in range(3)]],
        [(.44, .54, .03, .02, "gun"), (.47, .49, .03, .03, "shell"), (.505, .515, .03, .028, "shell"), (.53, .57, .03, .026, "lens"), (.17, .2, .03, .03, "gun")], white)
    gun("laser_rifle", [((.06, .2, .12), -.01, -.03, "shell"), ((.052, .06, .16), -.12, -.035, "gun"), ((.08, .44, .11), .36, .0, "shell"),
                        ((.05, .1, .12), .37, -.11, "gun"), ((.042, .06, .12), .21, -.09, "gun"), ((.085, .14, .025), .36, .068, "lens"),
                        ((.03, .2, .03), .36, .115, "gun"), ((.05, .03, .05), .28, .12, "gun"), ((.05, .03, .05), .44, .12, "gun"),
                        ((.07, .16, .05), .66, -.035, "gun"), ((.012, .1, .01), .29, -.105, "gun"), ((.012, .01, .05), .335, -.08, "gun"),
                        ((.03, .12, .04), .11, -.02, "gun"), ((.056, .08, .02), .37, -.175, "lens"),
                        *[((.086, .012, .07), .44 + .03 * k, -.005, "gun") for k in range(4)]],
        [(.55, 1.02, .02, .028, "gun"), (.66, .70, .02, .046, "lens"), (.78, .82, .02, .046, "lens"), (.90, .94, .02, .046, "lens"), (1.0, 1.07, .02, .038, "shell"),
         (1.068, 1.09, .02, .022, "lens"), (.58, 1.0, -.02, .01, "gun")], white)
    for name, (boxes, rods, mats) in GEAR.items(): gun(name, boxes, rods, mats)

def colour(**named): return {k: (lambda k=k, c=c: mat("g_" + k, c, 9, .45, 0, .3)) for k, c in named.items()}

# Everything else a soldier can carry, laid out the same way so it sits in the hand.
GEAR = {
    "rifle_clip": ([((.05, .1, .2), .26, 0, "steel"), ((.055, .12, .03), .26, .11, "brass"), ((.052, .008, .17), .235, 0, "rib"), ((.052, .008, .17), .285, 0, "rib"), ((.02, .05, .025), .265, .13, "tip")], [], colour(steel="33383a", brass="b9923f", rib="1d2022", tip="c07a3a")),
    "pistol_clip": ([((.04, .065, .15), .26, 0, "steel"), ((.045, .08, .025), .26, .085, "brass"), ((.045, .072, .015), .26, -.08, "rib"), ((.02, .035, .022), .265, .105, "tip")], [], colour(steel="33383a", brass="b9923f", rib="1d2022", tip="c07a3a")),
    "plasma_pistol_clip": ([((.09, .12, .16), .26, 0, "alloyc"), ((.1, .05, .1), .26, 0, "glowc"), ((.094, .02, .18), .2, 0, "trimc"), ((.094, .02, .18), .32, 0, "trimc")], [], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "grenade": ([((.03, .03, .09), .31, .06, "steel"), ((.014, .1, .016), .25, .105, "steel"), ((.012, .02, .06), .3, .085, "steel"), ((.125, .012, .012), .26, .055, "rib"), ((.012, .012, .125), .26, 0, "rib")], [(.2, .32, 0, .06, "drab"), (.18, .2, 0, .04, "steel"), (.32, .36, 0, .03, "steel")], colour(drab="4d5a30", steel="6b6f70", rib="2f3820")),
    "alien_grenade": ([], [(.21, .31, 0, .065, "alloyc"), (.245, .275, 0, .075, "glowc"), (.19, .21, 0, .035, "glowc"), (.31, .33, 0, .035, "glowc"), (.225, .235, 0, .08, "edgec"), (.285, .295, 0, .08, "edgec")], colour(alloyc="4b4470", glowc="ff5cd0", edgec="8f8ac0")),
    "smoke_grenade": ([((.03, .03, .08), .36, .05, "steel"), ((.014, .11, .016), .3, .085, "steel")], [(.19, .36, 0, .048, "pale"), (.25, .29, 0, .052, "band"), (.36, .39, 0, .025, "steel"), (.215, .225, 0, .052, "steel"), (.335, .345, 0, .052, "steel")], colour(pale="9aa29a", band="d8d8c8", steel="55595a")),
    "flare": ([((.012, .1, .012), .27, .032, "cap")], [(.14, .4, 0, .03, "red"), (.4, .45, 0, .034, "cap"), (.12, .14, 0, .034, "cap"), (.19, .2, 0, .032, "cap"), (.45, .47, 0, .018, "cap")], colour(red="c0392b", cap="d8b13a")),
    "medikit": ([((.12, .28, .2), .28, 0, "white"), ((.125, .11, .04), .28, 0, "cross"), ((.125, .04, .11), .28, 0, "cross"), ((.05, .1, .03), .28, .12, "dark"), ((.135, .03, .045), .19, .09, "dark"), ((.135, .03, .045), .37, .09, "dark"), ((.03, .025, .06), .22, .12, "dark"), ((.03, .025, .06), .34, .12, "dark")], [], colour(white="e4e1d4", cross="c0392b", dark="3a3c3c")),
    "stun_rod": ([((.05, .08, .05), .44, 0, "yellow"), ((.015, .04, .02), .3, .035, "yellow"), ((.008, .05, .05), .86, 0, "spark")], [(.12, .34, 0, .028, "grip"), (.34, .82, 0, .016, "steel"), (.82, .9, 0, .032, "spark"), (.93, .95, 0, .022, "spark"), (.14, .16, 0, .032, "steel"), (.19, .2, 0, .031, "steel"), (.23, .24, 0, .031, "steel"), (.6, .62, 0, .024, "yellow")], colour(grip="26282a", steel="8d9396", spark="6fd8ff", yellow="d9a71e")),
    # ---- the later guns, their loads and the devices ----
    "heavy_laser": ([((.11, .34, .15), .3, 0, "shell"), ((.08, .14, .18), .03, -.03, "dark"), ((.07, .06, .13), .24, -.12, "dark"), ((.13, .2, .05), .34, .1, "dark"),
                     ((.12, .02, .05), .5, .0, "lens"), ((.14, .09, .11), .56, 0, "dark"), *[((.14, .015, .12), .66 + .05 * k, 0, "shell") for k in range(4)]],
                    [(.55, 1.14, .02, .05, "dark"), (1.12, 1.2, .02, .07, "shell"), (1.195, 1.215, .02, .042, "lens")], colour(shell="9aa0a8", dark="2b2f33", lens="ff4438")),
    "plasma_rifle": ([((.085, .3, .1), .3, .01, "alloyc"), ((.05, .09, .15), .2, -.08, "alloyc"), ((.06, .18, .09), .02, -.02, "trimc"), ((.1, .12, .035), .34, .08, "glowc"),
                      ((.11, .05, .11), .5, .01, "trimc"), ((.04, .14, .05), .42, -.06, "trimc"), *[((.092, .012, .07), .62 + .04 * k, .01, "trimc") for k in range(4)]],
                     [(.44, .98, .01, .028, "alloyc"), (.55, .58, .01, .046, "glowc"), (.8, .83, .01, .042, "glowc"), (.97, 1.02, .01, .034, "glowc")], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "heavy_plasma": ([((.15, .4, .17), .32, .01, "alloyc"), ((.06, .1, .16), .22, -.12, "alloyc"), ((.11, .2, .15), .02, -.02, "trimc"), ((.17, .16, .05), .36, .12, "glowc"),
                      ((.19, .07, .18), .56, .01, "trimc"), ((.06, .2, .07), .44, -.11, "trimc"), *[((.02, .34, .05), .76, z, "trimc") for z in (-.075, .09)]],
                     [(.5, 1.06, .01, .055, "alloyc"), (.62, .66, .01, .085, "glowc"), (.82, .86, .01, .08, "glowc"), (1.05, 1.1, .01, .065, "glowc")], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "stun_launcher": ([((.11, .28, .12), .3, 0, "alloyc"), ((.05, .09, .15), .23, -.1, "alloyc"), ((.13, .1, .04), .3, .08, "glowc"), ((.06, .14, .09), .08, -.02, "trimc")],
                      [(.44, .7, .02, .09, "alloyc"), (.66, .72, .02, .11, "trimc"), (.715, .735, .02, .075, "glowc")], colour(alloyc="4b4470", glowc="59d8ff", trimc="8f8ac0")),
    "guided_launcher": ([((.07, .09, .18), .25, -.13, "trimc"), ((.07, .12, .1), .5, -.11, "trimc"), ((.09, .14, .07), .34, .15, "alloyc"), ((.06, .02, .04), .42, .16, "glowc")],
                        [(-.1, .9, .02, .105, "alloyc"), (-.12, -.06, .02, .125, "trimc"), (.84, .92, .02, .13, "trimc"), (.915, .935, .02, .08, "glowc"), (.34, .4, .02, .115, "trimc")], colour(alloyc="4b4470", glowc="ff5cd0", trimc="8f8ac0")),
    "plasma_rifle_clip": ([((.07, .11, .2), .26, 0, "alloyc"), ((.08, .045, .12), .26, 0, "glowc"), ((.075, .018, .22), .2, 0, "trimc")], [], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "heavy_plasma_clip": ([((.11, .14, .2), .26, 0, "alloyc"), ((.12, .06, .12), .26, 0, "glowc"), ((.115, .02, .22), .19, 0, "trimc"), ((.115, .02, .22), .33, 0, "trimc")], [], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "stun_shell": ([], [(.18, .34, 0, .06, "alloyc"), (.34, .4, 0, .045, "glowc"), (.21, .24, 0, .07, "edgec")], colour(alloyc="4b4470", glowc="59d8ff", edgec="8f8ac0")),
    "guided_bomb": ([((.012, .09, .16), .14, 0, "edgec"), ((.16, .09, .012), .14, 0, "edgec")], [(.1, .4, 0, .055, "alloyc"), (.4, .46, 0, .04, "glowc"), (.46, .49, 0, .02, "glowc"), (.27, .3, 0, .064, "edgec")], colour(alloyc="4b4470", glowc="ff5cd0", edgec="8f8ac0")),
    "motion_scanner": ([((.14, .2, .08), .28, 0, "body"), ((.11, .12, .012), .29, .045, "screen"), ((.02, .02, .014), .29, .055, "blip"), ((.05, .07, .1), .15, -.01, "dark"), ((.03, .03, .08), .39, .06, "dark")], [], colour(body="5d6443", screen="10331f", blip="58ff6a", dark="2b2f33")),
    "psi_amp": ([((.05, .12, .06), .22, 0, "dark"), ((.14, .03, .025), .66, .0, "trimc"), ((.025, .03, .14), .66, .0, "trimc")],
                [(.28, .72, 0, .022, "alloyc"), (.72, .82, 0, .055, "glowc"), (.7, .72, 0, .06, "trimc"), (.38, .41, 0, .035, "glowc"), (.5, .53, 0, .035, "glowc")], colour(alloyc="4b4470", glowc="c07aff", trimc="8f8ac0", dark="26282a")),
    "mind_probe": ([((.1, .16, .06), .28, 0, "alloyc"), ((.07, .08, .012), .28, .035, "glowc"), ((.012, .1, .012), .41, .02, "trimc"), ((.012, .1, .012), .41, -.02, "trimc")], [(.45, .48, 0, .025, "glowc")], colour(alloyc="4b4470", glowc="c07aff", trimc="8f8ac0")),
    "umbrite": ([((.09, .09, .1), .27, 0, "glowc"), ((.06, .06, .15), .34, .02, "deepc"), ((.05, .05, .08), .2, -.02, "deepc"), ((.14, .2, .03), .27, -.075, "base")], [], colour(glowc="ff9a3c", deepc="c0571c", base="3a3c3c")),
    "alien_reactor": ([((.24, .24, .05), .28, -.11, "edgec"), ((.24, .24, .05), .28, .11, "edgec"), *[((.035, .035, .2), .28 + dy, 0, "alloyc") for dy in (-.1, .1)]],
                      [(.21, .35, 0, .075, "glowc"), (.19, .37, 0, .03, "alloyc")], colour(alloyc="4b4470", glowc="ffb030", edgec="8f8ac0")),
    "alien_nav": ([((.22, .22, .05), .28, -.02, "alloyc"), ((.15, .15, .03), .28, .025, "edgec"), ((.07, .07, .04), .28, .055, "glowc"), ((.03, .26, .012), .28, .01, "glowc"), ((.26, .03, .012), .28, .01, "glowc")], [], colour(alloyc="4b4470", glowc="30e0ff", edgec="8f8ac0")),
    "laser_cannon": ([((.18, .34, .18), .24, 0, "dark"), ((.2, .08, .2), .08, 0, "shell"), ((.06, .1, .03), .26, .11, "lens")],
                     [(.4, 1.0, .05, .04, "shell"), (.4, 1.0, -.05, .04, "shell"), (.98, 1.03, .05, .025, "lens"), (.98, 1.03, -.05, .025, "lens"), (.6, .66, 0, .1, "dark")], colour(shell="9aa0a8", dark="2b2f33", lens="ff4438")),
    "plasma_beam": ([((.2, .32, .2), .22, 0, "alloyc"), ((.22, .08, .08), .22, .1, "glowc")], [(.38, .96, 0, .065, "alloyc"), (.5, .55, 0, .11, "trimc"), (.68, .73, 0, .1, "trimc"), (.95, 1.04, 0, .08, "glowc")], colour(alloyc="4b4470", glowc="58ff6a", trimc="8f8ac0")),
    "sunfire_launcher": ([((.3, .36, .12), .24, -.06, "alloyc"), ((.04, .4, .2), .4, .04, "trimc")], [(.1, .9, .08, .085, "alloyc"), (.88, .95, .08, .1, "trimc"), (.945, .965, .08, .065, "glowc")], colour(alloyc="4b4470", glowc="ffb030", trimc="8f8ac0")),
    "sunfire_ball": ([], [(.2, .23, 0, .07, "edgec"), (.23, .35, 0, .095, "glowc"), (.35, .38, 0, .07, "edgec"), (.165, .2, 0, .035, "alloyc"), (.38, .415, 0, .035, "alloyc")], colour(alloyc="4b4470", glowc="ffd060", edgec="8f8ac0")),
    "alien_alloys": ([((.2, .26, .05), .26, -.04, "alloyc"), ((.18, .2, .045), .29, .01, "edge"), ((.12, .14, .04), .23, .055, "alloyc")], [], colour(alloyc="5d5a86", edge="8f8ac0")),
}

# ---------------------------------------------------------------- scenery, each piece centred on its tile
def scenery():
    def piece(name, fn):
        setup(64, 64, 8); materials(); R.seed(hash_of(name))
        fn()
        objs = [o for o in bpy.context.scene.collection.objects if o.type == "MESH"]
        baked_mesh(objs)
        for o in [o for o in bpy.data.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o)
        for o in objs:
            for m in o.data.materials: plain(m)
        select(objs)
        if len(objs) > 1: bpy.ops.object.join()
        o = bpy.context.view_layer.objects.active; o.name = name
        write(os.path.join(OUT, name + ".glb"), export_attributes=False)
        print(name, "tris", sum(len(p.vertices) - 2 for p in o.data.polygons), flush=True)
    def tuft(c1, c2, n, h0, h1, spread):
        for k, c in enumerate((c1, c2)):
            bm = bmesh.new()
            for _ in range(n // 2):
                a = R.uniform(0, 6.3); r = R.uniform(0, spread); h = R.uniform(h0, h1)
                base = V(math.cos(a) * r, math.sin(a) * r, 0); side = V(-math.sin(a), math.cos(a), 0) * .014
                tip = base + V(math.cos(a) * h * .5, math.sin(a) * h * .5, h)
                q = [bm.verts.new(base - side), bm.verts.new(base + side), bm.verts.new(tip)]
                bm.faces.new(q)
                bm.faces.new([bm.verts.new(v.co) for v in reversed(q)])   # seen from both sides
            mesh_obj("tuft", bm, mat(f"{name_of}{k}", c, 5, .9))
    name_of = "t"
    piece("tuft", lambda: tuft("5c6a30", "7d7a40", 30, .07, .17, .12))
    name_of = "b"
    def bush():
        tuft("36522a", "55702f", 160, .25, .7, .6)
        # Many small leaves, so the outline is ragged.
        for k, c in enumerate(("33502a", "466229", "587235")):
            bm = bmesh.new()
            for _ in range(150):
                a = R.uniform(0, 6.3); r = R.uniform(0, .72) ** .7; z = R.uniform(.05, .62) * (1 - r * .5)
                p = V(math.cos(a) * r, math.sin(a) * r, z)
                q = [bm.verts.new(p + V(R.uniform(-.11, .11), R.uniform(-.11, .11), R.uniform(-.05, .07))) for _ in range(3)]
                bm.faces.new(q); bm.faces.new([bm.verts.new(v.co) for v in reversed(q)])
            mesh_obj("leaves", bm, mat(f"leaf{k}", c, 9, .95))
    piece("brush", bush)
    def pine(h):
        props.pine((0, 0), h)
        # A dark core, so the tree reads as a solid shape from a distance.
        cyl((0, 0, h * .22), (0, 0, h * .97), h * .23, mat("needlecore", "223320", 6, .95), r2=.02, seg=11)
    piece("pine", lambda: pine(3.3))
    piece("pine_small", lambda: pine(2.7))
    piece("rubble", lambda: (
        [box((R.uniform(.12, .42), R.uniform(.1, .3), R.uniform(.07, .18)), (R.uniform(-.75, .75), R.uniform(-.75, .75), R.uniform(.03, .14)),
             mat("rb%d" % (i % 3), ("8a4a34", "8d877b", "6e685c")[i % 3], 9), rot=(R.uniform(-.5, .5), R.uniform(-.5, .5), R.uniform(0, 6))) for i in range(26)]))
    piece("stone", lambda: [props.rock((R.uniform(-.6, .6), R.uniform(-.6, .6), .02), R.uniform(.05, .13)) for _ in range(4)])

def hash_of(s): return sum(ord(c) * (i + 1) for i, c in enumerate(s))

def plain(m):
    """Small scenery needs no painted picture: one colour per material."""
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    ramp = next((n for n in nt.nodes if n.type == "VALTORGB"), None)
    if ramp:
        els = ramp.color_ramp.elements
        colour = tuple(els[len(els) // 2].color)
        for name in ("Base Color", "Normal"):
            for link_ in list(b.inputs[name].links): nt.links.remove(link_)
        b.inputs["Base Color"].default_value = colour
    b.inputs["Metallic"].default_value = 0

# ---------------------------------------------------------------- ground and building surfaces that repeat without a seam
def surfaces():
    import numpy as np
    S = 512
    rng = np.random.default_rng(5)
    def noise_(scale, seed_shift=0):
        """Smooth noise that wraps at the edges; scale is the size of its patches in pixels."""
        f = np.fft.fftfreq(S) * S
        fx, fy = np.meshgrid(f, f)
        k = np.sqrt(fx ** 2 + fy ** 2)
        spec = np.fft.fft2(rng.standard_normal((S, S))) * np.exp(-(k * scale / S) ** 2)
        a = np.real(np.fft.ifft2(spec))
        return (a - a.min()) / (a.max() - a.min())
    def rgb(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float)
    def ramp(v, *stops):
        xs = [p for p, _ in stops]; cs = np.array([rgb(c) for _, c in stops])
        return np.stack([np.interp(v, xs, cs[:, i]) for i in range(3)], -1)
    def mixed(*scales):
        a = sum(noise_(s) * w for s, w in scales); return (a - a.min()) / (a.max() - a.min())
    def save(name, a):
        img = bpy.data.images.new(name, S, S, alpha=False)
        px = np.ones((S, S, 4), np.float32); px[..., :3] = np.clip(a / 255, 0, 1)[::-1]
        img.pixels.foreach_set(px.ravel()); img.filepath_raw = os.path.join(OUT, "surf_" + name + ".jpg"); img.file_format = "JPEG"
        bpy.context.scene.render.image_settings.quality = 88; img.save()
    y, x = np.mgrid[0:S, 0:S]
    grain = lambda: (noise_(3) - .5)[..., None]
    save("grass", ramp(mixed((90, .5), (30, .3), (7, .25)), (0, "39421f"), (.4, "4d5628"), (.6, "66662f"), (.85, "7f7342"), (1, "8d8049")) + grain() * 38)
    save("soil", ramp(mixed((60, .5), (16, .35), (5, .2)), (0, "4a3b26"), (.45, "66522f"), (.7, "80683f"), (1, "9a8154")) + grain() * 34)
    save("concrete", ramp(mixed((100, .5), (20, .3), (4, .2)), (0, "5f615c"), (.5, "7b7c74"), (1, "93928a")) + grain() * 22)
    # paving stones, 4 to a side
    cell = S // 4; gap = ((x % cell < 4) | (y % cell < 4))
    tone = rng.uniform(.85, 1.12, (4, 4))[y // cell, x // cell]
    pave = ramp(mixed((50, .5), (8, .3)), (0, "5d5e60"), (1, "87868a")) * tone[..., None] + grain() * 20
    pave[gap] *= .55; save("pavement", pave)
    # floor boards
    w = S // 8; board = x // w
    shift = rng.integers(0, S, 8)[board]
    wood = ramp(mixed((60, .2), (4, .8))[y, (x * 6) % S] * .5 + noise_(30) * .5, (0, "55391f"), (.5, "7a5530"), (1, "94704a"))
    wood = wood * rng.uniform(.82, 1.12, 8)[board][..., None] + grain() * 18
    wood[(x % w < 3) | ((y + shift) % (S // 2) < 3)] *= .5; save("planks", wood)
    # brickwork: 16 courses, 6 bricks long
    ch, bw = S // 16, S // 6
    row = y // ch; bx = (x + (row % 2) * bw // 2) % S
    ids = row * 7 + bx // bw
    brick = ramp(rng.uniform(0, 1, ids.max() + 1)[ids] * .7 + noise_(12) * .3, (0, "6b3527"), (.5, "8a4a34"), (1, "a0654a")) + grain() * 30
    mortar = (y % ch < 5) | (bx % bw < 5); brick[mortar] = rgb("9d9484") + grain()[mortar] * 30; save("brick", brick)
    # metal plates with rivets
    def plates(base, lo, hi, n):
        c = S // n
        m = ramp(mixed((120, .6), (14, .4)), (0, lo), (.5, base), (1, hi))
        m = m * rng.uniform(.9, 1.08, (n, n))[(y // c) % n, (x // c) % n][..., None] + grain() * 14
        m[(x % c < 4) | (y % c < 4)] *= .55
        m[((x % c < 8) | (x % c > c - 6)) & (y % c >= 4) & ((y % c < 8) | (y % c > c - 6))] *= 1.2
        for dx in (16, c - 14):
            for dy in (16, c - 14):
                m[((x % c - dx) ** 2 + (y % c - dy) ** 2) < 20] *= 1.45
        return m
    save("hull", plates("6b7584", "4f5866", "85909e", 3))
    save("deck", plates("474d5a", "343944", "59606e", 4))
    ripple = mixed((40, .6), (12, .4))
    save("water", ramp(ripple, (0, "1c3f52"), (.55, "2b5a6e"), (.8, "3f7486"), (1, "86aeb4")))

SOLDIERS = {
    "soldier": soldier,
    "soldier_b": lambda M, J: soldier(M, J, "beret", True, "8a5a3c", "1c130d"),
    "soldier_c": lambda M, J: soldier(M, J, "none", True, "d4a27c", "9a6a2c"),
    "soldier_d": lambda M, J: soldier(M, J, "helmet", False, "6a432c", "140e0a"),
}

# ---------------------------------------------------------------- the heavy suits and the vehicles
def power(M, J, jets=False):
    """Powered armour: the armoured figure with heavier plates; flight armour adds jets on the back."""
    out = armoured(M, J)
    plate = mat("powerp" + str(jets), ["55606a", "65727d", "454f58"] if not jets else ["8a6a34", "9c7a40", "73582c"], 3, .35, .1, .6)
    dark = mat("powerd", "1b1e22", 5, .5, 0, .4); lamp = mat("powerv" + str(jets), "ffb030" if not jets else "59d8ff", 2, .15, 0, .6)
    ch = J["chest"]
    out.append((box((.34, .09, .24), ch + V(0, -.23, -.04), plate, bevel=.05), "spine"))
    out.append((box((.11, .03, .045), ch + V(0, -.285, -.01), lamp, bevel=.012), "spine"))
    for s, x in (("L", 1), ("R", -1)):
        out.append((box((.2, .25, .13), J["sh" + s] + V(x * .075, 0, .07), plate, bevel=.05, rot=(0, x * .3, 0)), "spine"))
        out.append((cyl(J["el" + s].lerp(J["ha" + s], .15), J["el" + s].lerp(J["ha" + s], .8), .085, plate, seg=12), "fore" + s))
        out.append((cyl(J["kn" + s].lerp(J["ft" + s], .2), J["kn" + s].lerp(J["ft" + s], .85), .105, plate, seg=12), "shin" + s))
    if jets:
        for x in (-1, 1):
            out.append((cyl(ch + V(x * .13, .3, -.3), ch + V(x * .13, .3, .14), .085, plate, seg=12), "spine"))
            out.append((cyl(ch + V(x * .13, .3, -.37), ch + V(x * .13, .3, -.3), .06, lamp, seg=12), "spine"))
            out.append((box((.3, .04, .12), ch + V(x * .34, .27, .06), dark, bevel=.015), "spine"))
    return out

def flight(M, J): return power(M, J, True)

def tank(name, hover, turret):
    """A vehicle facing -Y, which the export turns to the game's forward."""
    setup(64, 64, 8); materials(); R.seed(hash_of(name))
    hull = mat("thull", ["55603c", "636e46", "465030"] if not hover else ["59566e", "67637f", "474459"], 3, .5, .1, .4)
    dark = mat("tdark", "1d201c", 6, .6, 0, .4); steel = mat("tsteel", "70767a", 6, .35, 0, .7)
    glow = mat("tglow" + turret, {"cannon": "d8b13a", "rocket": "c0392b", "laser": "ff4438", "plasma": "58ff6a", "sunfire": "ffb030"}[turret], 3, .3)
    if hover:
        ball((0, 0, .5), .85, hull, scale=(1.0, 1.25, .34), sub=4)
        cyl((0, 0, .34), (0, 0, .46), .9, dark, seg=24)
        for x in (-.6, .6):
            for y in (-.75, .75):
                cyl((x, y, .22), (x, y, .46), .2, steel, seg=14); cyl((x, y, .19), (x, y, .22), .15, glow, seg=14)
        base = .72
    else:
        for x in (-.68, .68):
            box((.36, 2.0, .46), (x, 0, .25), dark, bevel=.16)
            for y in (-.72, -.24, .24, .72): cyl((x - .2, y, .24), (x + .2, y, .24), .17, steel, seg=12)
        box((1.05, 1.85, .34), (0, 0, .46), hull, bevel=.08)
        box((1.3, .5, .1), (0, .72, .64), hull, bevel=.03)
        base = .66
    box((.86, .95, .34), (0, .12, base + .16), hull, bevel=.12); cyl((.2, .3, base + .32), (.2, .3, base + .42), .14, dark, seg=12)
    z = base + .18
    if turret == "cannon":
        cyl((0, -.3, z), (0, -1.35, z), .07, steel, seg=12); cyl((0, -1.25, z), (0, -1.4, z), .095, dark, seg=12)
    elif turret == "rocket":
        for x in (-.55, .55):
            box((.3, .8, .3), (x, .05, z + .05), dark, bevel=.04)
            for dx in (-.07, .07):
                for dz in (-.07, .07): cyl((x + dx, -.36, z + .05 + dz), (x + dx, -.44, z + .05 + dz), .045, glow, seg=8)
    elif turret == "laser":
        for x in (-.13, .13):
            cyl((x, -.3, z), (x, -1.2, z), .05, steel, seg=10); cyl((x, -1.18, z), (x, -1.24, z), .035, glow, seg=10)
            for y in (-.55, -.75, -.95): cyl((x, y, z), (x, y - .05, z), .08, dark, seg=10)
    elif turret == "plasma":
        cyl((0, -.3, z), (0, -1.2, z), .11, hull, seg=14)
        for y in (-.55, -.85, -1.15): cyl((0, y, z), (0, y - .06, z), .16, glow, seg=14)
    else:
        cyl((0, -.2, z + .08), (0, -.95, z + .08), .2, dark, seg=14); ball((0, -1.0, z + .08), .15, glow, sub=3)
    box((.04, .04, .5), (-.32, .5, base + .55), dark)
    objs = [o for o in bpy.context.scene.collection.objects if o.type == "MESH"]
    baked_mesh(objs)
    for o in objs:
        for m in o.data.materials: plain(m)
    select(objs); bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name
    write(os.path.join(OUT, name + ".glb"), export_attributes=False)

TANKS = {"tank_cannon": (False, "cannon"), "tank_rocket": (False, "rocket"), "tank_laser": (False, "laser"),
         "hover_plasma": (True, "plasma"), "hover_sunfire": (True, "sunfire")}

def vehicles():
    for name, (hover, turret) in TANKS.items(): tank(name, hover, turret)

# ----------------------------------------------------------------
if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    jobs = {
        "soldier": lambda: humanoid("soldier", soldier, ("rifle", "pistol", "none")),
        "soldier_b": lambda: humanoid("soldier_b", SOLDIERS["soldier_b"], ("rifle", "pistol", "none")),
        "soldier_c": lambda: humanoid("soldier_c", SOLDIERS["soldier_c"], ("rifle", "pistol", "none")),
        "soldier_d": lambda: humanoid("soldier_d", SOLDIERS["soldier_d"], ("rifle", "pistol", "none")),
        "soldier_armoured": lambda: humanoid("soldier_armoured", armoured, ("rifle", "pistol", "none")),
        "soldier_power": lambda: humanoid("soldier_power", power, ("rifle", "pistol", "none")),
        "soldier_flight": lambda: humanoid("soldier_flight", flight, ("rifle", "pistol", "none")),
        "vehicles": vehicles,
        "wisp_leader": lambda: humanoid("wisp_leader", wisp_leader, ("pistol", "none")),
        "wisp_commander": lambda: humanoid("wisp_commander", wisp_commander, ("pistol", "none")),
        "carapace_leader": lambda: humanoid("carapace_leader", carapace_leader, ("pistol", "none")),
        "civilian_a": lambda: humanoid("civilian_a", civilian("8c9aa8", "4a4236", "3a2a1a"), ("none",), civilian_clips),
        "civilian_b": lambda: humanoid("civilian_b", civilian("a8574a", "3c4658", "8a6a34", True), ("none",), civilian_clips),
        "wisp": lambda: humanoid("wisp", wisp, ("pistol", "none")),
        "carapace": lambda: humanoid("carapace", carapace, ("pistol", "none")),
        "skitter": skitter, "weapons": weapons, "scenery": scenery, "surfaces": surfaces,
    }
    for name in sys.argv[1:] or jobs:
        jobs[name]()
