"""Turns the downloaded CC0 sources into the field's game assets.
  blender -b --factory-startup -P blender/build_field.py -- <source dir> <assets/field dir> [tex] [trees | meshes]   (meshes: only the light meshes, no rendering)
Source dir layout and URLs: assets/licenses/field.md. Trees become (a) an 8-view impostor atlas and
(b) two light meshes: decimated trunk plus leaf cards textured with renders of the real foliage."""
import bpy, sys, os, math, numpy as np
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = args[0], args[1]
DO = args[2:] or ['tex', 'trees']
os.makedirs(OUT + '/tex', exist_ok=True); os.makedirs(OUT + '/models', exist_ok=True)
import OpenImageIO as oiio
from OpenImageIO import ImageBuf, ImageBufAlgo, ImageSpec, ImageOutput

def save(path, a, quality=90):
    a = np.ascontiguousarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))
    s = ImageSpec(a.shape[1], a.shape[0], a.shape[2], 'uint8')
    if path.endswith('.jpg'): s.attribute('Compression', f'jpeg:{quality}')
    s.attribute('oiio:UnassociatedAlpha', 1)      # we pass straight alpha; otherwise edges get divided by it
    o = ImageOutput.create(path); o.open(path, s); o.write_image(a); o.close()
def load(path):
    b = ImageBuf(path); return b.get_pixels(oiio.FLOAT)
def resize(a, w, h):
    b = ImageBuf(np.ascontiguousarray(a.astype(np.float32)))
    return ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h, 0, 1, 0, a.shape[2])).get_pixels(oiio.FLOAT)

