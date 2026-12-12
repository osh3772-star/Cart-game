"""Blender 5.3 headless build of course03: game meshes, editable .blend, review renders, meshes.bin."""
import bpy, bmesh, math, json, random, struct, sys, gzip, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import sin, cos, pi
import numpy as np

SRC = Path(__file__).resolve().parent
O = Path(os.environ.get('COURSE03_OUT', SRC.parent.parent / 'Builds' / 'course03-art'))   # .blend and renders (not committed)
O.mkdir(parents=True, exist_ok=True)
sys.path.insert(0, str(SRC))
import layout as lay
import terrain as ter
W = lay.WORK
cfg = json.loads((W / 'route.json').read_text())
P = [Vector((x, z, y)) for x, y, z in cfg['points']]; N = len(P); L = cfg['length']
BANK = cfg['bank']; WL = cfg['water']; SB = cfg['bridge']; SEC = cfg['sectors']
XY = np.array([[p.x, p.y] for p in P])
T = np.load(W / 'terrain.npz'); HG = T['H'].astype(float); DG = T['d'].astype(float); DSG = T['ds'].astype(float)
GX0 = float(T['x0']); GY0 = float(T['y0']); CELL = float(T['cell'])
rng = random.Random(30311)
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
RENDER = 'norender' not in args

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
sc = bpy.context.scene; sc.name = 'course03'
sc.unit_settings.system = 'METRIC'; sc.world = bpy.data.worlds.new('Valley morning')
Z = Vector((0, 0, 1))


def linear(x):
    x = x / 255; return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4


colors = {
    'Asphalt': '5A6169', 'RoadSide': '3E4950', 'Curb': 'E8915C', 'Cream': 'FFF3DA', 'Line': 'FFF8E8', 'Butter': 'F6E2A4',
    'GridInk': '2E3B42', 'Marine': '274764', 'Boost': 'F29A38', 'BoostLight': 'FFDE77',
    'Meadow': 'B4D98F', 'Meadow2': 'A8D18B', 'RoadGrass': '9FC985', 'Slope': '86B676', 'Hill': 'A1D29E', 'Hill2': '92C997',
    'BankGrass': '9CCB8E', 'Bank': 'CDC3A0', 'Path': 'DDC89E', 'FieldSoil': 'B99B6A',
    'Sandstone': 'D7BF8C', 'Earth': 'C6A675', 'DeepEarth': '8C765E',
    'Stream': '7FD0E2', 'StreamEdge': 'A6E0E6', 'PondLight': '8AD3DF', 'PondDeep': '5FB6CF', 'Wave': 'DDF4F2',
    'StoneA': 'CBC5B7', 'StoneB': 'A9ABA4', 'StoneC': 'DAC8B5', 'StoneD': '939A9E',
    'Bark': '9B7A5C', 'TrunkPink': 'D9B1A5', 'Mint1': '8FD3B4', 'Mint2': 'AADEC1', 'Mint3': '78C3A3',
    'Leaf1': '86C283', 'Leaf2': '9ACB86', 'Leaf3': '74B27E', 'Leaf4': 'ADD38C', 'Bush': '7DBA86', 'Bush2': '95C98C',
    'Pink': 'F4A6B8', 'Stem': '79A86A', 'Pink2': 'F8C6D0', 'FlowerCream': 'FFF4D8', 'FlowerBlue': 'A9CBEF', 'FlowerGold': 'F2C35A',
    'Plume': 'F2DFB4', 'Reed': 'B5C47E', 'Gold1': 'EDCB6E', 'Gold2': 'E2BA5C', 'Gold3': 'F4DA8C', 'Bund': 'C9A877',
    'Plaster': 'F6EBD0', 'Timber': '8E6B52', 'TimberDark': '6C5243', 'Straw': 'E8C88B', 'StrawShade': 'CFAE73',
    'Window': '667F8A', 'Paper': 'F4E8CC', 'Plank': 'BC8E64', 'PlankDark': '977050', 'Lantern': 'F7E2AE',
    'Banner': 'F7ECD4', 'Honey': 'E3A93F', 'HoneyLight': 'F6D27A', 'Bubble': 'CFEFF5', 'Coral': 'E6765B', 'Sign': '3F6C73', 'Mount1': 'BFDCCD', 'Mount2': 'C9D4E8', 'Ground': 'C9D8C6',
}


def rgb(k): return tuple(linear(int(colors[k][j:j + 2], 16)) for j in (0, 2, 4))


mats = {}


def mat(k):
    if k not in mats:
        m = bpy.data.materials.new(k); b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        col = rgb(k) + (1.,); m.diffuse_color = col; b.inputs['Base Color'].default_value = col
        b.inputs['Roughness'].default_value = .85; b.inputs['Specular IOR Level'].default_value = .19
        if k in ('Stream', 'StreamEdge', 'PondLight', 'PondDeep'):
            b.inputs['Roughness'].default_value = .18; b.inputs['Specular IOR Level'].default_value = .5
        mats[k] = m
    return mats[k]


class Batch:
    def __init__(self, name): self.name = name; self.v = []; self.f = []; self.col = []; self.smooth = []

    def add(self, verts, faces, color, smooth=False):
        off = len(self.v); self.v.extend([tuple(map(float, v)) for v in verts])
        self.f.extend([tuple(off + i for i in f) for f in faces])
        self.col.extend(color if isinstance(color, list) else [color] * len(faces)); self.smooth.extend([smooth] * len(faces))

    def bake(self):
        me = bpy.data.meshes.new(self.name); me.from_pydata(self.v, [], self.f); me.update()
        ob = bpy.data.objects.new(self.name, me); sc.collection.objects.link(ob); keys = list(dict.fromkeys(self.col))
        for k in keys: me.materials.append(mat(k))
        me.polygons.foreach_set('material_index', np.array([keys.index(k) for k in self.col], dtype=np.int32))
        me.polygons.foreach_set('use_smooth', np.asarray(self.smooth, dtype=bool)); return ob


NAMES = ['Road', 'Verge', 'RoadPaint', 'BoostPads', 'Skirt', 'Water', 'Waves', 'Rocks', 'Bridge', 'Fences',
         'Hut', 'Field', 'Pampas', 'Flowers', 'Trees', 'Bushes', 'LandmarkTree', 'StartGate', 'Wayfinding', 'DistantHills']
groups = {n: Batch(n) for n in NAMES}

# ---------------------------------------------------------------- route helpers
def basis(i):
    d = P[(i + 1) % N] - P[(i - 1) % N]; d.z = 0; d.normalize(); return d, Vector((d.y, -d.x, 0))


def at(s):
    u = (s % L) / L * N; i = int(u) % N; t = u - int(u); j = (i + 1) % N
    p = P[i].lerp(P[j], t); d0, _ = basis(i); d1, _ = basis(j); d = d0.lerp(d1, t).normalized()
    return p, d, Vector((d.y, -d.x, 0)), BANK[i] * (1 - t) + BANK[j] * t


def surf(s, x, h=0.0):
    p, d, r, b = at(s); return p + r * x + Z * (h + b * max(-6, min(6, x)))


def verge_h(s, x):
    p, d, r, b = at(s); return p.z + b * max(-6, min(6, x)) - .32 * min(1, max(0, (abs(x) - 6) / 1.45))


def rel(s): return (s - SB + L / 2) % L - L / 2


def grid_sample(G, x, y):
    fx = (np.asarray(x, float) - GX0) / CELL; fy = (np.asarray(y, float) - GY0) / CELL
    i = np.clip(np.floor(fx).astype(int), 0, G.shape[1] - 2); j = np.clip(np.floor(fy).astype(int), 0, G.shape[0] - 2)
    tx = np.clip(fx - i, 0, 1); ty = np.clip(fy - j, 0, 1)
    return G[j, i] * (1 - tx) * (1 - ty) + G[j, i + 1] * tx * (1 - ty) + G[j + 1, i] * (1 - tx) * ty + G[j + 1, i + 1] * tx * ty


def hgt(x, y): return float(grid_sample(HG, x, y))


