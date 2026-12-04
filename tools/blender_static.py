"""Make a static image-to-3D model game-ready: one cleaned mesh, fewer faces, FBX + its texture PNGs.

    blender -b -P tools/blender_static.py -- <model.glb> <out.fbx> <target_tris> [yaw_degrees]
        [lods=<tris>,<tris>] [bake=normal,ao] [basecolor=<png>] [colorfrom=<earlier.fbx>]

For props and tank shells (no rig). Joins the parts, optionally turns the model about the vertical,
decimates to target_tris (LOD0), smooths by angle so block edges stay crisp, and writes beside the FBX (Unity does
not hook up embedded FBX textures):
  <out>_basecolor.png   the colour (basecolor=: keep this PNG instead, e.g. a recoloured texture on the same UVs)
  <out>_metallic.png    URP metallic (R) and smoothness (A) from the model's metallicRoughness (tools/blender_pbr.py)
  <out>_normal.png, <out>_occlusion.png   with bake=: baked from the full model onto LOD0
colorfrom= bakes the colour of an earlier, approved version (its FBX and _basecolor.png) onto the new UVs.
lods= adds reduced copies (<out>_LOD1, _LOD2, ...): Unity groups them into a LOD group by name.
Prints the model's size (x = width, y = depth, z = height in Blender) for fitting it in the game.
"""
import math
import os
import shutil
import sys

import bpy
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_pbr  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
src, out, target_tris = os.path.abspath(argv[0]), os.path.abspath(argv[1]), int(argv[2])
opts = dict(a.split("=", 1) for a in argv[3:] if "=" in a)
plain = [a for a in argv[3:] if "=" not in a]
yaw = math.radians(float(plain[0])) if plain else 0.0  # turn a model that came out sideways
lod_counts = [int(n) for n in opts["lods"].split(",")] if "lods" in opts else []
bakes = tuple(opts["bake"].split(",")) if "bake" in opts else ()

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.type != "MESH" or o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
parts = list(bpy.data.objects)
bpy.ops.object.select_all(action="SELECT")
bpy.context.view_layer.objects.active = parts[0]
if len(parts) > 1:
    bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active
mesh.name = os.path.splitext(os.path.basename(out))[0]
mesh.matrix_world = Matrix.Rotation(yaw, 4, "Z") @ mesh.matrix_world  # glTF objects rotate by quaternion: go through the matrix
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

# Do not weld vertices: the image-to-3D mesh is split along its UV seams, and decimating a welded copy
# collapses it into shards (seen on the side table). Same reason the pieces are not separated by loose parts.
tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
high = None
if bakes:  # the full model, the source of the baked detail
    high = mesh.copy()
    high.data = mesh.data.copy()
    for col in mesh.users_collection:
        col.objects.link(high)
if target_tris < tris:
    dec = mesh.modifiers.new("decimate", "DECIMATE")
    dec.ratio = target_tris / tris
    bpy.ops.object.modifier_apply(modifier=dec.name)
# a normal map baked by tools/blender_retopo.py matches the smooth normals it was baked on: keep them
if not any(n.type == "NORMAL_MAP" for m in mesh.data.materials if m and m.node_tree for n in m.node_tree.nodes):
    bpy.ops.object.shade_smooth_by_angle(angle=0.7)
new_tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)

os.makedirs(os.path.dirname(out), exist_ok=True)
stem = os.path.splitext(os.path.basename(out))[0]
folder = os.path.dirname(out)
saved = []
for mat in mesh.data.materials:
    for link in mat.node_tree.links:
        # base colour, and the normal map tools/blender_retopo.py bakes (Unity reads <id>_normal.png as one)
        kind = "basecolor" if link.to_socket.name == "Base Color" else "normal" if link.to_node.type == "NORMAL_MAP" else None
        if kind and link.from_node.type == "TEX_IMAGE" and link.from_node.image:
            img = link.from_node.image
            img.filepath_raw = os.path.join(folder, f"{stem}_{kind}.png")  # the FBX names the texture by this file
            img.file_format = "PNG"
            if kind == "basecolor" and "basecolor" in opts:
                given = os.path.abspath(opts["basecolor"])
                if os.path.normcase(given) != os.path.normcase(img.filepath_raw):
                    shutil.copyfile(given, img.filepath_raw)
            else:
                img.save()
            saved.append(os.path.basename(img.filepath_raw))
if "colorfrom" in opts:  # keep the colours of an approved earlier version (see tools/blender_pbr.py)
    blender_pbr.transfer_color(mesh, os.path.abspath(opts["colorfrom"]), os.path.join(folder, f"{stem}_basecolor.png"))
mr = blender_pbr.metallic_source(mesh)
if mr:
    name, stats = blender_pbr.save_metallic(mr, os.path.join(folder, f"{stem}_metallic.png"))
    saved.append(name)
    print(f"METALLIC {stem}: {stats}")
if high:
    saved += blender_pbr.bake(mesh, high, folder, stem, kinds=bakes)
    bpy.data.objects.remove(high)
parts = blender_pbr.make_lods(mesh, lod_counts, stem) if lod_counts else [mesh]
bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = mesh
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_ALL", path_mode="STRIP", embed_textures=False)
d = mesh.dimensions

# A frame's opening, as fractions of the model's bounds, so the game can fit its glass and water into it:
# shoot rays front to back on a grid and grow the see-through region around the middle
from mathutils import Vector
from mathutils.bvhtree import BVHTree
lo = Vector([min(v.co[i] for v in mesh.data.vertices) for i in range(3)])
hi = Vector([max(v.co[i] for v in mesh.data.vertices) for i in range(3)])
tree = BVHTree.FromObject(mesh, bpy.context.evaluated_depsgraph_get())
n = 80
see = [[tree.ray_cast(Vector((lo.x + (i + 0.5) / n * d.x, lo.y - 1, lo.z + (j + 0.5) / n * d.z)), Vector((0, 1, 0)))[0] is None
        for j in range(n)] for i in range(n)]
seed = min(((i, j) for i in range(n) for j in range(n) if see[i][j] and 0 < i < n - 1 and 0 < j < n - 1),
           key=lambda c: (c[0] - n / 2) ** 2 + (c[1] - n / 2) ** 2, default=None)
region, todo = set(), [seed] if seed else []
while todo:
    i, j = todo.pop()
    if (i, j) in region or not (0 <= i < n and 0 <= j < n) or not see[i][j]:
        continue
    region.add((i, j))
    todo += [(i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)]
if region and not any(i in (0, n - 1) or j in (0, n - 1) for i, j in region):  # enclosed: a real opening
    xs, zs = [c[0] for c in region], [c[1] for c in region]
    print(f"OPENING x {min(xs) / n:.3f}-{(max(xs) + 1) / n:.3f} z {min(zs) / n:.3f}-{(max(zs) + 1) / n:.3f}")
print(f"STATIC {out}: tris {tris} -> {new_tris}, size w {d.x:.3f} d {d.y:.3f} h {d.z:.3f}, textures {saved}")
