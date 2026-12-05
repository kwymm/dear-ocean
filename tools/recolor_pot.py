"""The flower planter's pot in the cream of its picked concept (art/concepts/plant_flower_round.png, cream marble with
a gold band): the image-to-3D texture came out a darker tan in patches, which the game's warm light turned into brown
wicker (visual polish 2026-12-05). The source texture is kept; this writes a second one the game puts on the pot.

    python tools/recolor_pot.py Assets/_Game/Resources/Models/plant_flower_round_basecolor.png \
        Assets/_Game/Resources/Models/plant_flower_round_cream.png

Pot texels (low saturation: not the leaves, flowers or gold band) are lifted to the concept's cream and their patchy
light and dark evened out halfway; the rest is left as it is.
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

CREAM = np.array([226.0, 205.0, 190.0])  # the concept's pot, measured on its middle

src, dst = sys.argv[1], sys.argv[2]
img = Image.open(src).convert("RGB")
a = np.asarray(img).astype(float)
soft = np.asarray(img.filter(ImageFilter.GaussianBlur(6))).astype(float)
mx, mn = a.max(-1), a.min(-1)
sat = (mx - mn) / np.maximum(mx, 1)
pot = np.clip((0.3 - sat) / 0.08, 0, 1) * np.clip((mx - 80) / 20, 0, 1)  # soft edge into the plants
even = a * 0.5 + soft * 0.5
gain = CREAM / even[pot > 0.99].mean(0)
out = a * (1 - pot[..., None]) + np.clip(even * gain, 0, 255) * pot[..., None]
Image.fromarray(out.round().astype(np.uint8)).save(dst)
check = out[pot > 0.99].mean(0)
assert np.abs(check - CREAM).max() < 3, check
print(f"POT {dst}: {pot.mean():.0%} of the texture is pot, mean {check.round()}")
