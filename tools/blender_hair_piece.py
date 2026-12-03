"""Cut a hairstyle out of an image-to-3D model of the base body wearing it, and fit it onto the base body.

    blender -b -P tools/blender_hair_piece.py -- <base_rigged.glb> <with_hair.glb> <out.glb> [target_tris]

base_rigged.glb  the base body after UniRig: the hair is placed in its space, so blender_finalize.py can join it
with_hair.glb    TRELLIS model of the base image edited to wear the hairstyle (same body, pose and framing)

- Alignment: both models show the same body, so the parts that are not hair are matched. The hand-to-hand span gives
  the scale, the soles and the body's centre the position, then a few ICP steps on the body below the head.
- Hair: faces whose texture colour is a brown (warm hue, some saturation, not light), in the piece connected to the top
  of the model (eyes, brows and mouth are small islands of brown on the face and drop out), minus anything inside the
  base body. Skin, blush and nose are too light, innerwear and socks too grey.
- The open shell is lifted onto the cap, thickened inward, rebuilt from voxels into one smooth solid, softened and
  reduced to target_tris (default 3000). It gets one material,
  "Hair", in the cut's median colour: flat colour, the game gives it a soft gloss (look 2, ModelImportSettings).
"""
import math
import os
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
base_path, hair_path, out = (os.path.abspath(a) for a in argv[:3])
target = int(argv[3]) if len(argv) > 3 else 3000

bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)  # glTF splits vertices at UV seams: rejoin them
    meshes = [o for o in bpy.data.objects if o not in before and o.type == "MESH" and not o.name.startswith("Icosphere")]
    return max(meshes, key=lambda o: len(o.data.polygons))


def world_verts(o):
    co = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("co", co)
    m = np.array(o.matrix_world)
    return co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]


