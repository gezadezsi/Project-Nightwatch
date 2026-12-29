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

# ---------------------------------------------------------------- humanoid bodies
def soldier(M, J):
    parts = build(M, J)
    return [(o, w) for o, w in parts if w != "gun"]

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
        out.append((capsules("face", [(hd + V(0, 0, .01), hd + V(0, -.012, -.04), .11, .082)], M["skin"], .008), "head"))
        out.append((ball(hd + V(0, -.108, -.015), .02, M["skin"], scale=(.8, 1.2, 1.1)), "head"))
        for x in (-.038, .038): out.append((ball(hd + V(x, -.1, .016), .012, M["hair"], scale=(1.3, .6, .9)), "head"))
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
    out.append((cyl(hip + V(0, 0, .03), hip + V(0, 0, .065), .097, mat("wbelt", "c7a54a", 5, .35, 0, .8)), "hips"))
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
    for x in (-.05, .05): out.append((ball(head + V(x, -.155, .0), .022, eye), "head"))
    for x in (-1, 1): out.append((cyl(head + V(x * .06, -.1, -.07), head + V(x * .02, -.19, -.13), .022, hide, r2=.004), "head"))
    return out

def export(name, parts, rest, anims, bones, size=512):
    """Bakes the parts into one skinned mesh, poses the rig for every clip and writes the file."""
    import rig as R
    R.BONES = bones
    baked_mesh([o for o, _ in parts])
    for o, _ in parts:
        if len(o.data.polygons) > 500:
            md = o.modifiers.new("d", "DECIMATE"); md.ratio = .16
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

def humanoid(name, make, holds):
    setup(64, 64, 12); M = materials()
    rest, anims = humanoid_clips(holds)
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
    gun("rifle", [((.05, .26, .11), .02, -.03, "wood"), ((.06, .34, .09), .30, 0, "gun"), ((.065, .24, .07), .58, 0, "wood"),
                  ((.045, .08, .19), .37, -.12, "gun"), ((.015, .03, .06), .95, .05, "gun")],
        [(.68, 1.06, .01, .017, "gun"), (1.02, 1.10, .01, .026, "gun")], {})
    gun("pistol", [((.045, .22, .07), .31, .02, "gun"), ((.04, .06, .14), .24, -.07, "gun")], [(.40, .46, .03, .016, "gun")], {})
    gun("plasma_pistol", [((.10, .30, .12), .34, .02, "alloy"), ((.05, .07, .15), .24, -.08, "alloy"), ((.11, .08, .05), .36, .10, "glow")],
        [(.48, .66, .02, .04, "alloy"), (.64, .69, .02, .048, "glow")], alloy)
    gun("laser_pistol", [((.06, .26, .09), .33, .02, "shell"), ((.04, .06, .14), .24, -.07, "gun")],
        [(.46, .54, .03, .022, "gun"), (.53, .57, .03, .026, "lens")], white)
    gun("laser_rifle", [((.06, .28, .12), .03, -.02, "shell"), ((.08, .46, .12), .38, .0, "shell"), ((.05, .1, .12), .37, -.11, "gun")],
        [(.6, 1.02, .02, .03, "gun"), (.66, .72, .02, .045, "lens"), (.80, .86, .02, .045, "lens"), (1.0, 1.06, .02, .038, "lens")], white)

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

# ----------------------------------------------------------------
if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    jobs = {
        "soldier": lambda: humanoid("soldier", soldier, ("rifle", "pistol", "none")),
        "civilian_a": lambda: humanoid("civilian_a", civilian("8c9aa8", "4a4236", "3a2a1a"), ("none",)),
        "civilian_b": lambda: humanoid("civilian_b", civilian("a8574a", "3c4658", "8a6a34", True), ("none",)),
        "wisp": lambda: humanoid("wisp", wisp, ("pistol", "none")),
        "carapace": lambda: humanoid("carapace", carapace, ("pistol", "none")),
        "skitter": skitter, "weapons": weapons, "scenery": scenery, "surfaces": surfaces,
    }
    for name in sys.argv[1:] or jobs:
        jobs[name]()
