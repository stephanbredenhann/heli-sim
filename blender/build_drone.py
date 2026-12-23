"""Racing drones for FPV: assets/drone/quad250.glb and quad180.glb.

  $BLENDER -b -P blender/build_drone.py [-- --preview DIR]

Millimetres, +Y nose, +Z up, origin at the centre of gravity. Meshes: Body, Cam (tilts at run time), Bell (one motor's
spinning half) and the props P2R .. P4L (blades, R = clockwise from above) at 100 mm diameter, placed and scaled by the sim.
"""
import bpy, bmesh, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_heli import *
import build_heli as bh
from mathutils import Vector, Matrix
OUTD = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "assets", "drone")
UP = (0, 0, 1)

def mats_for():
    H = dict(canopy={}, accent=(.95, .22, .01), tip=(.95, .22, .01), batt_col=(.03, .05, .12))
    m = {x.name: x for x in [
        material("Carbon", rough=.32, coat=.6, img=image("carbon", carbon_image())), material("Alu", (.78, .79, .81), 1, .30), material("AluBlack", (.02, .02, .025), 1, .38), material("Steel", (.5, .5, .51), 1, .32),
        material("Accent", (.95, .22, .01), .85, .30), material("PropPlastic", (.95, .22, .01), 0, .28, coat=.5), material("Plastic", (.018, .018, .020), 0, .48), material("Wrap", (.03, .05, .12), 0, .30), material("Copper", (.72, .27, .10), 1, .35),
        material("Label", (.85, .85, .83), 0, .45), material("Board", (.008, .045, .02), 0, .40), material("Chip", (.012, .012, .014), 0, .25), material("Yellow", (.9, .62, .02), 0, .4), material("Red", (.6, .01, .01), 0, .4), material("Glass", (.004, .005, .012), 0, .04, coat=1), material("LED", (.9, .9, .9), 0, .4), material("Strap", (.03, .03, .035), 0, .85)]}
    return H, m

def at(z): return Matrix.Translation((0, 0, z))

