"""The garden's ground painting (art/concepts/garden_ground.png, Codex, 2026-12-05) made ready for the lawn.

    python tools/garden_ground.py art/concepts/garden_ground.png Assets/_Game/Resources/Textures/garden_ground.png

The painting is square with a garden drawn in a square; the game sees it from the side, where a square edge would
show, so the garden fades into the plain border lawn in a circle (radius 0.40 to 0.47 of the width). Its lawn green
is lime next to the picked mockup's moss green (background_1.png): green-hued pixels lose a quarter of their
saturation and a little brightness; the flowers, stones and path keep their colours.
HallLook.GroundSize and GroundCentre place it: the plain circle the terrace stands on measured 0.48 of the width
across, centred 0.504 from the left and 0.456 from the top.
"""
import sys

import numpy as np
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert("RGB")
hsv = np.asarray(im.convert("HSV")).astype(float)
green = (hsv[..., 0] > 40) & (hsv[..., 0] < 110)  # PIL hue 0-255: about 56 to 155 degrees
hsv[..., 1] = np.where(green, hsv[..., 1] * 0.75, hsv[..., 1])
hsv[..., 2] = np.where(green, hsv[..., 2] * 0.9, hsv[..., 2])
rgb = np.asarray(Image.fromarray(hsv.round().astype(np.uint8), "HSV").convert("RGB")).astype(float)
h, w = rgb.shape[:2]
edge = np.concatenate([rgb[:8].reshape(-1, 3), rgb[-8:].reshape(-1, 3), rgb[:, :8].reshape(-1, 3), rgb[:, -8:].reshape(-1, 3)])
border = np.median(edge, 0)
y, x = np.mgrid[0:h, 0:w]
r = np.hypot((x + 0.5) / w - 0.5, (y + 0.5) / h - 0.5)
t = np.clip((r - 0.40) / 0.07, 0, 1)[..., None]
t = t * t * (3 - 2 * t)
res = rgb * (1 - t) + border * t
assert np.abs(res[0, 0] - border).max() < 1 and np.abs(res[h // 2, w // 2] - rgb[h // 2, w // 2]).max() < 1
Image.fromarray(res.round().astype(np.uint8)).save(out)
print(f"GROUND {out}: {w}x{h}, border lawn {border.round()}, {green.mean():.0%} of the pixels green")
