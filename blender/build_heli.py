"""Parametric T-Rex class helicopter generator.

  $BLENDER -b -P blender/build_heli.py -- [trex250|trex450|trex500|trex600|trex700|trex800|all] [--preview DIR]

Everything is modelled in millimetres in Blender axes (x right, y nose, z up) and scaled to
metres at the end. glTF export turns that into x right, y up, -z nose (see docs/CONTRACT.md).
Main rotor turns clockwise from above, tail rotor top blade moves backwards.
"""
import bpy, bmesh, json, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "heli")
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ---------------------------------------------------------------- configuration (mm)
CFG = {
    "trex700": dict(
        k=1.0, R=791.0, blade=700.0, chord=60.0, bolt=91.0, tailR=140.5, tblade=105.0, tchord=29.0,
        hub=335.0, swash=258.0, boom_z=160.0, boom_r=17.5, tail_y=-941.0, tail_x=42.0,
        plate_x=27.0, plate_t=2.0,
        frame=[(-114, 136), (-114, 186), (-92, 206), (-52, 214), (-34, 226), (14, 230), (58, 226), (78, 206),
               (112, 196), (196, 176), (216, 160), (212, 132), (120, 86), (24, 78), (-58, 80), (-92, 112)],
        holes=[[(-96, 145), (-96, 176), (-74, 176), (-60, 145)], [(-52, 160), (-60, 196), (-30, 206), (-14, 160)],
               [(-8, 176), (-20, 212), (22, 216), (22, 176)], [(72, 150), (72, 186), (108, 182), (128, 150)],
               [(138, 150), (120, 178), (180, 166), (196, 148)], [(84, 94), (68, 140), (124, 140), (150, 112)],
               [(-48, 90), (-66, 112), (-54, 146), (-34, 146), (-34, 90)]],
        gear_z=104.0, gear_r=53.0, gear_teeth=104, gear_h=9.0, motor_y=61.0, motor_r=25.5, motor_h=58.0,
        batt=dict(y=(112, 268), z=(100, 146), w=46, tilt=-4), esc=dict(y=(108, 176), z=(196, 222), w=36),
        skid=dict(ys=(72, -62), top=80, half=104, r=5.2, tube=(-150, 168)),
        balls=[(40, 16), (-40, 16), (0, -44)], swash_r=30.0,
        servo=dict(l=40, w=20, d=26, horn=18, z=202), tail_servo="frame",
        post=(54, 168), strut=(-64, 100, 26, -430), clamp_y=(-114, -70),
        fin=[(-918, 178), (-934, 214), (-978, 292), (-992, 296), (-989, 262), (-974, 198), (-970, 158), (-977, 96),
             (-984, 52), (-970, 50), (-940, 104), (-920, 150)],
        canopy=dict(nose=330.0, tip_z=128.0,
            top=[(0, 128), (6, 146), (30, 170), (80, 204), (140, 236), (200, 262), (262, 282), (320, 290), (400, 286)],
            bot=[(0, 128), (6, 114), (30, 96), (80, 77), (140, 69), (200, 68), (262, 74), (320, 92), (400, 120)],
            wid=[(0, 0), (6, 15), (30, 31), (80, 46), (140, 55), (200, 58), (262, 56), (320, 48), (400, 36)],
            rear=[(0.0, 208), (0.16, 214), (0.34, 262), (0.48, 326), (0.58, 334), (0.68, 303), (0.78, 279), (0.9, 268), (1.0, 264)], n=2.35),
        colors=dict(base=(0.86, 0.87, 0.88), a=(0.95, 0.16, 0.02), b=(1.0, 0.55, 0.02), dark=(0.012, 0.014, 0.02)),
        number="700", accent=(0.80, 0.09, 0.015), tip=(0.95, 0.20, 0.02), skid_mat="Plastic", boom_mat="AluBlack", batt_col=(0.03, 0.09, 0.35)),
    "trex450": dict(
        k=0.47, R=355.0, blade=325.0, chord=32.0, bolt=30.0, tailR=79.0, tblade=60.0, tchord=17.0,
        hub=190.0, swash=149.0, boom_z=96.0, boom_r=6.0, tail_y=-440.0, tail_x=19.0,
        plate_x=15.2, plate_t=1.2,
        frame=[(-57, 82), (-57, 110), (-38, 114), (-26, 130), (8, 133), (36, 131), (44, 116), (64, 108), (92, 98), (93, 84),
               (62, 72), (30, 46), (-34, 44), (-44, 62)],
        holes=[[(-34, 74), (-40, 104), (-26, 108), (-14, 74)], [(-10, 88), (-17, 122), (4, 125), (4, 88)],
               [(12, 104), (12, 124), (31, 123), (33, 104)], [(48, 86), (45, 104), (60, 101), (82, 88)],
               [(-28, 51), (-32, 63), (22, 63), (18, 51)]],
        gear_z=69.0, gear_r=31.0, gear_teeth=121, gear_h=5.0, motor_y=36.0, motor_r=13.6, motor_h=27.0,
        batt=dict(y=(40, 132), z=(51, 74), w=33, tilt=3), esc=dict(y=(62, 104), z=(101, 111), w=24),
        skid=dict(ys=(34, -34), top=45, half=54, r=2.6, tube=(-82, 92)),
        balls=[(20.5, 9), (-20.5, 9), (0, -23)], swash_r=14.5,
        servo=dict(l=22.5, w=11.5, d=15, horn=11, z=116), tail_servo="boom",
        post=(39, 100), strut=(-36, 58, 14, -205), clamp_y=(-58, -32),
        fin=[(-428, 100), (-434, 118), (-456, 160), (-465, 162), (-464, 146), (-456, 114), (-453, 92), (-456, 60),
             (-459, 34), (-451, 33), (-438, 62), (-428, 88)],
        canopy=dict(nose=175.0, tip_z=78.0,
            top=[(0, 78), (4, 90), (18, 107), (45, 131), (80, 152), (115, 165), (150, 171), (185, 170), (220, 166)],
            bot=[(0, 78), (4, 67), (18, 54), (45, 43), (80, 38), (115, 38), (150, 44), (185, 56), (220, 70)],
            wid=[(0, 0), (4, 10), (18, 20), (45, 28.5), (80, 33), (115, 33.5), (150, 31), (185, 26), (220, 20)],
            rear=[(0.0, 112), (0.16, 118), (0.34, 150), (0.48, 173), (0.58, 176), (0.68, 159), (0.78, 149), (0.9, 144), (1.0, 142)], n=2.15),
        colors=dict(base=(0.90, 0.91, 0.92), a=(0.01, 0.12, 0.55), b=(0.35, 0.75, 0.03), dark=(0.012, 0.014, 0.02)),
        number="450", accent=(0.01, 0.10, 0.50), tip=(0.30, 0.72, 0.03), skid_mat="PlasticWhite", boom_mat="Alu", batt_col=(0.55, 0.42, 0.02)),
}

def sized(base, q, dz, canopy, **over):
    """A helicopter of another size: every dimension of `base` times q, lifted by dz (taller landing gear), then its own published numbers."""
    fixed = {"gear_teeth", "tail_servo", "colors", "number", "accent", "tip", "skid_mat", "boom_mat", "batt_col", "canopy"}
    B = CFG[base]; H = {}; yz = lambda ps: [(a * q, b * q + dz) for a, b in ps]; two = lambda r: tuple(x * q for x in r); up = lambda r: tuple(x * q + dz for x in r)
    for k, v in B.items():
        if k in fixed: H[k] = v
        elif k in ("hub", "swash", "boom_z", "gear_z"): H[k] = v * q + dz
        elif k in ("frame", "fin"): H[k] = yz(v)
        elif k == "holes": H[k] = [yz(h) for h in v]
        elif k == "post": H[k] = yz([v])[0]
        elif k in ("batt", "esc"): H[k] = dict(y=two(v["y"]), z=up(v["z"]), w=v["w"] * q, **({"tilt": v["tilt"]} if "tilt" in v else {}))
        elif k == "servo": H[k] = {a: b * q + (dz if a == "z" else 0) for a, b in v.items()}
        elif k == "skid": H[k] = dict(ys=two(v["ys"]), top=v["top"] * q + dz, half=v["half"] * q, r=v["r"] * q, tube=two(v["tube"]))
        elif k == "strut": H[k] = (v[0] * q, v[1] * q + dz, v[2] * q, v[3] * q)
        elif k == "balls": H[k] = [two(b) for b in v]
        elif isinstance(v, tuple): H[k] = two(v)
        else: H[k] = v * q
    C = canopy; H["canopy"] = dict(nose=C["nose"] * q, tip_z=C["top"][0][1] * q + dz, n=C["n"], rear=[(a, b * q) for a, b in C["rear"]], wid=[(a * q, b * q) for a, b in C["wid"]], top=yz(C["top"]), bot=yz(C["bot"]))
    H["q"], H["dz"] = q, dz; skid = over.pop("skid", None); H.update(over)
    if skid: H["skid"].update(skid)
    return H

DARK = (0.012, 0.014, 0.02)
CFG["trex250"] = sized("trex450", .7263, 0,                                     # short and round, big bubble window
    dict(nose=170, n=2.0, top=[(0, 84), (4, 98), (18, 119), (45, 145), (80, 164), (115, 174), (150, 176), (185, 172), (215, 166)],
         bot=[(0, 84), (4, 70), (18, 54), (45, 42), (80, 37), (115, 38), (150, 45), (185, 58), (215, 72)],
         wid=[(0, 0), (4, 12), (18, 23), (45, 31.5), (80, 35.5), (115, 35.5), (150, 32), (185, 26), (215, 20)],
         rear=[(0, 104), (.16, 112), (.34, 146), (.48, 166), (.58, 166), (.68, 152), (.78, 144), (.9, 139), (1, 137)]),
    R=230.0, blade=205.0, bolt=25.0, chord=21.5, tailR=54.0, tblade=37.0, tchord=12.5, boom_r=4.25, gear_teeth=120, tail_y=-298.5, tail_x=13.5,
    skid=dict(half=36, tube=(-55, 61.6)), number="250", style="bolt", accent=(.01, .16, .60), tip=(.95, .62, .01), skid_mat="Plastic", boom_mat="AluBlack", batt_col=(.45, .02, .02),
    colors=dict(base=(.95, .60, .01), a=(.01, .13, .55), b=(.92, .93, .94), dark=DARK))
