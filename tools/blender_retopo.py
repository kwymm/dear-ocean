"""Rebuild a character's mesh with clean quad topology, keeping its look (and its skinning, if rigged).

    blender -b -P tools/blender_retopo.py -- <model.glb> <out.glb> <target_quads> [floor=<percent>]

The image-to-3D mesh is a dense triangle soup; decimating it keeps the shape but leaves messy edges
that crease at the joints and are hard to fit clothes to. This voxel-remeshes a copy (watertight,
one shell: no inner layers), QuadriFlow-remeshes it to about target_quads quads, unwraps it and bakes
the original colour and surface detail (a normal map) onto the new UVs.
- Solid props and tank shells: the same, then tools/blender_static.py with target_tris 99999. Plain
  decimation leaves jagged edges and smeared colour; this keeps rounded edges at the same triangle count.
  Not for thin parts (fins, thin legs): the voxel pass erases or breaks them.
- New characters (pipeline step 2.5): run it on the TRELLIS model before UniRig, which then skins the
  clean mesh directly (no blender_fix_weights needed). About 3000 quads = 6000 triangles.
- Characters rigged before this step existed: run it on the rig_fixed.glb; the skin weights are copied
  over and the output feeds tools/blender_finalize.py with the old motions (target_tris 99999 there,
  so the quads are not decimated again).
- floor=1: cut off everything below 1% of the height first (the cut is capped). Image-to-3D turns the soft
  floor shadow under a character's feet into a thin sheet that joins the shoes and stretches when they walk;
  find the height with the sheet's slices (wider than the shoes, many vertices) before choosing the percent.
"""
import os
import sys

import bmesh
import bpy
from mathutils import Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out, quads = os.path.abspath(argv[0]), os.path.abspath(argv[1]), int(argv[2])
floor = next((float(a.split("=", 1)[1]) for a in argv[3:] if a.startswith("floor=")), 0.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o)
arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
body = next(o for o in bpy.data.objects if o.type == "MESH")
if arm:
    arm.data.pose_position = "REST"  # build the new surface on the bind pose
if floor:
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.transform(body.matrix_world)
    zs = [v.co.z for v in bm.verts]
    cut = min(zs) + floor / 100 * (max(zs) - min(zs))
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, cut),
                           plane_no=(0, 0, 1), clear_inner=True)
    bm.transform(body.matrix_world.inverted())
    bm.to_mesh(body.data)
    bm.free()
    print(f"FLOOR cut below {floor}% of the height")