def road_d(x, y): return float(np.sqrt(((XY - (x, y)) ** 2).sum(1)).min())


def gp(x, y, dz=0.0): return Vector((x, y, hgt(x, y) + dz))


# ---------------------------------------------------------------- primitive helpers
def box(g, p, axes, sizes, col):
    p = Vector(p); a, b, c = [Vector(q) * v * .5 for q, v in zip(axes, sizes)]
    vv = [p - a - b - c, p + a - b - c, p + a + b - c, p - a + b - c, p - a - b + c, p + a - b + c, p + a + b + c, p - a + b + c]
    g.add(vv, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], col)


I3 = (Vector((1, 0, 0)), Vector((0, 1, 0)), Z)


def yaw_axes(t): return (Vector((cos(t), sin(t), 0)), Vector((-sin(t), cos(t), 0)), Z)


def cube(g, p, sz, col): box(g, p, I3, sz, col)


def rod(g, a, b, ra, rb, col, sides=10):
    a = Vector(a); b = Vector(b); d = (b - a).normalized(); u = d.cross(Z)
    if u.length < .001: u = Vector((1, 0, 0))
    u.normalize(); v = d.cross(u)
    ring = [u * cos(2 * pi * k / sides) + v * sin(2 * pi * k / sides) for k in range(sides)]
    vv = [a + q * ra for q in ring] + [b + q * rb for q in ring]; ff = [tuple(reversed(range(sides))), tuple(range(sides, 2 * sides))]
    ff.extend((k, (k + 1) % sides, (k + 1) % sides + sides, k + sides) for k in range(sides)); g.add(vv, ff, col)


def ell(g, p, r, col, segments=12, nr=6, seed=0, smooth=True):
    x, y, z = p; rx, ry, rz = r; verts = [(x, y, z + rz)]; faces = []; rings = []
    for j in range(1, nr):
        lat = pi * j / nr; row = []
        for k in range(segments):
            a = 2 * pi * (k + .28 * (j % 2)) / segments; f = 1 + .038 * sin(3 * a + seed) * sin(lat) + .023 * cos(5 * a - 2 * lat + seed)
            row.append(len(verts)); verts.append((x + rx * sin(lat) * cos(a) * f, y + ry * sin(lat) * sin(a) * f, z + rz * cos(lat)))
        rings.append(row)
    for k in range(segments): faces.append((0, rings[0][k], rings[0][(k + 1) % segments]))
    for a, b in zip(rings, rings[1:]):
        for k in range(segments): faces.append((a[k], b[k], b[(k + 1) % segments], a[(k + 1) % segments]))
    bottom = len(verts); verts.append((x, y, z - rz))
    for k in range(segments): faces.append((bottom, rings[-1][(k + 1) % segments], rings[-1][k]))
    g.add(verts, faces, col, smooth)


def band(g, s0, s1, x0, x1, h, col, step=.65):
    """Flat strip on the road plane between right offsets x0 < x1."""
    n = max(1, math.ceil((s1 - s0) / step)); vv = []; ff = []
    for k in range(n + 1):
        s = s0 + (s1 - s0) * k / n; vv.extend([surf(s, x1, h), surf(s, x0, h)])
    for k in range(n): ff.append((2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1))
    g.add(vv, ff, col)


def sweep(g, s0, s1, x0, x1, h0, h1, col, step=.8):
    """Rectangular beam along the route: lateral x0<x1, height h0<h1 above the road plane."""
    n = max(1, math.ceil((s1 - s0) / step)); vv = []; ff = []
    for k in range(n + 1):
        s = s0 + (s1 - s0) * k / n; vv.extend([surf(s, x0, h0), surf(s, x1, h0), surf(s, x1, h1), surf(s, x0, h1)])
    for k in range(n):
        a = 4 * k; b = 4 * (k + 1)
        for j in range(4): ff.append((a + j, b + j, b + (j + 1) % 4, a + (j + 1) % 4))
    ff.append((0, 1, 2, 3)); ff.append((4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)); g.add(vv, ff, col)


def polygon(g, pts, z, col):
    pts = [tuple(p) for p in pts]; ctr = np.mean(pts, axis=0); n = len(pts)
    area = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n))
    g.add([(*ctr, z)] + [(x, y, z) for x, y in pts], [(0, 1 + i, 1 + (i + 1) % n) if area > 0 else (0, 1 + (i + 1) % n, 1 + i) for i in range(n)], col)


# ---------------------------------------------------------------- road, verge, paint
g = groups['Road']; v = []; faces = []; cc = []
for i, p in enumerate(P):
    d, r = basis(i); b = BANK[i]; R = p + r * 6 + Z * 6 * b; Lf = p - r * 6 - Z * 6 * b
    v.extend([R, Lf, Lf - Z * .27, R - Z * .27])
for i in range(N):
    a = i * 4; b = ((i + 1) % N) * 4
    for f, col in [((a, b, b + 1, a + 1), 'Asphalt'), ((a + 1, b + 1, b + 2, a + 2), 'RoadSide'), ((a + 2, b + 2, b + 3, a + 3), 'RoadSide'), ((a + 3, b + 3, b, a), 'RoadSide')]:
        faces.append(f); cc.append(col)
g.add(v, faces, cc)

for i in range(N):
    s0 = i * L / N; s1 = (i + 1) * L / N
    if abs(rel((s0 + s1) / 2)) < 8.6: continue
    for side in (-1, 1):
        a = surf(s0, side * 5.995, -.016); b = surf(s1, side * 5.995, -.016)
        c = surf(s1, side * 7.45); c.z = verge_h(s1, side * 7.45); e = surf(s0, side * 7.45); e.z = verge_h(s0, side * 7.45)
        groups['Verge'].add([a, b, c, e], [(0, 1, 2, 3) if side < 0 else (3, 2, 1, 0)], 'RoadGrass')

paint = groups['RoadPaint']
CURBS = 240
for side in (-1, 1):
    for i in range(CURBS):
        s0 = i * L / CURBS; s1 = (i + 1) * L / CURBS
        if abs(rel(s0)) < 9.4 or abs(rel(s1)) < 9.4: continue
        band(paint, s0, s1, min(side * 5.48, side * 5.98), max(side * 5.48, side * 5.98), .017, 'Curb' if i % 2 == 0 else 'Cream', 1.1)
    band(paint, 0, L, min(side * 5.24, side * 5.32), max(side * 5.24, side * 5.32), .020, 'Line', .79)
for s in np.arange(5, L - 3, 7.3):
    if abs(rel(s)) < 10.5 or abs(rel(s + 1.65)) < 10.5: continue
    band(paint, s, s + 1.65, -.075, .075, .020, 'Butter')
for row in range(3):
    for col in range(20):
        band(paint, -.87 + row * .58, -.87 + (row + 1) * .58, -5.48 + col * .548, -5.48 + (col + 1) * .548, .030, 'Cream' if (row + col) % 2 else 'GridInk')
