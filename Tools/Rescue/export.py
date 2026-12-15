"""blender -b Art/Rescue/Respawn-Propeller.blend -P Tools/Rescue/export.py

Keep the 103 authored samples intact, split into three clips at import. Two
skins let the claw leave after the original vehicle and pilot are visible.
Materials resolve to the existing garage assets, including the painted ears.
"""
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector
from bpy_extras import anim_utils

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/Rescue/Resources/Rescue'
SCENE = bpy.context.scene


def shisa(rig):
    # The fifth seat has the same crown height as O1. Its mane consists of
    # separate curls, so transfer weights per shell, not by nearest vertex.
    with bpy.data.libraries.load(str(ROOT / 'Art/Characters/Shisa/Shisa.blend')) as (_, data):
        data.objects = ['Seat5_Shisa_Fur']
    obj = data.objects[0]
    SCENE.collection.objects.link(obj)
    groups = {b.name: obj.vertex_groups.new(name=b.name) for b in rig.data.bones}
    verts = obj.data.vertices
    edges = {v.index: set() for v in verts}
    for e in obj.data.edges:
        a, b = e.vertices
        edges[a].add(b)
        edges[b].add(a)
    while edges:
        shell = set()
        queue = [next(iter(edges))]
        while queue:
            i = queue.pop()
            shell.add(i)
            queue.extend(edges.pop(i, set()) - shell)
        center = sum((verts[j].co for j in shell), Vector()) / len(shell)
        side = '.L' if center.x > 0 else '.R'
        if len(shell) > 1000:
            for j in shell:
                t = min(1, max(0, (verts[j].co.z - .32) / .26))
                w = t*t*(3-2*t)
                if w > 0:
                    groups['body_head'].add([j], w, 'REPLACE')
                if w < 1:
                    groups['body_belly'].add([j], 1-w, 'REPLACE')
            continue
        name = 'body_head'
        if center.z < .25:
            name = 'tail' if center.y > 0 else 'foot'+side
        elif center.z < .40:
            name = 'paw'+side
        elif center.z > .94:
            name = 'ear'+side
        groups[name].add(list(shell), 1, 'REPLACE')
    # Weld the seat mesh's split seam before expanding its outline. UVs are
    # per loop and retain their discontinuity after the positional weld.
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    obj.data.materials[0].name = 'Seat5_Source'
    # Match the other four racers' back-facing, ink-coloured silhouette.
    ink = obj.copy()
    ink.data = obj.data.copy()
    ink.name = 'Shisa_Outline'
    SCENE.collection.objects.link(ink)
    for v, src in zip(ink.data.vertices, verts):
        v.co += src.normal * .007
    ink.data.flip_normals()
    ink.data.materials.clear()
    ink.data.materials.append(bpy.data.materials['Hull_Ink'])
    return [obj, ink]


def palette(mat, seat):
    name = mat.name
    if name.endswith('_Coat') or name == 'Seat5_Source':
        return ('shisa_coat' if seat == 5 else f'original{seat}_coat'), (1, 1, 1, .22)
    if '_EarArt_' in name:
        return f'original{seat}_ear_{name[-1]}', (1, 1, 1, .22)
    bsdf = next(node for node in mat.node_tree.nodes if node.type == 'BSDF_PRINCIPLED')
    rgb = bsdf.inputs['Base Color'].default_value[:3]
    sheen = 0 if 'Ink' in name else 1 if name.startswith('M_') else .22
    return 'Enamel', (*rgb, sheen)


