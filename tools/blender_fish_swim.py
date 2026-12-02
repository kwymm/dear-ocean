"""Swim clips for a rigged fish, made from sine waves instead of an AI motion model: no licence question
(UniMate's weights are non-commercial), loops exactly, and runs in seconds.

    blender -b -P tools/blender_fish_swim.py -- <rigged.glb> <out_dir> [updown]

Writes <out_dir>/swim.glb (Swim_Normal) and <out_dir>/hover.glb (Swim_Idle). Feed them to
tools/blender_finalize.py as  swim=<out_dir>/swim.glb:loop hover=<out_dir>/hover.glb:loop.
- The spine is the longest bone chain from the root (UniRig's bone_0 ... bone_N for a fish). It bends in a
  travelling wave that grows toward the tail; the head turns a little the other way, so it stays calm.
- updown: the tail beats up and down (whales, dolphins) instead of side to side (fish, sharks).
- Clips are in place: the game's CreatureMotion moves and turns the fish.
"""
import math
import os
import sys

import bpy
from mathutils import Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_dir = os.path.abspath(argv[0]), os.path.abspath(argv[1])
updown = "updown" in argv[2:]
FPS = 30
WAVES = 0.75  # body wavelengths along the spine: 1 is an eel, 0.5 a stiff tuna
# name: seconds, tail beats per clip, bend per spine bone at the tail (degrees), bob (share of body length)
CLIPS = {"swim": (2.0, 2, 12.0, 0.0), "hover": (4.0, 2, 4.0, 0.012)}

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.context.scene.render.fps = FPS


def depth(b):
    return 1 + max((depth(c) for c in b.children), default=0)


chain = [next(b for b in arm.data.bones if b.parent is None)]
while chain[-1].children:
    chain.append(max(chain[-1].children, key=depth))
assert len(chain) >= 3, f"no spine: the longest chain has {len(chain)} bones"

W = arm.matrix_world
head, tail = W @ chain[0].head_local, W @ chain[-1].tail_local
length = (tail - head).length
along = (tail - head).normalized()  # toward the tail
up = Vector((0, 0, 1))
bend = along.cross(up).normalized() if updown else up  # the axis the spine bends about, in world space


def local(bone, v):
    """A world-space direction in the bone's rest frame (what pose rotations and locations are in)."""
    return ((W.to_3x3() @ bone.matrix_local.to_3x3()).inverted() @ v)


def make(name, seconds, beats, degrees, bob):
    frames = int(round(seconds * FPS))
    for b in chain:
        arm.pose.bones[b.name].rotation_mode = "QUATERNION"
    for f in range(frames + 1):  # the last frame repeats the first, so the loop is seamless
        phase = 2 * math.pi * beats * f / frames
        for i, b in enumerate(chain):
            s = ((W @ b.head_local) - head).dot(along) / length
            if i == 0:
                angle = -0.3 * degrees * math.sin(phase)  # the head counter-turns a little
            else:
                angle = degrees * (0.3 + 0.7 * s) * math.sin(phase - 2 * math.pi * WAVES * s)
            pb = arm.pose.bones[b.name]
            pb.rotation_quaternion = Quaternion(local(b, bend).normalized(), math.radians(angle))
            pb.keyframe_insert("rotation_quaternion", frame=f + 1)
        root = arm.pose.bones[chain[0].name]
        root.location = local(chain[0], up * bob * length * math.sin(2 * math.pi * f / frames))
        root.keyframe_insert("location", frame=f + 1)
    act = arm.animation_data.action
    act.name = name
    bpy.ops.object.select_all(action="SELECT")
    path = os.path.join(out_dir, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_animations=True)
    print(f"SWIM {path}: {frames} frames @{FPS}fps, {beats} beats, tail bend {degrees} deg/bone, spine {len(chain)} bones")
    arm.animation_data.action = None
    bpy.data.actions.remove(act)
    for pb in arm.pose.bones:
        pb.rotation_quaternion, pb.location = Quaternion(), Vector()


os.makedirs(out_dir, exist_ok=True)
for name, spec in CLIPS.items():
    make(name, *spec)