GRID = []
for i in range(4):
    ss = -4.0 - 3 * (i // 2); ww = (1 if i % 2 == 0 else -1) * 2.45; GRID.append((ss, ww))
    band(paint, ss + .95, ss + 1.13, ww - 1.12, ww + 1.12, .025, 'Cream')
    for q in (-1, 1): band(paint, ss + .48, ss + .95, ww + q * 1.05 - .065, ww + q * 1.05 + .065, .025, 'Cream')
# Wooden deck planks over the stream.
for k, s in enumerate(np.arange(SB - 9.0, SB + 9.0, .56)):
    band(paint, s + .02, s + .54, -5.98, 5.98, .014, 'Plank' if k % 2 else 'PlankDark', 1.0)

g = groups['BoostPads']
for mid in cfg['pads']:
    band(g, mid - 2.65, mid + 2.65, -5.10, -1.75, .045, 'Marine', .32)
    band(g, mid - 2.47, mid + 2.47, -4.93, -1.92, .059, 'Boost', .30)
    for pos in (-1.56, 0, 1.56):
        s = mid + pos
        g.add([surf(s + ds, -(3.43 + dw), .082) for ds, dw in [(-.52, -1.12), (.03, -1.12), (.69, 0), (.03, 1.12), (-.52, 1.12), (.14, 0)]], [(0, 1, 2, 3, 4, 5)], 'BoostLight')

# ---------------------------------------------------------------- terrain (squircle grid mapped to the island rim)
CEN = np.array((5.0, 8.0))


def rim_r(th):
    c = np.abs(np.cos(th)); s = np.abs(np.sin(th)); p = 3.0
    r = 1 / ((c / 129) ** p + (s / 132) ** p) ** (1 / p)
    return r * (1 + .035 * np.sin(3 * th + 1) + .02 * np.sin(5 * th - 2) + .014 * np.sin(7 * th + .4))


NG = 156
u = np.linspace(-1, 1, NG + 1); U, V = np.meshgrid(u, u)
xd = U * np.sqrt(1 - V ** 2 / 2); yd = V * np.sqrt(1 - U ** 2 / 2)
rho = np.hypot(xd, yd); th = np.arctan2(yd, xd); RR = rho * rim_r(th)
GXm = CEN[0] + RR * np.cos(th); GYm = CEN[1] + RR * np.sin(th); GZm = grid_sample(HG, GXm, GYm)
GDm = grid_sample(DG, GXm, GYm); GDSm = grid_sample(DSG, GXm, GYm)

FIELDS = [(-46, -104, 2, -90), (8, -104, 58, -90), (-46, -87, 2, -75), (8, -87, 58, -75)]
PATHS = [np.array(p, float) for p in ([(13, -42), (9, -35), (5, -30), (3, -26), (-2, -20), (-10, -15)],
                                       [(5, -74), (5, -88.5), (5, -104)], [(-46, -88.5), (58, -88.5)])]


def in_field(x, y, pad=0.0): return any(a - pad <= x <= c + pad and b - pad <= y <= d + pad for a, b, c, d in FIELDS)


def path_d(x, y):
    best = 1e9
    for pl in PATHS:
        A = pl[:-1]; B = pl[1:]; D = B - A; t = np.clip(((np.array((x, y)) - A) * D).sum(1) / (D ** 2).sum(1), 0, 1)
        best = min(best, float(np.min(np.linalg.norm(A + D * t[:, None] - (x, y), axis=1))))
    return best


# Ground carries smooth per-vertex colour (sRGB) instead of flat material colours.
def C(k): return np.array([int(colors[k][j:j + 2], 16) / 255 for j in (0, 2, 4)])
def sstep(a, b, x): u = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return u * u * (3 - 2 * u)
def mixc(base, k, t): t = np.clip(np.asarray(t, float), 0, 1)[..., None]; return base + (C(k) - base) * t
gyH, gxH = np.gradient(HG, CELL); SLOPEG = np.degrees(np.arctan(np.hypot(gxH, gyH)))
VX = GXm.ravel(); VY = GYm.ravel(); VZ = GZm.ravel(); VD = GDm.ravel(); VDS = GDSm.ravel(); VSL = grid_sample(SLOPEG, VX, VY)
pd = np.full(VX.size, 1e9)
for pl in PATHS:
    for A, B in zip(pl[:-1], pl[1:]):
        D = B - A; t = np.clip(((VX - A[0]) * D[0] + (VY - A[1]) * D[1]) / (D @ D), 0, 1)
        pd = np.minimum(pd, np.hypot(VX - (A[0] + D[0] * t), VY - (A[1] + D[1] * t)))
pe = np.minimum(np.asarray(ter.pond_edge_dist(VX, VY, ter.SPRING)), np.asarray(ter.pond_edge_dist(VX, VY, ter.REEDPOND)))
noise = .5 + .5 * (np.sin(VX / 19.0 + 1.3) * np.sin(VY / 15.0) * .65 + .35 * np.sin(VX / 7.3 - VY / 9.1))
col = mixc(np.tile(C('Meadow'), (VX.size, 1)), 'Hill', sstep(1.0, 6.5, VZ))
col = col * (1 - .07 * noise[:, None])
col = mixc(col, 'Slope', sstep(13, 27, VSL) * .75)
col = mixc(col, 'RoadGrass', 1 - sstep(9.2, 12.5, VD))
col = mixc(col, 'BankGrass', 1 - sstep(4.2, 7.5, np.minimum(VDS, pe + 3.6)))
col = mixc(col, 'Bank', 1 - sstep(3.1, 4.3, np.minimum(VDS, pe + 3.4)))
col = mixc(col, 'Path', 1 - sstep(.65, 1.35, pd))
infield = np.array([in_field(x, y, .6) for x, y in zip(VX, VY)])
col[infield] = C('FieldSoil')
GROUND_SRGB = np.clip(col, 0, 1)
verts = list(zip(VX, VY, VZ)); gf = []
vid = lambda i, j: j * (NG + 1) + i
for j in range(NG):
    for i in range(NG):
        q = [vid(i, j), vid(i + 1, j), vid(i + 1, j + 1), vid(i, j + 1)]
        if max(GDm[j, i], GDm[j, i + 1], GDm[j + 1, i + 1], GDm[j + 1, i]) < 5.7 and min(GDSm[j, i], GDSm[j, i + 1], GDSm[j + 1, i + 1], GDSm[j + 1, i]) > 9: continue   # hidden under the road
        gf.append(q)
gme = bpy.data.meshes.new('Ground'); gme.from_pydata(verts, [], gf); gme.update()
gme.polygons.foreach_set('use_smooth', np.ones(len(gf), dtype=bool))
attr = gme.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
lin = np.where(GROUND_SRGB <= .04045, GROUND_SRGB / 12.92, ((GROUND_SRGB + .055) / 1.055) ** 2.4)
attr.data.foreach_set('color', np.c_[lin, np.ones(len(lin))].astype(np.float32).ravel())
gm = bpy.data.materials.new('GroundVC'); bsdf = next(n for n in gm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
an = gm.node_tree.nodes.new('ShaderNodeAttribute'); an.attribute_name = 'Col'; gm.node_tree.links.new(an.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = .88; bsdf.inputs['Specular IOR Level'].default_value = .17; gm.diffuse_color = (*rgb('Meadow'), 1)
gme.materials.append(gm); ground_ob = bpy.data.objects.new('Ground', gme); sc.collection.objects.link(ground_ob)
VCOL = {'Ground': (GROUND_SRGB * 255 + .5).astype(np.uint8)}
# The soil skirt hangs from the outer ring of the grid.
ring = [(i, 0) for i in range(NG)] + [(NG, j) for j in range(NG)] + [(i, NG) for i in range(NG, 0, -1)] + [(0, j) for j in range(NG, 0, -1)]
rim = np.array([(GXm[j, i], GYm[j, i], GZm[j, i]) for i, j in ring])
layers = [(1.0, 0.0), (1.004, .10), (1.0, .26), (.993, .58), (.98, 1.0)]; base = -4.6
sk = groups['Skirt']
for (f1, t1), (f2, t2), col in zip(layers, layers[1:], ['Slope', 'Sandstone', 'Earth', 'DeepEarth']):
    for k in range(len(rim)):
        m = (k + 1) % len(rim); pts = []
        for idx_, f, t in ((k, f1, t1), (m, f1, t1), (m, f2, t2), (k, f2, t2)):
            x, y, z = rim[idx_]; pts.append((CEN[0] + (x - CEN[0]) * f, CEN[1] + (y - CEN[1]) * f, z + (base - z) * t))
        sk.add(pts, [(3, 2, 1, 0)], col)

# ---------------------------------------------------------------- water: stream ribbon, spring, reed pond
import terrain as ter
stream = ter.stream_line()[::3]
def pond_e(x, y, pond): return float(ter.pond_edge_dist(x, y, pond))
k0 = next(k for k, (x, y) in enumerate(stream) if pond_e(x, y, ter.SPRING) > -1.0)
k1 = max(k for k, (x, y) in enumerate(stream) if pond_e(x, y, ter.REEDPOND) > -1.0)
seg = stream[k0:k1 + 1]
g = groups['Water']; vv = []; ff = []
for k, (x, y) in enumerate(seg):
    a = seg[min(k + 1, len(seg) - 1)] - seg[max(k - 1, 0)]; a = a / np.linalg.norm(a); nrm = np.array((-a[1], a[0]))
    for w in (3.75, 2.2, -2.2, -3.75): vv.append((x + nrm[0] * w, y + nrm[1] * w, WL))
for k in range(len(seg) - 1):
    a = 4 * k; b = 4 * (k + 1)
    for j, col in ((0, 'StreamEdge'), (1, 'Stream'), (2, 'StreamEdge')):
        ff.append(((a + j, a + j + 1, b + j + 1, b + j), col))
g.add(vv, [f for f, _ in ff], [c for _, c in ff])


def pond_ring(pond, grow, z, col, n=72):
    (cx, cy), (rx, ry) = pond['c'], pond['r']; pts = []
    for k in range(n):
        t = 2 * pi * k / n; f = 1 + .03 * sin(3 * t + 1); pts.append((cx + (rx + grow) * cos(t) * f, cy + (ry + grow) * sin(t) * f))
    polygon(groups['Water'], pts, z, col)


pond_ring(ter.SPRING, .35, WL - .016, 'PondLight'); pond_ring(ter.SPRING, -1.8, WL - .006, 'PondDeep', 48)
pond_ring(ter.REEDPOND, .35, WL - .016, 'PondLight'); pond_ring(ter.REEDPOND, -3.5, WL - .006, 'PondDeep', 64)
for k in range(1, len(seg) - 1, 2):
    x, y = seg[k]; a = seg[k + 1] - seg[k - 1]; ang = math.atan2(a[1], a[0])
    for j in range(2):
        off = rng.uniform(-1.6, 1.6); n = np.array((-a[1], a[0])) / np.linalg.norm(a)
        px, py = x + n[0] * off + rng.uniform(-.5, .5), y + n[1] * off
        vv = []; L_ = rng.uniform(.5, 1.1); w = .07
        ca, sa = cos(ang), sin(ang)
        quad = [(-L_, -w), (L_, -w), (L_, w), (-L_, w)]
        groups['Waves'].add([(px + ca * qx - sa * qy, py + sa * qx + ca * qy, WL + .012) for qx, qy in quad], [(0, 1, 2, 3)], 'Wave')

# Stones on the banks, stepping stones by the hut, boulders round the spring.
rocks = groups['Rocks']; SC = ['StoneA', 'StoneB', 'StoneC', 'StoneD']
full = ter.stream_line()
for k in range(0, len(full), 3):
    x, y = full[k]
    for side in (-1, 1):
        if rng.random() < .45: continue
        a = full[min(k + 1, len(full) - 1)] - full[max(k - 1, 0)]; n = np.array((-a[1], a[0])) / np.linalg.norm(a)
        off = side * rng.uniform(3.1, 4.6); px, py = x + n[0] * off, y + n[1] * off
        if road_d(px, py) < 10.2 or pond_e(px, py, ter.SPRING) < 0 or pond_e(px, py, ter.REEDPOND) < 0: continue
        r = rng.uniform(.35, 1.0); ell(rocks, (px, py, hgt(px, py) + r * .12), (r * 1.15, r * .9, r * .55), SC[rng.randrange(4)], 9, 4, k)
kk = int(np.argmin(np.linalg.norm(full - (4, -29), axis=1))); x, y = full[kk]
a = full[kk + 1] - full[kk - 1]; n = np.array((-a[1], a[0])) / np.linalg.norm(a)
for off in (-3.2, -1.6, 0, 1.6, 3.2):
    px, py = x + n[0] * off, y + n[1] * off; ell(rocks, (px, py, max(WL + .05, hgt(px, py) + .05)), (.62, .55, .2), 'StoneA' if off % 3 else 'StoneC', 10, 4, int(off * 7))
(cx, cy), (rx, ry) = ter.SPRING['c'], ter.SPRING['r']
for k in range(13):
    t = 2 * pi * k / 13 + rng.uniform(-.15, .15); px, py = cx + (rx + 1.1) * cos(t), cy + (ry + 1.1) * sin(t); r = rng.uniform(.8, 1.6)
    ell(rocks, (px, py, hgt(px, py) + r * .2), (r, r * .85, r * .62), SC[k % 4], 10, 5, k)

# ---------------------------------------------------------------- stream bridge (timber deck on stone abutments)
br = groups['Bridge']
for side in (-1, 1):
    x0, x1 = (5.96, 6.30) if side > 0 else (-6.30, -5.96)
    sweep(br, SB - 9.2, SB + 9.2, x0, x1, -.62, .02, 'PlankDark', .6)        # edge beams
for k in np.arange(SB - 6.0, SB + 6.1, 1.2):
    sweep(br, k - .12, k + .12, -5.9, 5.9, -.52, -.268, 'Timber', .3)         # joists under the slab
for bent in (-3.6, 3.6):
    s = SB + bent
    sweep(br, s - .22, s + .22, -6.4, 6.4, -.86, -.6, 'TimberDark', .5)      # cap beam
    for x in (-4.6, -1.55, 1.55, 4.6):
        top = surf(s, x, -.85); bot = Vector((top.x, top.y, hgt(top.x, top.y) - .25)); rod(br, bot, top, .2, .19, 'Timber', 10)
for e in (-1, 1):                                                           # stone abutments
    for k in range(3):
        s = SB + e * (6.9 + k * .75); top = surf(s, 0, -.29); low = min(hgt(*surf(s, x, 0)[:2]) for x in (-6, 0, 6)) - .3 - .02 * k
        d_ = at(s)[1]; r_ = at(s)[2]; h = top.z - low
        box(br, (top.x, top.y, low + h / 2), (d_, -r_, Z), (.78, 13.5 - k * .1, h), SC[(k + (e > 0)) % 4])
railing = []
for side in (-1, 1):
    x = side * 6.42
    for s in np.arange(SB - 15.5, SB + 15.6, 2.0):
        base_h = .02 if abs(rel(s)) < 9.2 else verge_h(s, x) - at(s)[0].z - at(s)[3] * max(-6, min(6, x))
        p0 = surf(s, x, base_h - .05); p1 = surf(s, x, 1.08)
        box(br, (p0 + p1) / 2, (at(s)[1], -at(s)[2], Z), (.18, .18, (p1 - p0).length), 'Timber')
        if abs(abs(rel(s)) - 9.5) < 1.0 or abs(abs(rel(s)) - 15.5) < .2:
            box(br, p1 + Z * .1, (at(s)[1], -at(s)[2], Z), (.28, .28, .22), 'Lantern')
    sweep(br, SB - 15.5, SB + 15.5, x - .1, x + .1, .95, 1.07, 'Plank', .7)
    sweep(br, SB - 15.5, SB + 15.5, x - .07, x + .07, .52, .6, 'Plank', .7)

# ---------------------------------------------------------------- timber fences outside the tight corners
fe = groups['Fences']
for a, b, side in [(SEC['T1'] - 22, SEC['T1'] + 22, 1), (SEC['summit'] - 24, SEC['summit'] + 20, 1),
                   (SEC['hairpin1'] - 26, SEC['hairpin1'] + 26, 1), (SEC['hairpin2'] - 26, SEC['hairpin2'] + 24, -1),
                   (SEC['westBend'] - 18, SEC['westBend'] + 14, 1), (SEC['finalBend'] - 16, SEC['finalBend'] + 18, 1)]:
    posts = []
    for s in np.arange(a, b, 2.5):
        q = surf(s, side * 10.1); q.z = hgt(q.x, q.y); posts.append(q)
    for k, q in enumerate(posts):
        box(fe, q + Z * .45, yaw_axes(0), (.17, .17, 1.05), 'Timber')
        if k:
            pr = posts[k - 1]; d_ = (q - pr); dl = d_.length; d_.normalize(); n_ = Z.cross(d_).normalized(); up = d_.cross(n_)
            for hh in (.42, .78): box(fe, (q + pr) / 2 + Z * hh, (d_, n_, up), (dl, .08, .12), 'Plank')

# ---------------------------------------------------------------- start gate (timber gantry)
p, d, r, b = at(0); g = groups['StartGate']
for side in (-1, 1):
    foot = p + r * side * 6.75; foot.z = verge_h(0, side * 6.75) - .1
    rod(g, foot, foot + Z * (5.3 - (foot.z - p.z)), .3, .26, 'Timber', 12)
    rod(g, foot + Z * .1, foot + Z * .7, .36, .36, 'StoneB', 12)
    for k in range(4):
        for m in range(2): box(g, p + r * side * 6.75 + Z * (2.2 + k * .4) - d * (.3 + .002) + r * ((m - .5) * .3 * side), (d, -r, Z), (.02, .3, .4), 'Cream' if (k + m) % 2 else 'GridInk')
beam = p + Z * 5.05
box(g, beam, (d, -r, Z), (.5, 14.6, .5), 'Timber'); box(g, beam + Z * .38, (d, -r, Z), (.62, 15.6, .26), 'TimberDark')
box(g, beam - Z * .85, (d, -r, Z), (.16, 6.4, 1.2), 'Banner'); box(g, beam - Z * .85, (d, -r, Z), (.12, 6.6, 1.32), 'Timber')
for side in (-1, 1):
    for j in range(4):
        for k in range(2): box(g, beam + r * side * (4.3 + j * .44) + Z * ((k - .5) * .25) - d * .26, (d, -r, Z), (.02, .44, .25), 'Cream' if (j + k) % 2 else 'GridInk')
        for k in range(2): box(g, beam + r * side * (4.3 + j * .44) + Z * ((k - .5) * .25) + d * .26, (d, -r, Z), (.02, .44, .25), 'Cream' if (j + k) % 2 else 'GridInk')
objects_extra = []


def addtext(msg, name, loc, axes, size, col):
    data = bpy.data.curves.new(name, type='FONT'); data.body = msg; data.align_x = 'CENTER'; data.align_y = 'CENTER'
    data.size = size; data.space_character = 1.12; data.extrude = .009; data.bevel_depth = .002; data.bevel_resolution = 1; data.materials.append(mat(col))
    ob = bpy.data.objects.new(name, data); sc.collection.objects.link(ob); ob.matrix_world = Matrix.Translation(loc) @ Matrix(axes).transposed().to_4x4()
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg)); me.transform(ob.matrix_world)
    bpy.data.objects.remove(ob, do_unlink=True); ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob); objects_extra.append(ob)


