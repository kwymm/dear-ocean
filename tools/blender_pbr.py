"""PBR maps and LODs for game models, shared by tools/blender_static.py and tools/blender_finalize.py (AGENTS.md 5, 7).

- save_metallic: the TRELLIS metallicRoughness texture (glTF: G = roughness, B = metallic) as URP Lit's metallic map
  <id>_metallic.png (R = metallic, A = smoothness = 1 - roughness), raw: the game corrects it per material profile
  when it imports it (Assets/_Game/Scripts/Aquarium/MaterialProfiles.cs), so the AI values are never trusted as they are
- bake: a tangent-space normal map and ambient occlusion from the full TRELLIS mesh onto the reduced one
- make_lods: copies of the reduced mesh at fewer triangles, named <name>_LOD0, _LOD1, ... (Unity makes the LOD group)
"""
import os

import bpy
import numpy as np


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def metallic_source(obj):
    """The glTF metallicRoughness image of the object's materials (the image that feeds a Separate Color node)."""
    for mat in obj.data.materials:
        if not mat or not mat.node_tree:
            continue
        for n in mat.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image and any(
                    l.to_node.type in ("SEPARATE_COLOR", "SEPRGB") for l in n.outputs[0].links):
                return n.image
    return None


def save_metallic(img, path):
    """Writes the URP metallic map and returns its file name and the AI values (for the record)."""
    w, h = img.size
    src = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(src)
    src = src.reshape(-1, 4)
    out = np.zeros_like(src)
    out[:, 0] = src[:, 2]
    out[:, 3] = 1.0 - src[:, 1]
    dst = bpy.data.images.new(os.path.splitext(os.path.basename(path))[0], w, h, alpha=True)
    dst.colorspace_settings.name = "Non-Color"
    dst.alpha_mode = "STRAIGHT"
    dst.pixels.foreach_set(out.ravel())
    dst.filepath_raw = path
    dst.file_format = "PNG"
    dst.save()
    rough = src[:, 1]
    stats = f"AI roughness p5 {np.percentile(rough, 5):.2f} p50 {np.median(rough):.2f} p95 {np.percentile(rough, 95):.2f}, metallic mean {src[:, 2].mean():.2f}"
    return os.path.basename(path), stats


def _use_gpu(scene):
    scene.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = kind
            except TypeError:
                continue
            prefs.get_devices()
            gpus = [d for d in prefs.devices if d.type == kind]
            if gpus:
                for d in prefs.devices:
                    d.use = d.type == kind
                scene.cycles.device = "GPU"
                return kind
    except Exception as e:  # no GPU: the CPU bakes too, slower
        print(f"BAKE on CPU ({e})")
    scene.cycles.device = "CPU"
    return "CPU"


def bake(low, high, folder, stem, size=1024, kinds=("normal", "ao")):
    """Bakes from high (the full TRELLIS mesh) onto low's UVs. Returns the file names written."""
    scene = bpy.context.scene
    device = _use_gpu(scene)
    scene.cycles.samples = 32
    bk = scene.render.bake
    bk.use_selected_to_active = True
    bk.margin = 6
    d = low.dimensions
    bk.cage_extrusion = max(d.x, d.y, d.z) * 0.015  # the reduced surface sits up to ~1% off the full one
    bk.max_ray_distance = max(d.x, d.y, d.z) * 0.03
    saved = []
    for kind in kinds:
        img = bpy.data.images.new(f"{stem}_{kind}", size, size, alpha=False)
        img.colorspace_settings.name = "Non-Color"
        nodes = []
        for mat in low.data.materials:
            n = mat.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = img
            mat.node_tree.nodes.active = n
            nodes.append((mat, n))
        bpy.ops.object.select_all(action="DESELECT")
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        if kind == "normal":
            high.select_set(True)
            bk.use_selected_to_active = True
            bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT")
        else:
            # on the reduced mesh alone: baked from the full one, the reduced copy in the same place shadowed it black
            high.hide_render = True
            bk.use_selected_to_active = False
            scene.cycles.samples = 64
            bpy.ops.object.bake(type="AO")
            high.hide_render = False
        path = os.path.join(folder, f"{stem}_{'occlusion' if kind == 'ao' else kind}.png")
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        saved.append(os.path.basename(path))
        for mat, n in nodes:
            mat.node_tree.nodes.remove(n)
    print(f"BAKE {stem}: {saved} on {device}")
    return saved


