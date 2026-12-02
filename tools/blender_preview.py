"""Render a quick textured preview of a 3D file, for checking pipeline output.

    blender -b -P tools/blender_preview.py -- <model.glb|.fbx> <out.png> [yaw_degrees] [frames] [clip]

frames: comma list (e.g. 0,15,30,45) renders an animation at those frames to <out>_f<frame>.png,
with the camera framing the whole motion. EEVEE with a sun and bright ambient light; not a final render.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = os.path.abspath(argv[0]), os.path.abspath(argv[1])  # Blender does not resolve output paths against the shell's cwd
yaw = math.radians(float(argv[2]) if len(argv) > 2 else 35.0)
frames = [int(f) for f in argv[3].split(",")] if len(argv) > 3 else []
clip = argv[4] if len(argv) > 4 else None  # part of an action name, e.g. walk

bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src)
scene = bpy.context.scene
if clip:
    act = next(a for a in bpy.data.actions if clip in a.name)
    for o in scene.objects:
        if o.type == "ARMATURE" and o.animation_data:
            o.animation_data.action = act
            if hasattr(o.animation_data, "action_slot") and act.slots:
                o.animation_data.action_slot = act.slots[0]

# helper objects UniRig leaves behind (an unskinned icosphere) are not part of the model
meshes = [o for o in scene.objects if o.type == "MESH" and not o.name.startswith("Icosphere")]
for o in scene.objects:
    if o.type == "MESH" and o not in meshes:
        o.hide_render = True
if not meshes:
    sys.exit(f"no mesh in {src}")


def bounds():
    deps = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in meshes:
        ev = o.evaluated_get(deps)
        pts += [ev.matrix_world @ Vector(c) for c in ev.bound_box]
    return pts


pts = []
for f in frames or [scene.frame_current]:
    scene.frame_set(f)
    pts += bounds()
lo = Vector((min(c.x for c in pts), min(c.y for c in pts), min(c.z for c in pts)))
hi = Vector((max(c.x for c in pts), max(c.y for c in pts), max(c.z for c in pts)))
center, radius = (lo + hi) / 2, (hi - lo).length / 2

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.lens = 50
dist = radius / math.tan(cam.data.angle / 2) * 1.1
# glTF imports as Z-up with the model's front facing -Y
cam.location = center + Vector((math.sin(yaw) * dist, -math.cos(yaw) * dist, radius * 0.35))
cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT"
scene.eevee.taa_render_samples = 16
scene.view_settings.view_transform = "Standard"  # show texture colours as authored (AgX darkens them)
scene.world = bpy.data.worlds.new("w")
scene.world.use_nodes = True
scene.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.95, 0.93, 0.9, 1)
scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 2.5
sun.data.color = (1.0, 0.96, 0.9)
sun.rotation_euler = (math.radians(50), 0, math.radians(30))
scene.collection.objects.link(sun)
scene.render.resolution_x = scene.render.resolution_y = 512 if frames else 768

stem, ext = os.path.splitext(out)
for f in frames or [None]:
    if f is not None:
        scene.frame_set(f)
    scene.render.filepath = out if f is None else f"{stem}_f{f:03d}{ext}"
    bpy.ops.render.render(write_still=True)
tris = sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons)
end = int(max((a.frame_range[1] for a in bpy.data.actions), default=0))
print(f"PREVIEW {out}  meshes={len(meshes)} tris={tris} size={tuple(round(v, 3) for v in hi - lo)} last_frame={end}")