def body(H, g):
    k = H["k"]; a = H["frame"] * .35355; w = 7.2 * k + 1.2; pad = 15 * k; L = 66 * k; hw = 20
    # arms: one plate each, waisted between the hub and the motor pad
    for sx in (-1, 1):
        for sy in (-1, 1):
            d = Vector((sx, sy)).normalized(); n = Vector((-d.y, d.x)); r = a * math.sqrt(2)
            q = [(d * 6 * k + n * w * 1.25), (d * 40 * k + n * w), (d * (r - 22 * k) + n * w * .82), (d * (r - 8 * k) + n * pad * .95), (d * (r + 11 * k) + n * pad * .8), (d * (r + 15 * k) + n * pad * .25)]
            out = [tuple(p) for p in q] + [tuple(p - 2 * n * p.dot(n)) for p in reversed(q)]
            c = d * r; holes = [circle(c, 3.2, 14)] + [circle(c + Vector((math.cos(t), math.sin(t))) * 8 * min(1, k + .1), 1.5, 8) for t in (math.pi / 4 + i * math.pi / 2 for i in range(4))]
            holes.append(round_poly([tuple(d * 46 * k + n * w * .42), tuple(d * (r - 30 * k) + n * w * .34), tuple(d * (r - 30 * k) - n * w * .34), tuple(d * 46 * k - n * w * .42)], 2))
            g.add(plate(round_poly(out, 5 * k), holes, 4, at(-12 + (0.02 if sx * sy > 0 else 0)), .35), "Carbon")
            for i in range(4):
                t = math.pi / 4 + i * math.pi / 2; screw(g, (c.x + math.cos(t) * 8 * min(1, k + .1), c.y + math.sin(t) * 8 * min(1, k + .1), -14), (0, 0, -1), 2.3)
            # motor base, windings and the three wires with the speed controller
            g.add(cyl(13.2 * k + .4, 3.2, UP, (c.x, c.y, -10), 28), "AluBlack"); g.add(cyl(9.4 * k, 9.5, UP, (c.x, c.y, -7), 24, .3), "Steel")
            for i in range(12):
                t = i * math.pi / 6; g.add(box((2.7 * k, 5 * k, 7.2), (0, 0, 0), .9, 1, Matrix.Rotation(t, 3, "Z")) if False else xf(box((3.0 * k, 5.2 * k, 7.0), (0, 9.6 * k, 0), .9, 1), Matrix.Translation((c.x, c.y, -2.4)) @ Matrix.Rotation(t, 4, "Z")), "Copper")
            e = d * (r * .56); rot = Matrix.Rotation(math.atan2(d.y, d.x), 3, "Z"); g.add(box((27 * k, 12.5 * k, 4.6), (e.x, e.y, -7.4), 1.3, 2, rot), "Wrap"); g.add(box((9 * k, 9 * k, .5), (e.x, e.y, -4.95), .1, 1, rot), "Label")
            for o in (-3.2, 0, 3.2):
                p0 = d * (r * .56 + 13 * k) + n * o * k; p1 = d * (r - 13 * k) + n * o * .8 * k; g.add(tube([(p0.x, p0.y, -7), ((p0.x + p1.x) / 2, (p0.y + p1.y) / 2, -6.2), (p1.x, p1.y, -8)], .95, 7, 4), "Plastic")
            for o, m in ((-2.2, "Red"), (2.2, "Plastic")):
                p0 = d * (r * .56 - 13 * k) + n * o * k; g.add(tube([(p0.x, p0.y, -7), (p0.x * .7, p0.y * .7, -6), (sx * 13, sy * 12, -4)], 1.25, 7, 4), m)
            # a strip of lights under each arm end
            f = d * (r - 26 * k); g.add(box((16 * k, 7, 1.4), (f.x, f.y, -14.7), .3, 1, rot), "LED")
    # hub plates, standoffs
    outline = lambda s, l: round_poly([(-s, -l), (s, -l), (s * 1.12, -l * .35), (s * 1.12, l * .35), (s, l), (-s, l), (-s * 1.12, l * .35), (-s * 1.12, -l * .35)], 6)
    slots = [round_poly([(-9, y - 6), (9, y - 6), (6, y + 6), (-6, y + 6)], 2) for y in (-L * .66, L * .62)]
    g.add(plate(outline(hw, L), slots, 2, at(-9), .25), "Carbon"); g.add(plate(outline(hw - 1, L * .98), [round_poly([(-10, y - 7), (10, y - 7), (10, y + 7), (-10, y + 7)], 3) for y in (-L * .55, 0, L * .5)], 2, at(15.5), .25), "Carbon")
    for x in (-1, 1):
        for y in (-L * .86, -L * .28, L * .30, L * .84):
            p = (x * (hw - 4), y); g.add(lathe([(0, 0), (2.7, 0), (2.7, 4), (2.1, 5), (2.1, 17.5), (2.7, 18.5), (2.7, 22.5), (0, 22.5)], 14, UP, (*p, -8)), "Accent"); screw(g, (*p, 16.5), UP, 2.6); screw(g, (*p, -10), (0, 0, -1), 2.6)
    # flight controller and power board
    for z, m in ((-4.5, "Chip"), (3.5, "Board")):
        g.add(box((36 * min(1, k + .05), 36 * min(1, k + .05), 1.5), (0, 0, z), .3, 1), m)
        for x in (-1, 1):
            for y in (-1, 1): g.add(cyl(1.9, 7, UP, (x * 15.2, y * 15.2, z), 10), "Steel")
    for (x, y, sx, sy, h) in ((0, 1, 8, 8, 1.3), (-9, -7, 5, 5, 1.2), (9, 7, 4, 4, 1.5), (10, -8, 3, 6, 1), (-10, 8, 6, 3, 1)): g.add(box((sx, sy, h), (x, y, 4.3 + h / 2), .2, 1), "Chip")
    g.add(box((8, 6, 3), (0, -17, 5.6), .4, 1), "Steel")                                # usb socket
    # video transmitter with its fins, receiver
    g.add(box((24, 32, 3), (0, -L * .60, 8), .4, 1), "Board")
    for i in range(6): g.add(box((20, 1.1, 3.4), (0, -L * .60 - 11 + i * 4.4, 11), .1, 1), "Alu")
    g.add(box((13, 20, 4), (4, -L * .58, -5), 1, 2), "Plastic")
    # antenna: stalk and pagoda head
    b, h = Vector((0, -L * .90, 9)), Vector((0, -L * .90 - 16, 74 * min(1, k + .12))); g.add(cyl(3.1, 9, h - b, b - (h - b).normalized() * 2, 12), "Yellow"); g.add(tube([tuple(b), (0, -L * .90 - 4, 26), tuple(h)], 1.7, 10, 6), "Plastic")
    ax = (h - b).normalized(); g.add(lathe([(0, 0), (6, .3), (8.6, 2), (9, 5), (9, 15), (8, 18), (5, 19.6), (0, 20)], 28, ax, tuple(h)), "Accent"); g.add(lathe([(9.06, 7), (9.2, 7.3), (9.2, 11.7), (9.06, 12)], 28, ax, tuple(h)), "Label")
    for x in (-1, 1): g.add(tube([(x * 12, -L * .8, 2), (x * 24, -L * .98, 8), (x * 52 * k, -L * 1.25, 34 * k)], [1.3, 1.1, .7], 8, 6), "Plastic")
    # tail lights
    g.add(box((30, 2, 9), (0, -L - .5, 3), .4, 1), "Plastic")
    for i in range(4): g.add(box((5, 1.4, 5), (-10.5 + i * 7, -L - 2, 3), .3, 1), "LED")
    # battery on top, strap, plug, balance lead
    bl, bw, bt = H["batt"]; g.add(box((bw + 6, bl * .9, 1.6), (0, -4, 17.3), .4, 1), "Strap"); g.add(box((bw, bl, bt), (0, -4, 18.2 + bt / 2), 3.2, 3), "Wrap")
    for s in (-1, 1): g.add(box((.5, bl * .62, bt * .52), (s * (bw / 2 + .06), -2, 18.6 + bt / 2), .1, 1), "Label"); g.add(box((.7, bl * .60, bt * .12), (s * (bw / 2 + .12), -2, 18.6 + bt * .36), .1, 1), "Accent")
    g.add(box((bw * .7, bl * .55, .5), (0, -2, 18.4 + bt), .1, 1), "Label"); g.add(box((bw * .5, 6, .7), (0, 6, 18.45 + bt), .1, 1), "Accent")
    for s, z in ((1, 0), (-1, 0)): g.add(box((1.4, 18 * min(1, k + .1), bt + 2.6), (s * (bw / 2 + 1), -4, 17.6 + bt / 2), .4, 1), "Strap")
    g.add(box((bw + 3.2, 18 * min(1, k + .1), 1.4), (0, -4, 18.9 + bt), .5, 1), "Strap"); g.add(box((9, 3, 3), (bw / 2 - 6, -4, 20 + bt), .6, 1), "Steel")
    y0 = -4 - bl / 2
    for s, m in ((-3.2, "Red"), (3.2, "Plastic")): g.add(tube([(s, y0 + 1, 24 + bt * .3), (s, y0 - 13, 23), (s * .8, y0 - 12, 8), (s, -L * .7, 0)], 2.0, 9, 6), m)
    g.add(box((16, 8, 8), (0, y0 - 12, 16), 1.4, 2), "Yellow"); g.add(tube([(bw / 2 - 4, y0 + 1, 26), (bw / 2 + 5, y0 + 6, 32), (bw / 2 + 4, 0, 27)], 1.3, 8, 6), "Label")
    # camera cage
    for x in (-1, 1): g.add(side_plate(round_poly([(L * .80, -8), (L * 1.30, -8), (L * 1.40, 2), (L * 1.28, 15), (L * .80, 15)], 4), [circle((L * 1.12, 3), 3.4, 14)], 2, x * 15.5, .2), "Carbon")
    for z in (-6.5, 13): g.add(rod((-15, L * 1.26, z), (15, L * 1.26, z), 1.7), "Accent")

