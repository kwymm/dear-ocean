"""Cut the garden's painted objects (Codex single images on a plain background) out as game textures.

    python tools/garden_cards.py <in.png> <out.png> <size>

The background is the border colour, filled from the edges (so white petals inside the outline stay), with a
one-pixel soft edge. The picture is cropped to the object and scaled so its longer side is <size>; transparent
pixels take the colour of the nearest opaque ones, so the edges do not go pale in the smaller mipmaps.
The game stands each one up as a card that turns to the camera (HallLook.GardenCards, Shaders/GardenCard.shader):
the user's choice for background 1 was to keep the painted look rather than make 3D models (2026-12-05).
"""
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

src, out, size = sys.argv[1], sys.argv[2], int(sys.argv[3])
im = Image.open(src).convert("RGB")
a = np.asarray(im).astype(int)
border = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]])
bg = tuple(int(v) for v in np.median(border, 0))
marker = (255, 0, 255)
assert np.abs(a - marker).sum(2).min() > 30, "the marker colour is in the picture"
filled = im.copy()
h, w = a.shape[:2]
for x, y in [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)] + [(x, 0) for x in range(0, w, 64)] + [(x, h - 1) for x in range(0, w, 64)]:
    if filled.getpixel((x, y)) != marker:
        ImageDraw.floodfill(filled, (x, y), marker, thresh=12)
alpha = (np.asarray(filled) != marker).any(2)
alpha_im = Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.8))
al = np.asarray(alpha_im).astype(float) / 255
ys, xs = np.nonzero(al > 0.02)
x0, x1, y0, y1 = max(xs.min() - 4, 0), min(xs.max() + 5, w), max(ys.min() - 4, 0), min(ys.max() + 5, h)
rgb = a[y0:y1, x0:x1].astype(float)
al = al[y0:y1, x0:x1]
# bleed: the colour under the soft edge and around it from a blur weighted by the alpha
weighted = np.asarray(Image.fromarray((rgb * al[..., None]).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)), float)
weight = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)), float)[..., None] / 255
bled = np.where(al[..., None] > 0.5, rgb, weighted / np.maximum(weight, 1e-3))
card = Image.fromarray(np.dstack([np.clip(bled, 0, 255), al * 255]).round().astype(np.uint8), "RGBA")
scale = size / max(card.size)
card = card.resize((round(card.width * scale), round(card.height * scale)), Image.LANCZOS)
card.save(out)
print(f"CARD {out}: {card.width}x{card.height}, background {bg}, object {alpha.mean():.0%} of the picture")
