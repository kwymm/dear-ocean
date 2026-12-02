"""One review sheet per pipeline step, to approve or reject a model at a glance.

    blender -b -P tools/blender_review.py -- <out.png> <model.glb|.fbx> [<model> ...]
    blender -b -P tools/blender_review.py -- <out.png> <rigged.glb> --poses <annotation.json>
    blender -b -P tools/blender_review.py -- <out.png> <animated.glb|.fbx> --clip <name>

Asset sheet: one row per model (compare TRELLIS seeds side by side, or approve a finished model):
front, side, back, from above, the game camera's angle (49 degrees down, as in the hall), wireframe,
and a card with triangles, texture size, model size and the base colour's mean saturation/brightness
(CHECK when outside the art bible's range, docs/ART_BIBLE.md; fix with tools/blender_grade.py).
Pose test (after rigging and tools/blender_fix_weights.py; annotation.json from `wsl_unimate.sh prep`):
rest, arms raised, arms forward and sitting, arms down with the head turned and the body leaning,
from the front and the side, to catch tearing, collapsing joints and inner layers before making motions.
Clip strip: six evenly spaced frames of one clip from above and from the side, the camera fixed on the
bind pose, to judge a motion (a fish's tail wave, a bob) without opening Blender.
"""
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
poses = None
if "--poses" in argv:
    i = argv.index("--poses")
    poses = json.load(open(argv[i + 1], encoding="utf-8"))
    del argv[i:i + 2]
clip = None
if "--clip" in argv:
    i = argv.index("--clip")
    clip = argv[i + 1]
    del argv[i:i + 2]
out, models = os.path.abspath(argv[0]), [os.path.abspath(p) for p in argv[1:]]
CELL = 360
SAT, VAL = (0.55, 0.95), (0.40, 0.85)  # base colours of the approved assets (2026-12-02), docs/ART_BIBLE.md
tmp = tempfile.mkdtemp(prefix="review_")
scene = meshes = arm = cam = None


def load(path):
    global scene, meshes, arm, cam
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.name.startswith("Icosphere"):  # unskinned helper UniRig leaves behind
            bpy.data.objects.remove(o)
    scene = bpy.context.scene
    meshes = [o for o in scene.objects if o.type == "MESH"]
    arm = next((o for o in scene.objects if o.type == "ARMATURE"), None)
    if arm:  # show the bind pose, not a frame of some clip
        if arm.animation_data:
            arm.animation_data.action = None
        rest()
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene["eevee"] = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 16
    scene.view_settings.view_transform = "Standard"  # texture colours as authored
    scene.world = bpy.data.worlds.new("w")
    scene.world.use_nodes = True
    scene.world.color = (0.95, 0.93, 0.9)  # Workbench background (wireframe, card)
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (0.95, 0.93, 0.9, 1)
    bg.inputs["Strength"].default_value = 0.9
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(30))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x = scene.render.resolution_y = CELL


def rest():
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def bounds():
    deps = bpy.context.evaluated_depsgraph_get()
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.evaluated_get(deps).bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    return lo, hi


def shoot(name, yaw, pitch, fov=40):
    """Render the model framed whole, seen from yaw/pitch degrees (yaw 0 = its front, which faces -Y)."""
    scene.render.engine = scene["eevee"]
    place(yaw, pitch, fov)
    return render(name)