CFG["trex500"] = sized("trex700", .7075, 14,                                    # slim, low sharp nose, tail swept back
    dict(nose=348, n=2.5, top=[(0, 112), (6, 125), (30, 144), (80, 178), (140, 218), (200, 252), (262, 277), (320, 288), (400, 288)],
         bot=[(0, 112), (6, 102), (30, 89), (80, 75), (140, 67), (200, 66), (262, 73), (320, 92), (400, 124)],
         wid=[(0, 0), (6, 12), (30, 26), (80, 41), (140, 52), (200, 57), (262, 56), (320, 48), (400, 36)],
         rear=[(0, 204), (.16, 214), (.34, 262), (.48, 326), (.58, 362), (.68, 352), (.78, 312), (.9, 288), (1, 282)]),
    R=527.0, blade=470.0, bolt=57.0, chord=46.2, tailR=109.5, tblade=78.0, tchord=23.0, boom_r=9.5, gear_teeth=134, tail_y=-665.5, tail_x=29.7,
    skid=dict(half=75.5, tube=(-106, 119)), number="500", style="dots", accent=(.05, .42, .03), tip=(.12, .80, .04), boom_mat="AluBlack", batt_col=(.02, .22, .06),
    colors=dict(base=(.90, .91, .92), a=(.10, .72, .03), b=(.02, .30, .03), dark=DARK))
CFG["trex600"] = sized("trex700", .888, 8,                                      # full, rounded, long tail fairing
    dict(nose=326, n=2.6, top=[(0, 134), (6, 156), (30, 186), (80, 222), (140, 252), (200, 273), (262, 287), (320, 292), (400, 286)],
         bot=[(0, 134), (6, 116), (30, 95), (80, 76), (140, 68), (200, 67), (262, 72), (320, 88), (400, 116)],
         wid=[(0, 0), (6, 17), (30, 34), (80, 48), (140, 56), (200, 59), (262, 57), (320, 50), (400, 37)],
         rear=[(0, 214), (.16, 230), (.34, 290), (.48, 352), (.58, 372), (.68, 346), (.78, 306), (.9, 274), (1, 264)]),
    R=673.5, blade=600.0, bolt=73.5, chord=55.0, tailR=130.0, tblade=95.0, tchord=28.0, boom_r=10.75, gear_teeth=112, tail_y=-836.0, tail_x=37.3,
    skid=dict(half=105, tube=(-133, 149.4)), number="600", style="slash", accent=(.55, .57, .60), tip=(.88, .89, .90), boom_mat="Carbon", batt_col=(.05, .05, .06),
    colors=dict(base=(.72, .012, .015), a=(.92, .93, .94), b=(.95, .55, .02), dark=DARK))
CFG["trex800"] = sized("trex700", 1.1269, 0,                                    # long and stately
    dict(nose=344, n=2.3, top=[(0, 122), (6, 139), (30, 163), (80, 199), (140, 234), (200, 261), (262, 281), (320, 290), (420, 288)],
         bot=[(0, 122), (6, 109), (30, 92), (80, 75), (140, 67), (200, 66), (262, 71), (320, 86), (420, 122)],
         wid=[(0, 0), (6, 14), (30, 30), (80, 45), (140, 54), (200, 58), (262, 57), (320, 50), (420, 35)],
         rear=[(0, 220), (.16, 236), (.34, 306), (.48, 382), (.58, 404), (.68, 366), (.78, 322), (.9, 288), (1, 276)]),
    R=870.0, blade=780.0, bolt=90.0, chord=64.0, tailR=150.5, tblade=115.0, tchord=31.0, boom_r=12.0, gear_teeth=112, tail_y=-1060.5, tail_x=47.3,
    skid=dict(half=102, tube=(-169, 189.6)), number="800", style="race", accent=(.70, .42, .02), tip=(.95, .66, .01), boom_mat="Carbon", batt_col=(.02, .05, .30),
    colors=dict(base=(.020, .023, .030), a=(.96, .62, .01), b=(.90, .91, .92), dark=(.006, .007, .010)))
CFG["trex700"]["boom_r"] = 11.5

# ---------------------------------------------------------------- materials
def srgb(c): return c

def image(name, arr, srgb_space=True, path=None):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=False)
    if not srgb_space: img.colorspace_settings.name = "Non-Color"
    px = np.ones((h, w, 4), np.float32)
    a = np.clip(arr, 0, 1)
    if srgb_space:                        # byte images hold sRGB-encoded values
        a = np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)
    px[..., :3] = a
    img.pixels.foreach_set(px.ravel())
    img.update(); img.pack()
    return img

def material(name, color=(0.5, 0.5, 0.5), metal=0.0, rough=0.5, coat=0.0, img=None, rough_img=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.04
    if img:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    m.use_backface_culling = True
    return m

def carbon_image():
    n, cell = 64, 16                      # 4x4 tows, 2x2 twill
    yy, xx = np.mgrid[0:n, 0:n]
    cx, cy = xx // cell, yy // cell
    warp = ((cx + cy) % 4) < 2
    u = np.where(warp, (xx % cell), (yy % cell)) / (cell - 1) * 2 - 1
    tow = 0.65 + 0.35 * np.sqrt(np.clip(1 - u * u, 0, 1))
    v = np.where(warp, 0.030, 0.012) * tow
    return np.stack([v, v * 1.02, v * 1.08], -1)

def seg_dist(px, py, a, b):
    ax, ay = a; bx, by = b
    dx, dy = bx - ax, by - ay
    t = np.clip(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy + 1e-9), 0, 1)
    return np.hypot(px - ax - t * dx, py - ay - t * dy)

GLYPH = {"7": [((0, 2), (1, 2)), ((1, 2), (.35, 0))], "0": [((0, 0), (0, 2)), ((0, 2), (1, 2)), ((1, 2), (1, 0)), ((1, 0), (0, 0))],
         "4": [((0, 2), (0, .8)), ((0, .8), (1, .8)), ((1, 2), (1, 0))],
         "5": [((1, 2), (0, 2)), ((0, 2), (0, 1.1)), ((0, 1.1), (1, 1.1)), ((1, 1.1), (1, 0)), ((1, 0), (0, 0))],
         "2": [((0, 2), (1, 2)), ((1, 2), (1, 1.1)), ((1, 1.1), (0, 1.0)), ((0, 1.0), (0, 0)), ((0, 0), (1, 0))],
         "6": [((1, 2), (0, 2)), ((0, 2), (0, 0)), ((0, 0), (1, 0)), ((1, 0), (1, 1.1)), ((1, 1.1), (0, 1.1))],
         "8": [((0, 0), (0, 2)), ((0, 2), (1, 2)), ((1, 2), (1, 0)), ((1, 0), (0, 0)), ((0, 1.05), (1, 1.05))]}

