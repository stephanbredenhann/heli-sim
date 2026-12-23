"""Turns CC0 HDR panoramas into the sim's skies and measures the light in them.
  $BLENDER -b --factory-startup -P blender/build_sky.py -- <folder with NAME.hdr>     (sources: assets/licenses/field.md)
Writes assets/field/tex/sky_ID_{8k,4k}.jpg and sky_ID_ibl.hdr, and prints one C# line per sky for src/Field/SkyInfo.cs.
Sun strength is the sun's irradiance / pi in the same units as the picture, which is what a Godot light's energy means."""
import sys, os, numpy as np, OpenImageIO as oiio
from OpenImageIO import ImageBuf, ImageBufAlgo, ImageSpec, ImageOutput
SRC = sys.argv[sys.argv.index('--') + 1]; OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'assets/field/tex/')
ONLY = sys.argv[sys.argv.index('--') + 2:]
SKIES = dict(midday='kloofendal_48d_partly_cloudy', afternoon='table_mountain_1', golden='table_mountain_2', sunset='kloppenheim_06', overcast='kloofendal_overcast', night='qwantani_night')   # night is stored at day brightness and dimmed in the sim, to keep its detail
Y = np.array([.2126, .7152, .0722], np.float32); PEAK = 4.0
def resize(a, w, h):
    b = ImageBuf(np.ascontiguousarray(a.astype(np.float32))); return ImageBufAlgo.resize(b, filtername='box', roi=oiio.ROI(0, w, 0, h, 0, 1, 0, a.shape[2])).get_pixels(oiio.FLOAT)
def write(path, a, kind='uint8'):
    a = np.ascontiguousarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)) if kind == 'uint8' else np.ascontiguousarray(a.astype(np.float32))
    s = ImageSpec(a.shape[1], a.shape[0], 3, kind)
    if kind == 'uint8': s.attribute('Compression', 'jpeg:92')
    o = ImageOutput.create(path); o.open(path, s); o.write_image(a); o.close()
for key, name in SKIES.items():
    if ONLY and key not in ONLY: continue
    full = ImageBuf(f'{SRC}/{name}.hdr').get_pixels(oiio.FLOAT)[..., :3]
    if key == 'night':                # a floodlit town burns out part of the horizon: put the clean sky from the opposite side there
        hh, ww = full.shape[:2]; g = resize(full, 256, 128) @ Y; h2 = np.clip((g / np.median(g[:64]) - 1.15) / .9, 0, 1); pad = np.concatenate([h2[:, -8:], h2, h2[:, :8]], 1)
        h2 = np.mean([np.roll(np.roll(pad, a, 0), b, 1) for a in (-6, -3, 0, 3, 6) for b in (-6, -3, 0, 3, 6)], 0)[:, 8:-8]; h2 = np.clip(h2 * 1.6, 0, 1); h2 = np.where(np.abs(np.arange(256) / 256 - .615)[None] < .25, h2, 0)
        h2 = ImageBufAlgo.resize(ImageBuf(np.ascontiguousarray(h2[..., None].astype(np.float32))), filtername='triangle', roi=oiio.ROI(0, ww, 0, hh, 0, 1, 0, 1)).get_pixels(oiio.FLOAT)
        full = full * (1 - h2) + np.roll(full, ww // 2, 1) * h2; lum = (full @ Y)[..., None]
        full = full * np.clip(lum / np.median(lum[:hh // 2]), .02, 6) ** .75 * np.array([.62, .86, 1.45], np.float32); del lum   # darker, bluer, stars stand out
    s = resize(full, 2048, 1024); H, W = 1024, 2048
    th = (np.arange(H) + .5) / H * np.pi; ph = (np.arange(W) + .5) / W * 2 * np.pi
    d = np.stack([np.sin(th)[:, None] * np.cos(ph)[None], np.repeat(np.cos(th)[:, None], W, 1), np.sin(th)[:, None] * np.sin(ph)[None]], -1).astype(np.float32)
    dw = (np.sin(th) * (np.pi / H) * (2 * np.pi / W))[:, None].astype(np.float32); lum = s @ Y; up = np.cos(th)[:, None].astype(np.float32); sky = np.arange(H) < H // 2
    soft = resize(lum[..., None], 512, 256)[:, :, 0]; y, x = np.unravel_index(np.argmax(soft[:128]), (128, 512)); c = d[min(y * 4 + 2, H - 1), min(x * 4 + 2, W - 1)]
    near = (d @ c > np.cos(np.radians(4))) & sky[:, None]; w = np.where(near, np.maximum(lum - np.percentile(lum[near], 60), 0), 0) * dw; c = (d * w[..., None]).sum((0, 1)); c /= np.linalg.norm(c)
    a = d @ c; disc = (a > np.cos(np.radians(3))) & sky[:, None]; ring = (a > np.cos(np.radians(6))) & (a < np.cos(np.radians(4))) & sky[:, None]; around = np.median(s[ring], 0)
    sun = (np.where(disc[..., None], np.maximum(s - around, 0), 0) * dw[..., None]).sum((0, 1)); rest = np.where(disc[..., None], np.minimum(s, around), s)
    amb = (rest * (np.maximum(up, 0) * dw)[..., None]).sum((0, 1)); k = 0.42 / float(np.median(lum[:H // 2])); hz = s[int(H * .47):int(H * .495)].mean((0, 1)) * k
    e, el = sun * k / np.pi, float(np.degrees(np.arcsin(c[1]))); col = e / max(e.max(), 1e-6); u = float((np.arctan2(c[2], c[0]) / (2 * np.pi)) % 1); A = amb * k / np.pi
    print(f'SKY {key}: u={u:.4f} elev={el:.1f} sun={e.max():.2f} colour=({col[0]:.3f},{col[1]:.3f},{col[2]:.3f}) sky=({A[0]:.2f},{A[1]:.2f},{A[2]:.2f}) horizon=({hz[0]:.2f},{hz[1]:.2f},{hz[2]:.2f}) sun:sky on the ground {float(e @ Y) * c[1] / float(A @ Y):.2f} max={float(lum.max()) * k:.0f}', flush=True)
    ldr = np.sqrt(np.clip(full * k, 0, PEAK) / PEAK); write(OUT + f'sky_{key}_8k.jpg', ldr); write(OUT + f'sky_{key}_4k.jpg', resize(ldr, 4096, 2048))
    ibl = resize(np.minimum(full * k, 30), 1024, 512); i2 = d[::2, ::2] @ c > np.cos(np.radians(3)); ibl[i2] = np.minimum(ibl[i2], np.maximum(around * k, 0.1) * 1.5); write(OUT + f'sky_{key}_ibl.hdr', ibl, 'float')