# ------------------------------------------------------------------ textures
def textures():
    sky = load(SRC + '/sky_8k.hdr')[..., :3]; H, W, _ = sky.shape
    lum = sky @ np.array([.2126, .7152, .0722], np.float32)
    y, x = np.unravel_index(np.argmax(ImageBufAlgo.resize(ImageBuf(np.ascontiguousarray(lum[..., None])), roi=oiio.ROI(0, 1024, 0, 512)).get_pixels(oiio.FLOAT)[:256, :, 0]), (256, 1024))
    u, v = (x + .5) / 1024, (y + .5) / 512
    # Horizon colour just above the skyline, for fog.
    hz = sky[int(H * .47):int(H * .495)].mean((0, 1))
    up = sky[:H // 2]; med = float(np.median(lum[:H // 2]))
    print('SKYINFO sun u,v', u, v, 'elev', 90 - v * 180, 'horizon', hz, 'median', med, 'p99', np.percentile(lum, 99), 'max', lum.max())
    k = 0.42 / med                       # bring the sky to a fixed brightness
    s = sky * k; PEAK = 4.0
    ldr = np.sqrt(np.clip(s, 0, PEAK) / PEAK)
    save(OUT + '/tex/sky_8k.jpg', ldr[:, :], 92)
    save(OUT + '/tex/sky_4k.jpg', resize(ldr, 4096, 2048), 92)
    ibl = np.minimum(resize(s, 1024, 512), 12.0).astype(np.float32)   # the sun itself is a real light in game
    o = ImageOutput.create(OUT + '/tex/sky_ibl.hdr'); o.open(OUT + '/tex/sky_ibl.hdr', ImageSpec(1024, 512, 3, 'float')); o.write_image(np.ascontiguousarray(ibl)); o.close()

    # Four tileable noises, histogram-equalised so shader thresholds mean area fractions.
    n = 512; ch = []
    for i, (beta, lo) in enumerate(((1.6, 3), (1.9, 2), (1.7, 3), (1.2, 8))):
        r = np.random.default_rng(100 + i); f = np.fft.rfft2(r.standard_normal((n, n)))
        fr = np.hypot(np.fft.fftfreq(n)[:, None] * n, np.fft.rfftfreq(n)[None] * n)
        f *= np.where(fr < lo, 0, 1 / np.maximum(fr, 1) ** beta); a = np.fft.irfft2(f, (n, n))
        a = (a - a.mean()) / a.std(); ch.append(np.clip(.5 + a * .19, 0, 1))
    save(OUT + '/tex/noise.png', np.stack(ch, -1))

    def ground(name, diff, nor, size=2048, flat=True):
        d = load(diff)[..., :3]
        if flat:                          # remove large light/dark patches so tiling does not show
            low = resize(resize(np.concatenate([np.concatenate([d] * 3, 1)] * 3, 0)[1024:-1024:4, 1024:-1024:4], 24, 24), 1024, 1024)
            low = resize(low, d.shape[1] * 2, d.shape[0] * 2)[d.shape[0] // 2:d.shape[0] // 2 * 3, d.shape[1] // 2:d.shape[1] // 2 * 3]
            d = d / np.maximum(low, .02) * d.mean((0, 1))
        for s in (2048, 1024):
            if s <= size: save(f'{OUT}/tex/{name}_{s // 1024}k.jpg', resize(d, s, s), 88)
        if nor: save(f'{OUT}/tex/{name}_nor_{size // 1024}k.jpg', resize(load(nor)[..., :3], size, size), 88)
        print('ground', name, 'mean srgb', d.mean((0, 1)))
    ground('mown', SRC + '/Grass001/Grass001_2K-JPG_Color.jpg', SRC + '/Grass001/Grass001_2K-JPG_NormalGL.jpg')
    ground('rough', SRC + '/Grass004/Grass004_2K-JPG_Color.jpg', SRC + '/Grass004/Grass004_2K-JPG_NormalGL.jpg')
    ground('dirt', SRC + '/grass_path_2_Diffuse.jpg', None, 1024)
    ground('asphalt', SRC + '/asphalt_02_Diffuse.jpg', SRC + '/asphalt_02_nor_gl.jpg', 1024, False)

# ------------------------------------------------------------------ trees
T = {  # blend, object for renders, object for the mesh, leaf material, trunk material, bark image, spray radius, budgets
    'broad': dict(f='jacaranda_tree', src='jacaranda_tree_LOD1', leaf='jacaranda_tree_leaves', trunk='jacaranda_tree_trunk',
                  bark='jacaranda_tree_trunk_diff_1k.png', spray=1.25, cards=(3400, 620), bark_tris=(3200, 700), minz=2.0),
    'fir': dict(f='fir_tree_01', src='fir_tree_01_a_LOD1', leaf='fir_tree_01_twig', trunk='fir_tree_01_trunk_a',
                bark='fir_tree_01_bark_diff_1k.png', spray=.95, cards=(2300, 480), bark_tris=(1800, 450), minz=5.0),
    'small': dict(f='tree_small_02', src='tree_small_02_LOD1', leaf='tree_small_02_leaves', trunk='tree_small_02_trunk',
                  bark='tree_small_02_diff_1k.jpg', spray=.42, cards=(1500, 360), bark_tris=(1200, 350), minz=1.3),
}
ORDER = ['broad', 'fir', 'small']; RES = 512; VIEWS = 8

def nodes(mat):
    mat.use_nodes = True; nt = mat.node_tree
    dif = alp = None
    for n in nt.nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            if '_diff' in n.image.name and dif is None: dif = n.image
            if '_alpha' in n.image.name: alp = n.image
    return dif, alp

def flat_material(orig, mode, dif, alp):
    """Emission of albedo*AO or of view-space normals, with cut-out alpha."""
    m = bpy.data.materials.new(f'{orig}_{mode}'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); L = nt.links.new
    out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    if mode == 'albedo':
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = dif
        ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.samples = 4; ao.inputs['Distance'].default_value = AO_DIST
        mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value = .38; L(ao.outputs['AO'], mr.inputs['Value'])
        mx = nt.nodes.new('ShaderNodeVectorMath'); mx.operation = 'SCALE'; L(t.outputs['Color'], mx.inputs[0]); L(mr.outputs[0], mx.inputs['Scale'])
        L(mx.outputs[0], em.inputs['Color'])
    else:
        g = nt.nodes.new('ShaderNodeNewGeometry'); vt = nt.nodes.new('ShaderNodeVectorTransform')
        vt.vector_type = 'NORMAL'; vt.convert_from = 'WORLD'; vt.convert_to = 'CAMERA'; L(g.outputs['Normal'], vt.inputs[0])
        a = nt.nodes.new('ShaderNodeVectorMath'); a.operation = 'MULTIPLY_ADD'
        a.inputs[1].default_value = (.5, .5, -.5); a.inputs[2].default_value = (.5, .5, .5); L(vt.outputs[0], a.inputs[0]); L(a.outputs[0], em.inputs['Color'])
    if alp:
        ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = alp; ti.image.colorspace_settings.name = 'Non-Color'
        tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
        L(ti.outputs['Color'], mix.inputs[0]); L(tr.outputs[0], mix.inputs[1]); L(em.outputs[0], mix.inputs[2]); L(mix.outputs[0], out.inputs[0])
    else: L(em.outputs[0], out.inputs[0])
    return m

def setup(res):
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'; s.cycles.samples = 24; s.cycles.use_denoising = False
    s.cycles.transparent_max_bounces = 24; s.cycles.max_bounces = 0; s.render.film_transparent = True
    s.render.resolution_x = s.render.resolution_y = res; s.render.resolution_percentage = 100
    s.view_settings.view_transform = 'Raw'; s.render.image_settings.file_format = 'OPEN_EXR'; s.render.image_settings.color_mode = 'RGBA'
    s.render.image_settings.color_depth = '32'; s.render.filter_size = 1.0
    if not s.camera:
        c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); s.collection.objects.link(c); s.camera = c
    s.camera.data.type = 'ORTHO'; return s

def shoot(s, centre, direction, size, dist, roll_up=Vector((0, 0, 1))):
    d = Vector(direction).normalized(); z = d; x = roll_up.cross(z)
    if x.length < 1e-3: x = Vector((1, 0, 0))
    x.normalize(); y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = Vector(centre) + d * dist
    s.camera.matrix_world = m; s.camera.data.ortho_scale = size; s.camera.data.clip_end = dist * 3
    p = bpy.app.tempdir + 'shot.exr'; s.render.filepath = p; bpy.ops.render.render(write_still=True)
    a = load(p).copy(); a[..., :3] = np.where(a[..., 3:] > 1e-3, a[..., :3] / np.maximum(a[..., 3:], 1e-3), 0); return a

def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)

