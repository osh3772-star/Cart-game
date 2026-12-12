"""Blender background script. Put the two approved GLBs in Builds/ and run
blender -b --factory-startup -P Tools/Tour/bake_figures.py from the project root.
Export the same vertex-painted solids used by the existing Tour importer.
"""
import os
import struct
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector

root = Path.cwd()
for key, height, depth, budget in [('C001', 9, 1.48, 14500), ('C010', 3.1, 1.87, 5500)]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(root/'Builds'/(key+'.glb')))
    obj = bpy.context.object
    obj.name = key
    bpy.ops.object.transform_apply()
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # Join the UV islands before simplifying. We paint the final geometry directly.
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.0001)
    bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=.00008)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    low = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= low
        v.co.y *= depth
        v.co *= height/obj.dimensions.z
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.uv_layers.remove(obj.data.uv_layers.active)
    obj.data.materials.clear()
    obj.data.materials.append(bpy.data.materials.new("Enamel"))
    if key == 'C001':
        # Close scanning holes at the ruff, then discard isolated scan specks.
        obj.data.remesh_voxel_size = .083
        bpy.ops.object.voxel_remesh()
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        keep = {min(bm.verts, key=lambda v: v.co.z)}
        pending = list(keep)
        while pending:
            p = pending.pop()
            for edge in p.link_edges:
                q = edge.other_vert(p)
                if q not in keep:
                    keep.add(q)
                    pending.append(q)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in keep], context='VERTS')
        bmesh.ops.triangulate(bm, faces=list(bm.faces))
        bmesh.ops.smooth_vert(bm, verts=list(bm.verts), factor=.55,
                              use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.to_mesh(obj.data)
        bm.free()
    modifier = obj.modifiers.new("Budget", 'DECIMATE')
    modifier.ratio = min(1, budget/len(obj.data.polygons))
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    mesh = obj.data
    floor = min(v.co.z for v in mesh.vertices)
    for v in mesh.vertices:
        v.co.z -= floor
    mesh.update()
    mesh.calc_loop_triangles()
    assert not mesh.validate() and len(mesh.vertices) < 65536

    def swatch(p):
        x, y, z = p
        if key == 'C001':
            if z > 7.32 and abs(x) < .35 and y < -1.96:
                return 0xF8AE59
            if z < 3.51 and abs(x) > 1.47:
                return 0xE6C8AC
            return 0xFFF8F1
        if z > 1.04 or (abs(x) > .71 and z > .54 and y < -.12):
            return 0xBDE484
        return 0xCEAA8D

    def unity(v):
        return v.x, v.z, v.y

    with (root/'Assets/Tour/Architecture'/(key+'.bytes')).open('wb') as f:
        f.write(struct.pack('<4s4I', b'VUE1', len(mesh.vertices), 3*len(mesh.loop_triangles), 0, 0))
        for v in mesh.vertices:
            f.write(struct.pack('<6fIB', *unity(v.co), *unity(v.normal), swatch(v.co), 0))
        for tri in mesh.loop_triangles:
            a, b, c = tri.vertices
            f.write(struct.pack('<3H', a, c, b))
    print(key, len(mesh.loop_triangles), obj.dimensions[:])
    if os.getenv('FIGURE_QA'):
        import sys
        sys.path.insert(0, os.environ['FIGURE_QA'])
        import qa_check
        print(qa_check.run(objects=[key], uv=False))
        for x, z in ([(1.09, 5.92), (1.94, 5.39), (0, 5.25), (0, 7.68), (0, .91), (2.3, 2.4)]
                     if key == 'C001' else [(.31, 1.87), (.54, 1.73), (0, 1.70), (0, .61)]):
            print('anchor', x, z, [round(obj.ray_cast(Vector((s*x, -10, z)), Vector((0, 1, 0)))[1].y, 3) for s in (-1, 1)])
