"""Make a Codex surface picture into a game texture.
    python tools/texture_tile.py <in.png> <out.png> <size> [color [<dark tile hex> <light tile hex>]|detail [std]]
color   resize only (pictures whose tile edges are grout lines, like the floor checker). With two colours, the
        picture is a 2 x 2 checker: each tile keeps its veins but is moved to the colour tuned in the game
        (HallLook.Lavender and Pale; the Codex floor came out pinker, 2026-12-03)
detail  seamless grey detail map: the picture's light and dark mottling around a mean of exactly DETAIL_MEAN,
        multiplied in the game onto the surface's own palette colour (HallLook.Surfaces divides by the mean), so
        the colours tuned in the game stay and only the stone's texture is added. std: how strong (0.035; the
        walls use 0.02, at 0.035 their fine grain looked like sandpaper on a phone)
Seamless: the picture is blended with itself shifted by half, weighted so each edge comes from the shifted copy,
whose edges are the picture's continuous middle.
"""
import sys

import numpy as np
from PIL import Image

DETAIL_MEAN, DETAIL_STD = 0.9, float(sys.argv[5]) if len(sys.argv) > 5 and sys.argv[4] == "detail" else 0.035
src, out, size = sys.argv[1], sys.argv[2], int(sys.argv[3])
mode = sys.argv[4] if len(sys.argv) > 4 else "color"
im = Image.open(src).convert("RGB")
if mode == "color":
    im = im.resize((size, size), Image.LANCZOS)
    if len(sys.argv) > 6:
        a = np.asarray(im).astype(float)
        h = size // 2
        tiles = [np.s_[:h, :h], np.s_[:h, h:], np.s_[h:, :h], np.s_[h:, h:]]
        lum = [a[t].mean() for t in tiles]
        dark, light = (np.array([int(c.lstrip("#")[i:i + 2], 16) for i in (0, 2, 4)], float) for c in sys.argv[5:7])
        for t, l in zip(tiles, lum):
            a[t] *= (dark if l < np.median(lum) else light) / a[t].reshape(-1, 3).mean(0)
        im = Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8))
        assert sum(l < np.median(lum) for l in lum) == 2, "not a 2 x 2 checker"
    im.save(out)
    print(f"TEXTURE {out}: {size}px colour")
    sys.exit()
a = np.asarray(im.resize((size, size), Image.LANCZOS)).astype(float) / 255
lum = a @ [0.299, 0.587, 0.114]
w1 = np.sin(np.linspace(0, np.pi, size)) ** 2  # 0 at the edges, 1 in the middle
w = np.minimum.outer(w1, w1)
lum = w * lum + (1 - w) * np.roll(lum, (size // 2, size // 2), (0, 1))
d = DETAIL_MEAN + (lum - lum.mean()) / max(lum.std(), 1e-4) * DETAIL_STD
assert abs(np.clip(d, 0, 1).mean() - DETAIL_MEAN) < 0.01, "too much clipped"
g = (np.clip(d, 0, 1) * 255).round().astype(np.uint8)
Image.fromarray(g, "L").convert("RGB").save(out)
print(f"TEXTURE {out}: {size}px detail, mean {g.mean() / 255:.3f}, seam step {np.abs(g[:, 0].astype(int) - g[:, -1]).mean():.1f}")