def camera(H, g):       # looks along +Y, pivot at its centre
    g.add(box((26, 13, 26), (0, -4, 0), 1.6, 2), "Plastic"); g.add(box((24, 2, 24), (0, -11, 0), .4, 1), "Board"); g.add(lathe([(0, 0), (8.6, 0), (8.6, 4), (7.8, 4.6), (7.8, 10), (8.8, 11), (8.8, 16), (8.2, 16.6), (6.9, 16.6), (6.4, 14.4)], 28, (0, 1, 0), (0, 2, 0)), "AluBlack")
    g.add(lathe([(6.6, 0), (5.6, 1.8), (3.4, 3.0), (0, 3.5)], 24, (0, 1, 0), (0, 14.6, 0)), "Glass"); g.add(lathe([(8.86, 0), (9.0, .3), (9.0, 1.7), (8.86, 2)], 28, (0, 1, 0), (0, 14, 0)), "Accent")
    for s in (-1, 1): g.add(cyl(2.4, 3, (s, 0, 0), (s * 13, 0, 0), 12), "Steel")

def bell(H, g):         # pivot at the prop plane
    k = H["k"]; R = 14 * k + .4
    g.add(lathe([(R - 1.4, -18), (R, -17.6), (R, -10.5), (R - .5, -10), (R - .5, -8.5), (R, -8), (R, -6.8), (R - 2.5, -4.4), (R - 1.4, -17)], 36), "AluBlack"); g.add(lathe([(R + .05, -16.6), (R + .25, -16.3), (R + .25, -12.6), (R + .05, -12.3)], 36), "Accent")
    for i in range(6): t = i * math.pi / 3; g.add(xf(box((3.0 * k, R - 4, 2), (0, R / 2 + 1, -5.2), .5, 1), Matrix.Rotation(t, 4, "Z")), "AluBlack")
    g.add(cyl(4.9 * k + .4, 3.4, UP, (0, 0, -6), 20), "Accent"); g.add(cyl(2.5, 12, UP, (0, 0, -3), 14), "Steel")
    g.add(lathe([(0, 0), (4.6, 0)] + [(4.6, .1), (4.6, 4.2), (3.6, 5.6), (2.5, 6.2), (0, 6.2)], 6, UP, (0, 0, 3.2)), "Accent")