def only(*objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[-1]


# 0. close the source's holes (the floor cut's, and image-to-3D's own: char5_girl_v1 had 48 open edges on the hair).
# Left open, the voxel pass sinks a pit into each and the bakes see through them to the dark inside. Seam copies are
# merged first so seams stay shut; each new face corner takes its UV from a neighbouring face, so it bakes the colour
# around it. A floor cut is closed too: the soles then bake their own colour, not a stray one.
bm = bmesh.new()
bm.from_mesh(body.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
made = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=200)["faces"]  # sides: the most a hole may have
uv_layer = bm.loops.layers.uv.active
if uv_layer:
    for f in made:
        for loop in f.loops:
            near = next((x for x in loop.vert.link_loops if x.face not in made), None)
            if near:
                loop[uv_layer].uv = near[uv_layer].uv
bm.to_mesh(body.data)
bm.free()
if made:
    print(f"SOURCE HOLES {len(made)} filled")

# 1. a watertight copy, then clean quads
new = body.copy()
new.data = body.data.copy()
new.name = "Retopo"
bpy.context.collection.objects.link(new)
for m in list(new.modifiers):
    new.modifiers.remove(m)
new.vertex_groups.clear()
new.data.materials.clear()
size = max(body.dimensions)
only(new)
new.data.remesh_voxel_size = size / 300
bpy.ops.object.voxel_remesh()
# a coarser voxel remesh (~40k faces, still closed) keeps QuadriFlow quick
faces = len(new.data.polygons)
if faces > 40000:
    new.data.remesh_voxel_size *= (faces / 40000) ** 0.5
    bpy.ops.object.voxel_remesh()
# QuadriFlow also refuses meshes with any edge under 0.1 mm (reported as "not manifold"); voxel meshes
# of a 1 m model have a few, so run it at 100x scale
new.data.transform(Matrix.Scale(100, 4))
before = len(new.data.polygons)
for seed in range(5):  # QuadriFlow fails now and then on a given seed
    try:
        if "FINISHED" in bpy.ops.object.quadriflow_remesh(mode="FACES", target_faces=quads, seed=seed):
            break
    except RuntimeError as e:
        print(f"QuadriFlow seed {seed}: {e}")
if len(new.data.polygons) == before:
    sys.exit("QuadriFlow did not run (non-manifold input?)")
new.data.transform(Matrix.Scale(0.01, 4))
# QuadriFlow can leave a few tiny holes (char5_girl_v1: three on the back of the hair, at every quad count); closed
# before the bake, they get the colour of the surface around them instead of dark dots. A fill face can come out
# facing inward, and a game draws front faces only, so it showed as a hole: turn every face outward
bm = bmesh.new()
bm.from_mesh(new.data)
filled = bmesh.ops.holes_fill(bm, edges=bm.edges, sides=200)["faces"]
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(new.data)
bm.free()
if filled:
    print(f"HOLES {len(filled)} filled")
bpy.ops.object.shade_smooth()

# 2. fresh UVs
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")

# 3. bake the original colour onto them
img = bpy.data.images.new("retopo_basecolor", 1024, 1024)
mat = bpy.data.materials.new("Retopo")
mat.use_nodes = True
nodes = mat.node_tree.nodes
bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
tex = nodes.new("ShaderNodeTexImage")
tex.image = img
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
nodes.active = tex
new.data.materials.append(mat)
# the art is matte (the game sets metallic 0): a metallic source bakes black in the diffuse pass
for m in body.data.materials:
    b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m and m.node_tree else None
    if b:
        for link in list(b.inputs["Metallic"].links):
            m.node_tree.links.remove(link)
        b.inputs["Metallic"].default_value = 0.0
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 4
scene.render.bake.margin = 8
only(body, new)
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_selected_to_active=True,
                    cage_extrusion=size * 0.03, max_ray_distance=size * 0.06)
img.pack()

# 3b. and its surface detail as a normal map: the few new faces then shade like the dense original
# (rounded edges, grooves between stones) instead of showing their flat facets
nrm = bpy.data.images.new("retopo_normal", 1024, 1024)
nrm.colorspace_settings.name = "Non-Color"
ntex = nodes.new("ShaderNodeTexImage")
ntex.image = nrm
nodes.active = ntex
bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True,
                    cage_extrusion=size * 0.03, max_ray_distance=size * 0.06)
nrm.pack()
nmap = nodes.new("ShaderNodeNormalMap")
mat.node_tree.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
mat.node_tree.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
nodes.active = tex

# 4. skin weights from the original, at most 4 bones per vertex
if arm:
    for vg in body.vertex_groups:
        new.vertex_groups.new(name=vg.name)
    dt = new.modifiers.new("weights", "DATA_TRANSFER")
    dt.object = body
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    dt.layers_vgroup_select_src = "ALL"
    dt.layers_vgroup_select_dst = "NAME"
    only(new)
    bpy.ops.object.modifier_apply(modifier=dt.name)
    bpy.ops.object.vertex_group_limit_total(limit=4)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    new.modifiers.new("Armature", "ARMATURE").object = arm
    arm.data.pose_position = "POSE"

bpy.data.objects.remove(body)
new.name = "Body"
os.makedirs(os.path.dirname(out), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB")
tris = sum(len(p.vertices) - 2 for p in new.data.polygons)
print(f"RETOPO {out}: {len(new.data.polygons)} faces ({tris} tris), {len(new.vertex_groups)} groups")
