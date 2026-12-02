"""Check UniMate motions for faults that show in the game: feet sliding, the body sinking into the floor,
and hands passing through the body.

    blender -b -P tools/blender_motion_check.py -- <annotation.json> <motion.glb> [<motion.glb> ...]

annotation.json is the one `wsl_unimate.sh prep/build` wrote for this rig (it names the hips, spine,
neck, hands and feet). Numbers are in percent of the character's height, the same for every model:
  floor  how far the body's lowest point goes below the floor (its lowest point on the first frame)
  slide  how far a planted foot moves along the floor, per second
  hands  frames where a hand is inside the torso
A clip marked CHECK goes over LIMITS: look at it with blender_preview.py (or sample another) before using it.
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

LIMITS = {"floor": 2.0, "slide": 8.0, "hands": 0}
CONTACT = 0.01  # a foot is planted within 1% of the height of its lowest point (chibi feet lift only ~7%)

argv = sys.argv[sys.argv.index("--") + 1:]
ann = json.load(open(argv[0], encoding="utf-8"))
label = {j["raw"]: j["label"] for j in ann["joints"]}
pair = {p[2]: (p[0], p[1]) for p in ann["face_pair_alternatives"]}
hips = next(b for b, l in label.items() if l == "Hips")
neck = next((b for b, l in label.items() if l == "Neck"), None) or next(b for b, l in label.items() if l == "Head")  # some rigs have no neck
torso = {b for b, l in label.items() if l in ("Hips", "Spine")}


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.dot(ab), 1e-9)))
    return (p - (a + ab * t)).length


def check(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    scene = bpy.context.scene
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    meshes = [o for o in scene.objects if o.type == "MESH" and not o.name.startswith("Icosphere")]
    act = arm.animation_data.action
    start, end = (int(round(x)) for x in act.frame_range)
    fps = scene.render.fps / scene.render.fps_base

    def joint(name):
        return arm.matrix_world @ arm.pose.bones[name].head

    def mesh_z():
        deps = bpy.context.evaluated_depsgraph_get()
        lo, hi = float("inf"), -float("inf")
        for o in meshes:
            me = o.evaluated_get(deps).data
            co = np.empty(len(me.vertices) * 3, dtype=np.float32)
            me.vertices.foreach_get("co", co)
            co = co.reshape(-1, 3) @ np.array(o.matrix_world.to_3x3()).T + np.array(o.matrix_world.translation)
            lo, hi = min(lo, float(co[:, 2].min())), max(hi, float(co[:, 2].max()))
        return lo, hi

    # torso thickness on the first frame: how far the hips/spine-skinned vertices sit from the hips-neck line
    scene.frame_set(start)
    floor, top = mesh_z()
    height = top - floor
    a, b = joint(hips), joint(neck)
    deps = bpy.context.evaluated_depsgraph_get()
    dists = []
    for o in meshes:
        names = {g.index: g.name for g in o.vertex_groups}
        me = o.evaluated_get(deps).data
        for v in o.data.vertices:
            if v.groups and names.get(max(v.groups, key=lambda g: g.weight).group) in torso:
                dists.append(seg_dist(o.matrix_world @ me.vertices[v.index].co, a, b))
    radius = float(np.median(dists)) if dists else height * 0.1

    feet = {b: [] for k in ("Foot", "Toe") for b in pair.get(k, ())}  # heels and toes
    sink, inside = 0.0, 0
    for f in range(start, end + 1):
        scene.frame_set(f)
        sink = max(sink, floor - mesh_z()[0])
        a, b = joint(hips), joint(neck)
        if any(seg_dist(joint(h), a, b) < radius * 0.6 for h in pair.get("Hand", ())):
            inside += 1
        for foot in feet:
            feet[foot].append(joint(foot))

    slides = []
    for foot, pts in feet.items():
        low = min(p.z for p in pts)
        planted = [p.z < low + height * CONTACT for p in pts]
        moved = sum(((pts[i] - pts[i - 1]) * Vector((1, 1, 0))).length
                    for i in range(1, len(pts)) if planted[i] and planted[i - 1])
        seconds = max(sum(planted) / fps, 1e-3)
        slides.append(moved / seconds / height * 100)
    result = {"floor": sink / height * 100, "slide": max(slides, default=0.0), "hands": inside}
    bad = [k for k, v in result.items() if v > LIMITS[k]]
    print(f"MOTION {os.path.basename(path)}: {end - start + 1} frames @{fps:g}fps | floor {result['floor']:.1f}% | "
          f"slide {' / '.join(f'{s:.1f}' for s in slides)} %/s | hands inside {inside} frames | "
          f"{'CHECK ' + ', '.join(bad) if bad else 'ok'}")


for p in argv[1:]:
    check(os.path.abspath(p))
