"""Hall props built from exact shapes, where image-to-3D gave rough or off-target models (visual polish 2026-12-05):
regular structures (a slatted bench, a lantern, a cloth banner) are cleaner modelled than generated, and match the
picked map (art/mockups/2026-12-04/overview_2.png): a light natural-wood bench, warm lanterns in a bronze frame on the
cream posts, blue banners with a white fish.

    blender -b -P tools/blender_props.py -- <out folder> [bench|lantern|banner ...]

Per model writes <id>.fbx with <id>_LOD0..2 (LOD0 rounded edges in 3 segments, LOD1 in 1, LOD2 none),
<id>_basecolor.png, <id>_metallic.png (R metal, A smoothness), <id>_normal.png (grain, weave, hammered bronze), the
lantern's <id>_emission.png (the glass that glows), and <id>_preview.png (a Workbench look at LOD0). Front faces Blender -Y, which is the game's +Z.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(argv[0])
WANT = set(argv[1:]) or {"bench", "lantern", "banner"}
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ---- textures ----

def tile_noise(n, freqs, seed):
    """Tileable noise in 0..1 from sines of whole frequencies (so it wraps)."""
    r = np.random.default_rng(seed)
    y, x = np.mgrid[0:n, 0:n] / n
    v = np.zeros((n, n))
    for f in freqs:
        for _ in range(3):
            a, b, ph = r.integers(-f, f + 1), r.integers(-f, f + 1), r.uniform(0, 2 * np.pi)
            v += np.sin(2 * np.pi * (a * x + b * y) + ph) / f
    return (v - v.min()) / (v.max() - v.min())


def save_png(path, rgba, colour=True):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    if not colour:
        img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.flipud(rgba).astype(np.float32).ravel())  # Blender rows run bottom-up
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


def normal_map(height, strength):
    """Tangent-space normal map (OpenGL, as Unity reads it) of a tileable height map whose row 0 is the image's top."""
    du = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2
    dv = -(np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2  # v runs up the image
    n = np.dstack([-du * strength, -dv * strength, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return np.dstack([n * 0.5 + 0.5, np.ones_like(height)])


def srgb(hexcode):
    return np.array([int(hexcode[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def wood_texture(n=512):
    """Honey wood, grain along U, eight planks of slightly different tone along V (each slat takes one). Returns the
    colour and the grain (0..1) for the relief and gloss."""
    y, x = np.mgrid[0:n, 0:n] / n
    warp = tile_noise(n, [2, 3], 1)
    grain = np.sin(2 * np.pi * (y * 46 + warp * 1.6)) * 0.5 + 0.5
    fine = tile_noise(n, [24, 40], 2)
    plank = np.floor(y * 8).astype(int)
    tone = rng.uniform(-0.06, 0.06, 8)[plank]
    base = srgb("#D29A60")
    c = base[None, None, :] * (1 + tone[..., None]) * (0.9 + 0.1 * grain[..., None]) * (0.95 + 0.07 * fine[..., None])
    # a faint seam between planks, so the slats read apart even where they touch
    seam = np.clip(np.abs((y * 8) % 1 - 0.5) * 2 - 0.92, 0, 1) / 0.08
    c *= (1 - 0.18 * seam)[..., None]
    return np.dstack([np.clip(c, 0, 1), np.ones((n, n))]), grain * 0.7 + fine * 0.3 - seam * 0.6


# ---- geometry ----

def box(size, at, bevel, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o["bevel"] = bevel
    return o


def cylinder(r, h, at, verts=24, bevel=0.0, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=at)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=h, location=at)
    o = bpy.context.object
    o["bevel"] = bevel
    return o


def rod(points, radius, res=8):
    """A round rod along a smooth curve through `points`, as a mesh."""
    cu = bpy.data.curves.new("rod", "CURVE")
    cu.dimensions = "3D"
    cu.resolution_u = res
    cu.bevel_mode = "ROUND"
    cu.bevel_depth = radius
    cu.bevel_resolution = 2
    cu.use_fill_caps = True
    sp = cu.splines.new("BEZIER")
    sp.bezier_points.add(len(points) - 1)
    for bp, p in zip(sp.bezier_points, points):
        bp.co = p
        bp.handle_left_type = bp.handle_right_type = "AUTO"
    o = bpy.data.objects.new("rod", cu)
    bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.object
    o["bevel"] = 0.0
    return o


def uv_along(o, axis, scale, region=(0, 0, 1, 1), offset=(0, 0)):
    """Box-mapped UVs with the grain (U) along `axis` (0 x, 1 y, 2 z), `scale` (u, v) tiles per metre from the part's
    own corner plus `offset`, or squeezed into `region` (u0, v0, u1, v1) of the texture if it is not 0..1."""
    me = o.data
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    su, sv = scale if isinstance(scale, tuple) else (scale, scale)
    uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    tile = region == (0, 0, 1, 1)
    us, vs = [], []
    for poly in me.polygons:
        a = int(np.argmax(np.abs(poly.normal)))
        plane = [i for i in range(3) if i != a]
        if axis in plane:
            u_ax, v_ax = axis, [i for i in plane if i != axis][0]
        else:
            u_ax, v_ax = plane
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            us.append((p[u_ax] - lo[u_ax]) * su + offset[0])
            vs.append((p[v_ax] - lo[v_ax]) * sv + offset[1])
    us, vs = np.array(us), np.array(vs)
    if not tile:
        u0, v0, u1, v1 = region
        span = max(np.ptp(us), np.ptp(vs), 1e-6)
        us = u0 + (us - us.min()) / span * (u1 - u0)
        vs = v0 + (vs - vs.min()) / span * (v1 - v0)
    uv.data.foreach_set("uv", np.column_stack([us, vs]).ravel())


def uv_wrap(o, region, z0, z1):
    """Cylindrical UVs round Z inside `region`: the lantern's glass."""
    me = o.data
    uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    u0, v0, u1, v1 = region
    out = []
    for poly in me.polygons:
        c = poly.center
        a = (math.atan2(c.y, c.x) / (2 * math.pi)) % 1
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            out += [u0 + (u1 - u0) * a, v0 + (v1 - v0) * min(1, max(0, (p.z - z0) / (z1 - z0)))]
    uv.data.foreach_set("uv", out)


def finish(parts, name, material, lods=((3, 1.0), (1, 1.0), (0, 0))):
    """Joins the parts into one mesh per LOD: LOD0 with each part's edges rounded in 3 segments, then 1, then none."""
    objs = []
    for li, (segments, _) in enumerate(lods):
        copies = []
        for p in parts:
            c = p.copy()
            c.data = p.data.copy()
            bpy.context.collection.objects.link(c)
            w = p.get("bevel", 0.0)
            if segments and w > 0:
                m = c.modifiers.new("bevel", "BEVEL")
                m.width = w
                m.segments = segments
                m.limit_method = "ANGLE"
                m.angle_limit = math.radians(35)
                m.harden_normals = True  # flat faces stay flat, the rounded edges smooth
            copies.append(c)
        bpy.ops.object.select_all(action="DESELECT")
        for c in copies:
            c.select_set(True)
        bpy.context.view_layer.objects.active = copies[0]
        bpy.ops.object.convert(target="MESH")  # applies the bevels
        bpy.ops.object.join()
        o = bpy.context.object
        o.name = o.data.name = f"{name}_LOD{li}"
        o.data.materials.clear()
        o.data.materials.append(material)
        if segments:
            bpy.ops.object.shade_smooth()
        else:
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30))
        objs.append(o)
    for p in parts:
        bpy.data.objects.remove(p)
    return objs


def material(name, basecolor_path):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(basecolor_path)
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def export(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    out = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", path_mode="STRIP", embed_textures=False)
    d = objs[0].dimensions
    print(f"PROP {out}: tris {[tris(o) for o in objs]}, size w {d.x:.3f} d {d.y:.3f} h {d.z:.3f}")
    preview(objs, name)


def preview(objs, name):
    """A quick look at LOD0 (Workbench, the texture's colour) from the front-left and above, as the map sees it."""
    for o in objs[1:]:
        o.hide_render = True
    lod0 = objs[0]
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_WORKBENCH"
    except TypeError as e:
        print("no workbench:", e)
        return
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_cavity = True
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.film_transparent = False
    sc.world = sc.world or bpy.data.worlds.new("w")
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    centre = sum((lod0.matrix_world @ Vector(c) for c in lod0.bound_box), Vector()) / 8
    size = max(lod0.dimensions)
    direction = Vector((-0.55, -1.0, 0.75)).normalized()
    cam.location = centre + direction * size * 2.2
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    sc.render.filepath = os.path.join(OUT, name + "_preview.png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    for o in objs[1:]:
        o.hide_render = False


# ---- the models ----

def bench():
    """A park bench of light natural wood, 1.62 m wide, seat at 0.42 m: three seat slats, two back slats leaning
    back, four legs, side rails, curved armrests (overview_2: the benches by the tanks)."""
    name = "prop_bench_slat"
    colour, grain = wood_texture()
    tex = save_png(os.path.join(OUT, name + "_basecolor.png"), colour)
    save_png(os.path.join(OUT, name + "_normal.png"), normal_map(grain, 6), colour=False)
    gloss = np.zeros(grain.shape + (4,))
    gloss[..., 3] = 0.3 + 0.4 * grain  # the late wood a little glossier than the early
    save_png(os.path.join(OUT, name + "_metallic.png"), gloss, colour=False)
    mat = material(name, tex.filepath_raw)
    parts = []

    def slat(size, at, axis, plank, rot=(0, 0, 0), bevel=0.012):
        o = box(size, at, bevel, rot)
        # each slat on its own plank of the texture: the grain and tone differ slat to slat
        uv_along(o, axis, (1.6, 0.8), offset=(rng.uniform(0, 1), (plank + 0.08) / 8))  # 0.8/m: a slat stays in its plank
        parts.append(o)
        return o

    W, seat = 1.48, 0.42
    for i, y in enumerate((-0.17, -0.025, 0.12)):
        slat((W + 0.03, 0.125, 0.034), (0, y, seat), 0, i)  # into the legs
    lean = math.radians(14)
    for i, z in enumerate((0.6, 0.76)):
        y = 0.2 + (z - 0.45) * math.tan(lean)
        slat((W + 0.03, 0.03, 0.115), (0, y, z), 0, 3 + i, rot=(-lean, 0, 0))
    for s in (-1, 1):
        x = s * (W / 2 + 0.035)
        slat((0.06, 0.06, seat + 0.2), (x, -0.19, (seat + 0.2) / 2), 2, 5)              # front leg, up into the arm
        # back leg: straight to the seat, then leaning back with the back slats
        slat((0.06, 0.06, seat), (x, 0.2, seat / 2), 2, 6)
        h = 0.5
        slat((0.06, 0.05, h), (x, 0.2 + (h / 2) * math.sin(lean), seat + (h / 2) * math.cos(lean) - 0.02), 2, 6, rot=(-lean, 0, 0))
        slat((0.045, 0.42, 0.06), (x, 0.005, seat - 0.06), 1, 7)                          # side rail under the seat
        arm = rod([Vector((0, 0.275, 0.69)), Vector((0, 0.05, 0.645)), Vector((0, -0.19, 0.64)), Vector((0, -0.265, 0.6))], 0.032)
        arm.scale = (1.35, 1, 0.75)  # a flat-topped arm, wider than tall
        arm.location.x = x
        bpy.ops.object.transform_apply(location=True, scale=True)
        uv_along(arm, 1, (1.6, 0.8), offset=(0.3, 7.08 / 8))
        parts.append(arm)
    slat((W, 0.03, 0.07), (0, -0.2, seat - 0.06), 0, 4)                                  # apron under the front slat
    return export(finish(parts, name, mat), name)


def lantern():
    """A lantern 0.47 m tall: a bronze foot and ring, warm glass in four bronze bars, a domed bronze cap and a
    finial. The glass half of the texture glows (<id>_emission.png)."""
    name = "light_lantern"
    n = 256
    y, x = np.mgrid[0:n, 0:n] / n
    col = np.zeros((n, n, 4))
    met = np.zeros((n, n, 4))
    bronze = srgb("#B48A52") * (0.92 + 0.16 * tile_noise(n, [6, 12], 3))[..., None]  # warm bronze, gold in the light
    v = y  # glass: brighter in the middle of its height, like a flame behind frosted glass
    glass = srgb("#FFD898")[None, None, :] * (0.86 + 0.14 * np.sin(np.pi * v))[..., None]
    left = x < 0.5
    col[..., :3] = np.where(left[..., None], bronze, glass)
    col[..., 3] = 1
    met[..., 0] = np.where(left, 0.85, 0.0)
    met[..., 3] = np.where(left, 0.55, 0.95)
    save_png(os.path.join(OUT, name + "_basecolor.png"), col)
    save_png(os.path.join(OUT, name + "_metallic.png"), met, colour=False)
    save_png(os.path.join(OUT, name + "_normal.png"), normal_map(np.where(left, tile_noise(n, [16, 32], 5), 0.5), 4), colour=False)
    glow = np.zeros((n, n, 4))
    # amber, times the profile's warm white (MaterialProfiles.EmissiveLight): in game an amber flame, not cream (polish6)
    glow[..., :3] = np.where(left, 0, 1)[..., None] * (0.75 + 0.25 * np.sin(np.pi * v))[..., None] * srgb("#FFD08A")
    glow[..., 3] = 1
    save_png(os.path.join(OUT, name + "_emission.png"), glow)
    mat = material(name, os.path.join(OUT, name + "_basecolor.png"))
    BR, GL = (0.02, 0.02, 0.48, 0.98), (0.52, 0.02, 0.98, 0.98)
    parts = []

    def metal(o):
        uv_along(o, 2, 1, region=BR)
        parts.append(o)

    metal(cylinder(0.105, 0.035, (0, 0, 0.0175), 24, 0.008))          # foot
    metal(cylinder(0.088, 0.03, (0, 0, 0.05), 24, 0.006))             # ring under the glass
    g = cylinder(0.072, 0.22, (0, 0, 0.175), 24)
    uv_wrap(g, GL, 0.065, 0.285)
    parts.append(g)
    for i in range(4):
        a = math.radians(45 + 90 * i)
        metal(box((0.016, 0.016, 0.22), (math.cos(a) * 0.074, math.sin(a) * 0.074, 0.175), 0.004))
    metal(cylinder(0.094, 0.03, (0, 0, 0.3), 24, 0.006))              # ring over the glass
    metal(cylinder(0.105, 0.075, (0, 0, 0.352), 24, 0.0, r2=0.035))  # domed cap (a cone, rounded by its bevel below)
    metal(cylinder(0.035, 0.03, (0, 0, 0.402), 16, 0.006))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=0.028, location=(0, 0, 0.44))
    s = bpy.context.object
    s["bevel"] = 0.0
    metal(s)
    return export(finish(parts, name, mat), name)


def banner():
    """A cloth banner on a bronze rod: 0.46 m wide, 1.3 m tall, swallowtail hem, soft folds, sky blue with a pale
    border and a white fish (overview_2: the gate's banners). Drawn the same on both faces."""
    name = "sign_banner_fish"
    n = 512
    y, x = np.mgrid[0:n, 0:n] / n
    col = np.ones((n, n, 4))
    blue = srgb("#4E86D6")
    weave = 0.96 + 0.05 * tile_noise(n, [40, 64], 4)
    c = blue[None, None, :] * weave[..., None]
    # cloth texture region: x 0..0.8 is the cloth (u across the width, v up its height); x > 0.8 bronze
    cu, cv = x / 0.8, 1 - y  # v up
    border = ((cu < 0.045) | (cu > 0.955) | (cv > 0.95)) & (cu <= 1)
    c = np.where(border[..., None], srgb("#F1E6CF")[None, None, :] * weave[..., None], c)
    inner = ((np.abs(cu - 0.045) < 0.01) | (np.abs(cu - 0.955) < 0.01) | (np.abs(cv - 0.95) < 0.006)) & (cv <= 0.952)
    c = np.where(inner[..., None], srgb("#C9A061")[None, None, :], c)
    # the fish, facing left, in the upper middle: an oval body, a forked tail, an eye of the cloth's blue
    fx, fy = (cu - 0.44) / 0.62, (cv - 0.66) / 0.62 * (1.22 / 0.46)  # fish units, square on the cloth (0.46 x 1.22 m): ~55% of its width
    body = (fx / 0.36) ** 2 + (fy / 0.2) ** 2 < 1
    tx = fx - 0.3
    tail = (tx > 0) & (tx < 0.24) & (np.abs(fy) < 0.05 + tx * 0.9) & ~((tx > 0.12) & (np.abs(fy) < (tx - 0.12) * 1.4))
    fin = (fy > 0.12) & (fy < 0.27) & (fx > -0.12) & (fx < 0.14) & (fy - 0.12 < (0.14 - fx) * 0.6)
    eye = (fx + 0.22) ** 2 + (fy - 0.04) ** 2 < 0.035 ** 2
    fish = (body | tail | fin) & ~eye & (cu <= 1)
    c = np.where(fish[..., None], srgb("#FBF8F2")[None, None, :], c)
    bronze = srgb("#9A7046")
    c = np.where((x > 0.8)[..., None], bronze[None, None, :], c)
    col[..., :3] = np.clip(c, 0, 1)
    save_png(os.path.join(OUT, name + "_basecolor.png"), col)
    met = np.zeros((n, n, 4))
    met[..., 0] = np.where(x > 0.8, 0.85, 0)
    met[..., 3] = np.where(x > 0.8, 0.55, 0.15)
    save_png(os.path.join(OUT, name + "_metallic.png"), met, colour=False)
    save_png(os.path.join(OUT, name + "_normal.png"), normal_map(tile_noise(n, [40, 64], 4) + fish * 0.6, 3), colour=False)
    mat = material(name, os.path.join(OUT, name + "_basecolor.png"))

    W, H, notch, top = 0.46, 1.22, 0.14, 1.24
    bm = bmesh.new()
    cols, rows = 16, 24
    verts = {}
    for j in range(rows + 1):
        for i in range(cols + 1):
            u, v = i / cols, j / rows
            # the swallowtail: the hem rises to the notch in the middle
            hem = notch * (1 - abs(2 * u - 1))
            z = top - H + hem + (H - hem) * v
            xx = (u - 0.5) * W
            fold = 0.012 * math.sin(u * math.pi * 4) * (1 - 0.6 * v)  # folds fade toward the rod
            verts[i, j] = bm.verts.new((xx, fold, z))
    uvl = bm.loops.layers.uv.new("UVMap")
    for j in range(rows):
        for i in range(cols):
            f = bm.faces.new([verts[i, j], verts[i + 1, j], verts[i + 1, j + 1], verts[i, j + 1]])
            for loop in f.loops:
                p = loop.vert.co
                loop[uvl].uv = (0.8 * (p.x / W + 0.5), (p.z - (top - H)) / H)
    me = bpy.data.meshes.new("cloth")
    bm.to_mesh(me)
    cloth = bpy.data.objects.new("cloth", me)
    bpy.context.collection.objects.link(cloth)
    sol = cloth.modifiers.new("thick", "SOLIDIFY")
    sol.thickness = 0.012
    sol.offset = 0
    cloth["bevel"] = 0.0
    bpy.ops.object.select_all(action="DESELECT")
    cloth.select_set(True)
    bpy.context.view_layer.objects.active = cloth
    bpy.ops.object.convert(target="MESH")
    parts = [cloth]
    BR = (0.84, 0.02, 0.98, 0.98)
    r = cylinder(0.016, W + 0.1, (0, 0, top + 0.03), 12)
    r.rotation_euler = (0, math.radians(90), 0)
    bpy.ops.object.transform_apply(rotation=True)
    uv_along(r, 0, 1, region=BR)
    parts.append(r)
    for s in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=0.03, location=(s * (W / 2 + 0.07), 0, top + 0.03))
        f = bpy.context.object
        f["bevel"] = 0.0
        uv_along(f, 0, 1, region=BR)
        parts.append(f)
    # the rings that hold the cloth on the rod
    for u in (0.1, 0.5, 0.9):
        t = cylinder(0.022, 0.03, ((u - 0.5) * W, 0, top + 0.03), 12)
        t.rotation_euler = (0, math.radians(90), 0)
        bpy.ops.object.transform_apply(rotation=True)
        uv_along(t, 0, 1, region=BR)
        parts.append(t)
    return export(finish(parts, name, mat, lods=((2, 1.0), (1, 1.0), (0, 0))), name)


for kind, make in (("bench", bench), ("lantern", lantern), ("banner", banner)):
    if kind in WANT:
        reset()
        make()
