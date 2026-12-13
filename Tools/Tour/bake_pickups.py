"""From the repo root: blender --background --factory-startup -P Tools/Tour/bake_pickups.py

Build the small, shared race meshes from the original item GLBs. Only the
albedo is needed by the course shader. Leave the source models untouched.
"""
import json
import struct
from pathlib import Path
import bpy
import bmesh
from mathutils import Matrix, Vector

root = Path.cwd()
destination = root/'Assets/Tour/Pickups'
destination.mkdir(parents=True, exist_ok=True)


def base_colour(glb):
    raw = glb.read_bytes()
    length, kind = struct.unpack_from('<I4s', raw, 12)
    assert kind == b'JSON'
    doc = json.loads(raw[20:20+length])
    info = doc['materials'][0]['pbrMetallicRoughness']['baseColorTexture']
    image = doc['images'][doc['textures'][info['index']]['source']]
    assert image['mimeType'] == 'image/png'
    view = doc['bufferViews'][image['bufferView']]
    offset = 28 + length + view.get('byteOffset', 0)
    source = raw[offset:offset+view['byteLength']]
    assert source.startswith(b'\x89PNG')
    return source


def bake(name, width, budget):
    glb = root/'Art/ItemBox'/(name+'.glb')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(glb))
    model, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    model.name = model.data.name = name+'Course'
    bpy.context.view_layer.objects.active = model
    model.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mesh = model.data
    # Keep UVs per face corner when joining the edges of texture charts.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=0.000001)
    bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=0.000001)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.calc_loop_triangles()
    orig = len(mesh.loop_triangles)
    reduce = model.modifiers.new('Course silhouette', 'DECIMATE')
    reduce.ratio = min(1, budget / orig)
    reduce.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=reduce.name)
    mesh = model.data
    bpy.context.view_layer.update()
    centre = sum((Vector(p) for p in model.bound_box), Vector()) / 8
    mesh.transform(Matrix.Scale(width/model.dimensions.x, 4) @ Matrix.Translation(-centre))
    mesh.update()
    bpy.context.view_layer.update()
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    assert 0 < count <= budget+2 and mesh.uv_layers.active
    assert abs(model.dimensions.x-width) < .001
    dims = model.dimensions.copy()
    print('COURSE MESH', name, orig, count, dims)
    if 'inspect_model' in globals():
        inspect_model(model)
    # Unity references a single shared material directly. No exported material
    # slots, embedded normal maps, preview objects or animations are needed.
    mesh.materials.clear()
    file = str(destination/(name+'.fbx'))
    bpy.ops.export_scene.fbx(filepath=file, use_selection=True, object_types={'MESH'},
        axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True, mesh_smooth_type='FACE', use_triangles=True,
        bake_anim=False, add_leaf_bones=False, use_custom_props=False)
    (destination/(name+'.png')).write_bytes(base_colour(glb))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=file)
    copy, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    copy.data.calc_loop_triangles()
    assert len(copy.data.loop_triangles) == count and copy.data.uv_layers.active
    # Blender restores the FBX Y-up basis as a transform on the root.
    corners = [copy.matrix_world @ Vector(p) for p in copy.bound_box]
    size = Vector(max(c[i] for c in corners)-min(c[i] for c in corners) for i in range(3))
    assert (dims-size).length < .001 and (copy.scale-Vector((1,1,1))).length < .001
    assert not bpy.data.actions
    print('ROUND TRIP', name, count, size, copy.scale)


bake('RewardPouch', 1.25, 4100)
bake('SupplyCrate', 1.21, 3450)
