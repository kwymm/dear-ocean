"""Cut a HUD icon out of its flat magenta (#FF00FF) background and save it small for the game.
    python tools/icon_cutout.py art/concepts/icon_diary.png Assets/_Game/Resources/UI/icon_diary.png [size]
Alpha comes from the distance to magenta; the pink fringe on soft edges is taken out (despill); the result is
cropped to the icon and padded square.
"""
import sys

import numpy as np
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
size = int(sys.argv[3]) if len(sys.argv) > 3 else 256
a = np.asarray(Image.open(src).convert("RGB")).astype(float)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
spill = np.clip(np.minimum(r, b) - g, 0, None)  # how magenta a pixel is
alpha = np.clip(1 - (spill - 60) / 120, 0, 1)    # under 60 opaque, over 180 clear
a[..., 0] -= spill * (1 - alpha)
a[..., 2] -= spill * (1 - alpha)
rgba = np.dstack([np.clip(a, 0, 255), alpha * 255]).astype(np.uint8)
ys, xs = np.nonzero(alpha > 0.05)
assert len(xs), "no icon found: is the background magenta?"
im = Image.fromarray(rgba, "RGBA").crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
side = max(im.size)
sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
sq.resize((size, size), Image.LANCZOS).save(out)
print(f"ICON {out}: {size}px, {alpha.mean():.0%} of the picture kept")
