"""Blender 5.3 --factory-startup --background --python Tools/meadow/hollow.py"""
import bpy
import bmesh
import sys
from math import sin, cos, tau
from mathutils import Matrix
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cottages import colors, slot, export_mesh

walnut, edge, honey, gold = 0x985C43, 0x593846, 0xD9854D, 0xFFD677
ivory, celadon = 0xFFF0CD, 0x72C5BB


def part(at, dims, c, shape='box', taper=1, angle=0, tilt=0):
    m = (Matrix.Translation(at) @ Matrix.Rotation(angle, 4, 'Y') @
         Matrix.Rotation(tilt, 4, 'X') @ Matrix.Diagonal((*dims, 1)))
    if shape == 'box':
        created = bmesh.ops.create_cube(bm, size=1, matrix=m)
    elif shape == 'ball':
        created = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=.5, matrix=m)
    else:
        created = bmesh.ops.create_cone(bm, segments=12, radius1=.5, radius2=.5*taper,
                              depth=1, cap_ends=True, matrix=m)
    material = slot(c)
    for v in created['verts']:
        for face in v.link_faces:
            face.material_index = material


def cup(x, y, z):
    part((x, y, z+.19), (.32, .32, .38), ivory, 'cone', 1.28)
    part((x, y, z+.24), (.388, .388, .067), celadon, 'cone', 1.06)
    part((x, y, z+.381), (.35, .35, .015), edge, 'cone')


def tea():
    # Planks, corner strips and nail heads on the serving box
    part((0, 0, .52), (2.37, 1.31, 1.03), edge)
    for j in range(3):
        part((0, 0, .22+.31*j), (2.39, 1.37, .28), walnut if j != 1 else 0xAD6747)
    for x in (-1.04, 1.04):
        part((x, 0, .54), (.18, 1.45, 1.08), honey)
        for z in (.19, .87):
            part((x, -.73, z), (.071, .032, .071), gold, 'ball')
    part((0, 0, 1.11), (2.5, 1.49, .16), honey)
    # Enamel hurricane lamp with a flared shade, wire cage and hanging handle
    x = -.43
    for z, d, h, taper, c in [
            (1.29, .82, .21, .83, edge), (1.42, .69, .065, 1, gold),
            (1.51, .56, .14, .86, walnut), (2.06, .67, 1.02, 1.11, 0xFFF89D),
            (2.61, 1.07, .19, .62, 0xBE573A), (2.74, .66, .09, .83, gold),
            (2.87, .43, .19, .85, edge), (2.99, .53, .07, .95, honey)]:
        part((x, 0, z), (d, d, h), c, 'cone', taper)
    for s in (-1, 1):
        part((x+s*.412, 0, 2.03), (.07, .08, 1.28), edge, angle=s*.045)
        part((x+s*.275, 0, 3.075), (.042, .055, .74), edge, angle=-s*.31)
        part((x+s*.17, -.37+s*.019, 2.04), (.041, .051, .98), honey, angle=-s*.46)
    part((x, 0, 3.42), (.37, .071, .061), walnut)
    cup(.61, -.23, 1.19)
    for i in range(2):
        part((.54, .12+i*.102, 1.22), (.057, .058, .91), edge, angle=1.5708)


def study():
    # Two drawers, brass pulls, five bound volumes and a lidded case
    for x in (-1.45, 1.45):
        for y in (-.51, .51):
            part((x, y, .22), (.32, .31, .44), edge)
    part((0, 0, 1.05), (3.4, 1.4, 1.59), edge)
    for z in (.68, 1.43):
        part((0, -.05, z), (3.24, 1.45, .684), walnut)
        part((0, -.78, z), (3.04, .053, .51), honey)
        for x in (-.99, .99):
            part((x, -.83, z), (.28, .16, .211), edge, 'ball')
            part((x, -.93, z), (.21, .16, .19), gold, 'ball')
    part((0, 0, 1.94), (3.65, 1.59, .22), honey)
    for j, c in enumerate((celadon, 0xDB6555, gold, 0x607DAC, 0x849C67)):
        x, h = -1.38+.347*j, .94+.149*sin(j*1.7)
        part((x, 0, 2.05+h/2), (.312, .81, h), c)
        part((x, .037, 2.05+h), (.21, .672, .015), ivory)
        for z in (2.19, 1.92+h):
            part((x, -.412, z), (.29, .031, .042), ivory)
    part((1, 0, 2.31), (1.01, .9, .52), walnut)
    part((1, 0, 2.58), (1.09, .97, .13), gold)
    part((1, -.46, 2.465), (.18, .09, .24), edge)
    # The shelf is mounted above the cabinet on the same wall.
    part((0, .28, 3.65), (3.32, 1.06, .15), honey)
    for x in (-1.29, 1.29):
        part((x, .55, 3.44), (.17, .46, .35), walnut)
    cup(-.93, .19, 3.725)
    part((.68, .27, 4), (.62, .62, .62), celadon, 'ball')
    part((.68, .27, 4.31), (.32, .32, .28), celadon, 'cone', .73)
    part((.68, .27, 4.46), (.33, .33, .07), ivory, 'cone')
    part((.74, .27, 4.76), (.047, .05, .78), 0x82AC63, angle=.18)
    for j in range(5):
        a = j*tau/5
        part((.81+cos(a)*.18, .25, 5.14+sin(a)*.18), (.23, .14, .24), 0xFF9682, 'ball')
    part((.81, .18, 5.14), (.21, .17, .21), gold, 'ball')


if __name__ == '__main__':
    if bpy.data.filepath or set(bpy.data.objects.keys()) - {'Cube', 'Camera', 'Light'}:
        raise RuntimeError('Start with an unsaved factory scene')
    bpy.context.scene.view_settings.view_transform = 'Standard'
    bpy.data.objects.remove(bpy.data.objects['Cube'], do_unlink=True)
    for name, fn, offset in [('Lantern', tea, -2), ('Cabinet', study, 2)]:
        colors.clear()
        bm = bmesh.new()
        fn()
        export_mesh(bm, name, offset)
