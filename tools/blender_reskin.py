"""Put a new mesh of the same character on an existing rig: same bones, weights copied from the old mesh.

    blender -b -P tools/blender_reskin.py -- <rigged.glb> <new_mesh.glb> <out.glb>

The motions, sockets and annotation made for the rig keep working (they name the same bones). Used when the
character's surface is rebuilt (tools/blender_lowpoly.py) after rigging. Both meshes must come from the same
model, in the same place: the old one is only the source of the weights.
"""
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
rigged, new_path, out = argv[:3]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=rigged)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):  # unskinned helper UniRig leaves behind
        bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
old = next(o for o in bpy.data.objects if o.type == "MESH")
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=new_path)
new = next(o for o in set(bpy.data.objects) - before if o.type == "MESH")


def bounds(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return Vector([min(p[k] for p in pts) for k in range(3)]), Vector([max(p[k] for p in pts) for k in range(3)])


(a0, a1), (b0, b1) = bounds(old), bounds(new)
off = max((a0 - b0).length, (a1 - b1).length) / (a1 - a0).length
assert off < 0.03, f"the meshes are {off:.0%} of the height apart: not the same model in the same place?"

for g in old.vertex_groups:
    new.vertex_groups.new(name=g.name)
bpy.context.view_layer.objects.active = new
dt = new.modifiers.new("weights", "DATA_TRANSFER")
dt.object = old
dt.use_object_transform = True
dt.use_vert_data = True
dt.data_types_verts = {"VGROUP_WEIGHTS"}
dt.vert_mapping = "POLYINTERP_NEAREST"
dt.layers_vgroup_select_src = "ALL"
dt.layers_vgroup_select_dst = "NAME"
bpy.ops.object.modifier_apply(modifier=dt.name)

mw = new.matrix_world.copy()
bpy.data.objects.remove(old)
new.parent = arm
new.matrix_world = mw
mod = new.modifiers.new("Armature", "ARMATURE")
mod.object = arm
unweighted = sum(1 for v in new.data.vertices if not any(g.weight > 0 for g in v.groups))
assert unweighted == 0, f"{unweighted} vertices got no weight"
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB")
print(f"RESKIN {out}: {len(new.data.vertices)} vertices on {len(arm.data.bones)} bones, {len(new.vertex_groups)} groups")