def livery(H):
    """Top half of the texture = right side of the canopy, bottom half = left side. u runs tail->nose, v bottom->top."""
    C = H["canopy"]; col = H["colors"]
    W, HH = 1024, 512
    halves = []
    for side in (0, 1):
        v, u = np.mgrid[0:HH, 0:W].astype(np.float32)
        u /= W - 1; v /= HH - 1           # u: 0 rear, 1 nose
        img = np.empty((HH, W, 3), np.float32); img[:] = col["base"]
        def paint(mask_d, c, soft=0.0035):    # mask_d: signed, >0 inside
            m = np.clip(mask_d / soft + 0.5, 0, 1)[..., None]
            img[:] = img * (1 - m) + np.array(c, np.float32) * m
        # sweeps running from the low nose up over the rear
        s = lambda a, b, c, p: a + b * (1 - u) ** p + c * (1 - u)
        style = H.get("style", "sweep")
        if style == "sweep":
            lower = s(0.40, -0.55, 0.30, 2.0)
            paint(lower - v, col["a"])
            paint(np.minimum(lower - 0.0 - v, v - (lower - 0.035)), col["dark"])
            l2 = s(0.29, -0.55, 0.30, 2.0)
            paint(l2 - v, col["b"])
            l3 = s(0.17, -0.42, 0.24, 2.0)
            paint(l3 - v, col["dark"])
            # rear flash
            f = (v - 0.36) - (0.46 - u) * 1.35
            paint(np.minimum(np.minimum(f, 0.075 - f), 0.44 - u + v * .2), col["a"])
            f2 = f - 0.115
            paint(np.minimum(np.minimum(f2, 0.03 - f2), 0.44 - u + v * .2), col["dark"])
        elif style == "bolt":       # lightning edge along the flank
            zig = lambda o, amp=.16: o + .16 * (1 - u) + amp * (np.abs(((1 - u) * 2.6 + .15) % 1 - .5) * 2 - .5)
            paint(zig(.30) - v, col["b"]); paint(zig(.265) - v, col["a"]); paint(zig(.10, .10) - v, col["dark"])
            f = (v - .62) - (.40 - u) * .9; paint(np.minimum(np.minimum(f, .05 - f), .36 - u + v * .2), col["a"])
        elif style == "dots":       # colour breaking up into dots towards the nose
            gx, gy = u * 2 * 34, v * 34; row = np.floor(gy); cx = gx + (row % 2) * .5; d = np.hypot((cx % 1) - .5, (gy % 1) - .5)
            r = np.clip((.62 - u - (v - .5) * .35) * 1.9, 0, .80); paint((r - d) / 34, col["a"], .004)
            lower = s(.30, -.60, .42, 1.8); paint(lower + .03 - v, col["b"]); paint(lower - v, col["dark"])
            l2 = s(.17, -.50, .34, 1.8); paint(np.minimum(l2 - v, v - l2 + .035), col["a"])
        elif style == "slash":      # leaning bars behind the window, dark chin
            for o, w, c in ((.02, .085, "a"), (.125, .035, "dark"), (.175, .055, "a"), (.245, .016, "b")):
                q = u + (v - .5) * .30 - o; paint(np.minimum(np.minimum(q, w - q), v - .20), col[c])
            lower = s(.36, -.62, .46, 1.7); paint(lower + .022 - v, col["b"]); paint(lower + .008 - v, col["a"]); paint(lower - .03 - v, col["dark"])
        elif style == "race":       # two rising arcs with pin lines
            for o, w, c in ((.42, .115, "a"), (.285, .020, "b"), (.235, .055, "a"), (.155, .012, "b")):
                q = s(o, -.30, .52, 1.6) - v; paint(np.minimum(q, w - q), col[c])
            f = (v - .72) - (.34 - u) * .8; paint(np.minimum(np.minimum(f, .022 - f), .32 - u + v * .2), col["b"])
        # wrap-round windscreen: gloss black with a thin accent outline
        top_edge = 1.02 - 0.0 * u
        ws = np.minimum.reduce([u - (0.50 + (v - 0.55) * 0.42), v - (0.505 + (0.93 - u) * 0.36), (0.955 - u) * 1.0, top_edge - v])
        paint(ws + 0.013, col["b"]); paint(ws, col["dark"])
        # number: whichever of dark and light stands out from the paint under it
        ink = col["dark"]
        if H.get("style", "sweep") != "sweep": paint(np.minimum.reduce([u - .055, .30 - u, v - .495, .675 - v]) , col["dark"], .01); ink = (.93, .94, .95)
        au = W / HH
        nx = 0.10
        size = 0.052
        x0 = nx
        for i, ch in enumerate(H["number"]):
            for a, b in GLYPH[ch]:
                ix = i if side == 1 else i    # reading order is fixed below
                gx = lambda p: (x0 + (ix * 1.55 + p[0] + p[1] * 0.18) * size / au * 1.25)
                P = (u if side == 0 else (2 * x0 + 4.4 * size / au * 1.25 - u))
                d = seg_dist(P * au, v, (gx(a) * au, 0.53 + a[1] * size), (gx(b) * au, 0.53 + b[1] * size))
                paint(0.013 - d, ink, 0.004)
        halves.append(img)
    return np.concatenate([halves[1], halves[0]], 0)

def make_materials(H):
    return {m.name: m for m in [
        material("CanopyPaint", rough=0.28, coat=1.0, img=image("livery", livery(H))),
        material("Carbon", rough=0.32, coat=0.6, img=image("carbon", carbon_image())),
        material("AluBlack", (0.022, 0.023, 0.026), 0.85, 0.36),
        material("Alu", (0.78, 0.79, 0.81), 1.0, 0.27),
        material("AluAccent", H["accent"], 0.9, 0.30),
        material("Steel", (0.50, 0.50, 0.51), 1.0, 0.22),
        material("Plastic", (0.018, 0.018, 0.020), 0.0, 0.48),
        material("PlasticWhite", (0.80, 0.80, 0.77), 0.0, 0.42),
        material("BladeTip", H["tip"], 0.0, 0.25, coat=0.8),
        material("Wrap", H["batt_col"], 0.0, 0.30),
        material("Copper", (0.72, 0.27, 0.10), 1.0, 0.35),
        material("Label", (0.85, 0.85, 0.83), 0.0, 0.45)]}

# ---------------------------------------------------------------- geometry helpers
class Group:
    """Accumulates parts, then becomes one mesh object (one surface per material)."""
    def __init__(self): self.parts = []
    def add(self, bm, mat, angle=35, recalc=True):
        if recalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free()
        me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(angle))
        self.parts.append((me, mat)); return me

def xf(bm, M): bmesh.ops.transform(bm, matrix=M, verts=bm.verts); return bm

def frame_to(axis, origin=(0, 0, 0)):
    """Matrix taking local z to `axis`, moved to origin."""
    return Matrix.Translation(Vector(origin)) @ Vector(axis).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()

def lathe(profile, seg=32, axis=Z, origin=(0, 0, 0)):
    """profile: [(r, h)] along the axis; r=0 ends close to a point."""
    bm = bmesh.new(); rings = []
    for r, h in profile:
        if r < 1e-6: rings.append([bm.verts.new((0, 0, h))])
        else: rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), h)) for i in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1 and len(b) == 1: continue
            if len(a) == 1: bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1: bm.faces.new((a[i], a[j], b[0]))
            else: bm.faces.new((a[i], a[j], b[j], b[i]))
    return xf(bm, frame_to(axis, origin))

def cyl(r, h, axis=Z, origin=(0, 0, 0), seg=24, bev=None, bore=0.0):
    b = min(r, h) * 0.12 if bev is None else bev
    if bore: p = [(bore, 0), (r - b, 0), (r, b), (r, h - b), (r - b, h), (bore, h), (bore, 0)]
    else: p = [(0, 0), (r - b, 0), (r, b), (r, h - b), (r - b, h), (0, h)]
    return lathe(p, seg, axis, origin)

def rod(a, b, r, seg=12):
    a, b = Vector(a), Vector(b)
    return cyl(r, (b - a).length, b - a, a, seg, r * 0.15)

def box(size, center=(0, 0, 0), bev=0.8, seg=2, rot=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    xf(bm, Matrix.Diagonal((*size, 1)))
    bev = min(bev, min(size) * 0.45)
    if bev > 0: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=seg, profile=0.5, affect="EDGES")
    return xf(bm, Matrix.Translation(Vector(center)) @ (rot.to_4x4() if rot else Matrix.Identity(4)))

def ball(r, center, seg=12):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2 + 1, radius=r)
    return xf(bm, Matrix.Translation(Vector(center)))

def round_poly(pts, r, n=4):
    out = []; m = len(pts)
    for i in range(m):
        p0, p, p1 = Vector(pts[i - 1]), Vector(pts[i]), Vector(pts[(i + 1) % m])
        d0, d1 = p0 - p, p1 - p
        rr = min(r, d0.length * 0.45, d1.length * 0.45)
        a, b = p + d0.normalized() * rr, p + d1.normalized() * rr
        for k in range(n + 1):
            t = k / n; out.append(tuple((1 - t) ** 2 * a + 2 * t * (1 - t) * p + t * t * b))
    return out

def circle(c, r, n=16): return [(c[0] + r * math.cos(2 * math.pi * i / n), c[1] + r * math.sin(2 * math.pi * i / n)) for i in range(n)]

def plate(outline, holes, thick, M, bev=0.2):
    """2D outline with holes (filled Blender curve), extruded along local z, then moved by M."""
    cu = bpy.data.curves.new("c", "CURVE"); cu.dimensions = "2D"; cu.fill_mode = "BOTH"
    cu.extrude = max(thick / 2 - bev, 0.01); cu.bevel_depth = bev; cu.bevel_resolution = 0; cu.offset = -bev
    for poly in [outline] + list(holes):
        s = cu.splines.new("POLY"); s.points.add(len(poly) - 1); s.use_cyclic_u = True
        for q, p in zip(s.points, poly): q.co = (p[0], p[1], 0, 1)
    ob = bpy.data.objects.new("c", cu); bpy.context.scene.collection.objects.link(ob)
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bpy.data.objects.remove(ob); bpy.data.curves.remove(cu); bpy.data.meshes.remove(me)
    return xf(bm, M)