def bleed(a):
    """Spread colour into transparent texels so mipmaps do not get dark rims."""
    rgb, al = a[..., :3].copy(), a[..., 3]; have = al > .3; acc = rgb * have[..., None]; w = have.astype(np.float32); out = acc.copy(); done = have.copy()
    size = a.shape[0]; lv = [(acc, w)]
    while lv[-1][0].shape[0] > 1 and lv[-1][0].shape[0] % 2 == 0:
        c, k = lv[-1]; c = c.reshape(c.shape[0] // 2, 2, c.shape[1] // 2, 2, 3).sum((1, 3)); k = k.reshape(k.shape[0] // 2, 2, k.shape[1] // 2, 2).sum((1, 3)); lv.append((c, k))
    for i, (c, k) in enumerate(lv[1:], 1):
        f = 2 ** i; C = c.repeat(f, 0).repeat(f, 1); K = k.repeat(f, 0).repeat(f, 1); m = ~done & (K > 0); out[m] = C[m] / K[m][:, None]; done |= m
    return np.concatenate([out, al[..., None]], -1)

def subset(ob, keep, name):
    """New object with only the chosen faces (numpy: bmesh takes minutes on a million faces)."""
    m = ob.data; P, L = len(m.polygons), len(m.loops)
    st = np.empty(P, np.int32); m.polygons.foreach_get('loop_start', st); tot = np.empty(P, np.int32); m.polygons.foreach_get('loop_total', tot)
    vi = np.empty(L, np.int32); m.loops.foreach_get('vertex_index', vi); co = np.empty(len(m.vertices) * 3, np.float32); m.vertices.foreach_get('co', co)
    uv = np.empty(L * 2, np.float32); m.uv_layers[0].data.foreach_get('uv', uv); mi = np.empty(P, np.int32); m.polygons.foreach_get('material_index', mi)
    k = np.flatnonzero(keep); t = tot[k]; ns = np.concatenate([[0], np.cumsum(t)[:-1]]).astype(np.int32); li = np.repeat(st[k] - ns, t) + np.arange(t.sum())
    used, new = np.unique(vi[li], return_inverse=True); me = bpy.data.meshes.new(name)
    me.vertices.add(len(used)); me.vertices.foreach_set('co', co.reshape(-1, 3)[used].ravel()); me.loops.add(len(li)); me.loops.foreach_set('vertex_index', new.astype(np.int32).ravel())
    me.polygons.add(len(k)); me.polygons.foreach_set('loop_start', ns); me.polygons.foreach_set('material_index', mi[k])
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv.reshape(-1, 2)[li].ravel())
    for x in m.materials: me.materials.append(x)
    me.update(calc_edges=True); me.validate(); me.shade_smooth()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o

