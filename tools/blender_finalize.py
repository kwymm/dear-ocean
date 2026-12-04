"""Assemble a game-ready FBX: one rigged mesh, several motion clips, fewer faces.

    blender -b -P tools/blender_finalize.py -- <rigged.glb> <out.fbx> <target_tris> <name=motion.glb[:loop]> ... [sockets=annotation.json] [hair=hair.glb]

rigged.glb  the UniMate canonical asset after tools/blender_fix_weights.py (its bones match the motions)
motion.glb  UniMate animated outputs; each becomes one clip named <name>
:loop       trim the clip to the frames where it loops best and remove its forward drift
            (the game moves the character, the clip animates in place)
sockets     the rig's UniMate annotation.json: adds empty bones where dress-up items attach later
            (Socket_HeadTop, Socket_Face, Socket_Back, Socket_HandL, Socket_HandR; they follow the motions)
hair        a hairstyle from tools/blender_hair_piece.py: joined into the body after the face reduction, moved
            wholly by the head bone (needs sockets= for the labels), with its own flat-colour material "Hair"
"""
import json
import os
import sys

import bpy
from bpy_extras import anim_utils
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_pbr  # noqa: E402  metallic map and LODs (AGENTS.md 5, 7)

argv = sys.argv[sys.argv.index("--") + 1:]
base, out, target_tris = os.path.abspath(argv[0]), os.path.abspath(argv[1]), int(argv[2])
takes, sockets, hair = [], None, None
lods = []  # lods=<tris>,<tris>: reduced copies of the body for Unity's LOD group, the rig and clips shared
for spec in argv[3:]:
    name, path = spec.split("=", 1)
    if name == "sockets":
        sockets = json.load(open(path, encoding="utf-8"))
        continue
    if name == "hair":
        hair = os.path.abspath(path)
        continue
    if name == "lods":
        lods = [int(n) for n in path.split(",")]
        continue
    loop = path.endswith(":loop")
    takes.append((name, os.path.abspath(path[:-5] if loop else path), loop))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=base)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
arm.name, mesh.name = "Armature", "Body"
bones = {b.name for b in arm.data.bones}
root = next(b.name for b in arm.data.bones if b.parent is None)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)


def fcurves(act):
    """All F-curves of an action (Blender 4.4+ keeps them per slot in channelbags)."""
    if hasattr(act, "fcurves"):
        return list(act.fcurves)
    found = []
    for slot in act.slots:
        bag = anim_utils.action_get_channelbag_for_slot(act, slot)
        if bag:
            found += list(bag.fcurves)
    return found


def import_action(path, name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new_objs = set(bpy.data.objects) - before
    src_arm = next(o for o in new_objs if o.type == "ARMATURE")
    act = src_arm.animation_data.action
    act.name = name
    act.use_fake_user = True
    for o in new_objs:
        bpy.data.objects.remove(o)
    used = {fc.data_path.split('"')[1] for fc in fcurves(act) if fc.data_path.startswith("pose.bones")}
    if not used <= bones:
        sys.exit(f"{name}: motion bones {sorted(used - bones)} are not in the rig")
    return act


def curves(act, bone, prop):
    return [fc for fc in fcurves(act) if fc.data_path == f'pose.bones["{bone}"].{prop}']


def best_loop(act, min_len):
    """Frames (a, b), b - a >= min_len, whose poses match best (sum over bones of 1 - |q_a . q_b|)."""
    start, end = (int(round(x)) for x in act.frame_range)
    rot = {b: curves(act, b, "rotation_quaternion") for b in bones}
    rot = {b: sorted(c, key=lambda fc: fc.array_index) for b, c in rot.items() if len(c) == 4}
    pose = {f: {b: [fc.evaluate(f) for fc in c] for b, c in rot.items()} for f in range(start, end + 1)}

    def dist(a, b):
        d = 0.0
        for bone in rot:
            qa, qb = pose[a][bone], pose[b][bone]
            n = (sum(x * x for x in qa) * sum(x * x for x in qb)) ** 0.5 or 1.0
            d += 1 - abs(sum(x * y for x, y in zip(qa, qb))) / n
        return d

    candidates = [(dist(a, b) - 0.0005 * (b - a), a, b) for a in range(start, end - min_len + 1)
                  for b in range(a + min_len, end + 1)]
    _, a, b = min(candidates)
    return a, b, dist(a, b)


def remove_drift(act, a, b):
    """Make the root end where it starts: subtract the straight-line travel between a and b."""
    for fc in curves(act, root, "location"):
        va, vb = fc.evaluate(a), fc.evaluate(b)
        for k in fc.keyframe_points:
            t = min(max((k.co.x - a) / (b - a), 0.0), 1.0)
            shift = (vb - va) * t
            k.co.y -= shift
            k.handle_left.y -= shift
            k.handle_right.y -= shift
        fc.update()


for name, path, loop in takes:
    act = import_action(path, name)
    length = act.frame_range[1] - act.frame_range[0]
    if loop:
        a, b, d = best_loop(act, int(length * 0.5))
        remove_drift(act, a, b)
        act.use_frame_range = True
        act.frame_start, act.frame_end = a, b
        act.use_cyclic = True
        print(f"CLIP {name}: loop frames {a}-{b} of {int(length)} (pose mismatch {d:.3f}), in place")
    else:
        print(f"CLIP {name}: frames 0-{int(length)}")

# fewer faces for mobile; weights survive the collapse
tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
if target_tris < tris:
    dec = mesh.modifiers.new("decimate", "DECIMATE")
    dec.ratio = target_tris / tris
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
    bpy.ops.object.modifier_apply(modifier=dec.name)
    bpy.ops.object.shade_smooth()  # the collapse drops the imported custom normals; smooth them again
    # it also leaves loose vertices behind (5.9k of the clownfish's 8.1k at 1600 triangles): drop them
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.object.mode_set(mode="OBJECT")
new_tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)