addtext('S T A R T', 'StartLettering', beam - Z * .85 - d * .095, (r, Z, -d), .62, 'GridInk')
addtext('C O U R S E   0 3', 'GateLettering', beam - Z * .85 + d * .095, (-r, Z, d), .47, 'Coral')

# ---------------------------------------------------------------- thatched hut by the stream
HUT = Vector((12.0, -46.0, 0)); HUT.z = hgt(HUT.x, HUT.y); hy = math.radians(8)
ax = yaw_axes(hy); X_, Y_ = ax[0], ax[1]
def H_(x, y, z): return HUT + X_ * x + Y_ * y + Z * z
h_ = groups['Hut']
box(h_, H_(0, 0, .15), ax, (7.6, 5.8, .5), 'StoneB')
box(h_, H_(0, 0, 1.6), ax, (7.0, 5.2, 2.5), 'Plaster')
for x in (-3.5, -1.2, 1.2, 3.5):
    for y in (-2.6, 2.6): box(h_, H_(x, y + (.06 if y > 0 else -.06), 1.6), ax, (.22, .14, 2.5), 'Timber')
for y in (-2.6, 2.6):
    for z in (.5, 2.4): box(h_, H_(0, y + (.05 if y > 0 else -.05), z), ax, (7.2, .1, .2), 'Timber')