def merge(parts, rig, seat, label):
    coords, faces, uvs, colors, slots, weights, flat = [], [], [], [], {}, [], []
    for ob in parts:
        mesh = ob.data
        offset = len(coords)
        for v in mesh.vertices:
            coords.append(ob.matrix_world @ v.co)
            weights.append([(ob.vertex_groups[g.group].name, g.weight) for g in v.groups if g.weight > 0])
        uv = mesh.uv_layers.active
        paints = [palette(m, seat) for m in mesh.materials]
        for face in mesh.polygons:
            key, rgba = paints[face.material_index]
            slots.setdefault(key, []).append(len(faces))
            if not face.use_smooth:
                flat.append(len(faces))
            faces.append([offset+j for j in face.vertices])
            for j in face.loop_indices:
                uvs.extend(uv.data[j].uv if uv else (0, 0))
                colors.extend(rgba)

    data = bpy.data.meshes.new(label)
    data.from_pydata(coords, [], faces, shade_flat=False)
    for i in flat:
        data.polygons[i].use_smooth = False
    data.uv_layers.new(name='UVMap').data.foreach_set('uv', uvs)
    color = data.color_attributes.new(name='Paint', type='BYTE_COLOR', domain='CORNER')
    color.data.foreach_set('color', colors)
    for i, (key, indices) in enumerate(slots.items()):
        data.materials.append(bpy.data.materials.get(key) or bpy.data.materials.new(key))
        for j in indices:
            data.polygons[j].material_index = i
    data.update()
    obj = bpy.data.objects.new(label, data)
    SCENE.collection.objects.link(obj)
    obj.parent = rig
    obj.modifiers.new('Skin', 'ARMATURE').object = rig
    groups = {bone.name: obj.vertex_groups.new(name=bone.name) for bone in rig.data.bones}
    for i, row in enumerate(weights):
        assert 0 < len(row) <= 2 and abs(sum(w for _, w in row) - 1) < .0001
        for name, weight in row:
            groups[name].add([i], weight, 'REPLACE')
    return obj


def make(seat):
    source = 1 if seat == 5 else seat
    parts = [ob for ob in bpy.data.collections[f'Respawn_0{source}'].objects if ob.type == 'MESH']
    rig = bpy.data.objects[f'RIG_Respawn_O{source}']
    rig.hide_viewport = False
    rig.hide_set(False)
    rig.animation_data.use_nla = False
    action = bpy.data.actions[f'original{source}_Respawn_FullSequence']
    # The preview's Grab ends with a static ear pose. Ease into the true
    # CarryLoop phase so frame 25 and 73 also agree on the right ear.
    action = action.copy()
    channels = anim_utils.action_get_channelbag_for_slot(action, action.slots[0])
    for fc in channels.fcurves:
        if fc.data_path == 'pose.bones["ear.R"].rotation_quaternion':
            delta = fc.evaluate(73) - fc.evaluate(25)
            for pt in fc.keyframe_points:
                if 21 < pt.co.x <= 25:
                    pt.co.y += delta * (pt.co.x - 21) / 4
            fc.update()
    rig.animation_data.action = action
    rig.animation_data.action_slot = action.slots[0]
    SCENE.frame_set(1)
    claw = [ob for ob in parts if '_Prop_' in ob.name]
    pilot = shisa(rig) if seat == 5 else [ob for ob in parts if ob not in claw]
    return rig, merge(pilot, rig, seat, 'Passenger'), merge(claw, rig, seat, 'Lift')


def bake(seat):
    nodes = make(seat)
    bpy.context.view_layer.update()
    for ob in bpy.context.selected_objects:
        ob.select_set(False)
    for ob in nodes:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = nodes[0]
    path = DEST / f'Pilot{seat}.fbx'
    with bpy.context.temp_override(active_object=nodes[0], selected_objects=list(nodes)):
        result = bpy.ops.export_scene.fbx(
            filepath=str(path), use_selection=True, object_types={'ARMATURE', 'MESH'},
            axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
            add_leaf_bones=False, bake_space_transform=False, mesh_smooth_type='FACE',
            use_triangles=True, colors_type='SRGB', bake_anim=True, bake_anim_step=1,
            bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
            bake_anim_simplify_factor=0, path_mode='STRIP')
    assert result == {'FINISHED'} and path.stat().st_size > 10000
    print(path, path.stat().st_size, [(o.name, len(o.data.loop_triangles)) for o in nodes[1:]])
    for ob in nodes[1:]:
        bpy.data.objects.remove(ob, do_unlink=True)


if __name__ == '__main__':
    DEST.mkdir(parents=True, exist_ok=True)
    SCENE.frame_start, SCENE.frame_end = 1, 103
    for index in range(1, 6):
        bake(index)
