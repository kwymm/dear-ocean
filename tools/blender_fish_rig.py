"""Spine rig for a fish made by image-to-3D, without UniRig: one straight chain of bones from the head to the tail
and smooth weights along it. Quicker and steadier than UniRig for fish, whose fins never move on their own here.
    blender -b -P tools/blender_fish_rig.py -- <model.glb> <out_rigged.glb> [bones]
The fish must be drawn side-on facing left (docs/ART_BIBLE.md), so the model's head is at -X. It is turned to face
Blender's front (-Y, which the FBX export makes Unity's +Z, where CreatureMotion points a swimmer), like the
clownfish. Then feed the result to tools/blender_fish_swim.py and tools/blender_finalize.py.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = os.path.abspath(argv[0]), os.path.abspath(argv[1])
n = int(argv[2]) if len(argv) > 2 else 7  # the clownfish's UniRig spine had 7

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith("Icosphere")]
for o in list(bpy.data.objects):
    if o not in meshes:
        bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = meshes[0]
for o in meshes:
    o.select_set(True)
if len(meshes) > 1:
    bpy.ops.object.join()
fish = bpy.context.view_layer.objects.active
fish.parent = None
fish.matrix_world = Matrix.Rotation(math.radians(90), 4, "Z") @ fish.matrix_world  # head -X -> -Y
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

vs = [v.co.copy() for v in fish.data.vertices]
y0, y1 = min(v.y for v in vs), max(v.y for v in vs)
length = y1 - y0


def centre(y):
    """Middle of the body's cross-section at y (x and z), so the spine runs through the body, not its bounding box."""
    near = [v for v in vs if abs(v.y - y) < length / (2 * n)] or vs
    return Vector((sum(v.x for v in near) / len(near), y, sum(v.z for v in near) / len(near)))


arm_data = bpy.data.armatures.new("Armature")
arm = bpy.data.objects.new("Armature", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
joints = [centre(y0 + length * i / n) for i in range(n + 1)]
joints[0].y, joints[-1].y = y0, y1
prev = None
for i in range(n):
    b = arm_data.edit_bones.new(f"bone_{i}")
    b.head, b.tail = joints[i], joints[i + 1]
    if prev:
        b.parent, b.use_connect = prev, True
    prev = b
bpy.ops.object.mode_set(mode="OBJECT")

# each vertex follows the two bones nearest along the body, blended linearly (no stiff steps between segments)
groups = [fish.vertex_groups.new(name=f"bone_{i}") for i in range(n)]
for v in fish.data.vertices:
    s = min(max((v.co.y - y0) / length * n - 0.5, 0), n - 1)
    i = min(int(s), n - 2)
    f = s - i
    groups[i].add([v.index], 1 - f, "REPLACE")
    groups[i + 1].add([v.index], f, "REPLACE")
fish.parent = arm
fish.modifiers.new("Armature", "ARMATURE").object = arm

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_skins=True, export_animations=False)
assert os.path.exists(out), out
print(f"FISHRIG {out}: {n} bones, length {length:.3f}, {len(vs)} vertices")
