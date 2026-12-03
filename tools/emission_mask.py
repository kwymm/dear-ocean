"""Glow map for a lamp model: its frosted glass (pale, nearly colourless texels of the base colour) lights up.
    python tools/emission_mask.py Assets/_Game/Resources/Models/light_sconce_basecolor.png
Writes <id>_emission.png beside it; HallLook.Glow puts it on the model's material. The lamps are drawn switched
off (docs/ART_BIBLE.md), so the game decides what glows: light, warm glass (cream or white). Brass is saturated
and the lavender caps are bluer than red, so they stay out. The first cut (colourless only) missed the cream globes.
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

src = sys.argv[1]
a = np.asarray(Image.open(src).convert("RGB")).astype(float) / 255
v = a.max(-1)
s = (v - a.min(-1)) / np.maximum(v, 1e-4)
warm = np.clip((a[..., :2].max(-1) - a[..., 2] + 0.04) / 0.04, 0, 1)  # cream or white, not lavender (blue over red)
glass = np.clip((v - 0.76) / 0.08, 0, 1) * np.clip((0.34 - s) / 0.08, 0, 1) * warm
m = Image.fromarray((glass * 255).astype(np.uint8), "L").filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1))
out = src.replace("_basecolor.png", "_emission.png")
m.convert("RGB").save(out)
print(f"EMISSION {out}: {glass.mean():.1%} of the texture glows")
