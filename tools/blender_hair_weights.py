"""Make a rigged character's hair follow only the head and neck, never the shoulders or arms.
    blender -b -P tools/blender_hair_weights.py -- <rigged.glb> <out.glb> [min_height=0.45]

UniRig gives the bottom of a bob some shoulder and upper-arm weight. The rest pose has the arms out, so it looks fine
there, but once the walk lowers the arms they drag the hair's lower edge into two dents (char5_girl_v1: dark marks on
the back of the hair, the view the camera shows all game). A vertex is hair when every face around it has the hair's
colour (the median colour of the top of the head); its weight on bones outside the head's own chain (head, neck,
spine, ...) is moved to the head's parent, the neck.
"""
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
min_h = float(argv[2]) if len(argv) > 2 else 0.45

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons))
arm = next(x for x in bpy.data.objects if x.type == "ARMATURE")
mw = o.matrix_world
P = np.array([(mw @ v.co)[:] for v in o.data.vertices])
z0, z1 = P[:, 2].min(), P[:, 2].max()
H = (P[:, 2] - z0) / (z1 - z0)

mat = o.data.materials[0]
tex = next(l.from_node for l in mat.node_tree.links if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE").image
tw, th = tex.size
T = np.empty(tw * th * 4, np.float32)
tex.pixels.foreach_get(T)
T = T.reshape(th, tw, 4)[..., :3]
uv = o.data.uv_layers.active.data
F = []
for p in o.data.polygons:
    u = sum(uv[i].uv.x for i in p.loop_indices) / p.loop_total
    v = sum(uv[i].uv.y for i in p.loop_indices) / p.loop_total
    F.append(T[min(th - 1, int(v * th)), min(tw - 1, int(u * tw))])
F = np.array(F)
top = [p.index for p in o.data.polygons if H[list(p.vertices)].mean() > 0.9]
hair = np.median(F[top], axis=0)
near = np.abs(F - hair).sum(1) < 0.15
is_hair = np.ones(len(P), bool)
for p in o.data.polygons:
    if not near[p.index]:
        is_hair[list(p.vertices)] = False
is_hair &= H >= min_h

names = {g.index: g.name for g in o.vertex_groups}
head_name = max(names.values(), key=lambda n: sum(g.weight for v in o.data.vertices if H[v.index] > 0.9 for g in v.groups if names[g.group] == n))
chain, b = set(), arm.data.bones[head_name]
while b:
    chain.add(b.name)
    b = b.parent
neck = o.vertex_groups[arm.data.bones[head_name].parent.name]
moved = 0
for v in o.data.vertices:
    if not is_hair[v.index]:
        continue
    off = [(names[g.group], g.weight) for g in v.groups if names[g.group] not in chain]
    for name, w in off:
        o.vertex_groups[name].remove([v.index])
        neck.add([v.index], w, "ADD")
    moved += bool(off)
assert int(is_hair.sum()) > 100, "no hair found: is the top of the model hair?"
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB")
print(f"HAIRWEIGHTS {out}: {int(is_hair.sum())} hair vertices, {moved} taken off shoulders/arms, kept {sorted(chain)}")