for x in (-3.5, 3.5):
    for z in (.5, 2.4): box(h_, H_(x + (.05 if x > 0 else -.05), 0, z), ax, (.1, 4.9, .2), 'Timber')
box(h_, H_(-2.3, 2.66, 1.55), ax, (1.6, .06, 1.15), 'Window')
for k in range(5): box(h_, H_(-2.3 - .64 + k * .32, 2.7, 1.55), ax, (.05, .05, 1.05), 'Paper')
box(h_, H_(.9, 2.7, 1.3), ax, (1.35, .08, 2.0), 'TimberDark')
for k in range(4): box(h_, H_(.9 - .5 + k * .33, 2.77, 1.3), ax, (.05, .05, 1.9), 'Timber')
box(h_, H_(2.6, -2.66, 1.55), ax, (1.6, .06, 1.15), 'Window'); box(h_, H_(-3.56, 0, 1.55), ax, (.06, 1.5, 1.1), 'Window')
box(h_, H_(0, 3.35, .40), ax, (7.3, 1.3, .14), 'Plank')
for x in (-3.4, 3.4): box(h_, H_(x, 3.85, 1.45), ax, (.18, .18, 2.2), 'Timber')
# Hip roof, thick thatch: eave rectangle, fascia, two trapezoids and two hips.
ex, ey, z0, zt, rz, rl = 4.7, 3.85, 2.55, 3.05, 5.9, 1.9
pts = [H_(-ex, -ey, z0), H_(ex, -ey, z0), H_(ex, ey, z0), H_(-ex, ey, z0), H_(-ex, -ey, zt), H_(ex, -ey, zt), H_(ex, ey, zt), H_(-ex, ey, zt), H_(-rl, 0, rz), H_(rl, 0, rz)]
h_.add(pts, [(3, 2, 1, 0)], 'StrawShade')
h_.add(pts, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], 'StrawShade')
h_.add(pts, [(4, 5, 9, 8), (6, 7, 8, 9), (5, 6, 9), (7, 4, 8)], 'Straw')
box(h_, H_(0, 0, rz + .05), ax, (rl * 2 + .9, .7, .32), 'TimberDark')
for x in (-rl - .1, rl + .1):
    for sgn in (-1, 1): rod(h_, H_(x, sgn * .9, rz - .45), H_(x, -sgn * .55, rz + .75), .07, .06, 'Timber', 6)
for k, (fx, fy) in enumerate([(-5.6, 3.9), (-5.6, 6.4), (-3.2, 7.0), (5.8, 4.2), (6.4, 6.5)]):
    q = H_(fx, fy, 0); q.z = hgt(q.x, q.y); box(h_, q + Z * .5, ax, (.16, .16, 1.05), 'Timber')
for a_, b_ in [((-5.6, 3.9), (-5.6, 6.4)), ((-5.6, 6.4), (-3.2, 7.0)), ((5.8, 4.2), (6.4, 6.5))]:
    pa = H_(*a_, 0); pa.z = hgt(pa.x, pa.y); pb = H_(*b_, 0); pb.z = hgt(pb.x, pb.y)
    d_ = pb - pa; dl = d_.length; d_.normalize(); n_ = Z.cross(d_).normalized()
    for hh in (.45, .8): box(h_, (pa + pb) / 2 + Z * hh, (d_, n_, d_.cross(n_)), (dl, .07, .1), 'Plank')