def side_plate(outline, holes, thick, x, bev=0.2):
    """Plate in the side view: outline in (y, z), at height x."""
    M = Matrix(((0, 0, 1, x), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    return plate(outline, holes, thick, M, bev)

def loft(rings, caps=True, closed=True):
    bm = bmesh.new(); vr = [[bm.verts.new(p) for p in r] for r in rings]; n = len(rings[0])
    for a, b in zip(vr, vr[1:]):
        for i in range(n if closed else n - 1):
            j = (i + 1) % n; bm.faces.new((a[i], a[j], b[j], b[i]))
    if caps: bm.faces.new(vr[0][::-1]); bm.faces.new(vr[-1])
    return bm

def catmull(pts, per=6):
    P = [Vector(p) for p in pts]; P = [2 * P[0] - P[1]] + P + [2 * P[-1] - P[-2]]; out = []
    for i in range(1, len(P) - 2):
        for k in range(per):
            t = k / per; a, b, c, d = P[i - 1:i + 3]
            out.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [P[-2]]

def tube(pts, r, seg=10, per=6, wide=1.0, side=None):
    """Swept tube through pts. r may be a list; `wide` stretches the section along `side`."""
    path = catmull(pts, per) if per else [Vector(p) for p in pts]
    rs = np.interp(np.linspace(0, 1, len(path)), np.linspace(0, 1, len(r)), r) if hasattr(r, "__len__") else [r] * len(path)
    rings = []; ref = Vector(side) if side else None; prev = None
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if ref: u = (ref - t * ref.dot(t)).normalized()
        else:
            u = prev if prev else (Z if abs(t.z) < 0.9 else Y)
            u = (u - t * u.dot(t)).normalized(); prev = u
        v = t.cross(u)
        rings.append([p + u * (math.cos(a) * rs[i] * wide) + v * (math.sin(a) * rs[i]) for a in [2 * math.pi * k / seg for k in range(seg)]])
    return loft(rings)

def screw(g, p, axis, r, h=None, mat="Steel"):
    """Socket head cap screw standing on p."""
    h = h or r * 0.9
    g.add(lathe([(0, 0), (r, 0), (r, h * .85), (r * .88, h), (r * .5, h), (r * .5, h * .35), (0, h * .35)], 12, axis, p), mat, 30)

def gear_outline(r, teeth, depth):
    out = []
    for i in range(teeth):
        a = 2 * math.pi * i / teeth; s = 2 * math.pi / teeth
        for f, rr in ((-.28, r - depth), (-.13, r), (.13, r), (.28, r - depth)):
            out.append((rr * math.cos(a + f * s), rr * math.sin(a + f * s)))
    return out

def airfoil(chord, thick, n=11):
    """Symmetric section, closed loop (c, t), leading edge at c=0."""
    x = 0.5 * (1 - np.cos(np.linspace(0, math.pi, n)))
    y = 5 * thick * (.2969 * np.sqrt(x) - .1260 * x - .3516 * x ** 2 + .2843 * x ** 3 - .1036 * x ** 4)
    y[-1] = 0.004 / max(chord, 1) * 20 * .5
    return [(chord * a, chord * b) for a, b in zip(x[::-1], y[::-1])] + [(chord * a, -chord * b) for a, b in zip(x[1:], y[1:])]

BLADES = None   # when set, blades go into this group so the sim can hide them behind the rotor blur without hiding the grips
def blade(stations, lead, span, up, tip_from, g, tip_mat="BladeTip", body="Carbon", band=None):
    g = BLADES if BLADES is not None else g
    """stations: (span position, chord, leading edge offset ahead of the feathering axis, thickness).
    Split into materials by span so tips are painted."""
    L, S, U = Vector(lead), Vector(span), Vector(up)
    rings = [[S * s + L * (le - c) + U * t for c, t in airfoil(ch, th / ch)] for s, ch, le, th in stations]
    bm = loft(rings)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("b")
    def is_tip(f):
        s = f.calc_center_median().dot(S)
        return s > tip_from or (band and band[0] < s < band[1])
    tips = [f for f in bm.faces if is_tip(f)]
    bm2 = bm.copy(); bm2.faces.ensure_lookup_table()
    idx = {f.index for f in tips}
    bmesh.ops.delete(bm2, geom=[f for f in bm2.faces if f.index not in idx], context="FACES")
    bmesh.ops.delete(bm, geom=tips, context="FACES")
    g.add(bm, body, 50, recalc=False); g.add(bm2, tip_mat, 50, recalc=False)

# ---------------------------------------------------------------- smooth 1D curves
def hermite(xs, ys, q):
    xs, ys, q = map(lambda a: np.asarray(a, float), (xs, ys, q))
    d = np.diff(ys) / np.diff(xs); m = np.concatenate([[d[0]], (d[:-1] + d[1:]) / 2, [d[-1]]])
    i = np.clip(np.searchsorted(xs, q, "right") - 1, 0, len(xs) - 2)
    h = xs[i + 1] - xs[i]; t = np.clip((q - xs[i]) / h, 0, 1)
    return ((2 * t ** 3 - 3 * t ** 2 + 1) * ys[i] + (t ** 3 - 2 * t ** 2 + t) * h * m[i]
            + (-2 * t ** 3 + 3 * t ** 2) * ys[i + 1] + (t ** 3 - t ** 2) * h * m[i + 1])

def build_canopy(H, g):
    C = H["canopy"]; N, M = 46, 60
    L = max(u for _, u in C["rear"]); C["L"] = L
    curve = lambda key, u: hermite([math.sqrt(a) for a, _ in C[key]], [b for _, b in C[key]], np.sqrt(u))
    bm = bmesh.new(); grid = []
    for i in range(N + 1):
        row = []
        for j in range(M):
            th = -math.pi / 2 + 2 * math.pi * j / M
            phi = 1 - abs(1 - 2 * j / M)
            u = float(hermite([a for a, _ in C["rear"]], [b for _, b in C["rear"]], phi)) * (i / N) ** 1.7
            top, bot, w = (float(curve(k, u)) for k in ("top", "bot", "wid"))
            e = 2 / C["n"]; c, s = math.cos(th), math.sin(th)
            row.append(bm.verts.new((w * math.copysign(abs(c) ** e, c), C["nose"] - u,
                                     (top + bot) / 2 + (top - bot) / 2 * math.copysign(abs(s) ** e, s))))
        grid.append(row)
    for a, b in zip(grid, grid[1:]):
        for j in range(M):
            bm.faces.new((a[j], a[(j + 1) % M], b[(j + 1) % M], b[j]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-3)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum((f.calc_center_median() - Vector((0, C["nose"] - L / 2, H["boom_z"]))).dot(f.normal) for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    t = 1.3 * max(H["k"], .7)
    bm.normal_update()
    # inner skin and rim
    outer = list(bm.faces); rim = [e for e in bm.edges if e.is_boundary]
    inner = {v: bm.verts.new(v.co - v.normal * t) for v in list(bm.verts)}
    for f in outer: bm.faces.new([inner[v] for v in reversed(f.verts)])
    for e in rim:
        f = e.link_faces[0]; vs = list(f.verts); a, b = e.verts
        if vs[(vs.index(a) + 1) % len(vs)] != b: a, b = b, a
        bm.faces.new((b, a, inner[a], inner[b]))
    zs = [v.co.z for v in bm.verts]; C["z0"], C["z1"] = min(zs), max(zs)
    g.add(bm, "CanopyPaint", 60, recalc=False)
    # rubber grommets and pins where the canopy sits on its posts
    k = H["k"]; py, pz = post(H); u = C["nose"] - py
    top, bot, w = (float(curve(q, u)) for q in ("top", "bot", "wid")); c, h = (top + bot) / 2, (top - bot) / 2
    H["post_x"] = x = w * (1 - abs((pz - c) / h) ** C["n"]) ** (1 / C["n"])
    for s in (-1, 1):
        g.add(cyl(5.5 * k, 3.4 * k, X * s, (s * (x - 1.6 * k), py, pz), 20, 1 * k), "Plastic")
        g.add(cyl(2.4 * k, 5 * k, X * s, (s * (x - 1.6 * k), py, pz), 14), "AluAccent")

def post(H): return H["post"]

# ---------------------------------------------------------------- assemblies
def servo(g, H, out, side, horn_dir, x_plane, body_x):
    """Servo with its output axis along x at `out`=(y, z); horn arm points along horn_dir (y sign)."""
    s = H["servo"]; k = H["k"]; y, z = out
    l, w, d = s["l"], s["w"], s["d"]
    cy = y - horn_dir * (l / 2 - w / 2)
    cx = body_x
    g.add(box((d, l, w), (cx, cy, z), 1.2 * k), "AluBlack")
    g.add(box((d * .34, l + .3 * k, w + .3 * k), (cx - side * d * .12, cy, z), .8 * k), "Alu")
    g.add(box((d * .1, l * 1.36, w * .92), (cx + side * d * .28, cy, z), .5 * k), "AluBlack")
    g.add(box((d * .5, l * .55, .3 * k), (cx, cy, z + w / 2), 0), "Label")
    for e in (-1, 1):
        for f in (-1, 1): screw(g, (cx + side * d * .33, cy + e * l * .6, z + f * w * .25), X * side, 1.7 * k)
    x0 = cx + side * d / 2
    g.add(cyl(w * .3, abs(x_plane - x0), X * side, (x0, y, z), 20), "Steel")
    hx = x_plane - side * 1.5 * k; h = s["horn"]
    g.add(loft([[Vector((hx + a * 1.5 * k, y + horn_dir * t * h, z + b * (5.2 - 2.4 * t) * k)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for t in (-.25, 0, .5, 1.12)]), "AluAccent")
    screw(g, (hx + side * 1.5 * k, y, z), X * side, 2.6 * k)

def link(g, a, b, k, mat="Plastic"):
    """Pushrod with a ball end on each side."""
    a, b = Vector(a), Vector(b); d = (b - a).normalized()
    g.add(rod(a, b, 1.25 * k, 10), "Steel")
    for p, q in ((a, d), (b, -d)):
        g.add(cyl(2.4 * k, 11 * k, q, p + q * 2 * k, 12), mat)
        g.add(cyl(4.3 * k, 4.6 * k, X, p - X * 2.3 * k, 16, .5 * k), mat)
        g.add(ball(2.6 * k, p + X * 2.2 * k, 10), "Steel")

def body(H, g):
    k = H["k"]; px, pt = H["plate_x"], H["plate_t"]; sc, dz = H.get("q", 1), H.get("dz", 0)
    out = round_poly(H["frame"], 9 * k); holes = [round_poly(h, 6 * k) for h in H["holes"]]
    small = []
    c = Vector((sum(p[0] for p in H["frame"]) / len(H["frame"]), sum(p[1] for p in H["frame"]) / len(H["frame"])))
    pts = []
    for p in H["frame"]:
        d = c - Vector(p); pts.append(Vector(p) + d.normalized() * 6.5 * k * (1.2 if d.length > 90 * k else 1))
    def inside(p, poly):
        r = False
        for (x1, y1), (x2, y2) in zip(poly, poly[1:] + poly[:1]):
            if (y1 > p[1]) != (y2 > p[1]) and p[0] < (x2 - x1) * (p[1] - y1) / (y2 - y1) + x1: r = not r
        return r
    pts = [p for p in pts if not any(inside(p, h) for h in H["holes"])]
    gz, bz, by = H["gear_z"], H["boom_z"], H["clamp_y"]
    zt = max(z for y, z in H["frame"])
    pts += [Vector((s * 9 * k, z)) for s in (-1, 1) for z in (zt - 12 * k, gz + 24 * k)]
    for s in (-1, 1):
        g.add(side_plate(out, holes, pt, s * px, .25 * k), "Carbon", 30)
        for p in pts:
            g.add(cyl(3.1 * k, .7 * k, X * s, (s * (px + pt / 2), p.x, p.y), 14), "AluAccent")
            screw(g, (s * (px + pt / 2 + .7 * k), p.x, p.y), X * s, 2.3 * k)
    # cross members
    for p in pts[::2]: g.add(cyl(3 * k, 2 * px - pt, X, (-px + pt / 2, p.x, p.y), 12), "AluBlack")
    # mast bearing blocks
    W = 2 * px - pt
    for z, h, m in ((zt - 12 * k, 13 * k, "AluAccent"), (gz + 24 * k, 12 * k, "AluBlack")):
        g.add(box((W, 34 * k, h), (0, 0, z), 2 * k), m)
        g.add(cyl(11 * k, h + 3 * k, Z, (0, 0, z - h / 2 - 1.5 * k), 28), "Steel")
    # bottom plate and battery tray
    b = H["batt"]; tilt = Matrix.Rotation(math.radians(b["tilt"]), 3, "X")
    bc = Vector((0, sum(b["y"]) / 2, sum(b["z"]) / 2)); bl, bh = b["y"][1] - b["y"][0], b["z"][1] - b["z"][0]
    fz = min(z for y, z in H["frame"])
    g.add(box((W + 6 * k, 170 * k, 3 * k), (0, 4 * k, fz + 1 * k), 1 * k), "Plastic")
    g.add(box((b["w"] * .84, bl * 1.02, 2 * k), bc - tilt @ Vector((0, 0, bh / 2 + 1.6 * k)), .4 * k, rot=tilt), "Carbon")
    g.add(box((b["w"], bl, bh), bc, 3.5 * k, 3, tilt), "Wrap")
    g.add(box((b["w"] + .3, bl * .34, bh * .62), bc + tilt @ Vector((0, bl * .2, 0)), .2 * k, 1, tilt), "Label")
    for f in (-.3, .06): g.add(box((b["w"] + 1.6 * k, 15 * k, bh + 1.6 * k), bc + tilt @ Vector((0, bl * f - 12 * k, 0)), 3 * k, 2, tilt), "Plastic")
    for i, m in ((-1, "Wrap"), (1, "Plastic")):          # power leads: battery -> ESC
        e = H["esc"]
        g.add(tube([(i * 5 * k, bc.y - bl * .1, bc.z + bh * .45), (i * 7 * k, bc.y + bl * .12, bc.z + bh * .5 + 18 * k), (i * 7 * k, e["y"][1] + 7 * k, e["z"][0] - 2 * k),
                    (i * 7 * k, e["y"][1] - 6 * k, (e["z"][0] + e["z"][1]) / 2)], 2.7 * k, 10), "Copper" if i < 0 else m)
    # speed controller with a finned heat sink
    e = H["esc"]; ec = (0, sum(e["y"]) / 2, sum(e["z"]) / 2); el, eh = e["y"][1] - e["y"][0], e["z"][1] - e["z"][0]
    g.add(box((e["w"], el, eh * .55), (0, ec[1], e["z"][0] + eh * .28), 1.5 * k), "AluBlack")
    n = 11
    for i in range(n): g.add(box((1.2 * k, el * .86, eh * .5), ((i / (n - 1) - .5) * e["w"] * .86, ec[1], e["z"][0] + eh * .75), .25 * k, 1), "AluAccent")
    g.add(box((W, el * .9, 1.6 * k), (0, ec[1], e["z"][0] - 1 * k), .3 * k), "Carbon")
    # motor: base, stator windings, slotted can, shaft and pinion
    my, mr, mh = H["motor_y"], H["motor_r"], H["motor_h"]; mz = gz + H["gear_h"] + 7 * k
    g.add(box((W, 2 * mr * .95, 4 * k), (0, my, mz - 3 * k), 1 * k), "AluBlack")
    g.add(cyl(mr * .92, mh * .16, Z, (0, my, mz), 36), "AluBlack")
    g.add(cyl(mr * .84, mh * .12, Z, (0, my, mz + mh * .15), 36), "Copper")
    g.add(lathe([(mr * .9, mh * .27), (mr, mh * .29), (mr, mh * .80), (mr * .97, mh * .82), (mr * .97, mh * .86), (mr, mh * .88), (mr * .93, mh * .97), (mr * .55, mh), (0, mh)], 48, Z, (0, my, mz)), "AluAccent", 25)
    for i in range(12):
        a = 2 * math.pi * i / 12
        g.add(box((mr * .30, mr * .12, 1.2 * k), (mr * .72 * math.cos(a), my + mr * .72 * math.sin(a), mz + mh * .985), .4 * k, 1, Matrix.Rotation(a, 3, "Z")), "Plastic")
    g.add(cyl(mr * .2, mh * .06, Z, (0, my, mz + mh), 20), "Steel")
    pr = max(H["motor_y"] - H["gear_r"], 3 * k) - .3 * k
    g.add(plate(gear_outline(pr, 11, pr * .22), [], H["gear_h"] * 1.1, Matrix.Translation((0, my, gz)), .1 * k), "Steel", 25)
    # cyclic servos + links to the swash
    sv = H["servo"]; zs = H["swash"]
    for i, (bx, byy) in enumerate(H["balls"]):
        if bx:
            sd = 1 if bx > 0 else -1; xp = bx
            servo(g, H, (byy + sv["horn"], sv["z"]), sd, -1, xp, sd * (px - sv["d"] / 2 + 3 * k))
            link(g, (bx, byy, sv["z"]), (bx, byy, zs), k)
        else:
            servo(g, H, (byy - sv["horn"], sv["z"] + 6 * k), 1, 1, 1.5 * k, -sv["d"] / 2 - 4 * k)
            link(g, (0, byy, sv["z"] + 6 * k), (0, byy, zs), k)
    # swash anti-rotation guide
    ry = H["swash_r"] + 9 * k
    for s in (-1, 1): g.add(box((2.2 * k, 11 * k, zs - zt + 32 * k), (s * 3.6 * k, ry, (zs + zt) / 2 + 4 * k), .7 * k), "Plastic")
    g.add(box((9.4 * k, 11 * k, 8 * k), (0, ry, zt - 6 * k), 1 * k), "Plastic")
    g.add(box((8 * k, ry, 6 * k), (0, ry / 2, zt - 5 * k), 1 * k), "Plastic")
    # flybarless unit and receiver on the rear deck
    ty = by[0] * .55 if H["tail_servo"] == "boom" else -84 * sc
    if H["tail_servo"] == "boom": g.add(box((22 * sc, 27 * sc, 9 * sc), (0, -40 * sc, 120 * sc + dz), 1.2 * sc), "AluBlack"); g.add(box((17 * sc, 14 * sc, .4 * sc), (0, -40 * sc, 124.6 * sc + dz), 0), "Label")
    else:
        g.add(box((34 * sc, 42 * sc, 13 * sc), (0, 150 * sc, 184 * sc + dz), 2 * sc), "AluBlack"); g.add(box((26 * sc, 38 * sc, 11 * sc), (0, -96 * sc, 221 * sc + dz), 2 * sc), "AluBlack"); g.add(box((20 * sc, 20 * sc, .4 * sc), (0, -96 * sc, 226.6 * sc + dz), 0), "Label")
        g.add(box((44 * sc, 44 * sc, 2 * sc), (0, -92 * sc, 214.4 * sc + dz), .4 * sc), "Carbon")
    # boom, clamp, tail drive housing
    br = H["boom_r"]; ye, yt = by[1] + 6 * k, H["tail_y"] + 16 * k
    g.add(cyl(br, ye - yt, Y, (0, yt, bz), 40, .3 * k), H["boom_mat"])
    for yy in by: g.add(box((W, 15 * k, br * 2 + 9 * k), (0, yy + (7 * k if yy == by[0] else 0), bz), 3 * k), "AluBlack")
    for yy in by:
        for z in (-1, 1):
            for s in (-1, 1): screw(g, (s * (px + pt / 2), yy + (7 * k if yy == by[0] else 0), bz + z * (br + 1 * k)), X * s, 2.4 * k)
    g.add(lathe([(0, 0), (gz * .13, 0), (gz * .17, 9 * k), (gz * .11, 14 * k), (0, 14 * k)], 24, Y, (0, by[1] + 8 * k, bz)), "Steel")
    # boom struts with a two-piece clamp
    sy0, sz0, sx0, sy1 = H["strut"]; zc = bz - br * .55
    for s in (-1, 1):
        a, b2 = Vector((s * (sx0 + 4 * k), sy0, sz0)), Vector((s * (br * .9 + 3 * k), sy1, zc)); d = (b2 - a).normalized()
        g.add(rod(a + d * 10 * k, b2 - d * 10 * k, 3.6 * k, 16), "Carbon")
        for p, q in ((a, d), (b2, -d)):
            g.add(cyl(4.5 * k, 20 * k, q, p, 16), "AluAccent"); screw(g, p + X * s * 3 * k, X * s, 2.6 * k)
    g.add(cyl(br + 3.4 * k, 14 * k, Y, (0, sy1 - 7 * k, bz), 36, 1 * k), "Plastic")
    g.add(box((2 * br + 13 * k, 13 * k, 8 * k), (0, sy1, zc), 2 * k), "Plastic")
    # tail push rod, guides and tail servo
    rx, rz = br + 5.5 * k, bz + br * .35
    ts_y = by[0] - 32 * k if H["tail_servo"] == "boom" else -62 * sc
    if H["tail_servo"] == "boom":
        g.add(box((15 * sc, 9 * sc, 19 * sc), (0, ts_y, bz + br + 6 * sc), 1 * sc), "Plastic")
        g.add(cyl(br + 1.6 * sc, 8 * sc, Y, (0, ts_y + 7 * sc, bz), 28), "Plastic"); g.add(cyl(br + 1.6 * sc, 8 * sc, Y, (0, ts_y - 15 * sc, bz), 28), "Plastic")
        servo(g, H, (ts_y - 8 * sc, bz + br + 7 * sc), 1, -1, rx, 1.5 * sc); rod0 = (rx, ts_y - 8 * sc - sv["horn"], bz + br + 7 * sc)
    else:
        servo(g, H, (-34 * sc, 180 * sc + dz), 1, -1, max(rx, 23 * sc) + 4 * sc, 12 * sc); rod0 = (max(rx, 23 * sc) + 4 * sc, -34 * sc - sv["horn"], 180 * sc + dz)
    rod1 = (rx, H["tail_y"] + 30 * k, rz)
    g.add(rod(rod0, rod1, 1.7 * k, 10), "Carbon")
    for f in (.22, .45, .68, .9):
        p = Vector(rod0).lerp(Vector(rod1), f)
        g.add(cyl(br + 1.6 * k, 6 * k, Y, (0, p.y, bz), 28), "Plastic"); g.add(cyl(3.6 * k, 7 * k, Y, p - Y * .5 * k, 14), "Plastic")
        g.add(rod((br * .7, p.y + 3 * k, bz + br * .3), p + Y * 3 * k, 2 * k, 8), "Plastic")
    # tail case
    ty, tx = H["tail_y"], H["tail_x"]
    g.add(cyl(br + 4 * k, 30 * k, Y, (0, ty + 12 * k, bz), 32, 1.5 * k), "AluAccent")
    for s in (-1, 1):
        g.add(side_plate(round_poly([(ty + 26 * k, bz + br * .8), (ty + 26 * k, bz - br * .8), (ty - 8 * k, bz - 13 * k), (ty - 16 * k, bz), (ty - 8 * k, bz + 13 * k)], 5 * k), [], 3 * k, s * 10 * k), "AluBlack")
        for a, b2 in ((ty + 18 * k, 8 * k), (ty + 18 * k, -8 * k), (ty - 7 * k, 7 * k), (ty - 7 * k, -7 * k)):
            screw(g, (s * 11.5 * k, a, bz + b2), X * s, 2 * k)
    g.add(cyl(9.5 * k, 23 * k, X, (-11.5 * k, ty, bz), 28), "AluAccent")
    g.add(cyl(6.5 * k, 5 * k, X, (11 * k, ty, bz), 24), "Steel")
    g.add(cyl(2.5 * k, tx + 2 * k, X, (-4 * k, ty, bz), 16), "Steel")
    # bell crank to the pitch slider
    g.add(rod(rod1, (rx, ty + 21 * k, bz + 3 * k), 1.6 * k), "Steel")
    g.add(box((4 * k, 9 * k, 5 * k), (rx, ty + 21 * k, bz), 1 * k), "Plastic")
    g.add(tube([(rx - 1 * k, ty + 21 * k, bz), (tx - 19 * k, ty + 17 * k, bz), (tx - 17 * k, ty + 8.5 * k, bz)], 2.4 * k, 10), "AluAccent")
    # fin (left side, away from the rotor wash)
    fx = -15 * k
    fin = round_poly(H["fin"], 10 * k, 5)
    fc = Vector((ty - 20 * k, bz))
    lo = [(ty - 26 * k, bz - 26 * k), (ty - 33 * k, bz - 58 * k), (ty - 24 * k, bz - 52 * k), (ty - 14 * k, bz - 26 * k)]
    hi = [(ty - 14 * k, bz + 26 * k), (ty - 34 * k, bz + 72 * k), (ty - 40 * k, bz + 80 * k), (ty - 32 * k, bz + 30 * k)]
    g.add(side_plate(fin, [round_poly(h, 3 * k) for h in (lo, hi)], 2.2 * k, fx, .4 * k), "Carbon", 30)
    for a, z in ((ty + 7 * k, 6 * k), (ty + 7 * k, -6 * k), (ty - 9 * k, 0)):
        g.add(cyl(3.4 * k, 6 * k, X, (fx, a, bz + z), 14), "AluBlack"); screw(g, (fx - 1.1 * k, a, bz + z), -X, 2.5 * k)
    # landing gear
    S = H["skid"]; sm = H["skid_mat"]; hx, r = S["half"], S["r"]
    for y in S["ys"]:
        path = [(-hx, y, r), (-hx * .93, y, S["top"] * .32), (-hx * .72, y, S["top"] * .72), (-hx * .4, y, S["top"] * .97), (0, y, S["top"] * 1.0),
                (hx * .4, y, S["top"] * .97), (hx * .72, y, S["top"] * .72), (hx * .93, y, S["top"] * .32), (hx, y, r)]
        g.add(tube(path, [3 * k, 3.6 * k, 4.6 * k, 3.6 * k, 3 * k], 14, 6, 1.9, Y), sm, 50)
        for s in (-1, 1):
            g.add(cyl(r * 1.55, 20 * k, Y, (s * hx, y - 10 * k, r * 1.55), 20), sm)
            screw(g, (s * px * .6, y, S["top"] + 5 * k), Z, 2.6 * k)
        g.add(box((W + 4 * k, 15 * k, 9 * k), (0, y, S["top"] + .5 * k), 2 * k), sm)
    y0, y1 = S["tube"]
    for s in (-1, 1):
        g.add(tube([(s * hx, y0, r), (s * hx, y0 * .5, r), (s * hx, 0, r), (s * hx, y1 * .55, r), (s * hx, y1 * .82, r + 1.2 * k), (s * hx, y1 * .95, r + 9 * k), (s * hx, y1, r + 19 * k)], r, 14, 5), "AluBlack" if sm == "Plastic" else "Alu")
        g.add(ball(r * 1.12, (s * hx, y0, r * 1.12), 14), "Plastic"); g.add(ball(r * 1.12, (s * hx, y1, r + 19 * k), 14), "Plastic")
    # receiver aerials and canopy posts
    for s in (-1, 1):
        g.add(tube([(s * 8 * k, by[0] * .8, bz + br + 14 * k), (s * 24 * k, by[0] * 1.05, bz + br + 20 * k), (s * 40 * k, by[0] * 1.25, bz + br + 32 * k)], .8 * k, 8), "Plastic")
        g.add(cyl(2.6 * k, H["post_x"] - px - 1.5 * k, X * s, (s * px, *post(H)), 14), "AluAccent")

def main_hub(H, g):
    k = H["k"]; sx = H["bolt"] / 91; low = H["gear_z"] - H["hub"] - 6 * k; top = 25 * k if H["k"] > .55 else 14 * k / .47
    g.add(cyl(5 * k, -low, Z, (0, 0, low), 24, .4 * k), "Steel")
    hw = 17 * sx
    g.add(box((2 * hw, 25 * k, 29 * k), (0, 0, 0), 4 * k, 3), "AluAccent")
    g.add(box((1.2 * hw, 27 * k, 12 * k), (0, 0, 2 * k), 3 * k, 3), "AluBlack")
    g.add(lathe([(5 * k, -30 * k), (9 * k, -30 * k), (10 * k, -27 * k), (9 * k, -13 * k), (12 * k, -9 * k)], 32), "AluAccent")
    g.add(lathe([(11.5 * k, 13 * k), (11.5 * k, 15 * k), (9 * k, top * .82), (7.5 * k, top), (3 * k, top), (3 * k, top - 3 * k), (0, top - 3 * k)], 32), "AluBlack", 28)
    g.add(cyl(4 * k, 60 * sx, X, (-30 * sx, 0, 0), 20), "Steel")
    for s in (-1, 1):
        g.add(cyl(9 * k, 3 * sx, X * s, (s * hw, 0, 0), 28), "Steel")
        screw(g, (0, s * 12.5 * k, -21 * k), Y * s, 2.4 * k); screw(g, (hw * .5, s * 12.5 * k, -8 * k), Y * s, 2 * k)

def arm_pos(H): return 24 * H["bolt"] / 91 + 8 * H["k"], 31 * H["k"]

def main_grip(H, g):
    """Blade +X, leading edge at -Y (clockwise from above)."""
    k = H["k"]; sx = H["bolt"] / 91; B = H["bolt"]
    g.add(lathe([(5 * k, 0), (11.5 * k, 0), (13.5 * k, 2 * sx), (13.5 * k, 26 * sx), (12 * k, 29 * sx), (12 * k, 40 * sx), (0, 41 * sx)], 36, X, (20.5 * sx, 0, 0)), "AluBlack", 28)
    g.add(cyl(14 * k, 4 * sx, X, (29 * sx, 0, 0), 36), "AluAccent")
    th = H["chord"] * .115 + 1.6 * k
    for s in (-1, 1):                                  # clamp plates
        pl = round_poly([(50 * sx, -12 * k), (62 * sx, -16 * k), (B + 7 * sx, -13 * k), (B + 13 * sx, 0), (B + 7 * sx, 13 * k), (62 * sx, 16 * k), (50 * sx, 12 * k)], 7 * k)
        g.add(plate(pl, [circle((70 * sx, 0), 4.5 * k)], 5 * k, Matrix.Translation((0, 0, s * (th / 2 + 2.6 * k))), .7 * k), "AluBlack", 30)
    g.add(box((14 * sx, 24 * k, th + 9 * k), (55 * sx, 0, 0), 3 * k), "AluBlack")
    g.add(cyl(2.4 * k, th + 14 * k, Z, (B, 0, -th / 2 - 7 * k), 16), "Steel"); screw(g, (B, 0, th / 2 + 5.1 * k), Z, 4 * k)
    g.add(cyl(3.9 * k, 3.4 * k, Z, (B, 0, -th / 2 - 8.6 * k), 6, .3 * k), "Steel")
    # DFC arm: rigid link from the grip's leading side straight down to the swash
    ax, ay = arm_pos(H); drop = H["hub"] - H["swash"] - 5 * k
    g.add(loft([[Vector((ax + a * w, y, b * h)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for y, w, h in ((-9 * k, 7 * k, 8 * k), (-20 * k, 5.5 * k, 6.5 * k), (-ay, 4.6 * k, 5.5 * k), (-ay - 4 * k, 3.5 * k, 4.5 * k))]), "AluAccent")
    g.add(cyl(2.5 * k, drop * .52, -Z, (ax, -ay, 0), 14), "Steel")
    g.add(lathe([(0, 0), (3.6 * k, 0), (4.4 * k, 4 * k), (4 * k, drop * .55), (0, drop * .55)], 18, Z, (ax, -ay, -drop + 1 * k)), "Plastic")
    g.add(cyl(5 * k, 5 * k, X, (ax - 2.5 * k, -ay, -drop), 18), "Plastic"); g.add(ball(3 * k, (ax - 2 * k, -ay, -drop), 12), "Steel")
    # blade
    R, C, rc = H["R"], H["chord"], H["chord"] * .5; L = R - B; st = []
    th0 = H["chord"] * .115 + 1.2 * k
    for f in np.concatenate([[-.018, -.0175, -.016, 0, .02], np.linspace(.04, .20, 14), np.linspace(.24, .94, 15), [.955, .967, .978, .987, .993, .997, 1.0]]):
        t = min(max((f - .03) / .17, 0), 1); t = t * t * (3 - 2 * t)
        ch = rc + (C - rc) * t; le = rc * .5 + (C * .34 - rc * .5) * t; th = th0 + (C * .118 - th0) * t
        if f < -.015: q = {-.018: .55, -.0175: .8, -.016: .95}[round(float(f), 4)]; ch *= q; le *= q; th *= q
        if f > .955: q = (f - .955) / .045; le -= C * .42 * q ** 2.2; ch = max(ch - C * (.42 * q ** 2.2 + .10 * q ** 4), 3 * k); th *= 1 - .55 * q ** 2
        st.append((B + L * f, ch, le, th))
    blade(st, -Y, X, Z, B + L * .865, g, band=(B + L * .79, B + L * .825))

def swash(H, g, spin):
    k = H["k"]; r = H["swash_r"]
    g.add(lathe([(r * .66, -5 * k), (r * .95, -5 * k), (r, -3.5 * k), (r, 3 * k), (r * .95, 4.5 * k), (r * .66, 4.5 * k), (r * .66, -5 * k)], 48), "AluBlack", 28)
    for x, y in H["balls"]:
        d = Vector((x, y, 0)).normalized()
        g.add(cyl(3.2 * k, max(Vector((x, y)).length - r * .9 + 2 * k, 3 * k), d, d * r * .88, 14), "AluBlack"); g.add(ball(3.2 * k, (x, y, 0), 14), "Steel")
    g.add(cyl(2 * k, 13 * k, Y, (0, r * .95, 0), 12), "Steel"); g.add(ball(3 * k, (0, r + 10 * k, 0), 12), "Steel")
    # rotating inner half
    spin.add(lathe([(5.4 * k, -4 * k), (r * .62, -4 * k), (r * .62, 5 * k), (r * .72, 6 * k), (r * .72, 9 * k), (r * .55, 11 * k), (5.4 * k, 11 * k)], 40), "AluAccent", 28)
    spin.add(ball(8 * k, (0, 0, 7 * k), 18), "Steel")
    ax, ay = arm_pos(H)
    for s in (-1, 1): spin.add(rod((s * r * .3, -s * r * .45, 6.5 * k), (s * ax, -s * ay, 5 * k), 3.2 * k, 14), "AluAccent")

def main_gear(H, g):
    k, r, h = H["k"], H["gear_r"], H["gear_h"]; n = 6
    def spokes(ri, ro):
        hs = []
        for i in range(n):
            a0, a1 = 2 * math.pi * (i + .13) / n, 2 * math.pi * (i + .87) / n
            hs.append([(ro * math.cos(a), ro * math.sin(a)) for a in np.linspace(a0, a1, 7)] + [(ri * math.cos(a), ri * math.sin(a)) for a in np.linspace(a1 - .1, a0 + .1, 5)])
        return hs
    g.add(plate(gear_outline(r, H["gear_teeth"], 2.1 * k), spokes(r * .34, r * .80), h, Matrix.Identity(4), .15 * k), "PlasticWhite", 25)
    r2 = r * .78
    g.add(plate(gear_outline(r2, int(H["gear_teeth"] * .8), 1.8 * k), spokes(r2 * .42, r2 * .82), h * .55, Matrix.Translation((0, 0, h * .85)), .15 * k), "Plastic", 25)
    g.add(cyl(r * .30, h * 1.9, Z, (0, 0, -h * .65), 32), "AluAccent")
    for i in range(6): a = 2 * math.pi * i / 6; screw(g, (r * .22 * math.cos(a), r * .22 * math.sin(a), h * 1.25), Z, 1.9 * k)

def tail_hub(H, g):
    k = H["k"]
    g.add(box((12 * k, 13 * k, 19 * k), (0, 0, 0), 2.5 * k, 3), "AluAccent")
    g.add(cyl(5 * k, 4 * k, X, (6 * k, 0, 0), 20), "AluBlack"); screw(g, (10 * k, 0, 0), X, 2.6 * k)
    g.add(cyl(2.2 * k, 44 * k, Z, (0, 0, -22 * k), 14), "Steel")
    sx = -17 * k
    g.add(cyl(6.2 * k, 9 * k, X, (sx - 5 * k, 0, 0), 26, bore=3 * k), "AluBlack")
    g.add(cyl(8.2 * k, 3 * k, X, (sx - 1 * k, 0, 0), 26, bore=3 * k), "AluAccent")
    g.add(box((2.6 * k, 8 * k, 26 * k), (sx + 2.5 * k, 0, 0), 1 * k), "AluBlack")
    for s in (-1, 1): link(g, (sx + 3 * k, -s * 9 * k, s * 14 * k), (-1 * k, -s * 9 * k, s * 16 * k), k * .55)

def tail_grip(H, g):
    """Blade up (+Z), leading edge at -Y (top blade travels backwards)."""
    k = H["k"]; B = H["tailR"] - H["tblade"]; s = B / 35.5
    g.add(lathe([(2.6 * k, 0), (6.6 * k, 0), (7.4 * k, 1.5 * s), (7.4 * k, 11 * s), (6 * k, 14 * s), (0, 16 * s)], 28, Z, (0, 0, 10.5 * s)), "AluBlack", 28)
    th = 3.6 * k
    for e in (-1, 1):
        M = Matrix(((0, 0, 1, e * (th / 2 + 1.5 * k)), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        g.add(plate(round_poly([(-6 * k, 22 * s), (-7 * k, B), (-3 * k, B + 7 * s), (3 * k, B + 7 * s), (7 * k, B), (6 * k, 22 * s)], 4 * k), [], 2.6 * k, M, .4 * k), "AluBlack", 30)
    g.add(cyl(1.5 * k, 12 * k, X, (-6 * k, 0, B), 12), "Steel"); screw(g, (th / 2 + 2.8 * k, 0, B), X, 2.4 * k)
    g.add(box((5 * k, 10 * k, 5 * k), (-1 * k, -9 * k, 16 * s), 1.2 * k), "AluBlack")
    R, C = H["tailR"], H["tchord"]; L = R - B; st = []
    for f in np.concatenate([[-.05, -.045, 0, .05], np.linspace(.09, .3, 8), np.linspace(.36, .90, 8), [.93, .955, .975, .99, 1.0]]):
        t = min(max((f - .07) / .22, 0), 1); t = t * t * (3 - 2 * t); rc = C * .55
        ch = rc + (C - rc) * t; le = rc * .5 + (C * .36 - rc * .5) * t; tt = 3.3 * k + (C * .11 - 3.3 * k) * t
        if f < -.046: ch *= .7; le *= .7; tt *= .7
        if f > .92: q = (f - .92) / .08; le -= C * .22 * q ** 2.5; ch -= C * .42 * q ** 2.5; tt *= 1 - .5 * q
        st.append((B + L * f, ch, le, tt))
    blade(st, -Y, Z, X, B + L * .70, g, band=(B + L * .52, B + L * .60))

# ---------------------------------------------------------------- finishing
def finish(name, group, mats, H, loc=(0, 0, 0), parent=None, rot=None):
    """Joins the parts, writes UVs, converts to metres."""
    names = sorted({m for _, m in group.parts}); bm = bmesh.new(); bm.loops.layers.uv.new("UVMap")
    for me, m in group.parts:
        n = len(bm.faces); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        for f in bm.faces[n:]: f.material_index = names.index(m)
        bpy.data.meshes.remove(me)
    if rot: xf(bm, rot)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.normal_update(); uv = bm.loops.layers.uv.active; C = H["canopy"]
    for f in bm.faces:
        m = names[f.material_index]; n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        right = f.calc_center_median().x > 0
        for l in f.loops:
            p = l.vert.co
            if m == "CanopyPaint":
                u = 1 - (C["nose"] - p.y) / C["L"]; v = min(max((p.z - C["z0"]) / (C["z1"] - C["z0"]), .004), .996)
                l[uv].uv = (u, v * .5 + (.5 if right else 0))
            else:
                q = [(p.y, p.z), (p.x, p.y), (p.x, p.y)][ax] if ax != 1 else (p.x, p.z)
                l[uv].uv = (q[0] / 8, q[1] / 8)
    xf(bm, Matrix.Scale(.001, 4))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in names: me.materials.append(mats[m])
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.location = Vector(loc) * .001; ob.parent = parent
    return ob

def empty(name, loc=(0, 0, 0), parent=None):
    ob = bpy.data.objects.new(name, None); ob.empty_display_size = .02
    bpy.context.scene.collection.objects.link(ob); ob.location = Vector(loc) * .001; ob.parent = parent
    return ob

def g3(p): return [round(p[0] * .001, 5), round(p[2] * .001, 5), round(-p[1] * .001, 5)]   # mm Blender -> metres glTF

def bake_shade(H):
    """How open each spot is to the sky, stored as vertex colour: gives gaps and joints depth on every graphics setting."""
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 48
    sc.world = sc.world or bpy.data.worlds.new("w"); sc.world.light_settings.distance = .085 * H["k"]
    obs = [o for o in sc.objects if o.type == "MESH"]; bpy.context.view_layer.update()
    for o in obs:
        a = o.data.color_attributes.new("Shade", "BYTE_COLOR", "CORNER"); o.data.color_attributes.active_color = a; o.data.color_attributes.render_color_index = 0
    for o in obs:
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.bake(type="AO", target="VERTEX_COLORS")
        a = o.data.color_attributes["Shade"]; c = np.empty(len(a.data) * 4, np.float32); a.data.foreach_get("color", c); c = c.reshape(-1, 4)
        c[:, :3] = .40 + .60 * np.clip(c[:, :1] * 1.12, 0, 1); c[:, 3] = 1; a.data.foreach_set("color", c.ravel())

def build(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    H = CFG[key]; mats = make_materials(H)
    def grp(fn, *a): g = Group(); fn(H, g, *a); return g
    def split(fn):
        global BLADES
        BLADES = Group(); g = grp(fn); b = BLADES; BLADES = None; return g, b
    flip_z, flip_x = Matrix.Rotation(math.pi, 4, "Z"), Matrix.Rotation(math.pi, 4, "X")
    cg = grp(build_canopy)              # first: decides where the canopy posts end
    finish("Body", grp(body), mats, H); finish("Canopy", cg, mats, H)
    mr = empty("MainRotor", (0, 0, H["hub"])); finish("MainHub", grp(main_hub), mats, H, parent=mr)
    for n, rot in (("A", None), ("B", flip_z)):
        e = empty("Grip_" + n, parent=mr); gg, bg = split(main_grip); finish("GripPart_" + n, gg, mats, H, parent=e, rot=rot); finish("Blade_" + n, bg, mats, H, parent=e, rot=rot)
    sw = empty("Swash", (0, 0, H["swash"])); spin = Group(); ring = Group(); swash(H, ring, spin)
    finish("SwashRing", ring, mats, H, parent=sw); ss = empty("SwashSpin", parent=sw); finish("SwashInner", spin, mats, H, parent=ss)
    tr = empty("TailRotor", (H["tail_x"], H["tail_y"], H["boom_z"])); finish("TailHub", grp(tail_hub), mats, H, parent=tr)
    for n, rot in (("A", None), ("B", flip_x)):
        e = empty("TailGrip_" + n, parent=tr); gg, bg = split(tail_grip); finish("TailGripPart_" + n, gg, mats, H, parent=e, rot=rot); finish("TailBlade_" + n, bg, mats, H, parent=e, rot=rot)
    mg = empty("MainGear", (0, 0, H["gear_z"])); finish("Gears", grp(main_gear), mats, H, parent=mg)
    bake_shade(H)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, key + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=False, export_animations=False, export_cameras=False, export_lights=False, export_vertex_color="ACTIVE")
    S = H["skid"]; fb = min(H["fin"], key=lambda p: p[1]); C = H["canopy"]
    data = dict(mainHub=g3((0, 0, H["hub"])), tailHub=g3((H["tail_x"], H["tail_y"], H["boom_z"])),
                skidPoints=[g3((s * S["half"], y, 0)) for y in (S["tube"][1] * .82, S["tube"][0]) for s in (-1, 1)],
                canopyNose=g3((0, C["nose"], C["tip_z"])), finBottom=g3((-15 * H["k"], fb[0], fb[1])),
                mainRadius=H["R"] / 1000, tailRadius=H["tailR"] / 1000, mainChord=H["chord"] / 1000, tailChord=H["tchord"] / 1000,
                swash=g3((0, 0, H["swash"])), mainBladeRoot=H["bolt"] / 1000, tailBladeRoot=(H["tailR"] - H["tblade"]) / 1000,
                linkArm=round(arm_pos(H)[1] / 1000, 5), mainSpinSign=-1, tailSpinSign=1, tipColor=list(H["tip"]))
    json.dump(data, open(os.path.join(OUT, key + ".json"), "w"), indent=2)
    return path

# ---------------------------------------------------------------- checks and previews
def verify(key, path):
    H = CFG[key]
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=path)
    bpy.context.view_layer.update(); obs = bpy.context.scene.objects; bad = []
    tris = 0; surf = 0; lo = Vector((9, 9, 9)); hi = -lo
    want = ["Body", "Canopy", "MainRotor", "Grip_A", "Grip_B", "Blade_A", "Blade_B", "Swash", "SwashSpin", "TailRotor", "TailGrip_A", "TailGrip_B", "TailBlade_A", "TailBlade_B", "MainGear"]
    bad += ["missing " + n for n in want if n not in obs]
    def show(o, d=0):
        nonlocal tris, surf
        t = sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == "MESH" else 0
        tris += t; surf += len(o.data.materials) if t else 0
        q = o.matrix_basis.to_quaternion() if o.rotation_mode != "QUATERNION" else o.rotation_quaternion
        if abs(abs(q.w) - 1) > 1e-5: bad.append(o.name + " rotated")
        w = o.matrix_world.translation
        print("  " * d + f"{o.name} [{o.type}] gltf=({w.x:.4f},{w.z:.4f},{-w.y:.4f}) tris={t}")
        for c in sorted(o.children, key=lambda c: c.name): show(c, d + 1)
    for o in sorted(obs, key=lambda o: o.name):
        if not o.parent: show(o)
    def ext(names):
        P = [obs[n].matrix_world @ v.co for n in names for v in obs[n].data.vertices]
        return [(min(p[i] for p in P), max(p[i] for p in P)) for i in range(3)]
    bx, by, bz = ext(["Body", "Canopy"]); hz = ext(["MainHub"])[2]
    mx = ext(["Blade_A", "Blade_B"])[0]; tz = ext(["TailBlade_A", "TailBlade_B"])[2]
    print(f"length {by[1]-by[0]:.4f} width {bx[1]-bx[0]:.4f} height {hz[1]-bz[0]:.4f} ground {bz[0]:.4f} rotor {mx[1]-mx[0]:.4f} tail {tz[1]-tz[0]:.4f} tailClear {tz[0]:.4f} mainTailGap {-H['tail_y']/1000-H['tailR']/1000-H['R']/1000:.4f}")
    print(f"TRIS {tris} SURFACES {surf} MATERIALS {len(bpy.data.materials)}: {sorted(m.name for m in bpy.data.materials)} size {os.path.getsize(path)//1024} KB; problems: {bad or 'none'}")

def previews(key, out, only=None, samples=14):
    H = CFG[key]; sc = bpy.context.scene; L = -H["tail_y"] / 1000
    sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.device = "CPU"
    sc.render.resolution_x, sc.render.resolution_y = 1100, 640; sc.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND"); tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); cr = nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sp.inputs[0]); nt.links.new(sp.outputs["Z"], cr.inputs[0]); nt.links.new(cr.outputs[0], bg.inputs[0])
    cr.color_ramp.elements[0].color = (.75, .80, .85, 1); cr.color_ramp.elements[1].color = (.16, .32, .65, 1); bg.inputs[1].default_value = .8
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.5; sun.data.angle = .02; sun.rotation_euler = (.7, .35, .5); sc.collection.objects.link(sun)
    me = bpy.data.meshes.new("gr"); me.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)]); gr = bpy.data.objects.new("gr", me); sc.collection.objects.link(gr)
    me.materials.append(material("gnd", (.18, .20, .16), 0, .9))
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = .005
    hub, tz = H["hub"] / 1000, H["boom_z"] / 1000; k = H["k"]; n = H["canopy"]["nose"] / 1000
    views = dict(side=((L * 2.0, -L * .33, hub * 1.0), (0, -L * .33, hub * .5), 50), front34=((L * .75, L * 1.05, hub * 1.7), (0, -L * .05, hub * .5), 40),
                 head=((.26 * k, .40 * k, hub + .13 * k), (0, 0, hub - .055 * k), 45), tail=((.38 * k, -L - .30 * k, tz + .12 * k), (0, -L, tz), 45),
                 mech=((.62 * k, -.36 * k, hub * .85), (0, .0, hub * .45), 45), nocanopy=((.75 * k, .33 * k, hub * .75), (0, .07 * k, hub * .45), 45))
    for v, (p, t, f) in views.items():
        if only and v not in only: continue
        cam.location = p; cam.rotation_euler = (Vector(t) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = f
        bpy.data.objects["Canopy"].hide_render = v == "nocanopy"
        sc.render.filepath = os.path.join(out, f"{key}_{v}.png"); bpy.ops.render.render(write_still=True)

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = a[a.index("--preview") + 1] if "--preview" in a else None
    only = a[a.index("--views") + 1].split(",") if "--views" in a else None
    keys = [k for k in CFG if k in a] or list(CFG)
    for k in keys:
        p = build(k); print("=====", k); verify(k, p)
        if out: os.makedirs(out, exist_ok=True); previews(k, out, only)