def transfer_color(low, src_fbx, path):
    """Bakes the colour of an earlier, approved version of the model (its FBX with <id>_basecolor.png beside it) onto
    low's UVs and writes it to path: a remade mesh keeps colours that were already corrected (recoloured pots, flowers)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    src = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in [o for o in bpy.data.objects if o not in before and o.type != "MESH"]:
        bpy.data.objects.remove(o)
    tex = os.path.join(os.path.dirname(src_fbx), os.path.splitext(os.path.basename(src_fbx))[0] + "_basecolor.png")
    old = bpy.data.images.load(tex)
    for o in src:
        for mat in o.data.materials:
            mat.use_nodes = True
            nt = mat.node_tree
            bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
            img = nt.nodes.new("ShaderNodeTexImage")
            img.image = old
            nt.links.new(img.outputs[0], bsdf.inputs["Base Color"])
    scene = bpy.context.scene
    _use_gpu(scene)
    scene.cycles.samples = 4
    bk = scene.render.bake
    bk.use_selected_to_active = True
    bk.use_pass_direct = bk.use_pass_indirect = False
    bk.use_pass_color = True
    bk.margin = 6
    d = low.dimensions
    bk.cage_extrusion = max(d.x, d.y, d.z) * 0.03  # the earlier version was a retopology: up to a few % off
    bk.max_ray_distance = max(d.x, d.y, d.z) * 0.1
    w = old.size[0]
    own = next((l.from_node.image for m in low.data.materials for l in m.node_tree.links
                if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE"), None)
    out = bpy.data.images.new(os.path.splitext(os.path.basename(path))[0], w, w, alpha=False)
    nodes = []
    for mat in low.data.materials:
        n = mat.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = out
        mat.node_tree.nodes.active = n
        nodes.append((mat, n))
    bpy.ops.object.select_all(action="DESELECT")
    for o in src:
        o.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type="DIFFUSE")
    if own and tuple(own.size) == (w, w):
        # where no ray found the earlier version (parts it did not have, like soil under a retopologised pot) the
        # bake leaves black: keep the model's own colour there
        a = np.empty(w * w * 4, np.float32)
        b = np.empty(w * w * 4, np.float32)
        out.pixels.foreach_get(a)
        own.pixels.foreach_get(b)
        a, b = a.reshape(-1, 4), b.reshape(-1, 4)
        miss = a[:, :3].sum(1) < 1e-4
        a[miss] = b[miss]
        out.pixels.foreach_set(a.ravel())
        print(f"COLOR kept the model's own colour on {miss.mean():.1%} of the texture")
    out.filepath_raw = path
    out.file_format = "PNG"
    out.save()
    for mat, n in nodes:
        mat.node_tree.nodes.remove(n)
    for o in src:
        bpy.data.objects.remove(o)
    print(f"COLOR {os.path.basename(path)} from {os.path.basename(src_fbx)}")


def make_lods(obj, counts, name):
    """obj becomes <name>_LOD0; each count adds a copy reduced to about that many triangles. The copies keep the
    material, UVs, parent and modifiers (a rigged mesh's armature and vertex weights). Returns all LOD objects."""
    lods = [obj]
    base = tris(obj)
    for n in counts:
        c = obj.copy()
        c.data = obj.data.copy()
        for col in obj.users_collection:
            col.objects.link(c)
        if n < base:
            dec = c.modifiers.new("lod", "DECIMATE")
            dec.ratio = n / base
            bpy.ops.object.select_all(action="DESELECT")
            c.select_set(True)
            bpy.context.view_layer.objects.active = c
            bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
            bpy.ops.object.modifier_apply(modifier=dec.name)
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_all(action="SELECT")
            bpy.ops.mesh.delete_loose()
            bpy.ops.object.mode_set(mode="OBJECT")
        lods.append(c)
    for i, o in enumerate(lods):
        o.name = f"{name}_LOD{i}"
        o.data.name = o.name
    print(f"LODS {name}: {[tris(o) for o in lods]}")
    return lods