def face_colours(o):
    """Texture colour at each face's UV centre (TRELLIS: one image on Base Color)."""
    mat = o.data.materials[0]
    img = next(l.from_node.image for l in mat.node_tree.links
               if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE")
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[..., :3]
    uv = o.data.uv_layers.active.data
    out = np.zeros((len(o.data.polygons), 3), np.float32)
    for p in o.data.polygons:
        u = sum((uv[i].uv for i in p.loop_indices), Vector((0, 0))) / p.loop_total
        out[p.index] = px[min(h - 1, max(0, int(u.y * h))), min(w - 1, max(0, int(u.x * w)))]
    return out


def hair_faces(o, verts):
    """Brown faces: hair, hair cap, and the small brown features of the face."""
    col = face_colours(o)
    hi, lo = col.max(1), col.min(1)
    sat = (hi - lo) / np.maximum(hi, 1e-4)
    warm = (col[:, 0] >= col[:, 1]) & (col[:, 1] >= col[:, 2] - 0.02)  # red >= green >= blue: orange to brown
    return warm & (sat > 0.3) & (hi < 0.85), col


base = load(base_path)
hair = load(hair_path)
bv, hv = world_verts(base), world_verts(hair)
base_hair, _ = hair_faces(base, bv)
is_hair, colours = hair_faces(hair, hv)


def body_verts(o, verts, hair_mask):
    keep = np.ones(len(verts), bool)
    for p in o.data.polygons:
        if hair_mask[p.index]:
            keep[list(p.vertices)] = False
    return verts[keep]


bb, hb = body_verts(base, bv, base_hair), body_verts(hair, hv, is_hair)
scale = np.ptp(bb[:, 0]) / np.ptp(hb[:, 0])  # hand to hand


def anchor(v):
    low = v[v[:, 2] < v[:, 2].min() + 0.4 * np.ptp(v[:, 2])]  # legs and lower torso: never under hair
    return np.array([(v[:, 0].min() + v[:, 0].max()) / 2, low[:, 1].mean(), v[:, 2].min()])


move = anchor(bb) - anchor(hb) * scale
fit = Matrix.Translation(Vector(move)) @ Matrix.Scale(scale, 4)
# ICP on the body below the head: translation only, the scale is already set by the span
tree = BVHTree.FromPolygons([tuple(v) for v in bv], [tuple(p.vertices) for p in base.data.polygons])
probe = hb[hb[:, 2] < hb[:, 2].min() + 0.5 * np.ptp(hb[:, 2])]
probe = probe[:: max(1, len(probe) // 2000)]
for _ in range(15):
    pts = [fit @ Vector(p) for p in probe]
    near = [tree.find_nearest(p)[0] for p in pts]
    shift = sum((n - p for n, p in zip(near, pts) if n), Vector()) / len(pts)
    fit = Matrix.Translation(shift) @ fit
hair.matrix_world = fit @ hair.matrix_world
print(f"FIT scale {scale:.4f}, last ICP step {shift.length:.5f}")

# cut: hair-coloured faces connected to the top, outside the base body
bm = bmesh.new()
bm.from_mesh(hair.data)
bm.transform(hair.matrix_world)
bm.faces.ensure_lookup_table()
# below the hair cap only hair that stands off the body counts (a brownish smudge on the model's back does not)
base_centres = np.array([bv[list(p.vertices)].mean(0) for p in base.data.polygons])
cap_low = np.percentile(base_centres[base_hair][:, 2], 2)
height = np.ptp(bv[:, 2])
# the rig's mesh may come back with its faces wound inward: read the outward side off the top of the head
top = Vector(bv[bv[:, 2].argmax()])
outward = 1 if tree.find_nearest(top + Vector((0, 0, 0.01)))[1].z > 0 else -1
inside = set()
for f in bm.faces:
    if is_hair[f.index]:
        c = f.calc_center_median()
        loc, nrm, _, _ = tree.find_nearest(c)
        # hair just under the cap stays (it is lifted over it below); deeper faces are the hair model's own skull
        if loc is not None and ((c - loc).dot(nrm) * outward < -0.02 * height or (c.z < cap_low and (c - loc).length < 0.015 * height)):
            inside.add(f.index)
seed = max((f for f in bm.faces if is_hair[f.index]), key=lambda f: f.calc_center_median().z)
keep, stack = {seed.index}, [seed]
while stack:  # flood the hair colour from the top
    for e in stack.pop().edges:
        for g in e.link_faces:
            if g.index not in keep and is_hair[g.index] and g.index not in inside:
                keep.add(g.index)
                stack.append(g)
median = np.median(colours[sorted(keep)], axis=0)
print(f"CUT hair-coloured {int(is_hair.sum())} of {len(is_hair)}, inside or on the body {len(inside)}, connected to the top {len(keep)}")
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
piece = bpy.data.objects.new("Hair", bpy.data.meshes.new("Hair"))
bm.to_mesh(piece.data)
bm.free()
bpy.context.scene.collection.objects.link(piece)
for o in list(bpy.data.objects):
    if o is not piece:
        bpy.data.objects.remove(o)
cut_faces = len(piece.data.polygons)

bpy.context.view_layer.objects.active = piece
piece.select_set(True)
LIFT = 0.006  # of the height: the hair sits on the cap instead of dipping under it in patches
bm = bmesh.new()
bm.from_mesh(piece.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
# small holes in the cut (a dropped face or two) would stay as dents in the solid
bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=24)
bm.normal_update()
for v in bm.verts:
    loc, nrm, _, _ = tree.find_nearest(v.co)
    under = max(0.0, -(v.co - loc).dot(nrm) * outward) if loc is not None and v.co.z >= cap_low else 0.0
    v.co += v.normal * (LIFT * height + under)
bm.to_mesh(piece.data)
bm.free()
# one solid, smooth volume: thicken the open shell, rebuild it from voxels (fuses layers, fills small gaps, melts
# TRELLIS's creases), then soften what is left
sol = piece.modifiers.new("close", "SOLIDIFY")
sol.thickness, sol.offset = 0.015 * height, -1  # inward: the outer surface stays where TRELLIS put it
bpy.ops.object.modifier_apply(modifier=sol.name)
rem = piece.modifiers.new("solid", "REMESH")
rem.mode, rem.voxel_size = "VOXEL", 0.005 * height
bpy.ops.object.modifier_apply(modifier=rem.name)
smooth = piece.modifiers.new("soften", "SMOOTH")
smooth.factor, smooth.iterations = 0.5, 10
bpy.ops.object.modifier_apply(modifier=smooth.name)
tris = sum(len(p.vertices) - 2 for p in piece.data.polygons)
if target < tris:
    dec = piece.modifiers.new("dec", "DECIMATE")
    dec.ratio = target / tris
    bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.object.shade_smooth()
piece.data.uv_layers.new(name="UVMap")  # the body's UVs carry over on join; keep one layer on both

mat = bpy.data.materials.new("Hair")
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
linear = np.where(median <= 0.04045, median / 12.92, ((median + 0.055) / 1.055) ** 2.4)  # texels are sRGB, the input is linear
bsdf.inputs["Base Color"].default_value = (*linear, 1)
bsdf.inputs["Roughness"].default_value = 0.55
piece.data.materials.append(mat)

top_gap = (bv[:, 2].max() - max(v.co.z for v in piece.data.vertices)) / height
assert cut_faces > 200, f"only {cut_faces} hair faces: check the hair colour (NEAR) or the alignment"
assert top_gap < 0.02, f"the hair top sits {top_gap:.1%} below the base head's top: the cap would show"
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True)
print(f"HAIR {out}: cut {cut_faces} faces ({len(inside)} inside or on the body dropped), "
      f"{sum(len(p.vertices) - 2 for p in piece.data.polygons)} tris, colour {tuple(round(float(c), 3) for c in median)}")
