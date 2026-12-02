"""Walk, run and idle clips for a rigged character, made by script in Blender instead of UniMate: commercial-safe
(UniMate's weights are non-commercial), loops exactly, and runs in seconds.

    blender -b -P tools/blender_character_motion.py -- <rigged.glb> <annotation.json> <out_dir>

Writes <out_dir>/walk.glb, run.glb and idle.glb. Feed them to tools/blender_finalize.py as
walk=<out_dir>/walk.glb:loop run=<out_dir>/run.glb:loop idle=<out_dir>/idle.glb:loop.
- Bones are found by the joint labels in annotation.json (`wsl_unimate.sh prep`: rule labels, no UniMate weights).
- Every clip starts from arms hanging down (ARM_DOWN degrees out from straight down), not the model's A-pose.
- walk / run: the legs swing about the side axis, the knee bends while the leg swings forward and the feet stay level.
  Every frame the hips are lowered until the mesh's lowest point is back on the floor, so the shoes never sink
  into it and the body bobs by itself. Arms swing against the legs, the pelvis turns a little, the chest turns back.
  run: quicker and bigger, elbows bent, leaning forward, and a small hop while the legs are apart.
- idle: only the spine, head and arms move (breathing, a slow sway), so the feet stay planted.
- Clips are in place: the game moves and turns the character. Tune the WALK and IDLE tables.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, ann_path, out_dir = (os.path.abspath(a) for a in argv[:3])
FPS = 24  # what the glTF import (and so blender_finalize) runs at: keys then land on whole frames
# degrees; seconds is one full cycle (two steps)
WALK = dict(seconds=0.625, thigh=30.0, knee=55.0, toe=10.0, arm=24.0, elbow=18.0, lean=4.0, turn=7.0, hop=0.0)
RUN = dict(seconds=0.5, thigh=42.0, knee=85.0, toe=12.0, arm=38.0, elbow=70.0, lean=10.0, turn=9.0, hop=0.035)
ARM_DOWN = 14.0  # upper arms hang this far out from straight down (the pose test's "arms down")
IDLE = dict(seconds=4.0, breath=1.8, sway=1.6, nod=1.5, arm=2.5)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.context.scene.render.fps = FPS
W = arm.matrix_world
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))  # glTF characters face -Y

by_label = {}
for j in json.load(open(ann_path, encoding="utf-8"))["joints"]:
    by_label.setdefault(j["label"], []).append(j["raw"])


def bone(label, required=True):
    names = by_label.get(label)
    if not names and required:
        sys.exit(f"annotation has no '{label}' joint")
    return names[0] if names else None


hips = bone("Hips")
spine = by_label.get("Spine", [])  # root to chest
head = bone("Head")
side = {}  # per side: thigh, shin, foot, toe, upper arm, forearm, and which way is outward (+1 = +X)
for s in ("Left", "Right"):
    parts = {k: bone(f"{s} {k}", k not in ("Toe", "Forearm")) for k in ("Thigh", "Shin", "Foot", "Toe", "Upper Arm", "Forearm")}
    parts["out"] = 1.0 if (W @ arm.data.bones[parts["Thigh"]].head_local).x > 0 else -1.0
    side[s] = parts
assert side["Left"]["out"] != side["Right"]["out"], "both thighs are on the same side"


def local(name, v):
    """A world-space direction in the bone's rest frame (what pose rotations and locations are in)."""
    return (W.to_3x3() @ arm.data.bones[name].matrix_local.to_3x3()).inverted() @ v


def turn(pose, name, axis, degrees):
    """Add a rotation about a world axis. About +X, positive tilts an upward bone forward, a downward one back."""
    if name:
        q = Quaternion(local(name, axis).normalized(), math.radians(degrees))
        pose[name] = q @ pose.get(name, Quaternion())


meshes = [o for o in bpy.data.objects if o.type == "MESH"]


def mesh_span():
    """Lowest and highest point of the skinned mesh as posed now (the shoe, not the foot bone, meets the floor)."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    zs = [(o.matrix_world @ v.co).z for o in meshes for v in o.evaluated_get(deps).data.vertices]
    return min(zs), max(zs)


rest_low, top = mesh_span()
height = top - rest_low


def arms_down(pose):
    """Turn each upper arm from the model's A-pose to hang down beside the body."""
    for s in side.values():
        b = arm.data.bones[s["Upper Arm"]]
        rest = ((W @ b.tail_local) - (W @ b.head_local)).normalized()
        want = Vector((s["out"] * math.tan(math.radians(ARM_DOWN)), 0, -1)).normalized()
        axis, angle = rest.rotation_difference(want).to_axis_angle()
        turn(pose, s["Upper Arm"], axis, math.degrees(angle))


