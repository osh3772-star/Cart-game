"""Run with Blender 5.3 --background --factory-startup --python Tools/meadow/cottages.py.
One coloured mesh per house. Front faces -Y. Export X,Z,Y and flip winding for Unity.
"""
import bpy
import bmesh
from math import sin, cos, tau, pi, copysign
from mathutils import Matrix, Vector
from pathlib import Path
from struct import pack

root = Path(__file__).resolve().parents[2]
colors = {}
wood, dark, straw, wall = 0xB07950, 0x784736, 0xF5D681, 0xFFF0CB


def slot(c):
    if c not in colors:
        mat = bpy.data.materials.new(f'Paint {c:06X}')
        rgb = tuple((((c >> i) & 255) / 255)**2.2 for i in (16, 8, 0))
        mat.diffuse_color = (*rgb, 1)
        mat.use_nodes = True
        node = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        node.inputs['Base Color'].default_value = (*rgb, 1)
        colors[c] = mat
    return list(colors).index(c)


def cottage(tile):
    name = 'Apricot' if tile else 'Straw'
    colors.clear()
    bm = bmesh.new()

    def part(center, size, c, roundness=0, rot=0):
        transform = Matrix.Translation(center) @ Matrix.Rotation(rot, 4, 'X') @ Matrix.Diagonal((*size, 1))
        before = len(bm.faces)
        if roundness:
            bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=.5, matrix=transform)
        else:
            bmesh.ops.create_cube(bm, size=1, matrix=transform)
        bm.faces.ensure_lookup_table()
        for i in range(before, len(bm.faces)):
            bm.faces[i].material_index = slot(c)

    # Single-storey timber frame. Recessed shop front, crossbars, serving shelf and split curtains.
    part((0, 0, .18), (8.7, 6.95, .36), wood)
    part((0, .5, 1.92), (7.75, 4.98, 3.34), wall)
    for x in (-3.89, 3.89):
        part((x, 0, 1.96), (.32, 6, 3.35), wall)
        for y in (-2.94, 2.86):
            part((x, y, 2), (.4, .38, 3.54), dark)
        k = 1 if x > 0 else -1
        part((k*4.07, -.1, 2), (.18, 2.45, 1.75), 0x845141)
        for j in range(4):
            for h in (1.66, 2.34):
                part((k*4.16, -.94+j*.56, h), (.08, .45, .57), 0xFFDA8A)
    part((0, -2, 1.95), (7.45, .22, 3.22), 0x613F37)
    part((0, -2.29, .79), (7.56, .57, 1.0), wood)
    part((0, -2.38, 1.3), (7.5, .84, .16), 0xD79C67)
    part((0, -2.97, 3.4), (8.8, .38, .44), dark)
    for j in range(5):
        x = (j-2)*1.45
        part((x, -3, 2.81), (1.41, .12, 1.15+.055*sin(j*3)), 0x67B6AD if tile else 0xF7A8B8)
        part((x, -3.065, 2.4), (1.4, .03, .055), wall)
        for i in range(5):
            a=i*tau/5
            part((x+.138*cos(a), -3.07, 2.78+.138*sin(a)), (.18, .054, .18), wall, 1)
        part((x, -3.084, 2.78), (.14, .056, .14), 0xFFC454, 1)
        for n in range(2):
            xx=x+(n-.5)*.6
            part((xx, -2.46, 1.6), (.47, .45, .54), [0xF5C087, 0xD27A56, 0x99CBBF][(j+n)%3], 1)
            part((xx, -2.46, 1.84), (.32, .31, .11), dark, 1)
    if tile:
        for s in (-1, 1):
            part((0, 1.94*s, 4.55), (9.55, 4.64, .36), dark, rot=-s*.435)
            for j in range(21):
                part(((j-10)*.45, 1.99*s, 4.77), (.54, 4.66, .5), [0xEE925E, 0xDA704A, 0xF5A263][j%3], 1, -s*.435)
        for x in (-4.05, 4.05):
            for j in range(6):
                part((x, 0, 3.54+j*.29), (.28-j*.012, 6.23-j*1.02, .32), wall)
        part((0, 0, 5.84), (9.96, .74, .77), 0xC3563A, 1)
        for x in (-3.95, 3.95):
            part((x, -3.58, 3.12), (.12, .1, 1.12), dark)
            part((x, -3.58, 2.49), (.81, .82, 1.08), 0xEE5940, 1)
            for h in (2, 2.98):
                part((x, -3.58, h), (.46, .46, .17), dark, 1)
            part((x, -3.58, 1.79), (.12, .12, .32), 0xED9F42)
    else:
        # Superelliptic eaves with a wavy straw hem and a rounded ridge.
        rows = []
        for h,w,d,c in [(3.42,4.15,3.5,dark),(3.28,4.88,4.01,0xBF8042),(3.57,5.03,4.15,straw),
                        (4.32,4.6,3.78,straw),(5.8,3.52,2.32,0xF8DE93),(6.81,2.87,.98,0xF5E3AC),(7,2.44,.48,straw)]:
            ring = []
            for j in range(64):
                a=tau*j/64
                ring.append(bm.verts.new((w*copysign(abs(cos(a))**.54,cos(a)),d*copysign(abs(sin(a))**.54,sin(a)),h+.086*sin(a*13)*min(1.,7-h))))
            if rows:
                for i in range(64):
                    f = bm.faces.new((rows[-1][i-1],rows[-1][i],ring[i],ring[i-1]))
                    f.material_index=slot(c)
            rows.append(ring)
        bm.faces.new(rows[0][::-1]).material_index=slot(dark)
        bm.faces.new(rows[-1]).material_index=slot(straw)
        for x in (-2.33,2.33):
            part((x,0,6.94),(.57,.7,.7),wood)
        for i in range(17):
            part(((i-8)*.46,-3.88,3.89),(.67,.41,1.13),0xF2CD75 if i%3 else straw,1,-.48)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    mesh=bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    for mat in colors.values():
        mesh.materials.append(mat)
    obj.location.x = 6 if tile else -6
    with (root/'Assets/Meadow'/f'{name}.bytes').open('wb') as out:
        out.write(pack('<II',len(mesh.vertices),len(mesh.polygons)))
        for v in mesh.vertices:
            out.write(pack('<fff',v.co.x,v.co.z,v.co.y))
        palette=list(colors)
        for face in mesh.polygons:
            a,b,c=face.vertices
            out.write(pack('<HHHI',a,c,b,palette[face.material_index]))
    print(name,len(mesh.vertices),len(mesh.polygons))


if __name__ == '__main__':
    if bpy.data.filepath or set(bpy.data.objects.keys()) - {'Cube','Camera','Light'}:
        raise RuntimeError('Start with an unsaved factory scene')
    bpy.context.scene.view_settings.view_transform='Standard'
    bpy.data.objects.remove(bpy.data.objects['Cube'],do_unlink=True)
    cottage(False)
    cottage(True)

