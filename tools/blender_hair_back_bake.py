"""One flat hair colour on the back and top of a rigged character's hair, baked so UV island borders are covered too.
    blender -b -P tools/blender_hair_back_bake.py -- <rigged.glb> <out.glb> [min_height=0.5] [normal]

image-to-3D paints dark blotches into the back of the hair (it never saw it); char5_girl_v1 showed them all game, as
the camera walks behind her. With "normal", the normal map is flattened there instead (run once for each).
Above 0.54 of the height everything but the face and fringe is hair; from min_height to 0.54 only faces at least as
dark as the hair are, so the light collar stays."""
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
min_h = float(argv[2]) if len(argv) > 2 else 0.5
normal = "normal" in argv[3:]  # flatten the normal map there instead (pits baked from holes in the source)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons))

zs = [(o.matrix_world @ v.co).z for v in o.data.vertices]
z0, z1 = min(zs), max(zs)

mat = o.data.materials[0]
tex_node = next(l.from_node for l in mat.node_tree.links if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE")
tex = tex_node.image
tw, th = tex.size
T = np.empty(tw * th * 4, np.float32)
tex.pixels.foreach_get(T)
T = T.reshape(th, tw, 4)
L = np.array([0.3, 0.59, 0.11])
mw = o.matrix_world
uv = o.data.uv_layers.active.data

def face_colour(p):
    u = sum((uv[i].uv.x for i in p.loop_indices)) / p.loop_total
    v = sum((uv[i].uv.y for i in p.loop_indices)) / p.loop_total
    return T[min(th - 1, int(v * th)), min(tw - 1, int(u * tw)), :3]

ys = [(mw @ v.co).y for v in o.data.vertices if ((mw @ v.co).z - z0) / (z1 - z0) >= 0.54]
y_mid = (min(ys) + max(ys)) / 2  # the head's middle, front to back
hi, lo = [], []
for p in o.data.polygons:
    c = mw @ p.center
    n = (mw.to_3x3() @ p.normal).normalized()
    h = (c.z - z0) / (z1 - z0)
    # Blender front is -Y: the face and fringe stay as painted. Behind the head's middle all is hair, whichever way a
    # face turns (the walls of a small dent face forward and were left dark)
    if h < min_h or (n.y < -0.15 and c.y < y_mid):
        continue
    (hi if h >= 0.54 else lo).append(p.index)  # above the shoulders, all but the face is hair (the bob hides the cheeks and neck)
hair = np.median(np.array([face_colour(o.data.polygons[i]) for i in hi]), axis=0)
w = np.zeros(len(o.data.polygons), np.float32)
w[hi] = 1
for i in lo:
    w[i] = float(face_colour(o.data.polygons[i]) @ L < 1.25 * float(hair @ L))
attr = o.data.attributes.new("hair_w", "FLOAT", "FACE")
attr.data.foreach_set("value", w)

bake = bpy.data.materials.new("bake")
bake.use_nodes = True
nt = bake.node_tree
nt.nodes.clear()
outn = nt.nodes.new("ShaderNodeOutputMaterial")
em = nt.nodes.new("ShaderNodeEmission")
mix = nt.nodes.new("ShaderNodeMix")
mix.data_type = "RGBA"
orig = nt.nodes.new("ShaderNodeTexImage")
orig.image = tex
wa = nt.nodes.new("ShaderNodeAttribute")
wa.attribute_name = "hair_w"
nt.links.new(wa.outputs["Fac"], mix.inputs["Factor"])
nt.links.new(orig.outputs["Color"], mix.inputs[6])
lin = np.where(hair <= 0.04045, hair / 12.92, ((hair + 0.055) / 1.055) ** 2.4)  # the texture's values are sRGB, the node's are linear
mix.inputs[7].default_value = (*lin.tolist(), 1)
if normal:
    nmap = next(n for n in mat.node_tree.nodes if n.type == "NORMAL_MAP")
    orig.image = next(l.from_node for l in mat.node_tree.links if l.to_node == nmap and l.from_node.type == "TEX_IMAGE").image
    mix.inputs[7].default_value = (0.5, 0.5, 1, 1)
nt.links.new(mix.outputs[2], em.inputs["Color"])
nt.links.new(em.outputs[0], outn.inputs[0])
target = nt.nodes.new("ShaderNodeTexImage")
result = bpy.data.images.new("hair_baked", tw, th)
if normal:
    result.colorspace_settings.name = "Non-Color"
target.image = result
nt.nodes.active = target
o.data.materials[0] = bake
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 1
bpy.ops.object.select_all(action="DESELECT")
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.bake(type="EMIT", margin=16)
o.data.materials[0] = mat
if normal:
    next(l.from_node for l in mat.node_tree.links if l.to_node == nmap and l.from_node.type == "TEX_IMAGE").image = result
else:
    tex_node.image = result
o.data.attributes.remove(o.data.attributes["hair_w"])
result.pack()
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB")
print(f"HAIRBAKE {out}: {int(w.sum())} faces set to {np.round(hair, 3).tolist()}" + (" (normal map)" if normal else ""))
