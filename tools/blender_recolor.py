"""Put the concept image's own colours back on a TRELLIS model.

    blender -b -P tools/blender_recolor.py -- <model.glb> <image.png> <out.glb> [k=16]

TRELLIS de-lights the image when it bakes the texture, and can shift the colours a long way: on base_body_v1 the
peach skin came out orange and the brown hair cap near black, on every seed. The image is the design, so its colours win.
- Parts seen from the front take the image's pixels: a front projection, baked into the model's own UVs. The image
  must be the front view the model was made from, with the background transparent (or plain). Only faces turned
  toward the front take it (fading out from 0.6 to 0.3), and not near an outline or a step in depth seen from the
  front: the picture's edges never match the model's exactly, and put skin-coloured specks on hair and shoes (char5).
- Everywhere else the texture keeps its own light and shade and only its colours move: each k-means colour of the
  texture is matched to the image colour it shows at the front, and every texel is shifted by its nearby colours'
  moves, weighted by closeness. (Replacing each texel by its cluster's colour, as before, broke smooth shading
  into blotches.)
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src, image_path, out = (os.path.abspath(a) for a in argv[:3])
K = int(next((a[2:] for a in argv[3:] if a.startswith("k=")), 16))  # more clusters keep close colours apart (cream cardigan vs skin)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons))
mat = o.data.materials[0]
tex_node = next(l.from_node for l in mat.node_tree.links
                if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE")
tex = tex_node.image
tw, th = tex.size
T = np.empty(tw * th * 4, np.float32)
tex.pixels.foreach_get(T)
T = T.reshape(th, tw, 4)[..., :3].copy()

ref = bpy.data.images.load(image_path)
iw, ih = ref.size
R = np.empty(iw * ih * 4, np.float32)
ref.pixels.foreach_get(R)
R = R.reshape(ih, iw, 4)  # row 0 is the bottom of the picture
alpha = R[..., 3] if R[..., 3].min() < 0.5 else (np.abs(R[..., :3] - R[0, 0, :3]).sum(-1) > 0.06).astype(np.float32)
solid = alpha > 0.5
for _ in range(max(2, ih // 120)):  # shrink the silhouette: the outline's pixels are not used
    solid = solid & np.roll(solid, 1, 0) & np.roll(solid, -1, 0) & np.roll(solid, 1, 1) & np.roll(solid, -1, 1)
rows = np.where((alpha > 0.5).sum(1) > 4)[0]  # a few stray pixels do not move the frame
cols = np.where((alpha > 0.5).sum(0) > 4)[0]
r0, r1, c0, c1 = rows[0], rows[-1], cols[0], cols[-1]

# model -> picture: the front view is orthographic, front is -Y, so x and z map onto the silhouette's box
mw = o.matrix_world
verts = np.array([tuple(mw @ v.co) for v in o.data.vertices])
x0, x1 = verts[:, 0].min(), verts[:, 0].max()
z0, z1 = verts[:, 2].min(), verts[:, 2].max()


def to_pixel(p):
    return (c0 + (p[0] - x0) / (x1 - x0) * (c1 - c0), r0 + (p[2] - z0) / (z1 - z0) * (r1 - r0))


tree = BVHTree.FromPolygons([tuple(v) for v in verts], [tuple(p.vertices) for p in o.data.polygons])
uv = o.data.uv_layers.active.data
n = len(o.data.polygons)
weight = np.zeros(n, np.float32)
face_tex = np.zeros((n, 3), np.float32)
face_img = np.full((n, 3), np.nan, np.float32)
for p in o.data.polygons:
    u = sum((uv[i].uv for i in p.loop_indices), Vector((0, 0))) / p.loop_total
    face_tex[p.index] = T[min(th - 1, int(u.y * th)), min(tw - 1, int(u.x * tw))]
    c = mw @ p.center
    nrm = (mw.to_3x3() @ p.normal).normalized()
    facing = abs(nrm.y)  # TRELLIS winds some outer faces backwards (char5_boy_v2 seed 1: half of those seen around the eyes, 2026-12-04);
    # a true back face is never the first thing hit from the front, which the ray below checks
    if facing < 0.3:
        continue
    hit = tree.ray_cast(Vector((c.x, verts[:, 1].min() - 1, c.z)), Vector((0, 1, 0)))
    if hit[2] is None or (hit[0] - c).length > 0.01 * (z1 - z0):  # TRELLIS leaves thin inner layers just under the skin
        continue  # something else is in front of it
    px, py = to_pixel(c)
    px, py = int(round(px)), int(round(py))
    if not solid[py, px]:
        continue
    weight[p.index] = min(1.0, (facing - 0.3) / 0.3)  # full at 0.6, fades toward the sides
    face_img[p.index] = R[py, px, :3]

# k-means of the texture; each cluster takes the median picture colour of its front faces
mask = T.max(-1) > 0.02
cols_t = T[mask]
rng = np.random.default_rng(0)
cen = cols_t[rng.choice(len(cols_t), K, replace=False)]
sample = cols_t[rng.choice(len(cols_t), min(60000, len(cols_t)), replace=False)]
for _ in range(30):
    lab = ((sample[:, None] - cen[None]) ** 2).sum(-1).argmin(1)
    cen = np.array([sample[lab == k].mean(0) if (lab == k).any() else cen[k] for k in range(K)])
face_lab = ((face_tex[:, None] - cen[None]) ** 2).sum(-1).argmin(1)
mapped = cen.copy()
for k in range(K):
    seen = face_img[(face_lab == k) & ~np.isnan(face_img[:, 0])]
    if len(seen) >= 10:
        mapped[k] = np.median(seen, axis=0)
front_share = float((weight > 0).mean())  # before the edges below are taken out
# inner outlines too (the bangs' edge over the forehead, a shoe over the other leg) never match the picture exactly:
# projected across one, skin went onto hair as specks (char5). Faces near a step in depth, seen from the front, keep
# the model's own texture; the eyes and mouth lie on smooth skin and keep the picture.
step = 0.012 * (z1 - z0)
for p in o.data.polygons:
    if weight[p.index] == 0:
        continue
    c = mw @ p.center
    for dx, dz in ((step, 0), (-step, 0), (0, step), (0, -step)):
        hit = tree.ray_cast(Vector((c.x + dx, verts[:, 1].min() - 1, c.z + dz)), Vector((0, 1, 0)))
        if hit[0] is None or abs(hit[0].y - c.y) > 2 * step:
            weight[p.index] = 0
            break
T1 = np.zeros_like(T)
shift = mapped - cen
for s in range(0, len(cols_t), 200000):  # soft: each texel moves with the clusters near its colour
    c = cols_t[s:s + 200000]
    d2 = ((c[:, None] - cen[None]) ** 2).sum(-1)
    wgt = np.exp(-(d2 - d2.min(1, keepdims=True)) / (2 * 0.05 ** 2))
    cols_t[s:s + 200000] = np.clip(c + (wgt @ shift) / wgt.sum(1, keepdims=True), 0, 1)
T1[mask] = cols_t
m = mask.copy()
for _ in range(16):  # fill the gaps between UV islands so mipmaps do not bleed
    acc = np.zeros_like(T1)
    cnt = np.zeros(m.shape, np.float32)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        acc += np.roll(np.roll(T1 * m[..., None], dy, 0), dx, 1)
        cnt += np.roll(np.roll(m, dy, 0), dx, 1)
    grow = (~m) & (cnt > 0)
    T1[grow] = acc[grow] / cnt[grow][:, None]
    m |= grow
base_img = bpy.data.images.new("palette", tw, th)
base_img.pixels.foreach_set(np.concatenate([T1, np.ones((th, tw, 1), np.float32)], -1).ravel())

# bake: palette colours, with the front projection laid over the front faces
front = o.data.uv_layers.new(name="front")
for p in o.data.polygons:
    for i in p.loop_indices:
        q = to_pixel(mw @ o.data.vertices[o.data.loops[i].vertex_index].co)
        front.data[i].uv = (q[0] / iw, q[1] / ih)
attr = o.data.attributes.new("front_w", "FLOAT", "FACE")
attr.data.foreach_set("value", weight)
bake = bpy.data.materials.new("bake")
bake.use_nodes = True
nt = bake.node_tree
nt.nodes.clear()
outn = nt.nodes.new("ShaderNodeOutputMaterial")
em = nt.nodes.new("ShaderNodeEmission")
mix = nt.nodes.new("ShaderNodeMix")
mix.data_type = "RGBA"
pal = nt.nodes.new("ShaderNodeTexImage")
pal.image = base_img
pal_uv = nt.nodes.new("ShaderNodeUVMap")
pal_uv.uv_map = o.data.uv_layers[0].name
pic = nt.nodes.new("ShaderNodeTexImage")
pic.image = ref
pic.extension = "EXTEND"
pic_uv = nt.nodes.new("ShaderNodeUVMap")
pic_uv.uv_map = "front"
w_attr = nt.nodes.new("ShaderNodeAttribute")
w_attr.attribute_name = "front_w"
fac = nt.nodes.new("ShaderNodeMath")
fac.operation = "MULTIPLY"
nt.links.new(pal_uv.outputs[0], pal.inputs["Vector"])
nt.links.new(pic_uv.outputs[0], pic.inputs["Vector"])
nt.links.new(w_attr.outputs["Fac"], fac.inputs[0])
nt.links.new(pic.outputs["Alpha"], fac.inputs[1])
nt.links.new(fac.outputs[0], mix.inputs["Factor"])
nt.links.new(pal.outputs["Color"], mix.inputs[6])  # A colour
nt.links.new(pic.outputs["Color"], mix.inputs[7])  # B colour
nt.links.new(mix.outputs[2], em.inputs["Color"])
nt.links.new(em.outputs[0], outn.inputs[0])
target = nt.nodes.new("ShaderNodeTexImage")
result = bpy.data.images.new("recolored", tw, th)
target.image = result
nt.nodes.active = target
o.data.materials[0] = bake
o.data.uv_layers.active = o.data.uv_layers[0]
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 1
bpy.ops.object.select_all(action="DESELECT")
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.bake(type="EMIT", margin=8)

o.data.materials[0] = mat
tex_node.image = result
o.data.uv_layers.remove(o.data.uv_layers["front"])
o.data.attributes.remove(o.data.attributes["front_w"])
result.pack()
assert front_share > 0.05, f"only {front_share:.0%} of faces seen from the front: is the picture the model's front view?"
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True)
moved = np.abs(mapped - cen).mean()
print(f"RECOLOR {out}: {front_share:.0%} of faces seen in the picture, {float((weight > 0).mean()):.0%} take it, palette shift {moved:.3f}")
