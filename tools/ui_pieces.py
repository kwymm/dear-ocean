"""Button pieces of the two HUD styles the user picked (2026-12-05) for UIKit (Resources/UI).

    python tools/ui_pieces.py plate art/concepts/ui1_plaque.png Assets/_Game/Resources/UI/ui1_plaque.png plaque
    python tools/ui_pieces.py plate art/concepts/ui1_round.png  Assets/_Game/Resources/UI/ui1_round.png  round
    python tools/ui_pieces.py plate art/concepts/ui1_panel.png  Assets/_Game/Resources/UI/ui1_panel.png  panel
    python tools/ui_pieces.py pearl Assets/_Game/Resources/UI/icon_bag.png Assets/_Game/Resources/UI/icon_bag_pearl.png

plate: keys out the flat magenta background (as tools/icon_cutout.py) and crops to the piece. A plaque is scaled to
160 px tall (UIKit keeps its round ends, 80 px each, when it stretches it); a window panel is scaled to 640 px wide
(UIKit keeps its frame, PanelBorder px, when it stretches it); a ribbon to 180 px tall; a square or round plate or a slot
is padded square at 256 px.
pearl: the same icon in style 2's colours: the warm orange and brown turn lavender and plum, cream and other colours
stay (the user asked for the icons' colours only to change, 2026-12-05). An optional third number raises the
saturation a colour needs to change (icon_close: 0.5, its peach fill stays cream).
"""
import colorsys
import sys

import numpy as np
from PIL import Image


def key_magenta(path):
    a = np.asarray(Image.open(path).convert("RGB")).astype(float)
    spill = np.clip(np.minimum(a[..., 0], a[..., 2]) - a[..., 1], 0, None)  # how magenta a pixel is
    alpha = np.clip(1 - (spill - 60) / 120, 0, 1)
    a[..., 0] -= spill * (1 - alpha)
    a[..., 2] -= spill * (1 - alpha)
    ys, xs = np.nonzero(alpha > 0.05)
    assert len(xs) and alpha.mean() < 0.9, "no piece found on a magenta background"
    rgba = np.dstack([np.clip(a, 0, 255), alpha * 255]).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA").crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))


def plate(src, out, kind):
    im = key_magenta(src)
    if kind == "panel":
        im = im.resize((640, round(im.height * 640 / im.width)), Image.LANCZOS)
        row = np.asarray(im.convert("L"))[im.height // 2].astype(int)
        print("frame profile (every 4 px from the left):", row[:120:4].tolist())
    elif kind == "ribbon":
        im = im.resize((round(im.width * 180 / im.height), 180), Image.LANCZOS)
    elif kind == "plaque":
        assert im.width > 2.2 * im.height, f"a plaque should be wide, got {im.size}"
        im = im.resize((round(im.width * 160 / im.height), 160), Image.LANCZOS)
    else:
        side = max(im.size)
        sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
        im = sq.resize((256, 256), Image.LANCZOS)
    im.save(out)
    print(f"PLATE {out}: {im.width}x{im.height}")


def pearl(src, out, min_sat=0.32):
    im = Image.open(src).convert("RGBA")
    a = np.asarray(im).astype(float) / 255
    hsv = np.array([colorsys.rgb_to_hsv(*p) for p in a[..., :3].reshape(-1, 3)]).reshape(a.shape[:2] + (3,))
    warm = (hsv[..., 1] > min_sat) & (hsv[..., 0] < 0.125)  # orange, brown, gold; cream highlights and leaves stay
    hsv[..., 0] = np.where(warm, 0.74, hsv[..., 0])     # lavender
    hsv[..., 1] = np.where(warm, hsv[..., 1] * 0.62, hsv[..., 1])
    hsv[..., 2] = np.where(warm, np.minimum(1, hsv[..., 2] * 1.04), hsv[..., 2])
    rgb = np.array([colorsys.hsv_to_rgb(*p) for p in hsv.reshape(-1, 3)]).reshape(a.shape[:2] + (3,))
    Image.fromarray((np.dstack([rgb, a[..., 3:]]) * 255).round().astype(np.uint8), "RGBA").save(out)
    print(f"PEARL {out}: {warm[a[..., 3] > 0.5].mean():.0%} of the icon recoloured")


if __name__ == "__main__":
    {"plate": lambda: plate(*sys.argv[2:5]), "pearl": lambda: pearl(*sys.argv[2:4], *map(float, sys.argv[4:5]))}[sys.argv[1]]()