def fix_uv(ob):
    """Some sources store UVs as a plain 3-component corner attribute."""
    m = ob.data
    if len(m.uv_layers): return
    v = np.empty(len(m.loops) * 3, np.float32); m.attributes['UVMap'].data.foreach_get('vector', v); m.attributes.remove(m.attributes['UVMap'])
    m.uv_layers.new(name='UVMap').data.foreach_set('uv', v.reshape(-1, 3)[:, :2].ravel())

def poly(ob, attr, n=1, t=np.float32):
    a = np.empty(len(ob.data.polygons) * n, t); ob.data.polygons.foreach_get(attr, a); return a.reshape(-1, n) if n > 1 else a

def trees():
    global AO_DIST
    atlas_a = np.zeros((RES * len(ORDER), RES * VIEWS, 4), np.float32); atlas_n = np.zeros((RES * len(ORDER), RES * VIEWS, 3), np.float32) + .5
    cs = ['namespace HeliSim.Field;', '', '/// <summary>Generated by blender/build_field.py.</summary>', 'static class TreeKinds', '{',
          '    public static readonly (string Name, float Height, float Crown, float Trunk, float Card)[] All =', '    {']
    for row, name in enumerate(ORDER):
        c = T[name]; bpy.ops.wm.open_mainfile(filepath=f"{SRC}/{c['f']}/{c['f']}.blend"); rng = np.random.default_rng(row + 1)
        for i in bpy.data.images:          # some files point at .png names without the resolution suffix
            if i.source == 'FILE' and not os.path.exists(bpy.path.abspath(i.filepath)):
                b, e = os.path.splitext(os.path.basename(i.filepath))
                for q in (b + '_1k' + e, b + '_1k.png', b + '_1k.jpg'):
                    p = f"{SRC}/{c['f']}/textures/{q}"
                    if os.path.exists(p): i.filepath = p; i.reload(); break
        ob = bpy.data.objects[c['src']]
        for o in bpy.data.objects: o.hide_render = o is not ob
        ob.hide_render = False; ob.location = (0, 0, 0); fix_uv(ob)
        mats = [s.material for s in ob.material_slots]; info = [nodes(m) for m in mats]
        cen = poly(ob, 'center', 3); mi = poly(ob, 'material_index', 1, np.int32)
        leaf = mi == [m.name for m in mats].index(c['leaf']); trunk = mi == [m.name for m in mats].index(c['trunk'])
        lc = cen[leaf]; top = lc[:, 2].max(); mid = lc.mean(0)
        crown = float(np.percentile(np.hypot(lc[:, 0], lc[:, 1]), 96)); base = cen[trunk & (cen[:, 2] > .5 * top / 12) & (cen[:, 2] < 1.6 * top / 12)]
        axis = np.median(base[:, :2], 0); trad = float(np.percentile(np.hypot(*(base[:, :2] - axis).T), 90)); half = float(np.abs(lc[:, :2] - axis).max())
        AO_DIST = crown * .45; card = max(top, 2 * half) * 1.03
        flat = {m: [flat_material(s.name, m, *i) for s, i in zip(mats, info)] for m in ('albedo', 'normal')}
        def use(o, m):
            for s, q in zip(o.material_slots, flat[m]): s.material = q
        s = setup(RES)
        print('TREE', name, 'top', top, 'crown', crown, 'trunk r', trad, 'at', axis, 'card', card, flush=True)
        for m in ('albedo', 'normal') if RENDER else ():
            use(ob, m)
            for v in range(VIEWS):
                a = v * math.tau / VIEWS; im = shoot(s, (axis[0], axis[1], card / 2), (math.sin(a), -math.cos(a), 0), card, 60)
                Y, X = row * RES, v * RES
                if m == 'albedo':
                    im = bleed(im); atlas_a[Y:Y + RES, X:X + RES] = np.concatenate([srgb(im[..., :3]), im[..., 3:]], -1)
                    alpha = im[..., 3]
                else:                    # half real leaf normals, half a round crown: reads soft, not noisy
                    gx, gy = np.meshgrid(np.linspace(-.5, .5, RES), np.linspace(1, 0, RES)); r = crown / card
                    nx = np.clip(gx / r, -.95, .95); ny = np.clip((gy * card - mid[2]) / (top - mid[2]) * .8, -.6, .9); nz = np.sqrt(np.clip(1 - nx ** 2 - ny ** 2, .05, 1))
                    q = (im[..., :3] * 2 - 1) * .6 * (im[..., 3:] > .1) + np.stack([nx, ny, nz], -1); q /= np.linalg.norm(q, axis=-1, keepdims=True); atlas_n[Y:Y + RES, X:X + RES] = q * .5 + .5
        # --- leaf cards: photographs of four real chunks of the outer crown
        R = c['spray']; atlas = np.zeros((1024, 1024, 4), np.float32); picks = 0; tries = 0; use(ob, 'albedo'); notrunk = ~trunk
        while RENDER and picks < 4 and tries < 40:
            tries += 1; p = lc[rng.integers(len(lc))]; out = np.array([p[0] - axis[0], p[1] - axis[1], (p[2] - mid[2]) * (.8 if name != 'fir' else 0)]); q = np.linalg.norm(out)
            if q < crown * .45: continue
            out /= q; ctr = p - out * R * .35; near = np.linalg.norm(cen - ctr, axis=1) < R
            if (near & leaf).sum() < 60 * (1 if name == 'fir' else 4): continue
            o = subset(ob, near & notrunk, 'spray'); ob.hide_render = True
            view = Vector(np.cross(out, [0, 0, 1])) * .3 + Vector((0, 0, 1)) if name == 'fir' else Vector(out) + Vector((0, 0, .5))
            im = shoot(setup(RES), ctr, view, 2 * R * 1.02, 20, Vector(out) if name == 'fir' else Vector((0, 0, 1))); bpy.data.objects.remove(o); ob.hide_render = False
            cov = (im[..., 3] > .4).mean()
            if cov < .22: continue
            yy, xx = divmod(picks, 2); im = bleed(im); atlas[yy * 512:yy * 512 + 512, xx * 512:xx * 512 + 512] = np.concatenate([srgb(im[..., :3]), im[..., 3:]], -1); picks += 1
            print('  spray', picks, 'cover', cov, flush=True)
        if RENDER: save(f'{OUT}/tex/{name}_leaf.png', atlas)
        bark = load(f"{SRC}/{c['f']}/textures/{c['bark']}")[..., :3]; save(f'{OUT}/tex/{name}_bark.jpg', resize(bark, 512, 512), 88)
        # --- light meshes
        for lod in (0, 1):
            tr = subset(ob, trunk, 'bark'); tr.data.materials.clear(); bm = bpy.data.materials.new('bark'); tr.data.materials.append(bm)
            tr.data.polygons.foreach_set('material_index', np.zeros(len(tr.data.polygons), np.int32))
            bpy.context.view_layer.objects.active = tr; tris = sum(len(p.vertices) - 2 for p in tr.data.polygons)
            for mod in list(tr.modifiers): tr.modifiers.remove(mod)
            d = tr.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, c['bark_tris'][lod] / tris); d.use_collapse_triangulate = True
            for x in bpy.data.objects: x.select_set(x is tr)
            bpy.ops.object.modifier_apply(modifier='d')
            for uv in list(tr.data.uv_layers)[1:]: tr.data.uv_layers.remove(uv)
            tr.data.uv_layers[0].name = 'UVMap'
            for ca in list(tr.data.color_attributes): tr.data.color_attributes.remove(ca)
            # one card per occupied voxel; bisect the voxel size to hit the budget
            lo, hi = .02 * crown, 1.5 * crown
            for _ in range(24):
                vs = (lo * hi) ** .5; key = np.floor(lc / vs).astype(np.int64); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
                if len(first) > c['cards'][lod]: lo = vs
                else: hi = vs
            n = len(first); cnt = np.bincount(inv.ravel(), minlength=n); pts = np.stack([np.bincount(inv.ravel(), lc[:, i], n) / cnt for i in range(3)], 1)
            pts, cnt = pts[cnt > np.percentile(cnt, 6)], cnt[cnt > np.percentile(cnt, 6)]; n = len(pts)
            half_c = np.maximum(vs * (.92 if name != 'fir' else 1.0), R * (.45 if lod == 0 else .6)) * (.85 + .3 * rng.random(n)); V, F, UV, N, AO = [], [], [], [], []
            for i, p in enumerate(pts):
                o = np.array([p[0] - axis[0], p[1] - axis[1], 0.]); rr = np.linalg.norm(o) + 1e-6; od = o / rr
                sph = np.array([o[0] / crown, o[1] / crown, (p[2] - mid[2]) / (top - mid[2]) * .9 + .15]); depth = min(1, np.linalg.norm(sph)); sn = sph / (np.linalg.norm(sph) + 1e-6)
                if name == 'fir': nn = np.array([0, 0, 1.]) + od * .35 + rng.normal(0, .28, 3); upv = od + [0, 0, -.25] + rng.normal(0, .25, 3)
                else: nn = sn * .8 + rng.normal(0, .55, 3); upv = np.array([0, 0, 1.]) + rng.normal(0, .5, 3)
                nn /= np.linalg.norm(nn); xx = np.cross(upv, nn); xx /= np.linalg.norm(xx) + 1e-9; yy = np.cross(nn, xx); h = half_c[i]; k = len(V); t = rng.integers(4); fl = 1 if rng.random() < .5 else -1
                bow = nn * h * (.28 if name != 'fir' else .16)
                for a, b, z in ((-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1), (0, 0, 0)):
                    V.append(p + xx * a * h + yy * b * h - bow * z); UV.append(((t % 2 + .5 + .5 * a * fl * .98) / 2, 1 - (t // 2 + .5 - .5 * b * .98) / 2)); N.append(sn * .85 + nn * .35); AO.append(.42 + .58 * depth ** 1.6)
                F += [(k, k + 1, k + 4), (k + 1, k + 2, k + 4), (k + 2, k + 3, k + 4), (k + 3, k, k + 4)]
            me = bpy.data.meshes.new('leaf'); me.from_pydata([tuple(v) for v in V], [], F); lm = bpy.data.materials.new('leaf'); me.materials.append(lm); u = me.uv_layers.new(name='UVMap')
            idx = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', idx); u.data.foreach_set('uv', np.array(UV, np.float32)[idx].ravel())
            N = np.array(N); N /= np.linalg.norm(N, axis=1, keepdims=True); me.normals_split_custom_set_from_vertices(N)
            lo_ = bpy.data.objects.new('leaf', me); bpy.context.scene.collection.objects.link(lo_)
            for ob2, ao in ((lo_, np.array(AO, np.float32)), (tr, np.full(len(tr.data.vertices), .8, np.float32))):
                ca = ob2.data.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set('color', np.stack([ao, ao, ao, np.ones_like(ao)], 1).ravel()); ob2.data.color_attributes.active_color = ca
            for x in bpy.data.objects: x.select_set(x in (lo_, tr))
            bpy.context.view_layer.objects.active = tr; bpy.ops.object.join(); tr.name = name
            tr.data.transform(Matrix.Translation((-axis[0], -axis[1], 0))); tris = sum(len(p.vertices) - 2 for p in tr.data.polygons); print('  lod', lod, 'tris', tris, 'cards', n, 'voxel', vs, flush=True)
            for x in bpy.data.objects: x.select_set(x is tr)
            bpy.ops.export_scene.gltf(filepath=f'{OUT}/models/{name}_l{lod}.glb', use_selection=True, export_image_format='NONE', export_apply=False, export_vertex_color='ACTIVE', export_yup=True, export_animations=False)
            bpy.data.objects.remove(tr); bpy.data.materials.remove(bm); bpy.data.materials.remove(lm)
        cs.append(f'        ("{name}", {top:.2f}f, {crown:.2f}f, {trad:.2f}f, {card:.2f}f),')
    cs += ['    };', '}', '']
    open(OUT + '/../../src/Field/TreeKinds.cs', 'w').write('\n'.join(cs))
    for suf, k in (('', 1), ('_half', 2)) if RENDER else ():
        save(f'{OUT}/tex/trees_albedo{suf}.png', resize(atlas_a, RES * VIEWS // k, RES * 3 // k)); save(f'{OUT}/tex/trees_normal{suf}.png', resize(atlas_n, RES * VIEWS // k, RES * 3 // k))

if 'tex' in DO: textures()
RENDER = 'trees' in DO
if RENDER or 'meshes' in DO: trees()
