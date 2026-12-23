"""Low-polygon helicopters for the Potato and Low tiers, made from the full GLBs.

  $BLENDER -b -P blender/build_heli_lite.py        (run after build_heli.py)

Every colour goes into vertex colours, so a part is one surface; only the canopy keeps its texture. Parts too small to see
move (grips, inner swash, gears) are merged into their neighbours. Pivots and names the sim animates stay the same.
"""
import bpy, os
from mathutils import Matrix
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "assets", "heli")
RATIO = dict(Body=.14, Canopy=.30, Gears=.05, MainHub=.25, GripPart_A=.20, GripPart_B=.20, Blade_A=.45, Blade_B=.45, SwashRing=.25, SwashInner=.20, TailHub=.15, TailGripPart_A=.20, TailGripPart_B=.20, TailBlade_A=.40, TailBlade_B=.40)
MERGE = dict(Body=["Gears"], MainHub=["GripPart_A", "GripPart_B"], TailHub=["TailGripPart_A", "TailGripPart_B"], SwashRing=["SwashInner"])
FLAT = dict(Carbon=(.045, .048, .055), CanopyPaint=None)

def colour(m):
    if m.name in FLAT and FLAT[m.name]: return FLAT[m.name]
    n = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None); s = n.inputs["Base Color"] if n else None; c = s.default_value if s else (.5, .5, .5, 1)
    if s and s.is_linked and s.links[0].from_node.type == "MIX":      # colour times baked shading: the colour is the loose input
        c = next((i.default_value for i in s.links[0].from_node.inputs if i.type == "RGBA" and not i.is_linked and i.enabled), c)
    met = n.inputs["Metallic"].default_value if n else 0
    return tuple(max(.03, v * (1 - .35 * met)) for v in c[:3])   # metals look too bright without reflections

import sys
for key in [k for k in sys.argv if k.startswith("trex")] or ["trex250", "trex450", "trex500", "trex600", "trex700", "trex800"]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f"{OUT}/{key}.glb"); obs = bpy.data.objects
    lite = bpy.data.materials.new("Lite"); lite.use_nodes = True
    vc = lite.node_tree.nodes.new("ShaderNodeVertexColor"); vc.layer_name = "Color"; bsdf = next(n for n in lite.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); lite.node_tree.links.new(vc.outputs[0], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = .5
    for ob in [o for o in obs if o.type == "MESH"]:
        me = ob.data; mats = list(me.materials); old = me.color_attributes[0] if len(me.color_attributes) else None; n = len(me.loops); lv = [i for i in range(n)] if old and old.domain == "CORNER" else [l.vertex_index for l in me.loops]; shade = [old.data[i].color[0] for i in lv] if old else [1] * n   # baked shading of the full model
        keep = [m and m.name.startswith("CanopyPaint") for m in mats]
        for a in list(me.color_attributes): me.color_attributes.remove(a)
        ca = me.color_attributes.new("Color", "FLOAT_COLOR", "CORNER"); cols = [(1, 1, 1) if k else colour(m) for k, m in zip(keep, mats)]
        for p in me.polygons:
            for li in p.loop_indices: ca.data[li].color = (*(x * shade[li] for x in cols[p.material_index]), 1)
        paint = next((m for k, m in zip(keep, mats) if k), None); idx = [p.material_index for p in me.polygons]
        me.materials.clear(); me.materials.append(lite)
        if paint: me.materials.append(paint)
        for p, i in zip(me.polygons, idx): p.material_index = 1 if keep[i] else 0
        md = ob.modifiers.new("d", "DECIMATE"); md.ratio = RATIO.get(ob.name, .2); bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.modifier_apply(modifier="d"); ob.select_set(False)
    for to, parts in MERGE.items():
        t = obs[to]; t.select_set(True); bpy.context.view_layer.objects.active = t
        for n in parts:
            o = obs[n]; w = o.matrix_world.copy(); o.parent = None; o.matrix_world = w; o.select_set(True)
        bpy.ops.object.join(); bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/{key}_lite.glb", export_format="GLB", export_yup=True, export_animations=False, export_vertex_color="MATERIAL", export_image_format="JPEG")
    m = [o for o in obs if o.type == "MESH"]; print("LITE", key, "tris", sum(len(p.vertices) - 2 for o in m for p in o.data.polygons), "surfaces", sum(len(o.data.materials) for o in m), "meshes", sorted(o.name for o in m), "kB", os.path.getsize(f"{OUT}/{key}_lite.glb") // 1024)
