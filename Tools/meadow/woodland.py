"""Blender 5.3 --factory-startup --background --python Tools/meadow/woodland.py
Dawn woodland. Metres, front toward -Y. Vertex palette, no external textures.
"""
import sys
from math import cos, sin, tau, pi, sqrt
from pathlib import Path
import bpy
import bmesh

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hollow
from cottages import colors, export_mesh, slot
from twilight import limb, part

bark, dark, honey, blond = 0x996044, 0x603D37, 0xC5844B, 0xE7B875
moss, leaf, mint = 0x437E59, 0x699E54, 0x97BF60
ivory, paper, orange = 0xFFF1C9, 0xF2D599, 0xF98746


def sculpt():
    # Build a continuous trunk with a deep open arch. The front has a reveal,
    # a curved lintel and an inset inner wall, all sharing the boundary loop.
    bm = hollow.bm
    def v(x, y, z):
        return bm.verts.new((x, y, z))

    def face(points, color):
        bm.faces.new(points).material_index = slot(color)

    def band(first, second, color):
        for i in range(len(first)):
            face([first[i-1], first[i], second[i], second[i-1]], color)

    front = 16
    arc = [(.577*(2*i/front-1)) for i in range(front+1)]
    arc += [.577+(tau-1.154)*i/36 for i in range(1, 36)]
    rows = []
    for j, (height, width) in enumerate(((0, 3.68), (.32, 3.59), (2.44, 3.54),
                                          (5.49, 3.31), (9.24, 3.23), (13.35, 3.78))):
        row = []
        for i, a in enumerate(arc):
            z = height
            if i <= front and j == 2:
                z += 1.86*sqrt(max(0, 1-(sin(a)/sin(.577))**2))
            r = width + (.12*sin(a*11+j*.21) if i > front else 0)
            row.append(v(r*sin(a), -r*cos(a), z))
        if j:
            for i in range(len(row)):
                if j == 2 and 0 < i <= front:
                    continue
                prev = rows[-1]
                c = (0xAD6C47, 0xA56543, 0x945B42, 0xA56A46, 0x9D6041)[i % 5]
                face([prev[i-1], prev[i], row[i], row[i-1]], c)
        rows.append(row)
    face(rows[0], dark)
    face(rows[-1], bark)
    rim = rows[1][:front+1]+rows[2][:front+1][::-1]
    inner = [v(p.co.x*.93, -.73, p.co.z) for p in rim]
    band(rim, inner, 0x795041)
    face(inner, 0x4B3535)
    for i in range(1, front+1):
        a, b = rows[2][i-1].co, rows[2][i].co
        limb(a, b, .14, .14, dark, 8)
    for i in (0, front):
        foot = rows[1][i].co.lerp(rows[2][i].co, .02)
        limb(foot, rows[2][i].co, .18, .14, dark)
    # Knotted burls and root flare around the back and sides.
    for i in range(11):
        a = .95+i*(tau-1.9)/10
        x, y = sin(a), -cos(a)
        c = honey if i % 3 == 0 else bark
        limb((x*6.42, y*6.42, .23), (x*3.41, y*3.41, 1.52), .21, .91, c)
        limb((x*3.47, y*3.47, 1.35), (x*2.62, y*2.62, 6.1), .91, .45, c)
        limb((x*1.1, y*1.1, 8.91), (x*7.54, y*7.54, 13.37), 1.17, .59, bark)
    for x, y, z in ((-2.62, -2.27, 2.84), (.23, -3.29, 6.44), (2.52, -2.23, 8.86)):
        for j, c in enumerate((honey, dark, bark, dark)):
            part((x, y-j*.08, z), (.77-.17*j, .36, 1.22-.25*j), c, 'ball', angle=.29)


