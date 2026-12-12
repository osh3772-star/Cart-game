"""Blender 5.3 --factory-startup --background --python Tools/meadow/twilight.py
Original game meshes. One unit per metre. Blender -Y faces the viewer.
"""
from pathlib import Path
from math import cos, sin, pi, tau
import sys
import bpy
import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hollow
from cottages import colors, slot, export_mesh

part = hollow.part
cream, ochre, amber, lemon = 0xFFF6DE, 0xBC6D32, 0xFFA840, 0xFFDF67
ink, blush, teal = 0x53365A, 0xF58482, 0x74DCDC
wood, dark, light = 0xA96943, 0x704137, 0xC68852


def limb(a, b, r, tip, color, sides=9):
    a, b = Vector(a), Vector(b)
    rot = (b-a).to_track_quat('Z', 'Y')
    m = Matrix.Translation((a+b)/2) @ rot.to_matrix().to_4x4()
    shape = bmesh.ops.create_cone(hollow.bm, segments=sides, radius1=r, radius2=tip,
                                  depth=(b-a).length, cap_ends=True, matrix=m)
    material = slot(color)
    for v in shape['verts']:
        for f in v.link_faces:
            f.material_index = material


def star():
    # Convex cheeks on a folded sugar star. Four rings around a ten-point outline.
    bm = hollow.bm
    prev = None
    for radius, depth, color in ((.53, -.52, lemon), (.89, -.32, 0xFFF09A), (1, -.12, lemon),
                                 (1, .12, amber), (.82, .35, 0xFFCC4F), (.4, .50, lemon)):
        row = []
        for j in range(10):
            a = pi*j/5
            r = radius * (1 if j % 2 else 1.8)
            row.append(bm.verts.new((sin(a)*r, depth, cos(a)*r+1.48)))
        if prev:
            for i in range(10):
                bm.faces.new([prev[i-1], prev[i], row[i], row[i-1]]).material_index = slot(color)
        else:
            bm.faces.new(row).material_index = slot(lemon)
        prev = row
    bm.faces.new(row).material_index = slot(lemon)
    for sign in (-1, 1):
        x = sign*.34
        part((x, -.528, 1.51), (.13, .096, .236), ink, 'ball')
        part((x-.009, -.572, 1.56), (.048, .025, .054), cream, 'ball')
        part((sign*.55, -.502, 1.3), (.23, .087, .109), blush, 'ball')
        limb((0, -.543, 1.31), (sign*.105, -.545, 1.39), .024, .021, ink, 6)
        for j in range(3):
            part((sign*(1.61-j*.108), .16, 1.33-j*.245), (1.64-.14*j, .42, .376),
                 cream if j != 1 else 0xDCF9FF, 'ball', angle=-sign*(.54-.15*j))


def oak():
    # Fluted trunk, spreading roots and low climbing branch. Keep the swing clear of the bole.
    limb((0, 0, .03), (-.35, .19, 4.42), 3.08, 1.91, wood, 15)
    limb((-.37, .21, 3.9), (.67, .17, 12), 1.91, 2.44, wood, 14)
    for i in range(11):
        u = Vector((cos(i*tau/11), sin(i*tau/11), 0))
        foot = u*(4.3+.87*sin(i*4))+Vector((0, 0, .29))
        mid = u*2.72+Vector((0, 0, 1.01))
        limb(foot, mid, .24, .88, wood, 7)
        limb(mid, u*1.25+Vector((-.31, .08, 4.8+.8*sin(i))), .87, .48, light if i % 3 else dark, 7)
    for x, z in ((-.83, 3.46), (.91, 5.63)):
        for j, c in enumerate((light, dark, wood, dark)):
            part((x, -1.89-j*.09, z), (.91-j*.19, .28, 1.34-j*.25), c, 'ball', angle=.2)
    for sign in (1, -1):
        elbow = (sign*4.19, -1.17, 7.42+sign*.78)
        end = (sign*10, -2.06, 7.94+sign*.84)
        limb((0, 0, 4.43), elbow, 1.76, 1.08, wood)
        limb(elbow, end, 1.15, .54, wood)
        limb((sign*9.68, -2, end[2]), (sign*11, -.93, 11.67), .57, .32, wood)
        limb((sign*4, -1.07, elbow[2]), (sign*5.27, 0, 12.34), .81, .58, wood)
        limb((0, 0, 6.81), (sign*6.65, 6.3, 12.69), 1.24, .52, wood)
        x = 7.27+sign*1.01
        limb((x, -1.97, 1.03), (x, -1.97, 8.62), .066, .06, 0xE8BC7E)
        part((x, -1.97, 1.19), (.26, .26, .29), dark, 'ball')
    part((7.27, -1.97, 1.34), (2.54, .91, .19), light)
    for i in range(14):
        a = i*tau/14
        part((cos(a)*10.49, sin(a)*9.11, 12.01+sin(i*3.6)*.81),
             (10.31, 9.2, 7.59+sin(i*4)), (0x518860, 0x5E9C62, 0x73AC62)[i % 3], 'ball')
        for j in (-1, 1):
            part((cos(a+j*.113)*13.13, sin(a+j*.113)*11.21, 11.76+sin(i)*.81),
                 (4.96, 4.48, 4.73), 0x669D62 if j < 0 else 0x8CB862, 'ball')
    for i in range(9):
        a = i*tau/9
        part((cos(a)*6.93, sin(a)*6.44, 15.61+sin(i*3.3)),
             (12.13, 11.47, 8.83), 0x83B862 if i % 2 else 0x74AD5F, 'ball')
    part((-.84, .66, 18), (16.88, 16, 8.75), 0x94C965, 'ball')