# ---------------------------------------------------------------- golden field with bunds and a farm path
fd = groups['Field']
for (x0, y0, x1, y1) in FIELDS:
    z = max(hgt(x, y) for x in (x0, x1) for y in (y0, y1))
    for (a, b, c, d_) in [(x0 - .5, y0 - .5, x1 + .5, y0), (x0 - .5, y1, x1 + .5, y1 + .5), (x0 - .5, y0, x0, y1), (x1, y0, x1 + .5, y1)]:
        cube(fd, ((a + c) / 2, (b + d_) / 2, z + .02), (c - a, d_ - b, .5), 'Bund')
    rows = np.arange(y0 + .55, y1 - .3, .85)
    for ri, y in enumerate(rows):
        xs_ = np.arange(x0 + .4, x1 - 4.3, 4.0)
        for ci, x in enumerate(xs_):
            hh = .55 + .12 * sin(x * .31 + y * .7) + .05 * rng.random()
            col = ['Gold1', 'Gold2', 'Gold3'][(ri + ci // 3) % 3]
            cube(fd, (x + 2.0, y, z - .2 + hh / 2), (4.0 - .02, .52, hh), col)
pp = groups['Pampas']


def pampas(x, y, seed):
    rr = random.Random(seed); z = hgt(x, y) - .05
    for k in range(rr.randint(4, 6)):
        a = rr.uniform(0, 2 * pi); lean = Vector((cos(a), sin(a), 0)) * rr.uniform(.15, .45)
        base = Vector((x + rr.uniform(-.3, .3), y + rr.uniform(-.3, .3), z)); hh = rr.uniform(1.5, 2.3); tip = base + Z * hh + lean
        rod(pp, base, tip - Z * .45, .035, .02, 'Reed', 4)
        mid = tip - Z * .2 + lean * .1; ell(pp, (mid.x, mid.y, mid.z), (.11, .11, .38), 'Plume', 6, 3, seed + k)
    for k in range(2):
        a = pi * k; ell(pp, (x + .3 * cos(a), y + .3 * sin(a), z + .3), (.45, .42, .42), 'Reed', 7, 3, seed)


plist = []
for x in np.arange(-44, 58, 7.4):
    for y in (-105.6, -73.4):
        if abs(x - 5) > 2 and road_d(x, y) > 11: plist.append((x + rng.uniform(-1, 1), y + rng.uniform(-.6, .6)))
for k in range(16):
    t = 2 * pi * k / 16; (cx, cy), (rx, ry) = ter.REEDPOND['c'], ter.REEDPOND['r']; plist.append((cx + (rx + 1.6) * cos(t), cy + (ry + 1.6) * sin(t)))
for k, (x, y) in enumerate(plist): pampas(x, y, 900 + k)
# Reeds standing in the shallows of the pond.
for k in range(60):
    t = rng.uniform(0, 2 * pi); (cx, cy), (rx, ry) = ter.REEDPOND['c'], ter.REEDPOND['r']; f = rng.uniform(.78, .98)
    x, y = cx + rx * f * cos(t), cy + ry * f * sin(t); rod(pp, (x, y, WL - .3), (x + rng.uniform(-.2, .2), y, WL + rng.uniform(.8, 1.5)), .03, .015, 'Reed', 4)

# ---------------------------------------------------------------- flowers, bushes, trees
fl = groups['Flowers']


def flower_clump(x, y, seed, palette):
    rr = random.Random(seed); z = hgt(x, y)
    ell(fl, (x, y, z + .1), (.44, .4, .28), 'Leaf2' if seed % 2 else 'Bush2', 8, 3, seed)
    for k in range(rr.randint(5, 7)):
        a = rr.uniform(0, 2 * pi); rr_ = rr.uniform(.05, .42); s = rr.uniform(.15, .22)
        ell(fl, (x + rr_ * cos(a), y + rr_ * sin(a), z + .36 + rr.uniform(0, .12)), (s, s, s * .55), palette[k % len(palette)], 6, 2, seed + k)
        if k == 0: ell(fl, (x + rr_ * cos(a), y + rr_ * sin(a), z + .36 + s * .45), (s * .35, s * .35, s * .25), 'FlowerGold', 5, 2, seed)
    if palette[0] == 'Pink' and seed % 3 == 0:
        for k in range(2):
            a = rr.uniform(0, 2 * pi); tip = Vector((x + .5 * cos(a), y + .5 * sin(a), z + rr.uniform(.8, 1.1)))
            rod(fl, (x + .45 * cos(a), y + .45 * sin(a), z), tip, .03, .025, 'Stem', 4); ell(fl, tip, (.32, .32, .14), 'Pink', 8, 2, seed + 9)
            ell(fl, tip + Z * .08, (.09, .09, .06), 'FlowerCream', 5, 2, seed)


def ok_spot(x, y, road=10.8, water=5.2, hut=6.5):
    if road_d(x, y) < road or float(grid_sample(DSG, x, y)) < water: return False
    if pond_e(x, y, ter.SPRING) < 2.6 or pond_e(x, y, ter.REEDPOND) < 3.0: return False
    if (Vector((x, y, 0)) - Vector((HUT.x, HUT.y, 0))).length < hut or in_field(x, y, 1.0) or path_d(x, y) < 1.4: return False
    if abs(x - 5) < 1.5 and y < -72: return False
    tt = math.atan2(y - CEN[1], x - CEN[0]); return math.hypot(x - CEN[0], y - CEN[1]) < .9 * float(rim_r(tt))


fspots = []
for k in range(2200):
    x = rng.uniform(-50, 40); y = rng.uniform(-60, -4)
    near_stream = float(grid_sample(DSG, x, y)) < 12; near_hut = (Vector((x, y, 0)) - Vector((HUT.x, HUT.y, 0))).length < 14
    if not (near_stream or near_hut or (-42 < x < 18 and -20 < y < -6)): continue
    if not ok_spot(x, y, 10.8, 4.9, 5.5): continue
    if any((x - a) ** 2 + (y - b) ** 2 < 2.0 ** 2 for a, b in fspots): continue
    fspots.append((x, y))
    if len(fspots) >= 150: break
pal = [['Pink', 'Pink2', 'FlowerCream'], ['FlowerCream', 'FlowerGold', 'FlowerCream'], ['FlowerBlue', 'FlowerCream', 'Pink2'], ['Pink', 'FlowerCream']]
for k, (x, y) in enumerate(fspots): flower_clump(x, y, 2000 + k, pal[k % 4])

bu = groups['Bushes']


def bush(x, y, seed, s=1.0):
    rr = random.Random(seed); z = hgt(x, y)
    for k in range(3):
        a = 2 * pi * k / 3 + rr.random(); ell(bu, (x + .5 * s * cos(a), y + .5 * s * sin(a), z + .35 * s), (.75 * s, .7 * s, .62 * s), ['Bush', 'Bush2', 'Leaf3'][(seed + k) % 3], 8, 4, seed + k)


tr = groups['Trees']


def tree(x, y, h, seed, forest=False, g=None):
    g = g or tr; rr = random.Random(seed); base = Vector((x, y, hgt(x, y) - .08))
    trunk = 'TrunkPink' if forest else 'Bark'; leaves = ['Mint1', 'Mint2', 'Mint3'] if forest else ['Leaf1', 'Leaf2', 'Leaf3', 'Leaf4']
    rod(g, base, base + Z * h * .6, h * .055, h * .036, trunk, 8)
    for j in range(3):
        a = j * 2 * pi / 3 + rr.uniform(-.35, .35); reach = h * .17; q = base + Vector((reach * cos(a), reach * sin(a), h * (.55 + .05 * j)))
        rod(g, base + Z * h * .4, q, h * .03, h * .015, trunk, 6); rr_ = h * .23
        ell(g, q + Z * h * .05, (rr_, rr_ * .93, h * .21), leaves[(j + seed) % len(leaves)], 10, 5, seed + j)
    ell(g, base + Z * h * .8, (h * .27, h * .25, h * .23), leaves[seed % len(leaves)], 11, 6, seed)


# Landmark tree inside hairpin 1: wide canopy over the switchback.
lt = groups['LandmarkTree']; hx, hyy = -12.0, 58.25; hb = Vector((hx, hyy, hgt(hx, hyy) - .1))
rod(lt, hb, hb + Z * 5.2, .78, .52, 'Bark', 14)
for j in range(5):
    a = j * 2 * pi / 5 + .3; q = hb + Vector((2.6 * cos(a), 2.6 * sin(a), 5.6 + .4 * (j % 2)))
    rod(lt, hb + Z * 3.6, q, .32, .16, 'Bark', 8); ell(lt, q + Z * 1.1, (3.0, 2.8, 2.2), ['Leaf1', 'Leaf3', 'Leaf2', 'Leaf4', 'Leaf1'][j], 14, 7, 40 + j)
ell(lt, hb + Z * 8.2, (3.8, 3.6, 2.6), 'Leaf2', 16, 8, 47)
for k in range(10):
    a = 2 * pi * k / 10; x, y = hx + 2.0 * cos(a), hyy + 2.0 * sin(a); flower_clump(x, y, 3100 + k, pal[k % 4])

placed = [(hx, hyy, 7.0), (HUT.x, HUT.y, 4.5)]
def try_tree(x, y, h, seed, forest, road=11.5):
    if not ok_spot(x, y, road + h * .18, 6.5, 7.5): return False
    if any((x - a) ** 2 + (y - b) ** 2 < (h * .3 + c * .3 + 1.4) ** 2 for a, b, c in placed): return False
    tree(x, y, h, seed, forest); placed.append((x, y, h)); return True


# Forest on the hillside and behind the ridge (pale trunks, mint canopies), meadow trees elsewhere.
n_forest = n_meadow = 0
for k in range(6000):
    x = rng.uniform(-125, 135); y = rng.uniform(-125, 140)
    z = hgt(x, y); hill = y > 14 or (x > 80 and y > -50)
    if hill:
        if n_forest >= 92: continue
        if try_tree(x, y, rng.uniform(4.2, 7.4), 5000 + k, True): n_forest += 1
    else:
        if n_meadow >= 38 or rng.random() < .55: continue
        if try_tree(x, y, rng.uniform(3.6, 6.6), 7000 + k, False): n_meadow += 1
    if n_forest >= 92 and n_meadow >= 38: break
for x, y, h in [(20.5, -40.0, 6.2), (3.0, -52.0, 5.0)]:
    if ok_spot(x, y, 11, 5.5, 4.0): tree(x, y, h, int(x * 13), False); placed.append((x, y, h))
nb = 0
for k in range(5000):
    x = rng.uniform(-110, 120); y = rng.uniform(-110, 130)
    if not ok_spot(x, y, 10.6, 5.6, 6.0): continue
    if any((x - a) ** 2 + (y - b) ** 2 < (c * .26 + 1.3) ** 2 for a, b, c in placed): continue
    bush(x, y, 8000 + k, rng.uniform(.7, 1.25)); placed.append((x, y, 2.5)); nb += 1
    if nb >= 70: break

# ---------------------------------------------------------------- wayfinding chevrons ahead of the tight corners
for ss in (SEC['T1'] - 8, SEC['summit'] - 10, SEC['hairpin1'] - 14, SEC['hairpin1'] + 6, SEC['hairpin2'] - 14, SEC['hairpin2'] + 6, SEC['westBend'] - 6, SEC['finalBend'] - 6):
    p_, d_, r_, b_ = at(ss); turn = (at(ss + 12)[1] - d_).dot(r_); side = -1 if turn > 0 else 1   # outside of the turn
    q = surf(ss, side * 10.4); q.z = hgt(q.x, q.y) + 1.95; g = groups['Wayfinding']
    for j in (-.68, .68): rod(g, q + r_ * j - Z * 2.1, q + r_ * j, .067, .064, 'TimberDark')
    box(g, q, (d_, -r_, Z), (.21, 2.4, 1.05), 'Sign')
    for off in (-.48, .40):
        sgn = 1 if turn > 0 else -1; a_ = q - d_ * .12 + r_ * off
        pts = [a_ + r_ * (sgn * x) + Z * z for x, z in [(-.38, .34), (-.01, .34), (.38, 0), (-.01, -.34), (-.38, -.34), (-.03, 0)]]
        g.add(pts, [(0, 1, 2, 3, 4, 5), (5, 4, 3, 2, 1, 0)], 'Cream')

# ---------------------------------------------------------------- distant ranges (game backdrop)
dh = groups['DistantHills']
for radius, lo, hi, col, seed in [(380, 12, 38, 'Mount1', 3), (520, 30, 78, 'Mount2', 9)]:
    n = 360; top = []
    for k in range(n):
        t = 2 * pi * k / n
        u_ = .45 + .22 * sin(2 * t + seed) + .15 * sin(5 * t - seed) + .12 * abs(sin(9 * t + 2 * seed)) + .06 * sin(23 * t + seed)
        h = lo + (hi - lo) * max(0, u_) * (1.2 if 1.0 < t < 2.5 else 1.0)   # taller range behind the ridge (north)
        top.append((CEN[0] + radius * cos(t), CEN[1] + radius * sin(t), h))
    for k in range(n):
        a = top[k]; b = top[(k + 1) % n]
        dh.add([(a[0], a[1], -40), (b[0], b[1], -40), b, a], [(3, 2, 1, 0)], col)   # faces the island

# ---------------------------------------------------------------- game props (instanced by Unity, kept out of the renders)
props = {n: Batch(n) for n in ('Prop_ItemPod', 'Prop_Honey', 'Prop_Bubble')}
g = props['Prop_ItemPod']                                # star-candy item pod, as on the item button
ell(g, (0, 0, 0), (.42, .42, .42), 'Pink2', 14, 7, 1)
phi = (1 + 5 ** .5) / 2
dirs = [Vector(v).normalized() for v in [(0, 1, phi), (0, -1, phi), (0, 1, -phi), (0, -1, -phi), (1, phi, 0), (-1, phi, 0), (1, -phi, 0), (-1, -phi, 0), (phi, 0, 1), (-phi, 0, 1), (phi, 0, -1), (-phi, 0, -1)]]
for k, dv in enumerate(dirs):
    rod(g, dv * .3, dv * .6, .17, .05, ['Pink', 'FlowerCream', 'Mint2'][k % 3], 8)
g = props['Prop_Honey']                                  # sticky puddle dropped behind a kart
pts = [(1.75 * (1 + .12 * sin(3 * t) + .07 * sin(5 * t + 1)) * cos(t), 1.75 * (1 + .12 * sin(3 * t) + .07 * sin(5 * t + 1)) * sin(t)) for t in np.linspace(0, 2 * pi, 40, endpoint=False)]
polygon(g, pts, .03, 'Honey')
for k, (x, y, r_) in enumerate([(.4, .3, .5), (-.55, -.2, .35), (.1, -.7, .28)]):
    polygon(g, [(x + r_ * cos(t), y + r_ * .7 * sin(t)) for t in np.linspace(0, 2 * pi, 16, endpoint=False)], .045, 'HoneyLight')
ell(props['Prop_Bubble'], (0, 0, 0), (1.3, 1.3, 1.15), 'Bubble', 24, 12, 0)   # soap-bubble shield
objects = {n: b.bake() for n, b in groups.items() if b.f}
prop_col = bpy.data.collections.new('Props | course03'); sc.collection.children.link(prop_col); prop_col.hide_render = True
for n, b in props.items():
    ob = b.bake(); sc.collection.objects.unlink(ob); prop_col.objects.link(ob); ob.hide_set(True); objects[n] = ob
objects['Ground'] = ground_ob
for ob in objects_extra: objects[ob.name] = ob

# ---------------------------------------------------------------- QA (blender-asset-qa) and stats
bm = bmesh.new(); bm.from_mesh(objects['Road'].data)
seams = sum(not e.is_manifold for e in bm.edges); deg = sum(f.calc_area() < 1e-9 for f in bm.faces); bm.free()
sys.path.insert(0, os.environ.get('BLENDER_ASSET_QA', os.path.expanduser('~/.claude/skills/blender-asset-qa/scripts')))
try:
    import qa_check
except ImportError:   # the mesh QA checker is optional; the manifold and degenerate-face checks below still run
    class qa_check:
        @staticmethod
        def run(**_):
            print('QA skipped: blender-asset-qa scripts not found'); return {'errors': [], 'warnings': []}
q_road = qa_check.run(objects=['Road'], profile='game', uv=False, eps=.00015, tol=.002)
q_surf = qa_check.run(objects=['Road', 'Verge', 'RoadPaint', 'Bridge', 'BoostPads'], profile='render', uv=False, eps=.004, tol=.01)
q_env = qa_check.run(objects=['Ground', 'Water', 'Verge', 'Rocks', 'Hut', 'Field'], profile='render', uv=False, eps=.004, tol=.01)
for o in objects.values(): o.data.calc_loop_triangles()
stats = {'lengthXZ': L, 'length3D': sum((P[(i + 1) % N] - p).length for i, p in enumerate(P)), 'roadWidth': 12, 'nodes': N,
         'roadVertices': len(objects['Road'].data.vertices), 'roadNonManifoldEdges': seams, 'degenerateRoadFaces': deg,
         'triangles': sum(len(o.data.loop_triangles) for k, o in objects.items() if not k.startswith('Prop_')), 'roadQAErrors': q_road['errors'],
         'surfaceQA': {'errors': [e for e in q_surf['errors'] if 'floating' not in e], 'floatingDecals': sum('floating' in e for e in q_surf['errors']), 'warnings': q_surf['warnings'][:12]},
         'envQA': {'errors': [e for e in q_env['errors'] if 'floating' not in e], 'floating': sum('floating' in e for e in q_env['errors']), 'warnings': q_env['warnings'][:12]},
         'heightRange': [min(p.z for p in P), max(p.z for p in P)], 'trees': {'forest': n_forest, 'meadow': n_meadow + 2, 'landmark': 1},
         'flowerClumps': len(fspots) + 10, 'bushes': nb, 'pampas': len(plist),
         'features': {k: len(o.data.loop_triangles) for k, o in objects.items()}}
print('STATS', json.dumps(stats))
assert seams == 0 and deg == 0 and not q_road['errors'], stats
(W / 'meshstats.json').write_text(json.dumps(stats, indent=2))

# ---------------------------------------------------------------- mesh transfer to Unity (Y-up, left-handed: swap y/z, flip winding)
with gzip.open(W / 'meshes.bin', 'wb') as f:
    f.write(struct.pack('<i', len(objects)))
    for name, ob in objects.items():
        me = ob.data; me.calc_loop_triangles(); vs = []; indices = []; cache = {}
        vc = VCOL.get(name); GLOSS = {'Stream': 70, 'StreamEdge': 140, 'PondLight': 110, 'PondDeep': 70}   # vertex alpha < 255 = glossy in Unity
        for tri in me.loop_triangles:
            m = me.materials[tri.material_index]
            if vc is None: raw = colors[m.name].lower(); color = [int(raw[k:k + 2], 16) for k in (0, 2, 4)]
            for lid in (tri.loops[0], tri.loops[2], tri.loops[1]):
                loop = me.loops[lid]; p_ = me.vertices[loop.vertex_index].co; nn = me.corner_normals[lid].vector
                if vc is not None: color = [int(c_) for c_ in vc[loop.vertex_index]]; raw = '%02x%02x%02x' % tuple(color)
                key = (loop.vertex_index, tuple(round(v_, 5) for v_ in nn), raw)
                if key not in cache:
                    cache[key] = len(vs); vs.append(struct.pack('<6f4B', p_.x, p_.z, p_.y, nn.x, nn.z, nn.y, *color, GLOSS.get(m.name, 255)))
                indices.append(cache[key])
        buf = name.encode(); f.write(struct.pack('<i', len(buf)) + buf + struct.pack('<ii', len(vs), len(indices))); f.write(b''.join(vs)); f.write(np.asarray(indices, dtype='<i4').tobytes())

# ---------------------------------------------------------------- construction data, cameras, renders
guide = bpy.data.collections.new('Construction | course03'); sc.collection.children.link(guide); guide.hide_render = True
data = bpy.data.curves.new('Driving line | metres', 'CURVE'); data.dimensions = '3D'; spline = data.splines.new('POLY'); spline.points.add(N - 1)
for pt, q in zip(spline.points, P): pt.co = (*q, 1)
spline.use_cyclic_u = True; ob = bpy.data.objects.new('course03_centerline', data); guide.objects.link(ob)
for j, (ss, ww) in enumerate(GRID):
    pt = surf(ss, ww, .02); tan = at(ss)[1]; o = bpy.data.objects.new('Grid_%02d' % (j + 1), None); guide.objects.link(o)
    o.location = pt; o.rotation_euler.z = math.atan2(tan.y, tan.x) - pi / 2; o.empty_display_size = .48
data = bpy.data.curves.new('Stream line', 'CURVE'); data.dimensions = '3D'; sp = data.splines.new('POLY'); fl_ = ter.stream_line()[::4]; sp.points.add(len(fl_) - 1)
for pt, (x, y) in zip(sp.points, fl_): pt.co = (x, y, WL, 1)
o = bpy.data.objects.new('course03_stream', data); guide.objects.link(o)

studio = bpy.data.collections.new('Render | course03'); sc.collection.children.link(studio)


def camera(name, xyz, tgt, scal=None, lens=40):
    data = bpy.data.cameras.new(name); ob = bpy.data.objects.new(name, data); studio.objects.link(ob); ob.location = xyz
    ob.rotation_euler = (Vector(tgt) - ob.location).to_track_quat('-Z', 'Y').to_euler(); data.clip_end = 1500
    if scal: data.type = 'ORTHO'; data.ortho_scale = scal
    else: data.lens = lens
    return ob


view = camera('course03 | overview', (-168, -205, 215), (8, 4, 2), 262)
plan = camera('course03 | plan', (8, 6, 300), (8, 6.001, 0), 300)
grid_c = camera('course03 | grid', surf(-18, 2.25, 2.38), surf(12, .25, 2.35), lens=23)
hill_c = camera('course03 | switchbacks', (92, -46, 38), (-2, 48, 3), lens=33)
brid_c = camera('course03 | stream', (40, -66, 9), (-30, -28, .5), lens=30)
ridge_c = camera('course03 | ridge', (40, 86, 16), (-14, -40, -2), lens=26)
data = bpy.data.lights.new('Valley morning', 'SUN'); data.energy = 2.2; data.angle = .14; data.color = (1, .93, .79)
sun = bpy.data.objects.new('Valley morning', data); studio.objects.link(sun); sun.rotation_euler = Vector((.41, .59, -1)).to_track_quat('-Z', 'Y').to_euler()
world = sc.world; bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.66, .82, .92, 1); bg.inputs[1].default_value = .78
me = bpy.data.meshes.new('Studio ground'); me.from_pydata([(-2400, -2400, -4.9), (2400, -2400, -4.9), (2400, 2400, -4.9), (-2400, 2400, -4.9)], [], [(0, 1, 2, 3)])
floor = bpy.data.objects.new('Studio ground', me); studio.objects.link(floor); me.materials.append(mat('Ground'))
sc.render.engine = 'CYCLES'; sc.cycles.samples = 20; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
try: sc.view_settings.view_transform = 'Khronos PBR Neutral'
except TypeError: pass
sc.view_settings.exposure = -.17; sc.render.resolution_percentage = 100; sc.render.image_settings.file_format = 'PNG'
sc.render.threads_mode = 'FIXED'; sc.render.threads = 12; sc.camera = view
bpy.context.preferences.filepaths.save_version = 0
sc.render.resolution_x = 1480; sc.render.resolution_y = 1000; sc.render.filepath = '//course03-overview.png'
bpy.ops.wm.save_as_mainfile(filepath=str(O / 'course03.blend'), compress=True)


def shot(cam, path, x, y, samples, hide=()):
    for n in hide: objects[n].hide_render = True
    sc.camera = cam; sc.render.resolution_x = x; sc.render.resolution_y = y; sc.cycles.samples = samples; sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True, scene=sc.name)
    for n in hide: objects[n].hide_render = False


if RENDER:
    shot(plan, W / 'plan.png', 1200, 1200, 8, ('DistantHills',))
    shot(view, O / 'course03-overview.png', 1480, 1000, 22, ('DistantHills',))
    shot(hill_c, O / 'course03-switchbacks.png', 1280, 760, 18)
    shot(brid_c, O / 'course03-stream.png', 1280, 760, 18)
    shot(ridge_c, O / 'course03-ridge.png', 1280, 760, 18)
print('BUILD_DONE')
