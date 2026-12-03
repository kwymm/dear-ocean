"""Turn an image-to-3D model so the picture it was made from is its front view (seen from -Y, Blender's front).
    blender -b --python-exit-code 1 -P tools/blender_face_front.py -- <model.glb> <picture.png> <out.glb>
TRELLIS does not always build the model facing the picture's camera: characters and planters came out facing -Y,
but the goldfish came out side-on to it (2026-12-03), so recolouring from the front painted the wrong side and the
fish rig put the spine across the body. This tries the four quarter turns about the vertical and keeps the one
whose silhouette seen from the front matches the picture's best (overlap of the two masks, each scaled to fit the
same square; a mirrored side view loses, because the head and tail swap sides).
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, pic, out = (os.path.abspath(a) for a in argv[:3])
N = 64  # mask size: enough to tell a head from a tail


def fit(mask):
    """The mask's content scaled (aspect kept) and centred in an N x N square."""
    ys, xs = np.nonzero(mask)
    crop = mask[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = crop.shape
    s = (N - 2) / max(h, w)
    out = np.zeros((N, N), bool)
    yy, xx = np.mgrid[0:N, 0:N]
    oy, ox = (N - h * s) / 2, (N - w * s) / 2
    iy, ix = ((yy - oy) / s).astype(int), ((xx - ox) / s).astype(int)
    inside = (iy >= 0) & (iy < h) & (ix >= 0) & (ix < w)
    out[inside] = crop[iy[inside], ix[inside]]
    return out


# the picture's mask: everything unlike its border colour (the backgrounds are plain)
img = bpy.data.images.load(pic)
w, h = img.size
px = np.empty(w * h * 4, np.float32)
img.pixels.foreach_get(px)
px = px.reshape(h, w, 4)[::-1, :, :3]  # top row first, like the picture
border = np.median(np.concatenate([px[0], px[-1], px[:, 0], px[:, -1]]), axis=0)
want = fit(np.abs(px - border).sum(-1) > 0.12)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
pts = []
for o in meshes:
    me = o.data
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3) @ np.array(o.matrix_world.to_3x3()).T + np.array(o.matrix_world.translation)
    # triangle centres as well as corners fill the silhouette between sparse vertices
    tri = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", tri)
    pts += [co, tri.reshape(-1, 3) @ np.array(o.matrix_world.to_3x3()).T + np.array(o.matrix_world.translation)]
pts = np.concatenate(pts)

best = None
for quarter in range(4):
    a = quarter * math.pi / 2
    x = pts[:, 0] * math.cos(a) - pts[:, 1] * math.sin(a)  # turned by a about Z, seen from -Y: x right, z up
    z = pts[:, 2]
    span = max(np.ptp(x), np.ptp(z), 1e-6)
    res = 256
    gx = ((x - x.min()) / span * (res - 1)).astype(int)
    gz = ((z.max() - z) / span * (res - 1)).astype(int)
    grid = np.zeros((gz.max() + 1, gx.max() + 1), bool)
    grid[gz, gx] = True
    for _ in range(2):  # close the gaps between splatted points
        g = grid.copy()
        g[1:] |= grid[:-1]; g[:-1] |= grid[1:]; g[:, 1:] |= grid[:, :-1]; g[:, :-1] |= grid[:, 1:]
        grid = g
    got = fit(grid)
    iou = (got & want).sum() / max((got | want).sum(), 1)
    print(f"  quarter turn {quarter}: overlap {iou:.2f}")
    if best is None or iou > best[1]:
        best = (quarter, iou)

quarter, iou = best
turn = Matrix.Rotation(quarter * math.pi / 2, 4, "Z")
for o in bpy.data.objects:
    if o.parent is None:
        o.matrix_world = turn @ o.matrix_world
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True)
assert os.path.exists(out), out
print(f"FRONT {os.path.basename(out)}: turned {quarter * 90} degrees, silhouette overlap {iou:.2f}")
if iou < 0.6:
    print("FRONT WARNING: no turn matches the picture well; look at the model")