def window(x, y, base, scale):
    # Rounded head, jambs and a sloped wood sill.
    def p(u, w):
        return x+u*scale, y, base+w*scale
    part(p(0, 1.38), (1.51*scale, .34, 1.54*scale), dark, 'ball')
    part(p(0, .73), (1.48*scale, .306, 1.433*scale), dark)
    part((x, y-.173, base+1.41*scale), (1.31*scale, .16, 1.31*scale), 0xA5CBD0, 'ball')
    part((x, y-.19, base+.71*scale), (1.29*scale, .15, 1.41*scale), 0x5E7273)
    for sign in (-1, 1):
        part(p(sign*.74, .72), (.21*scale, .62, 1.56*scale), honey)
    for i in range(12):
        def point(k):
            return p(.735*cos(pi*k/12), 1.41+.735*sin(pi*k/12))
        limb(point(i), point(i+1), .12*scale, .125*scale, blond, 8)
    part((x, y-.27, base+scale), (.12*scale, .126, 2.13*scale), honey)
    part((x, y-.28, base+1.19*scale), (1.49*scale, .161, .12*scale), blond)
    part(p(0, 0), (1.94*scale, .91, .21*scale), honey)


def lantern(x, y, z, s):
    part((x, y, z), (.72*s, .71*s, 1.15*s), paper)
    for sign in (-1, 1):
        part((x, y, z+sign*.59*s), (.91*s, .87*s, .148*s), dark)
        for t in (-1, 1):
            part((x+sign*.361*s, y+t*.343*s, z), (.085*s, .092*s, 1.13*s), bark)
        part((x, y-.363*s, z+sign*.39*s), (.663*s, .049*s, .062*s), honey)


def cap(x, y, z, r, color):
    part((x, y, z), (2*r, 2*r, .52*r), ivory, 'ball')
    part((x, y, z+.223*r), (2.04*r, 2.04*r, .879*r), color, 'ball')
    for i in range(9):
        a = i*tau/9
        part((x+r*.77*sin(a), y-r*.77*cos(a), z+.49*r), (.27*r, .249*r, .181*r), ivory, 'ball')
    part((x-.16*r, y, z+.642*r), (.45*r, .42*r, .09*r), ivory, 'ball')


def canopy():
    for i in range(16):
        a = i*tau/16
        x, y = cos(a), sin(a)
        z = 14.35+.84*sin(i*2.61)
        part((x*8.42, y*8.42, z), (9.71, 9.22, 6.82),
             (0x5E9C62, 0x438760, 0x78AD5F)[i % 3], 'ball')
        for j in (-1, 1):
            part((x*10.85-y*j*1.9, y*10.85+x*j*1.9, z-.89+j*.39),
                 (4.38, 4.86, 4.05), moss if j == 1 else 0x78AC6C, 'ball')
    for i in range(8):
        a = i*tau/8
        part((cos(a)*5.1, sin(a)*5.1, 17.2+.66*sin(3*a)),
             (12.18, 11.96, 7.08), 0x71B06B if i % 2 else 0x87BD67, 'ball')
    part((.4, -.2, 19.46), (15.41, 16.27, 7.38), 0x99C779, 'ball')