def gait_pose(c, t):
    pose = {}
    arms_down(pose)
    p = 2 * math.pi * t
    for s, ph in (("Left", p), ("Right", p + math.pi)):
        d = side[s]
        forward = math.sin(ph)                             # +1: this leg is fully forward
        swing = max(0.0, math.cos(ph + 0.35)) ** 1.5       # bends the knee as the leg passes under the body
        thigh, knee = c["thigh"] * forward, 4.0 + c["knee"] * swing
        turn(pose, d["Thigh"], X, -thigh)
        turn(pose, d["Shin"], X, knee)
        turn(pose, d["Foot"], X, thigh - knee - c["toe"] * swing)  # level, toes up while the foot swings
        arm_fwd = c["arm"] * forward                       # each arm swings with the opposite leg
        other = "Right" if s == "Left" else "Left"
        turn(pose, side[other]["Upper Arm"], X, -arm_fwd)
        turn(pose, side[other]["Forearm"], X, -c["elbow"] * (0.6 + 0.4 * max(0.0, arm_fwd / c["arm"])))
    # the pelvis turns toward the forward leg, the chest turns back so the shoulders stay calm
    yaw = -c["turn"] * math.sin(p) * side["Left"]["out"]
    turn(pose, hips, Z, yaw)
    if spine:
        turn(pose, spine[0], X, c["lean"])
        turn(pose, spine[-1], Z, -1.2 * yaw)
    turn(pose, head, X, -0.6 * c["lean"])
    return pose


def idle_pose(t):
    c, pose = IDLE, {}
    arms_down(pose)
    w = 2 * math.pi * t
    breath = 0.5 - 0.5 * math.cos(2 * w)  # two slow breaths per clip
    if spine:
        turn(pose, spine[0], Y, c["sway"] * math.sin(w))
        turn(pose, spine[-1], X, -c["breath"] * breath)
    turn(pose, head, Y, -0.6 * c["sway"] * math.sin(w - 0.6))
    turn(pose, head, X, c["nod"] * math.sin(w + 1.3))
    for s in side.values():
        turn(pose, s["Upper Arm"], Y, -c["arm"] * breath * s["out"])  # arms ease out on the in-breath
    return pose


def make(name, seconds, pose_at, grounded, hop=0.0):
    frames = int(round(seconds * FPS))
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
    hip_pb = arm.pose.bones[hips]
    lows = []
    for f in range(frames + 1):  # the last frame repeats the first, so the loop is seamless
        pose = pose_at(f / frames)
        for n, q in pose.items():
            arm.pose.bones[n].rotation_quaternion = q
        hip_pb.location = Vector()
        if grounded:
            lift = mesh_span()[0] - rest_low
            up = hop * height * math.sin(2 * math.pi * f / frames) ** 2  # airborne while the legs are apart
            hip_pb.location = local(hips, Z) * (up - lift)
            lows.append(up - lift)
            hip_pb.keyframe_insert("location", frame=f + 1)
        for n in pose:
            arm.pose.bones[n].keyframe_insert("rotation_quaternion", frame=f + 1)
    act = arm.animation_data.action
    act.name = name
    bpy.ops.object.select_all(action="SELECT")
    path = os.path.join(out_dir, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_animations=True)
    bob = f", hips bob {(max(lows) - min(lows)) / height * 100:.1f}% of height" if lows else ""
    print(f"MOTION {path}: {frames} frames @{FPS}fps, {len(pose)} bones{bob}")
    arm.animation_data.action = None
    bpy.data.actions.remove(act)
    for pb in arm.pose.bones:
        pb.rotation_quaternion, pb.location = Quaternion(), Vector()


os.makedirs(out_dir, exist_ok=True)
for name, c in (("walk", WALK), ("run", RUN)):
    make(name, c["seconds"], lambda t, c=c: gait_pose(c, t), True, c["hop"])
make("idle", IDLE["seconds"], idle_pose, False)
