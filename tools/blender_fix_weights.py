"""Even out skin weights of an AI-generated, rigged mesh so overlapping layers move together.

    blender -b -P tools/blender_fix_weights.py -- <in.glb> <out.glb> [smooth_repeat]

TRELLIS meshes often hold a second surface under clothing. UniRig weights the layers slightly differently,
so the inner one pokes through when the body bends. Weights are moved onto a single-shell voxel proxy,
smoothed there, and copied back to every vertex by proximity, so coincident layers get the same weights.
"""
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = os.path.abspath(argv[0]), os.path.abspath(argv[1])
repeat = int(argv[2]) if len(argv) > 2 else 4

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):  # unskinned helper UniRig leaves behind
        bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
ctx = bpy.context


def select_only(*objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    ctx.view_layer.objects.active = objs[0]


def transfer_weights(source, target):
    mod = target.modifiers.new("wt", "DATA_TRANSFER")
    mod.object = source
    mod.use_vert_data = True
    mod.data_types_verts = {"VGROUP_WEIGHTS"}
    mod.vert_mapping = "POLYINTERP_NEAREST"
    mod.layers_vgroup_select_src = "ALL"
    mod.layers_vgroup_select_dst = "NAME"
    select_only(target)
    bpy.ops.object.datalayout_transfer(modifier=mod.name)  # create matching groups on the target
    bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
    bpy.ops.object.modifier_apply(modifier=mod.name)


# evaluate in rest pose so proxy and mesh line up
if arm.animation_data:
    arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.matrix_basis.identity()
ctx.view_layer.update()

# single-shell proxy without the armature deformation
proxy = mesh.copy()
proxy.data = mesh.data.copy()
proxy.name = "weight_proxy"
ctx.scene.collection.objects.link(proxy)
for m in list(proxy.modifiers):
    proxy.modifiers.remove(m)
proxy.vertex_groups.clear()
size = max(mesh.dimensions)
remesh = proxy.modifiers.new("remesh", "REMESH")
remesh.mode = "VOXEL"
remesh.voxel_size = size / 90
select_only(proxy)
bpy.ops.object.modifier_apply(modifier=remesh.name)

transfer_weights(mesh, proxy)
select_only(proxy)
bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.5, repeat=repeat)
bpy.ops.object.mode_set(mode="OBJECT")

old_groups = [g.name for g in mesh.vertex_groups]
mesh.vertex_groups.clear()
transfer_weights(proxy, mesh)
select_only(mesh)
bpy.ops.object.vertex_group_normalize_all(lock_active=False)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)  # Unity skins with 4 bones per vertex
bpy.ops.object.vertex_group_normalize_all(lock_active=False)
bpy.data.objects.remove(proxy)

weighted = sum(1 for v in mesh.data.vertices if v.groups)
missing = set(old_groups) - {g.name for g in mesh.vertex_groups}
select_only(mesh, arm)
bpy.ops.export_scene.gltf(filepath=out, use_selection=True, export_animations=False)
print(f"WEIGHTS {out}: {weighted}/{len(mesh.data.vertices)} vertices weighted, groups {len(mesh.vertex_groups)} (lost: {sorted(missing) or 'none'})")