def prop(blades, hand):
    def f(H, g):        # 100 mm across, 90 % pitch ratio
        g.add(lathe([(2.6, -2.6), (5.0, -2.6), (5.2, -2.2), (5.2, 2.6), (4.7, 3.1), (2.6, 3.1), (2.6, -2.6)], 24), "PropPlastic")
        for b in range(blades):
            rings = []; rs = [3.8, 6, 9, 13, 18, 24, 30, 36, 41, 45, 48, 49.6]; ch = [5.4, 6.4, 8.2, 10.6, 12.2, 12.6, 12.0, 10.9, 9.6, 8.0, 5.6, 2.6]
            for r, c in zip(rs, ch):
                th = math.atan(90 / (2 * math.pi * max(r, 8))) * (.82 + .1 * r / 50); t = max(.09, .20 - .11 * r / 30); sweep = 1.8 * math.sin(r / 50 * math.pi) - 3.2 * max(0, (r - 38) / 12) ** 2
                ring = []
                for x, z in airfoil(c, t, 7):
                    x -= c * .38; x += 0; z += .06 * c * (1 - (2 * (x + c * .38) / c - 1) ** 2); x2, z2 = x * math.cos(th) + z * math.sin(th), -x * math.sin(th) + z * math.cos(th); ring.append(Vector((-(x2 - sweep) * hand, r, z2)))
                rings.append(ring)
            bm = loft(rings); g.add(xf(bm, Matrix.Rotation(b * 2 * math.pi / blades, 4, "Z")), "PropPlastic", 60)
    return f

SPEC = dict(quad250=dict(frame=250, k=1.0, batt=(74, 35, 33)), quad180=dict(frame=180, k=.76, batt=(58, 30, 27)))
def build(key):
    bpy.ops.wm.read_factory_settings(use_empty=True); H, mats = mats_for(); H.update(SPEC[key])
    def grp(fn): g = Group(); fn(H, g); return g
    finish("Body", grp(body), mats, H); finish("Cam", grp(camera), mats, H, loc=(0, 400, 0)); finish("Bell", grp(bell), mats, H, loc=(400, 0, 0))
    for i, n in enumerate((2, 3, 4)):
        for s, h in (("R", 1), ("L", -1)): finish(f"P{n}{s}", grp(prop(n, h)), mats, H, loc=(-400 - 150 * i, 200 * h, 0))
    bake_shade(H); os.makedirs(OUTD, exist_ok=True); path = os.path.join(OUTD, key + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=False, export_animations=False, export_cameras=False, export_lights=False, export_vertex_color="ACTIVE")
    print("TRIS", key, sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons), {o.name: [round(x, 3) for x in o.dimensions] for o in bpy.data.objects if o.type == "MESH"}, os.path.getsize(path) // 1024, "KB"); return H

def preview(key, H, out):
    a = H["frame"] * .35355e-3; ob = bpy.data.objects; col = bpy.context.scene.collection; k = H["k"]
    for i, (x, y) in enumerate(((1, -1), (1, 1), (-1, -1), (-1, 1))):
        for src in ("Bell", "P3" + "RLLR"[i]):
            c = ob[src].copy(); c.location = (x * a, y * a, .014); col.objects.link(c)
            if src[0] == "P": c.scale = (1.27 * (1 if k == 1 else .8),) * 3
    cam = ob["Cam"]; cam.location = (0, 66 * k * 1.12e-3, .003); cam.rotation_euler = (math.radians(30), 0, 0)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.cycles.device = "CPU"; sc.render.resolution_x, sc.render.resolution_y = 1100, 700
    w = bpy.data.worlds.new("w2"); sc.world = w; w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.55, .65, .8, 1)
    s = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); s.data.energy = 3.5; s.rotation_euler = (.7, .35, .5); col.objects.link(s); c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); col.objects.link(c); sc.camera = c; c.data.clip_start = .005; c.data.lens = 50
    for n, p in dict(front=(.26, .40, .20), back=(-.28, -.36, .26)).items():
        c.location = Vector(p) * k; c.rotation_euler = (Vector((0, 0, .008)) - c.location).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = os.path.join(out, f"{key}_{n}.png"); bpy.ops.render.render(write_still=True)

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for key in [k for k in SPEC if k in a] or list(SPEC):
        H = build(key)
        if "--preview" in a: preview(key, H, a[a.index("--preview") + 1])
