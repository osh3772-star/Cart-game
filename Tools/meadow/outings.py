"""Blender 5.3 --factory-startup --background --python Tools/meadow/outings.py
Metres, bottom-centre pivots. Front faces Blender -Y, Unity -Z.
"""
from pathlib import Path
from math import cos, sin, tau, pi
import sys
import bpy
import bmesh

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hollow
from cottages import colors, export_mesh

part = hollow.part
wood, edge, oak, cream = 0xB87654, 0x744239, 0xDD995D, 0xFFF6DE
peach, mint, lemon, plum = 0xF58482, 0x60B9A8, 0xFCE38A, 0x59445F


def picnic():
    # One continuous mat under the chairs and table
    part((0, 0, .022), (6, 4.5, .044), 0xF7A8B8)
    for s in (-1, 1):
        for t in (-1, 1):
            part((s*1.01, t*.69, .5), (.19, .19, .926), wood)
        part((0, s*.71, .85), (2.15, .14, .25), edge)
        x = s*1.97
        for i in (-1, 1):
            part((x-s*.42, i*.42, .37), (.14, .138, .66), wood)
            part((x+s*.46, i*.42, .82), (.14, .14, 1.56), wood)
        part((x, 0, .72), (1.04, 1.08, .14), oak)
        for j in range(2):
            part((x+s*.46, 0, 1.18+j*.34), (.151, 1.094, .25), oak)
        for y in (-.4, .4):
            part((x+s*.54, y, 1.52), (.036, .072, .072), lemon, 'ball')
    for i in range(7):
        part((0, (i-3)*.28, 1.01), (2.62, .266, .145), oak if i%2 else 0xE7AD70)
    for x, y, w in ((-.76, -.2, .78), (.78, -.19, .83), (0, .49, .48)):
        part((x, y, 1.115), (w, w, .067), cream, 'cone', 1.04)
        part((x, y, 1.15), (.81*w, .81*w, .018), 0xF5DEBA, 'cone')
    for x in (-.81, .72):
        for i in range(3):
            part((x+.129*cos(i*2.094), -.19+.132*sin(i*2.094), 1.238),
                 (.287, .28, .19), (peach, lemon, mint)[i], 'ball')
    # Tea cup, water tumbler and spouted pot
    hollow.cup(-.81, .52, 1.073)
    part((.85, .52, 1.287), (.298, .298, .415), 0xA0DFED, 'cone', 1.13)
    part((.85, .52, 1.504), (.35, .35, .03), cream, 'cone')
    part((0, .49, 1.435), (.68, .64, .594), 0x69B9AD, 'ball')
    part((0, .49, 1.719), (.44, .44, .072), mint, 'cone', .72)
    part((0, .49, 1.817), (.133, .133, .136), cream, 'ball')
    part((.339, .49, 1.526), (.244, .244, .418), mint, 'cone', .56, .758)
    part((-.32, .49, 1.471), (.272, .11, .331), edge, 'ball')


def stall(tint):
    for x in (-2.06, 2.06):
        for y in (-1.08, 1.08):
            part((x, y, 1.62), (.21, .21, 3.24), wood)
        part((x, 0, 3.16), (.27, 2.57, .22), edge)
        part((x, 0, 3.6), (.23, .25, .76), oak)
    for i in range(11):
        part(((i-5)*.372, -.71, .549), (.363, .682, 1.078), wood if i%2 else oak)
    part((0, -.71, 1.157), (4.59, 1.06, .168), 0xEAAF6F)
    for h in (.19, .948):
        part((0, -1.074, h), (4.18, .121, .133), edge)
    # Back bar with two shelves of coloured bottles
    for j in range(2):
        z = 1.26+j*.79
        part((0, 1.01, z), (4.23, .45, .141), oak)
        for i in range(8):
            x = (i-3.5)*.443
            c = [mint, 0xF7A8B8, lemon, 0x72A2CE][(j+i)%4]
            part((x, 1, z+.24), (.236, .236, .35), c, 'cone', .93)
            part((x, 1, z+.452), (.126, .126, .166), c, 'cone')
            part((x, 1, z+.243), (.241, .241, .128), cream, 'cone')
    for j in range(3):
        x = (j-1)*1.15
        part((x, -.74, 1.31), (1.114, .756, .15), edge)
        for i in range(6):
            part((x+(i%3-1)*.308, -.915+(i//3)*.336, 1.47),
                 (.32, .31, .32), [0xF35F61, lemon, 0xA9D47E][j], 'ball')
    for j in range(9):
        x = (j-4)*.55
        c = tint if j%2==0 else cream
        for side in (-1, 1):
            part((x, side*.73, 3.56), (.543, 1.774, .135), c, tilt=-side*.57)
        part((x, -1.466, 3.016), (.515, .115, .392), c)
        part((x, -1.466, 2.827), (.54, .113, .356), c, 'ball')


def gallery():
    # A 12 m bay. Six stepped benches, side braces and a scalloped two-tone canopy.
    for i in range(6):
        y, z = (i-2.5)*.966, .62+i*.61
        part((0, y, z/2), (11.96, .954, z), edge)
        part((0, y, z+.036), (12, .959, .125), oak)
        part((0, y+.12, z+.314), (11.64, .48, .244), (peach, mint, lemon)[i%3])
        part((0, y+.33, z+.59), (11.6, .13, .42), wood)
    for x in (-5.74, 5.74):
        part((x, 2.88, 3.51), (.32, .35, 6.96), edge)
        part((x, -2.91, 3.08), (.24, .25, 6.1), wood)
        part((x, 0, 6.411), (.28, 6.82, .24), edge, tilt=.135)
        part((x, 0, 2.92), (.13, 6.63, .16), cream, tilt=.556)
    for i in range(12):
        x = i-5.5
        c = mint if i%2 else 0xACDFBE
        part((x, 0, 6.62), (.993, 7.024, .23), c, tilt=.135)
        part((x, -3.403, 5.992), (.99, .191, .37), c)
        part((x, -3.403, 5.82), (.986, .184, .398), c, 'ball')
    part((0, -3.29, .36), (12, .28, .717), plum)
    part((0, -3.29, .75), (11.99, .304, .108), lemon)


if __name__ == '__main__':
    if bpy.data.filepath or set(bpy.data.objects.keys()) - {'Cube', 'Camera', 'Light'}:
        raise RuntimeError('Start in an unsaved default scene')
    bpy.context.scene.view_settings.view_transform = 'Standard'
    bpy.data.objects.remove(bpy.data.objects['Cube'], do_unlink=True)
    for name, fn, x in [('Picnic', picnic, -14), ('Market', lambda: stall(peach), -6),
                        ('Gallery', gallery, 5)]:
        colors.clear()
        hollow.bm = bmesh.new()
        fn()
        # Snap outside eaves to the modular grid, keeping the pivot below the centre.
        for axis in (0, 1):
            lo = min(v.co[axis] for v in hollow.bm.verts)
            hi = max(v.co[axis] for v in hollow.bm.verts)
            span = round(2*(hi-lo))*.5
            for v in hollow.bm.verts:
                v.co[axis] = (v.co[axis]-(hi+lo)*.5)*span/(hi-lo)
        export_mesh(hollow.bm, name, x)