def house():
    sculpt()
    canopy()
    window(-.07, -3.48, 9.38, 1.2)
    window(-1.84, -2.98, 6.91, .89)
    window(2.21, -2.71, 5.91, .69)
    cap(3.43, -1.89, 7.87, 1.94, orange)
    for i in range(3):
        y = -3.28-i*.56
        z = 5.16-i*.18
        limb((-3.37-i*.096, y, z), (3.39+i*.096, y, z), .37, .36, bark, 14)
        for t in (-1, 1):
            limb((t*(3.34+i*.096), y, z), (t*(3.46+i*.096), y, z), .273, .255, blond)
    for i in range(21):
        x = -3.32+i*.33
        for j in range(2):
            part((x, -3.23-.73*j, 5.43+.22*sin(i*1.47)-.17*j),
                 (.85, 1.31, .48), (mint, moss, 0x50A288)[(i+j) % 3], 'ball', angle=sin(i)*.4)
        if i % 6 == 1:
            for k in range(4):
                part((x+.12*sin(k), -4.76, 5.03-k*.21), (.36, .21, .53),
                     0x47866A if k % 2 else leaf, 'ball', angle=.6*(-1)**k)
    for sign in (-1, 1):
        limb((sign*2.57, -4.39, 4.79), (sign*2.57, -4.39, 3.97), .055, .05, dark)
        lantern(sign*2.57, -4.39, 3.31, 1)
    # Ground-level apron and three steps off the right side.
    for i in range(15):
        part(((i-7)*.51, -5.08, .417), (.49, 4.74, .256), honey if i % 2 else 0xD4995F)
    for i in range(3):
        part((3.98+i*.41, -5.6, .33-i*.116), (.405, 1.94, .214), honey)
    for j in (-1, 1):
        part((4.28, -5.6+j*.72, .123), (1.57, .17, .135), dark, angle=.189)
        part((j*1.36, -5.68, 1.36), (.24, 1.09, .19), dark)
    for s in (-1, 1):
        part((0, -5.33+s*1.96, .184), (7.62, .31, .344), dark)
        for j in (-1, 1):
            part((s*1.36, -5.68+j*.31, .99), (.18, .191, .91), bark)
    for i in (-1, 0, 1):
        part((0, -5.67+i*.39, 1.48), (3.66, .374, .161), blond)
    lantern(-3.64, -7.84, .506, .72)


def picnic():
    # A round table, a slatted chair and one stool.
    limb((0, 0, .05), (0, 0, 1.16), .21, .16, bark)
    limb((0, 0, .01), (0, 0, .17), .67, .35, honey)
    limb((0, 0, 1.12), (0, 0, 1.33), 1.23, 1.23, honey, 24)
    limb((0, 0, 1.31), (0, 0, 1.39), 1.18, 1.15, blond, 24)
    for j in range(4):
        x, y = sin(j*pi/2+.78)*.56, cos(j*pi/2+.78)*.56
        limb((1.92+x, y, 0), (1.92+x, y, .73), .087, .071, dark)
        limb((-1.89+x, y, 0), (-1.89+x, y, .72), .087, .071, dark)
    limb((1.92, 0, .66), (1.92, 0, .84), .67, .65, honey, 16)
    part((-1.89, 0, .77), (1.21, 1.19, .162), honey)
    for sign in (-1, 1):
        part((-2.39, sign*.49, 1.1), (.135, .13, 1.67), bark)
    for j in range(2):
        part((-2.4, 0, 1.32+j*.39), (.189, 1.22, .292), blond)


def fungi():
    for x, y, s, c in [(-.69, .08, .57, 0xF7A8B8), (.58, .28, .73, orange),
                        (-.06, -.49, .375, 0xF9D55C)]:
        limb((x, y, .01), (x, y, s*1.34), .38*s, .29*s, ivory)
        cap(x, y, s*1.34, s, c)


if __name__ == '__main__':
    if bpy.data.filepath or set(bpy.data.objects.keys()) - {'Cube', 'Camera', 'Light'}:
        raise RuntimeError('Start in a new unsaved factory scene')
    bpy.context.scene.view_settings.view_transform = 'Standard'
    bpy.data.objects.remove(bpy.data.objects['Cube'], do_unlink=True)
    for name, fn, x in [('Hearthwood', house, 0), ('LogTable', picnic, 17),
                        ('Toadstools', fungi, -16)]:
        colors.clear()
        hollow.bm = bmesh.new()
        fn()
        for axis in (0, 1, 2):
            lo = min(v.co[axis] for v in hollow.bm.verts)
            hi = max(v.co[axis] for v in hollow.bm.verts)
            origin = lo if axis == 2 else (hi+lo)*.5
            for v in hollow.bm.verts:
                v.co[axis] = (v.co[axis]-origin)*round(2*(hi-lo))*.5/(hi-lo)
        export_mesh(hollow.bm, name, x)
