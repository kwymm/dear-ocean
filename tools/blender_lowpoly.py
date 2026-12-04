"""Make an image-to-3D character light enough for phones while keeping its own smooth surface and texture.

    blender -b -P tools/blender_lowpoly.py -- <model.glb> <out.glb> [target_tris=12000] [max_hidden=0.75]

Why not tools/blender_retopo.py for characters: rebuilding the body from voxels and re-baking the colour onto new
quads put lumps, pits and jagged colour edges into char5 that the TRELLIS model itself does not have (2026-12-03).
Here the model keeps its own faces, UVs and texture:
- faces with no way out are deleted (TRELLIS leaves thin layers under the skin; UniRig would weight
  them and they would poke through when the body bends),
- seam copies are merged (glTF splits vertices at UV seams; unmerged, the reduction would open cracks along them),
- the triangles are reduced by edge collapse, which keeps the UVs on each face.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
target = int(argv[2]) if len(argv) > 2 else 12000
# a character is one figure, ~60% inner faces; a pile of props can be ~90% (1024 TRELLIS pebbles, chest, 2026-12-04)
max_hidden = float(argv[3]) if len(argv) > 3 else 0.75

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons))
bm = bmesh.new()
bm.from_mesh(o.data)
bm.transform(o.matrix_world)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bm.faces.ensure_lookup_table()
before = len(bm.faces)

# hidden faces: every ray from them, out of either side, runs into the model (an outer face has a way out; a face
# wound the wrong way still finds it out of its back)
tree = BVHTree.FromBMesh(bm)
size = max(max(v.co[k] for v in bm.verts) - min(v.co[k] for v in bm.verts) for k in range(3))
seen = set()
for f in bm.faces:
    c, n = f.calc_center_median(), f.normal
    if n.length < 0.5:
        continue
    t1 = n.orthogonal().normalized()
    t2 = n.cross(t1)
    dirs = [n] + [(n + (t1 * math.cos(a) + t2 * math.sin(a)) * 1.2).normalized() for a in (0, 1.26, 2.51, 3.77, 5.03)]
    if any(tree.ray_cast(c + s * d * 1e-4 * size, s * d)[0] is None for s in (1, -1) for d in dirs):
        seen.add(f.index)
hidden = [f for f in bm.faces if f.index not in seen]
bmesh.ops.delete(bm, geom=hidden, context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.transform(o.matrix_world.inverted())
bm.to_mesh(o.data)
bm.free()

tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
bpy.context.view_layer.objects.active = o
o.select_set(True)
if target < tris:
    dec = o.modifiers.new("dec", "DECIMATE")
    dec.ratio = target / tris
    bpy.ops.object.modifier_apply(modifier=dec.name)
if o.data.has_custom_normals:  # the imported normals no longer fit the reduced faces
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.shade_smooth()
new = sum(len(p.vertices) - 2 for p in o.data.polygons)
assert len(hidden) < max_hidden * before, f"{len(hidden)} of {before} faces hidden: is the model one figure?"  # TRELLIS: a thin double shell, ~60% inner
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True)
print(f"LOWPOLY {out}: {before} faces, {len(hidden)} hidden deleted, {tris} -> {new} tris")