def place(yaw, pitch, fov=40):
    lo, hi = bounds()
    c, r = (lo + hi) / 2, (hi - lo).length / 2
    cam.data.type = "PERSP"
    cam.data.angle = math.radians(fov)
    y, p = math.radians(yaw), math.radians(pitch)
    d = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)))
    cam.location = c + d * r / math.sin(cam.data.angle / 2) * 1.02
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def render(name):
    path = os.path.join(tmp, f"{len(os.listdir(tmp)):03d}_{name}.png")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def wire(name):
    """Front view of the edges over a plain surface (Workbench)."""
    lo, hi = bounds()
    size = max(hi - lo)
    copies = []
    ink = bpy.data.materials.new("ink")
    ink.diffuse_color = (0.08, 0.08, 0.1, 1)
    for m in meshes:
        for mat in m.data.materials:
            if mat:
                mat.diffuse_color = (0.93, 0.9, 0.86, 1)
        w = m.copy()
        w.data = m.data.copy()
        scene.collection.objects.link(w)
        w.data.materials.append(ink)
        mod = w.modifiers.new("wire", "WIREFRAME")
        mod.thickness, mod.use_replace, mod.material_offset = size * 0.0015, True, len(w.data.materials) - 1
        mod.use_even_offset = False  # even offset spikes out of thin faces
        copies.append(w)
    place(0, 10)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    path = render(name)
    for w in copies:
        bpy.data.objects.remove(w)
    return path


def card(name, lines):
    """The model's numbers as a text card (Blender's font has no Hangul: English only)."""
    hidden = [o for o in scene.objects if not o.hide_render]
    for o in hidden:
        o.hide_render = True
    txt = bpy.data.curves.new("card", "FONT")
    txt.body = "\n".join(lines)
    ink = bpy.data.materials.new("ink")
    ink.diffuse_color = (0.12, 0.1, 0.1, 1)
    txt.materials.append(ink)
    t = bpy.data.objects.new("card", txt)
    scene.collection.objects.link(t)
    bpy.context.view_layer.update()
    pts = [t.matrix_world @ Vector(c) for c in t.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = max(hi.x - lo.x, hi.y - lo.y) * 1.15
    cam.location = ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, 10)
    cam.rotation_euler = (0, 0, 0)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "FLAT"
    scene.display.shading.color_type = "MATERIAL"
    path = render(name)
    bpy.data.objects.remove(t)
    for o in hidden:
        o.hide_render = False
    return path


def colour_stats():
    """Mean saturation and brightness of the base colour texture(s), ignoring empty atlas space."""
    px = []
    size = None
    for m in meshes:
        for mat in m.data.materials:
            for link in (mat.node_tree.links if mat and mat.node_tree else []):
                if link.to_socket.name == "Base Color" and link.from_node.type == "TEX_IMAGE" and link.from_node.image:
                    img = link.from_node.image
                    size = size or tuple(img.size)
                    a = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
                    px.append(a[(a[:, 3] > 0.5) & (a[:, :3].max(1) > 0.02), :3])
    if not px or not sum(len(p) for p in px):
        return None, None, size
    rgb = np.concatenate(px)
    hi, lo = rgb.max(1), rgb.min(1)
    return float(((hi - lo) / np.maximum(hi, 1e-4)).mean()), float(hi.mean()), size


def asset_row(path):
    load(path)
    lo, hi = bounds()
    tris = sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons)
    sat, val, tex = colour_stats()
    lines = [os.path.basename(path), f"tris {tris}", f"texture {tex[0]}x{tex[1]}" if tex else "no texture",
             "size w %.2f d %.2f h %.2f" % tuple(hi - lo)]
    if arm:
        lines.append(f"bones {len(arm.data.bones)}")
    if sat is not None:
        ok = SAT[0] <= sat <= SAT[1] and VAL[0] <= val <= VAL[1]
        lines.append(f"sat {sat:.2f} val {val:.2f} {'ok' if ok else 'CHECK'}")
        print(f"REVIEW {os.path.basename(path)}: tris {tris}, sat {sat:.2f}, val {val:.2f}, {'ok' if ok else 'CHECK colour'}")
    row = [shoot("front", 0, 10), shoot("side", 90, 10), shoot("back", 180, 10), shoot("above", 35, 60),
           shoot("game", 0, 49, fov=50), wire("wire"), card("card", lines)]
    return row


# ---- pose test --------------------------------------------------------------------------------------

def rotate(bone, q):
    """Turn a pose bone about its head by q, given in world space."""
    pb = arm.pose.bones[bone]
    w = arm.matrix_world.to_quaternion()
    q = w.inverted() @ q @ w
    h = pb.matrix.translation.copy()
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()