def add_sockets(ann):
    """Empty bones on the surface, placed from the vertices each labelled bone moves most."""
    label = {j["raw"]: j["label"] for j in ann["joints"]}
    pair = {p[2]: (p[0], p[1]) for p in ann["face_pair_alternatives"]}
    head = next(b for b, l in label.items() if l == "Head")
    chest = [j["raw"] for j in ann["joints"] if j["label"] == "Spine"][-1]
    names = {g.index: g.name for g in mesh.vertex_groups}
    to_arm = arm.matrix_world.inverted() @ mesh.matrix_world
    own = {}
    for v in mesh.data.vertices:
        if v.groups:
            own.setdefault(names.get(max(v.groups, key=lambda g: g.weight).group), []).append(to_arm @ v.co)

    def box(bone_names):
        pts = [p for b in bone_names for p in own.get(b, [])]
        return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])

    lo, hi = box([head])
    mid = (lo + hi) / 2
    places = [("Socket_HeadTop", head, Vector((mid.x, mid.y, hi.z))),
              ("Socket_Face", head, Vector((mid.x, lo.y, mid.z))),  # glTF fronts face -Y
              ("Socket_Back", chest, (lambda l, h: Vector(((l.x + h.x) / 2, h.y, (l.z + h.z) / 2)))(*box([chest])))]
    for side, hand in zip("RL", pair["Hand"]):
        l, h = box([hand] + [c.name for c in arm.data.bones[hand].children_recursive])
        places.append((f"Socket_Hand{side}", hand, (l + h) / 2))
    length = max(mesh.dimensions) * 0.03
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, pos in places:
        b = arm.data.edit_bones.new(name)
        b.head, b.tail = pos, pos + Vector((0, 0, length))
        b.parent, b.use_deform = arm.data.edit_bones[parent], False
    bpy.ops.object.mode_set(mode="OBJECT")
    print("SOCKETS " + ", ".join(f"{n} on {p}" for n, p, _ in places))


if sockets:
    add_sockets(sockets)

if hair:  # after the sockets, so the head sockets sit on the head and not on this hairstyle
    head = next(j["raw"] for j in sockets["joints"] if j["label"] == "Head")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=hair)
    pieces = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for p in pieces:
        p.vertex_groups.new(name=head).add(range(len(p.data.vertices)), 1.0, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    for p in pieces:
        p.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.join()
    new_tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
    print(f"HAIR {os.path.basename(hair)} on {head}")

arm.animation_data_create()
if takes:
    first = bpy.data.actions[takes[0][0]]
    arm.animation_data.action = first
    if hasattr(arm.animation_data, "action_slot") and first.slots:
        arm.animation_data.action_slot = first.slots[0]
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
mesh.select_set(True)
bpy.context.view_layer.objects.active = arm
os.makedirs(os.path.dirname(out), exist_ok=True)

# Unity does not hook up textures embedded in the FBX: write the base colour beside it, named after the model
stem = os.path.splitext(os.path.basename(out))[0]
saved = []
for mat in mesh.data.materials:
    for link in mat.node_tree.links:
        # base colour, and the normal map tools/blender_retopo.py bakes (Unity reads <id>_normal.png as one)
        kind = "basecolor" if link.to_socket.name == "Base Color" else "normal" if link.to_node.type == "NORMAL_MAP" else None
        if kind and link.from_node.type == "TEX_IMAGE" and link.from_node.image:
            img = link.from_node.image
            img.filepath_raw = os.path.join(os.path.dirname(out), f"{stem}_{kind}.png")
            img.file_format = "PNG"
            img.save()
            saved.append(os.path.basename(img.filepath_raw))

mr = blender_pbr.metallic_source(mesh)
if mr:
    mr_name, mr_stats = blender_pbr.save_metallic(mr, os.path.join(os.path.dirname(out), f"{stem}_metallic.png"))
    saved.append(mr_name)
    print(f"METALLIC {stem}: {mr_stats}")
if lods:
    parts = blender_pbr.make_lods(mesh, lods, mesh.name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts + [arm]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm

# FBX_SCALE_ALL: Unity then imports the rig at scale 1 instead of a 100x parent over 1/100 bones
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
    apply_scale_options="FBX_SCALE_ALL", bake_anim=True, bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, path_mode="STRIP", embed_textures=False)
print(f"FINAL {out}: tris {tris} -> {new_tris}, bones {len(bones)}, clips {[t[0] for t in takes]}, textures {saved}")