def roll():
    # Baled straw with a two-turn spiral on both end caps.
    limb((0, -1.14, 1.1), (0, 1.14, 1.1), 1.07, 1.07, 0xEAB34B, 16)
    for k in range(22):
        a = k*tau/22
        x, z = 1.013*cos(a), 1.1+1.013*sin(a)
        limb((x, -1.13, z), (x, 1.13, z), .083, .08, 0xF8CA61 if k % 3 else 0xFFE8A5, 5)
    for s in (-1, 1):
        limb((0, s*.58, 1.1), (0, s*.72, 1.1), 1.13, 1.13, 0x945537, 16)
        for j in range(36):
            def point(k):
                r, a = .076+.025*k, k*pi/9
                return r*cos(a), s*1.146, 1.1+r*sin(a)
            limb(point(j), point(j+1), .056, .057, 0xFFDF81, 5)


def barn():
    red = 0xC9583E
    part((0, 0, 2.52), (9.74, 10.8, 5.04), red)
    for s in (-1, 1):
        part((s*2.68, 0, 6.66), (6.89, 12.29, .33), 0x476279, angle=s*.593)
        part((s*2.75, -6.135, 6.51), (6.74, .21, .32), cream, angle=s*.593)
        part((s*4.81, 0, 2.51), (.33, 11.12, 5.17), cream)
        for j in range(4):
            y = j*2.43-3.63
            part((s*5, y, 2.93), (.18, 1.61, 1.72), cream)
            part((s*5.07, y, 2.93), (.081, 1.31, 1.42), 0xFFDA79)
            part((s*5.12, y, 2.95), (.09, .093, 1.53), wood)
        part((0, s*5.42, 4.91), (9.96, .36, .31), cream)
        part((0, s*5.51, 2.28), (4.63, .24, 4.56), 0x983E37)
        for t in (-1, 1):
            part((2.33*t, s*5.61, 2.22), (.29, .235, 4.41), cream)
            part((0, s*(5.71+t*.053), 2.27), (.23, .14, 5.96), cream, angle=t*.79)
        part((0, s*5.34, 6.42), (1.94, .62, 1.96), cream)
        for j in range(5):
            part((0, s*5.64, 5.81+j*.3), (1.55, .21, .23), dark)
    for j in range(11):
        part((0, 0, 5.08+.283*j), (9.54-.818*j, 10.76, .29), red)
    part((0, 0, 8.37), (.51, 12.49, .31), 0x6A8A91)
    part((0, .2, 9.08), (2.54, 2.46, 2.64), cream)
    part((0, .2, 11), (4.26, 4.26, 1.82), 0x476279, 'cone', .04)
    part((0, .2, 12), (.51, .51, .51), amber, 'ball')


if __name__ == '__main__':
    if bpy.data.filepath or set(bpy.data.objects.keys()) - {'Cube', 'Camera', 'Light'}:
        raise RuntimeError('Start in an unsaved factory scene')
    bpy.context.scene.view_settings.view_transform = 'Standard'
    bpy.data.objects.remove(bpy.data.objects['Cube'], do_unlink=True)
    for name, fn, x in [('Sugarwing', star, -26), ('HillOak', oak, 0),
                        ('HayRoll', roll, -21), ('RedBarn', barn, 25)]:
        colors.clear()
        hollow.bm = bmesh.new()
        fn()
        for axis in (0, 1, 2):
            lo = min(v.co[axis] for v in hollow.bm.verts)
            hi = max(v.co[axis] for v in hollow.bm.verts)
            offset = lo if axis == 2 else (hi+lo)*.5
            for v in hollow.bm.verts:
                v.co[axis] = (v.co[axis]-offset)*round(2*(hi-lo))*.5/(hi-lo)
        export_mesh(hollow.bm, name, x)