def aim(bone, target):
    """Point a pose bone along a world direction."""
    pb = arm.pose.bones[bone]
    cur = (arm.matrix_world.to_3x3() @ pb.matrix.to_3x3() @ Vector((0, 1, 0))).normalized()
    rotate(bone, cur.rotation_difference(Vector(target).normalized()))


def pose_rows(path, ann):
    load(path)
    label = {j["raw"]: j["label"] for j in ann["joints"]}
    pair = {p[2]: (p[0], p[1]) for p in ann["face_pair_alternatives"]}
    side = {b: (1 if arm.data.bones[b].head_local.x >= 0 else -1) for p in pair.values() for b in p}
    head = next(b for b, l in label.items() if l == "Head")
    chest = [j["raw"] for j in ann["joints"] if j["label"] == "Spine"][-1]

    def arms(direction):
        for b in pair.get("Upper Arm", ()):
            aim(b, (side[b] * direction[0], direction[1], direction[2]))

    def leg(foot):
        """Upper and lower leg: the first two bones above the foot's chain that point down (on chibi rigs
        the label "Thigh" can sit on a short sideways hip bone)."""
        chain, b = [], arm.data.bones[foot]
        while b.parent and label.get(b.name) not in ("Hips", "Spine"):
            chain.insert(0, b)
            b = b.parent
        down = [b.name for b in chain if (b.tail_local - b.head_local).normalized().z < -0.7]
        return down[:2]

    def sit():
        arms((0.2, -1, 0))
        for foot in pair.get("Foot", ()):
            parts = leg(foot)
            if parts:
                aim(parts[0], (0, -1, -0.3))
            if len(parts) > 1:
                aim(parts[1], (0, 0.1, -1))

    def turn():
        arms((0.25, 0, -1))
        rotate(chest, Quaternion((1, 0, 0), math.radians(25)))  # lean forward (front is -Y)
        rotate(head, Quaternion((0, 0, 1), math.radians(50)))

    grid = [[], []]
    for name, pose in [("rest", lambda: None), ("arms_up", lambda: arms((1, 0, 1))), ("sit", sit), ("turn", turn)]:
        rest()
        pose()
        grid[0].append(shoot(name + "_front", 25, 10))
        grid[1].append(shoot(name + "_side", 110, 10))
    return grid


def clip_rows(path, name):
    load(path)
    act = next(a for a in bpy.data.actions if a.name.split("|")[-1] == name)  # FBX names it Armature|<name>
    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and act.slots:
        arm.animation_data.action_slot = act.slots[0]
    start, end = (int(round(x)) for x in act.frame_range)
    frames = [start + (end - start) * k // 6 for k in range(6)]
    grid = []
    for view, yaw, pitch in (("above", 0, 89), ("side", 90, 10)):
        place(yaw, pitch, fov=50)  # framed on the bind pose, then held, so the motion shows
        scene.render.engine = scene["eevee"]
        row = []
        for f in frames:
            scene.frame_set(f)
            row.append(render(f"{view}_{f}"))
        grid.append(row)
    print(f"CLIP {name}: frames {frames} of {start}-{end}")
    return grid


def compose(grid):
    cols = max(len(r) for r in grid)
    H, W = CELL * len(grid), CELL * cols
    sheet = np.ones((H, W, 4), dtype=np.float32)
    for r, row in enumerate(grid):
        for c, p in enumerate(row):
            img = bpy.data.images.load(p)
            a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
            y0 = H - (r + 1) * CELL  # Blender images start at the bottom row
            sheet[y0:y0 + a.shape[0], c * CELL:c * CELL + a.shape[1]] = a
            bpy.data.images.remove(img)
    img = bpy.data.images.new("sheet", W, H)
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw, img.file_format = out, "PNG"
    os.makedirs(os.path.dirname(out), exist_ok=True)
    img.save()
    print(f"SHEET {out}: {len(grid)} rows x {cols}")


if clip:
    compose(clip_rows(models[0], clip))
else:
    compose(pose_rows(models[0], poses) if poses else [asset_row(m) for m in models])
