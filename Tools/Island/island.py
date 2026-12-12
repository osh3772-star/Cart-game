"""Build the standalone island from project root with Blender 5.3 --background --factory-startup.
Use -- preview to render drafts, -- final to export the editable scene and game mesh.
"""
import bpy
import random
import json
import sys
from pathlib import Path
from math import pi, tau, sin, cos, sqrt
from mathutils import Vector as V, Matrix
from mathutils.geometry import tessellate_polygon
from functools import lru_cache

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
out = Path.cwd() / 'Art/Island'
temp = Path.cwd() / 'Builds/Island'
renders = Path.cwd() / 'docs/images/island'
for folder in (temp, renders, out):
    folder.mkdir(exist_ok=True, parents=True)
final = 'final' in sys.argv
rng = random.Random(13283)
pick, rnd = rng.choice, rng.uniform
up = V((0, 0, 1))
zero = V((0, 0, 0))
ink = '331f30'
white = 'fff9ef'
materials = {}


def material(name):
    if name in materials:
        return materials[name]
    m = bpy.data.materials.new('M_' + name)
    tree = m.node_tree
    bsdf = tree.nodes.get('Principled BSDF')
    colors = tree.nodes.new('ShaderNodeVertexColor')
    colors.layer_name = 'Color'
    tree.links.new(colors.outputs[0], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = .39 if name == 'Surf' else .72
    bsdf.inputs['Specular IOR Level'].default_value = .14 if name == 'Surf' else .09
    materials[name] = m
    return m


@lru_cache(None)
def rgb(hexcode):
    return tuple(int(hexcode[i:i+2],16)/255 for i in (0,2,4)) + (1,)


def group(name):
    global collection
    collection = bpy.data.collections.new(name)
    sc.collection.children.link(collection)


def start(name, origin=zero, angle=0, style='Paint'):
    global title, pos, rot, verts, faces, colors, style_name, soft
    title, pos, rot = name, V(origin), Matrix.Rotation(angle, 3, 'Z')
    style_name = style
    verts, faces, colors, soft = [], [], [], []


def finish():
    mesh = bpy.data.meshes.new(title)
    mesh.from_pydata(verts, [], faces)
    if title in {'S009_Header','S009_Menu','C047_Apron'}:
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
        bm.to_mesh(mesh)
        bm.free()
        colors[:] = [colors[0]]*len(mesh.vertices)
    mesh.update()
    assert not mesh.validate(), title
    mesh.polygons.foreach_set('use_smooth', soft)
    mesh.materials.append(material(style_name))
    layer = mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='POINT')
    layer.data.foreach_set('color_srgb', [v for c in colors for v in rgb(c)])
    obj = bpy.data.objects.new(title,mesh)
    collection.objects.link(obj)
    obj.location = pos
    obj.rotation_euler = rot.to_euler()
    return obj


def vert(v, c):
    colors.append(c)
    verts.append(tuple(v))
    return len(verts)-1


def face(indices, smooth=True):
    faces.append(tuple(indices))
    soft.append(smooth)


def strip(a,b,closed=False,flip=False,smooth=True):
    for j in range(len(a) if closed else len(a)-1):
        k = (j+1)%len(a)
        q = [a[j],a[k],b[k],b[j]]
        face(q[::-1] if flip else q,smooth)


def disc(row, p, c, flip=False, smooth=False):
    idx = vert(p,c)
    for a,b in zip(row, row[1:]+row[:1]):
        face((b,a,idx) if flip else (a,b,idx),smooth)


def oval(center, radii, color, n=12, m=7, turn=0, bank=0, dome=False):
    # Front reliefs terminate on the reference plane. No unseen costume surfaces.
    vec = V(center)
    rx,ry,rz = radii
    R = Matrix.Rotation(turn,3,'Z') @ Matrix.Rotation(bank,3,'Y')
    a = R @ V((rx,0,0))
    b = R @ V((0,ry,0))
    d = R @ V((0,0,rz))
    paint = [color]*m if isinstance(color,str) else color
    for j in range(0 if dome else 1,m):
        v = j*pi/(2*m) if dome else -pi/2+j*pi/m
        row = []
        for i in range(n):
            u = i*tau/n
            q = a*cos(u) + (d if dome else b)*sin(u)
            row.append(vert(vec + q*cos(v) + (-b if dome else d)*sin(v),paint[j*len(paint)//m]))
        if not j and dome:
            # Flat opaque backing for reliefs viewed from the opposite shore.
            disc(row,vec,paint[0],True)
        if j:
            if j==1 and not dome:
                disc(row,vec-d,paint[0],True,True)
            else:
                strip(last,row,True)
        last = row
    disc(row,vec+(-b if dome else d),paint[-1],False,True)


def rod(points,radius,c,n=7,cap=True):
    pts = list(map(V,points))
    last = None
    for j,p in enumerate(pts):
        w = (pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)]).normalized()
        x = w.orthogonal().normalized() if not j else (x - w*w.dot(x)).normalized()
        y = w.cross(x)
        r = radius[j] if type(radius)==list else radius
        row = [vert(p + r*(x*cos(i*tau/n)+y*sin(i*tau/n)), c) for i in range(n)]
        if last is not None:
            strip(last,row,True)
        elif cap:
            disc(row,p,c,True)
        last = row
    if cap:
        disc(row,pts[-1],c)


def box(p, size, c, angle=0):
    x,y,z = [a/2 for a in size]
    R = Matrix.Rotation(angle,3,'Z')
    ids = [vert(V(p)+R@V((i*x,j*y,k*z)),c)
           for k in (-1,1) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    strip(ids[:4],ids[4:],True,False,False)
    face(ids[:4][::-1],False)
    face(ids[4:],False)


def smooth(path, samples=5, loop=False):
    ps = list(map(V,path))
    get = lambda i: ps[i%len(ps) if loop else max(0,min(i,len(ps)-1))]
    result = []
    for k in range(len(ps) if loop else len(ps)-1):
        a,b,c,d = [get(k+i) for i in (-1,0,1,2)]
        for j in range(samples):
            t = j/samples
            result.append(b + .5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(-a+3*b-3*c+d))))
    if not loop:
        result.append(ps[-1])
    return result


def patch(path, y, c, edge=0, rounded=True, depth=None):
    # Front-view silhouette, winding faces the viewer.
    path = smooth(path,4,True) if rounded else list(map(V,path))
    pts = [V((x, y if depth is None else depth(x,z)+y,z)) for x,z in path]
    ids = [vert(p,c) for p in pts]
    for i,j,k in tessellate_polygon([path]):
        a,b,d = (path[v] for v in (i,j,k))
        face((ids[i],ids[j],ids[k]) if (b-a).cross(d-a)>0 else (ids[k],ids[j],ids[i]))
    if edge:
        rod(pts+[pts[0]],edge,ink,6,False)


def stroke(path, depth, r=.12, c=ink, line=False):
    pts = [V((x,depth(x,z) if callable(depth) else depth,z)) for x,z in
           (path if line else smooth(path))]
    rod(pts,r,c,7,False)
    for p in (pts[0],pts[-1]):
        oval(p,(r*1.01,)*3,c,8,5)


def local(t):
    return V((sin(t),-cos(t),0))


def radius(t):
    return 65+9*sin(3*t+.6)+4.1*sin(5*t-1.2)+2.8*cos(4*t-.2)+1.4*sin(7*t)


def level(t):
    return 2.3+2.2*(1-cos(t))+.85*sin(3*t)-.62*sin(4*t)


def profile(t):
    h = level(t)
    crown = .43+.29*cos(t*5)
    hill = (.5-.5*cos(t))**2
    outer = 24+2*sin(6*t)+1.4*cos(9*t)
    return [(-24,-1.1),(-21,.18),(-18,.48),(-15,h*.57),(-11,h+crown+hill*5),
            (-7.4,h+.1),(-5.9,h-.035),(-5.55,h-.03),(-5.15,h-.02),(-4.93,h),
            (-4.70,h+.02),(-4,h+.048),(0,h+.12),(4,h+.048),(4.7,h+.02),(4.93,h),
            (5.15,h-.02),(5.55,h-.03),(5.9,h-.035),(7.4,h+.1),(11,h+crown+hill*3.3),
            (15,h*.78),(outer-5,.74),(outer-2,.14),(outer,-1.05)]


def ground(t,d=0):
    pp = profile(t)
    for (u,a),(v,b) in zip(pp,pp[1:]):
        if d<=v:
            return a+(b-a)*((d-u)/(v-u))
    return -1


def P(t,d=0,z=0):
    return local(t)*(radius(t)+d)+up*(ground(t,d)+z)


group('B001_Coast')
start('B001_Ribbon')
N = 384
palette = ('eab171 f9cf89 ffe6a3 d8e85b 70cc41 8dde45 b7e54b e0ca68 f6c475 fffff0 '
           'ffe7a0 f4bb6b fbd185 f4bb6b ffe7a0 fffff0 f6c475 e0ca68 b7e54b 8dde45 '
           '70cc41 97dd51 ffe6a3 f9cf89 eab171').split()
road = []
for i in range(N):
    t = tau*i/N
    road.append(P(t))
    row = [vert(local(t)*(radius(t)+u)+up*h, palette[j]) for j,(u,h) in enumerate(profile(t))]
    if i:
        strip(last,row)
    else:
        first = row
    last = row
strip(last,first)
finish()
length = sum((p-road[i-1]).length for i,p in enumerate(road))
# Authored closed center line. A non-rendering guide is also available in the .blend.
guide = bpy.data.curves.new('B001_Guide','CURVE')
guide.dimensions = '3D'
spline = guide.splines.new('POLY')
spline.points.add(len(road)-1)
spline.use_cyclic_u = True
for p,q in zip(spline.points,road):
    p.co = (*q,1)
route = bpy.data.objects.new('B001_Guide',guide)
collection.objects.link(route)
route.hide_render = True
route.hide_set(True)
print('Ring length',length)

start('B001_Sea',style='Surf')
for i in range(N):
    t = i*tau/N
    r = radius(t)
    edge = r+profile(t)[-1][0]
    row = [vert(local(t)*dist,c) for dist,c in
           [(6,'0c97c5'),(r-29,'11cad2'),(r-21,'68eddb'),(edge-4,'70f4e1'),
            (edge+3,'20d4dc'),(edge+11,'02aada'),(edge+26,'127cdb'),
            (edge+66,'154dbc'),(1100,'1a54bf')]]
    if i:
        strip(last,row)
    else:
        first = row
    last = row
    if not i:
        ring = []
    ring.append(row[0])
strip(last,first)
disc(ring,zero,'087daf')
finish()

start('B001_Surf',style='Surf')
for side in (1,-1):
    for band in range(3):
        for i in range(N*2):
            t = tau*i/(N*2)
            base = radius(t) + (profile(t)[-1][0]-2 if side>0 else -21)
            offset = -.6+band*2.4+.38*sin(43*t+band)+.28*sin(81*t+band)
            w = (.48 if band==0 else .24)*(1+.77*sin(33*t+band*2))
            row = [vert(local(t)*(base+side*offset+d)+up*(.058+band*.015-(.083+band*.015)*(d!=0)),c)
                   for d,c in ((-w,'88f7ec'),(0,'ffffff'),(w,'eaffff'))]
            if i:
                strip(last,row)
            else:
                first = row
            last = row
        strip(last,first)
for i in range(1550):
    t = rnd(0,tau)
    r = radius(t)
    d = rnd(9,r-27) if i%4==0 else r+rnd(28,96)
    p = local(t)*d+up*rnd(.055,.095)
    w = rnd(.22,1.95)
    c = pick(('fffaff','b6fff5','73ebff','69d7ff'))
    row = [vert((p.x+x*w,p.y+y*w,-.012),c) for x,y in [(-1,0),(0,-.11),(1,0),(0,.11)]]
    disc(row,p,c)
finish()

# Curls in the key visual, with a rising translucent-looking color band and white spray.
def breaker(side,x,y,z,scale):
    def curl(a,w=0):
        r = (9.6-1.18*a)+w
        return V((x+side*scale*(r*sin(a)-.9*a), y, z+scale*(7-r*cos(a))))
    for i in range(40):
        a = i/39*6.63
        row = []
        for j,c in enumerate(('094db6','1263cc','14a2dd','41dded','bdfffa','ffffff')):
            v = j/5
            p = curl(a,(-3.5+4.3*v)*(1.06-a/7))
            p.y += scale*((1-v)*3+1.7*cos(a*.6))
            row.append(vert(p,c))
        if i:
            strip(last,row,False,side==1)
        last = row
        if 9<i<38 and i%2:
            rr = scale*rnd(.28,.93)*(1.5-a*.12)
            oval(p,(rr,rr*.74,rr*1.07),'eaffff',9,5)
            for j in range(2):
                direction = V((rnd(-.18,.18)+1.23*(2*j-1),rnd(-.75,.1),rnd(.55,1.24)))
                bead = rnd(.12,.32)*scale
                q = p+direction.normalized()*(rr-bead*.37)
                oval(q,(bead,)*3,'edffff',7,4)
    # Flat seaward base under the breaking lip.
    for i in range(18):
        a = i/17*2.98
        q = curl(a,-3.35*(1.06-a/7))
        q.y += scale*(3.15+1.7*cos(a*.6))
        row = [vert((q.x,q.y+v*scale*1.4,q.z*(1-v)-v),c)
               for v,c in ((0,'1164bc'),(.44,'117cd4'),(1,'0bbadb'))]
        if i:
            strip(last,row,False,side==1)
        last = row


group('S011_Lagoon')
start('S011_Breakers',style='Surf')
for s in (-1,1):
    breaker(s,s*21,12,0,1.16 if s>0 else 1.32)
    breaker(s,s*27,15,0,.68)
finish()

# Timber landing and paired mooring piles at the outer edge.
dock_t = -.32
dock = local(dock_t)*(radius(dock_t)+16)
start('B001_Landing',dock,dock_t)
for i in range(39):
    y = -i*.77
    box((0,y,1.61),(8.8+rnd(-.11,.11),.735,.38),pick(('cc8149','e29958','d68750','efb372')))
    if i%2==0:
        for s in (-1,1):
            rod([(s*3.65,y,1.79),(s*3.65,y,1.835)],.073,'664232',7)
for s in (-1,1):
    box((s*3.65,-14.6,1.26),(.62,30,.68),'905232')
    for i in range(7):
        y = -1-i*4.6
        rod([(s*4.25,y,-1.3),(s*4.25,y,2.67)],.435,'96532e',10)
        rod([(s*4.25,y,2.65),(s*4.25,y,2.72)],.414,'f8c581',10)
        for z in (2.18,2.33):
            rod([(s*4.25,y,z),(s*4.25,y,z+.13)],.48,'f1cb8a',10)
finish()

# C018 is a front relief on the waterline, proportioned from view 06.
group('C018_C019')
start('C018', (0,5,0))
oval((0,.013,6.5),(10.15,7.1,9.3),['ad1635','dc1839','f9474e','ff6966'],48,16,dome=True)
oval((0,.02,12.4),(10.05,7.17,6.6),white,48,16,dome=True)
oval((0,0,20.6),(12.1,8.3,10.3),white,64,24,dome=True)


def mask(x,z):
    return -8.3*sqrt(max(.01,1-(x/12.1)**2-((z-20.6)/10.3)**2))


def bow(x,z):
    return -7.1*sqrt(max(.01,1-(x/10.15)**2-((z-6.5)/9.3)**2))


def map_face(fn,base):
    for i in range(base,len(verts)):
        x,y,z = verts[i]
        verts[i] = (x,y+fn(x,z),z)


def band(points,fn,c,raise_by):
    previous = None
    for x,z,z2 in points:
        row = [vert((x,fn(x,h)-raise_by,h),c) for h in (z,z2)]
        if previous:
            strip(previous,row)
        previous = row


band([(x,9.05-.007*x*x,10.26-.007*x*x) for x in (i*.24 for i in range(-40,41))],
     lambda x,z:min(bow(x,z),-7.17*sqrt(max(.01,1-(x/10.05)**2-((z-12.4)/6.6)**2))),
     'ff999e',.068)
for s in (-1,1):
    oval((s*3,-6.54,9.45),(.125,.48,.22),'ff999e',12,6)
hem = [(-9.25,6.92)]
for i in range(-2,3):
    x = i*3.7
    hem.extend([(x-1.2,5.85),(x,5.5),(x+1.2,5.85),(x+1.85,6.92)])
stroke(hem,lambda x,z:bow(x,z)-.01,.105,'bd243d')
for s in (-1,1):
    # Raised flippers, three scallops, and paired decorative hair tufts.
    oval((s*11.35,.163,14.44),(2.53,2.5,5.14),white,22,13,0,s*.76,True)
    for j in (-1,0,1):
        oval((s*(13.65+j*1.05),.112+.024*j,16.7-j*1.08),(1.24,1.56,1.98),white,16,9,0,s*.76,True)
    for j in (0,1):
        stroke([(s*(12.48+j*.98),16.82-j*.84),(s*(13.12+j*.98),16.22-j*.84)],
               -2.22,.097)
    for j in (-1,0,1):
        oval((s*(8.07+j*1.93),.2+.029*j,30.06-.7*j-.84*j*j),
             (2.12,2.24,3.92),'21192d',20,10,0,s*(.59+j*.53),True)
        oval((s*(7.94+j*.91),-1.83+.024*j,29.46-.54*j-.35*j*j),
             (1.15,.89,1.97),'ff624c',16,9,0,s*(.59+j*.35),True)
# Curved dark cap and central curl following the round forehead.
for i in range(121):
    u = -1+2*i/120
    x = u*11.23
    top = 20.6+10.3*sqrt(1-(x/12.1)**2)
    bottom = 27.84-3.16*u*u-6.81/(1+(x/2.13)**6)
    row = []
    for j in range(21):
        z = bottom+(top-bottom)*j/20
        row.append(vert((x,mask(x,z)-.125,z),'221b30'))
    if i:
        strip(last,row)
    last = row
for s in (-1,1):
    base = len(verts)
    oval((s*5.27,-.12,21.55),(2.45,.44,1.78),ink,32,14)
    oval((s*5.27,-.35,21.52),(2.22,.48,1.53),'fff8f5',32,14)
    oval((s*4.6,-.69,21.56),(1.39,.43,1.58),ink,24,12)
    oval((s*4.6,-.82,21.56),(1.21,.49,1.39),'ef493c',24,12)
    oval((s*4.38,-1.24,21.18),(.62,.18,.76),ink,18,10)
    oval((s*4.38,-1.34,21.18),(.45,.21,.56),white,18,10)
    # Trim the eyes at the ink line to keep both whisker marks visible.
    for i in range(base,len(verts)):
        x,y,z = verts[i]
        floor = 20.53-.043*(abs(x)-4.45)**2-.104*y
        verts[i] = (x,y,floor+(z-floor)*.098 if z<floor else z)
    stroke([(s*2.88,20.48),(s*4.45,20.58),(s*6.1,20.5),(s*7.52,20.17)],-1.52,.13)
    stroke([(s*2.94,23.97),(s*3.49,23.56),(s*4.04,23.68)],-.18,.144)
    stroke([(s*4.37,18.98),(s*5.48,19.17),(s*6.53,19.13)],-.19,.156)
    stroke([(s*4.52,18.22),(s*5.54,18.09),(s*6.46,17.73)],-.15,.14)
    map_face(mask,base)
base = len(verts)
patch([(-1.4,19.71),(-.68,19.52),(0,19.86),(.65,19.5),(1.41,19.7),
       (1.12,19.13),(1.01,17.58),(-.94,17.58),(-1.21,19.04)],-.16,ink)
patch([(-.98,19.22),(-.43,19.15),(0,19.48),(.41,19.14),(.97,19.25),
       (.58,18.8),(-.58,18.82)],-.266,white,rounded=False)
oval((0,-.201,19.19),(.092,.2,.092),white,10,6)
stroke([(-.36,16.87),(.34,16.76)],-.16,.13)
map_face(mask,base)
finish()

# Front views only. Left and right share sculpted details, mirrored as in the pair.
for s in (-1,1):
    start('C019_'+('A' if s<0 else 'B'),(s*15,-7,.18),s*-.23)
    def mini(x,z):
        return -2.97*sqrt(max(.01,1-(x/4.05)**2-((z-5.8)/4.04)**2))
    oval((0,.04,3),(3.7,2.6,3.95),['bb283e','f44752','ff7c7d'],32,14,0,s*.51,True)
    oval((0,0,5.8),(4.05,2.97,4.04),white,36,16,dome=True)
    for k in (-1,1):
        oval((k*3.88,.08,4.2-s*k*.77),(1.34,1.13,.85),white,16,8,0,s*.22,True)
        oval((-s*3.53,.2+.034*k,1.06+k*.71),(1.39,.85,.69),'ef4750',14,8,0,s*k*.54,True)
        for j in (-1,1):
            stroke([(k*4,4.2-s*k*.77+j*.18),(k*4.48,4.2-s*k*.77+j*.27)],-1.11,.062)
    base = len(verts)
    for k in (-1,1):
        oval((-s*.98+k*.9,-.08,7.55-s*k*.21),(.19,.143,.21),ink,12,7)
    oval((-s*.65,-.16,6.25),(.46,.28,.8),ink,20,9,0,s*.21)
    oval((-s*.68,-.4,5.93),(.27,.117,.21),'ffa3a0',12,6)
    oval((-s*.61,-.4,6.73),(.285,.098,.149),white,12,6)
    map_face(mini,base)
    oval((-s*1.28,-.66,9.05),(.68,1.05,.92),'df3d50',16,9,0,s*.24)
    for k in (-1,1):
        stroke([(-s*1.28+k*.16,9.46),(-s*1.29+k*.55,10.1)],-.78,.103)
    for k in range(-1,2):
        x = k*1.67
        stroke([(x-.81,2.17),(x,1.66),(x+.81,2.16)],
               lambda x,z:-2.6*sqrt(max(.02,1-(x/3.7)**2-((z-3)/3.95)**2))-.095,.083,'9b2b40')
    finish()

# Leaf blades: arched fronds have a raised rib, split outer margins and a pale tip.
def blade(root, a, size, lift, curl, width, palette, split=False):
    d = local(a)
    v = up.cross(d)
    steps = 19 if split else 5
    for i in range(steps+1):
        u = i/steps
        p = root + up*(.037*lift) + d*(u*size) + up*(size*(lift*u-curl*u*u))
        w = size*width*(.035+sin(pi*u)**.67)
        row = []
        for s in (-1,0,1):
            cut = .44 if split and i%2 and 3<i<steps-1 else 1
            q = p + s*w*cut*v - up*(s*s*.51*w)
            if s and split:
                q -= d*w*(.44 if cut<1 else .12)
            c = palette[2] if u>.79 else palette[0 if s else 1]
            row.append(vert(q,c))
        if i:
            strip(last,row,False,True)
        last = row


greens = [('138b52','64c636','afd937'),('008471','28ba68','81db48'),
          ('359b34','8ece2f','dfec59'),('007465','24aa55','93cc32')]


def palm(p,h,angle):
    d = local(angle)
    pts = [p - up*.72 + h*(up*1.05*u + d*(.6*u-.36*u*u)) for u in (j/13 for j in range(14))]
    for i,q in enumerate(pts):
        w = h*(.0507-.025*i/13)
        row = [vert(q+local(j*tau/9)*w,'b66d35' if i%2 else 'e1994c') for j in range(9)]
        if i:
            strip(last,row,True)
        last = row
    for i in range(10):
        a = angle + i*2.4
        blade(q,a,rnd(.39,.65)*h,.74+i*.075,1.26, .158,greens[i%3],True)
    for j in range(3):
        oval(q+local(j*tau/3)*h*.065-up*.034*h,(h*.055,h*.054,h*.073),'a2642a',8,5)


def garden(p,size):
    a = rnd(0,tau)
    for i in range(8):
        blade(p,a+i*2.429,size*rnd(.63,1.25),1.51+i*.116,1.14,.225,pick(greens))


def bloom(p,size,a):
    normal = (up*.79 + local(a)*.71).normalized()
    u = up.cross(normal).normalized()
    v = normal.cross(u)
    c1,c2 = pick([('de2546','ff6547'),('ee3675','ff9aba'),('fd8731','ffdf44'),
                  ('f43840','ff7656'),('ffac34','fff9d3')])
    for j in range(5):
        aa = tau*j/5+a
        d = u*cos(aa)+v*sin(aa)
        e = normal.cross(d)
        for k,(r,w,z,c) in enumerate(((0,.065,0,'991e3b'),(.52,.43,.17,c1),
                                        (.87,.45,.23,c2),(1.03,.19,.29,c2))):
            row = [vert(p+size*(d*(r+.036)+e*(s*w+r*.15)+normal*(z+s*s*.12)),c) for s in (-1,0,1)]
            if k:
                strip(last,row,False,True)
            last = row
    oval(p+normal*size*.19,(.23*size,)*3,'ffbd18',7,4)
    if size>.47:
        rod([p,p+normal*size*.79],size*.047,'ff9733',5)
        oval(p+normal*size*.79,(size*.134,)*3,'ffe65b',7,4)


def shrub(p,r):
    oval(p,(r,r*.873,.914*r),['005c4b','008c55','4ab82d','9ed83c'],9,5)


group('B001_Tropical')
for k in range(8):
    start('B001_Grove_%02d'%k)
    for j in range(5):
        t = (k+(j+.47)/5)*pi/4
        # Leave the timber landing and the shop approach unobstructed.
        if -.48 < t-tau < -.14 or .94<t<1.24:
            continue
        d = rnd(10.8,14.4)
        palm(P(t,d,-.25),rnd(9.5,17.6),t+rnd(-.9,.9))
    for j in range(3):
        t = (k+(j+.5)/3)*pi/4
        if 1.19<t<5.1:
            palm(P(t,-12,-.15),rnd(9,16),t+pi+rnd(-.6,.6))
    for j in range(48):
        t = (k+rnd(0,1))*pi/4
        side = pick((-1,1))
        if side>0 and (-.47<t-tau<-.18 or .85<t<1.25):
            continue
        if side<0 and (t<.66 or t>5.57):
            continue
        d = side*(rnd(9.7,14)+.92)
        size = rnd(1.24,3.31)
        shrub(P(t,d,-.35),size)
        if j%4==0:
            garden(P(t,d-side*1.26,-.37),size*1.35)
    finish()
    start('B001_Border_%02d'%k)
    for j in range(22):
        t = (k+rnd(0,1))*pi/4
        side = pick((-1,1))
        if side>0 and (-.4<t-tau<-.21 or .9<t<1.22):
            continue
        d = side*rnd(6.84,8.66)
        a = t+(pi if side>0 else 0)
        size = rnd(.69,1.68)
        garden(P(t,d,-.197),size)
        for i in range(3):
            q = P(t+.009*(i-1),d,.5*size)
            bloom(q,size*rnd(.29,.53),a+rnd(-1.14,1.14))
    for j in range(41):
        t = (k+rnd(0,1))*pi/4
        d = pick((-1,1))*rnd(5.84,7.53)
        r = rnd(.095,.282)
        oval(P(t,d,.012),(r*1.5,r,r*.53),pick(('fff59b','fbfbde','f98c6b','ffcd27')),6,3)
    finish()

# Dense canopy and draping vines, seen behind the eating spot and on the far turn.
for i,t in enumerate([.97,1.26,1.39,1.53,2.3,2.47,2.65,2.82,3.04,3.24,3.41,3.67]):
    start('B001_Canopy_%02d'%i)
    p = P(t,13.6,-1.8)
    h = rnd(12.4,18.7)
    top = p+up*h
    rod([p,p+up*4,top],[2.1,1.08,1.48],'945027',10)
    for j in range(5):
        a = t+j*tau/5
        q = top+local(a)*4.3+up*rnd(-1.85,.73)
        rod([top-up*(5+j*.09),q],[.87,.42],'995834',7)
        shrub(q,rnd(4.5,6.5))
    shrub(top+up*3.66,6.71)
    end = top-local(t)*5.6
    vine = smooth([top-up*2.6,(top+end)*.5-up*8.5,end],10)
    rod(vine,.129,'397f25',6)
    for j in (5,8,11,14,17):
        blade(vine[j],t+pi+.93*(-1)**j,1.12,-.4,.38,.33,greens[2])
    finish()

# A rocky shelf carries the crest into the lagoon behind the figures.
start('S011_Rocks')
for x in range(-24,25,3):
    h = rnd(4,9)
    oval((x,14+1.9*cos(x),.7),(rnd(2.7,4.1),4,h),
         ['253761','30466e','566d8a','96a9b5'],9,5,0,rnd(-.5,.5))
finish()

# White foam coils and broken wakes around the three figures.
start('S011_Wake',style='Surf')
for x,y,r in ((0,5,10.6),(-15,-7,4.33),(15,-7,4.33)):
    for i in range(3):
        for j in range(68):
            t = tau*j/68
            p = V((x,y,.115+i*.046+.045*(x!=0)))+local(t)*(r+i*1.46+.27*cos(7*t))
            w = (.175+.115*sin(t*9))*(2.4-i)
            row = [vert(p+local(t)*w*s-up*(p.z+.034)*abs(s),c) for s,c in [(-1,'65eee6'),(0,'ffffff'),(1,'cefff7')]]
            if j:
                strip(last,row)
            else:
                first = row
            last = row
        strip(last,first)
finish()

# Visitors by the pier: two leaves on the left, one on the right.
group('C042_Landing')
visitors = P(-.18,10.72,-.53)
for s in (-1,1):
    start('C042_'+('A' if s<0 else 'B'),visitors,-.18+pi+.47)
    x = s*1.95
    tone = '9c837b'
    oval((x,0,3.26),(1.95,1.41,1.76),tone,32,15,dome=True)
    for j in range(33):
        a = j*pi/32
        d = V((-cos(a),-sin(a),0))
        c = '674e48' if j%2 else '947973'
        row = [vert(V((x,.072,z))+d*r,col) for z,r,col in
               ((-1.22,2.24,c),(.22,1.87,c),(.78,1.56,tone),(1.42,1.36,tone),(2.07,1.36,tone))]
        if j:
            strip(last,row)
        else:
            skirt_edge = row
        last = row
    for a,b,c,d in zip(row,row[1:],skirt_edge[1:],skirt_edge):
        face((a,b,c,d),False)
    for k in (-1,1):
        oval((x+k*.93,-1.04,1.56),(.375,.391,.257),tone,14,8)
        oval((x+k*1.07,-1.14,3.65),(.112,.21,.157),'442928',13,7)
        oval((x+k*1.07,-1.349,3.71),(.054,.046,.093),'fff9dc',10,6)
        if s>0:
            for j in range(-2,3):
                xx = x+.98*k+.126*j
                def surface(u,v):
                    return -1.414*sqrt(max(.04,1-((u-x)/1.95)**2-((v-3.26)/1.76)**2))
                oval((xx,surface(xx,3.12)-.015,3.12),(.035,.066,.112),'543334',10,6,0,.38)
    for k in ((-1,1) if s<0 else (1,)):
        o = x+.36*k
        patch([(o-.241*k,4.9),(o-.34*k,5.56),(o+.44*k,5.96),
               (o+.35*k,5.31)],-.094,'977265',.056)
        stroke([(x+.125*k,4.99),(o+.42*k,5.91)],-.16,.039)
        for j in range(2):
            xx = x+k*(.22+.21*j)
            z = 5.2+.26*j
            stroke([(xx-.07*k,z+.21),(xx,z),(xx+.27*k,z-.01)],-.156,.028)
    finish()

# Reference S009: hanging plank sign, simple front boards and soup placard.
group('S009_Woodland')
stand_angle = 1.12-pi+.56
stand_pos = P(1.12,10.7,-.22)
start('S009_Front',stand_pos,stand_angle)
for s in (-1,1):
    box((s*3.66,.18,3.15),(.45,.64,8.42),'85412a')
    rod([(s*2.65,0,7.72),(s*2.65,0,5.7)],.067,'552d25',7)
box((0,.05,7.58),(8.32,.84,.52),'9a4f27')
for j in range(8):
    box((0,.41,.34+j*.57),(7.3,.36,.53),('efb670','f2c17f')[j%2])
box((0,-.17,5.68),(7.03,.45,2.26),'ffde9a')
for j in range(8):
    w = rnd(.33,.7)
    box((-2.7+(j%4)*1.72,-.406,5.68+(-1 if j<4 else 1)*rnd(.92,1)),(w,.03,.04),'ca7740')
box((-4.89,.03,4.42),(2.05,.43,4.19),'423f49')
box((-4.89,.24,1.43),(.28,.36,4.5),'8a4e32')
finish()

# The chef is drawn in low relief, tracing only the documented front outline.
chef = Matrix.Rotation(stand_angle,3,'Z') @ V((4.53,-.26,-.38))
start('C047',stand_pos+chef,stand_angle)
skin = 'ffe1ae'
def draw(points,y,c=skin,r=.049):
    patch(points,y,c,r)

draw([(-1.61,2.12),(-1.48,1.04),(-1.38,.31),(-1.11,.1),(-.57,.12),(-.64,.29),
      (-.97,.49),(-.76,1.89)],-.68)
draw([(.49,1.91),(.67,.96),(.59,.35),(.86,.24),(1.53,.29),(1.3,.47),(1.05,.59),
      (1.42,1.85)],-.69)
draw([(-1.57,1.93),(-1.77,2.67),(-1.65,3.72),(-1.33,4.32),(-1.43,4.88),
      (-1.12,5.64),(-.4,6.06),(-.09,6.13),(.06,6.32),(.21,6.13),(.83,5.91),
      (1.28,5.28),(1.3,4.66),(1.16,4.31),(1.62,3.92),(1.72,3.19),
      (1.61,2.63),(1.4,1.83),(.32,1.54)],-.79)
draw([(-1.57,2.18),(-.25,1.99),(1.33,2.02),(1.65,1.02),(.73,.89),
      (-.68,.95),(-.83,1.88)],-.89,'47424b')
draw([(-1.59,4.21),(-1.01,4.12),(-.7,3.67),(-.24,3.51),(.06,3.24),(.53,3.27),
      (.81,2.97),(.21,2.7),(-.29,2.67),(-.72,2.82),(-1.28,2.99),(-1.68,3.44)],-.98)
draw([(0,3.59),(.48,3.69),(.91,3.6),(1.58,3.71),(1.85,3.17),(1.54,2.82),
      (1.03,2.8),(.62,3.02),(.26,3.27),(.08,3.26)],-1.09)
for j in range(3):
    stroke([(.79+j*.18,3.64),(.99+j*.18,3.79),(1.16+j*.17,3.72)],-1.14,.028)
for x,z in [(-.04,5.29),(.61,5.22)]:
    oval((x,-.87,z),(.113,.034,.117),ink,14,7)
    oval((x,-.91,z),(.068,.023,.07),white,12,6)
    oval((x,-.939,z),(.027,.015,.032),ink,8,5)
    stroke([(x-.113,z+.203),(x-.012,z+.23),(x+.11,z+.167)],-.873,.024)
draw([(-.31,4.98),(.04,5.06),(.28,4.99),(.49,5.04),(.98,4.78),
      (.58,4.78),(.28,4.93),(-.13,4.89)],-.96,'856052',.033)
stroke([(.158,4.86),(.29,4.73),(.45,4.84)],-.93,.037)
stroke([(-1.33,5.43),(-.95,5.59),(-1.09,5.39),(-.63,5.51)],-.87,.046,ink,True)
finish()


def letters(label,content,center,width,height,color):
    font = bpy.data.curves.new(label,'FONT')
    font.font = jp
    font.body = content
    font.align_x = 'CENTER'
    font.align_y = 'CENTER'
    font.resolution_u = 3
    font.extrude = .025
    ob = bpy.data.objects.new(label,font)
    collection.objects.link(ob)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(ob)
    bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.curves.remove(font)
    pts = [v.co.copy() for v in mesh.vertices]
    assert pts
    dx,dy = [max(p[j] for p in pts)-min(p[j] for p in pts) for j in (0,1)]
    start(label,stand_pos+(chef if label.startswith('C047') else zero),stand_angle)
    for p in pts:
        vert(V(center)+V((p.x*width/dx,-p.z,p.y*height/dy)),color)
    for tri in mesh.polygons:
        face(tri.vertices,False)
    bpy.data.meshes.remove(mesh)
    finish()


jp = bpy.data.fonts.load('C:/Windows/Fonts/meiryob.ttc')
letters('S009_Header',''.join(map(chr,[23798,20108,37070])),(0,-.405,5.72),5.42,1.53,ink)
letters('S009_Menu','貝\n汁',(-4.89,-.194,4.46),1.34,3.07,white)
letters('C047_Apron','味自慢',(.29,-.9,1.47),1.59,.65,white)
bpy.data.fonts.remove(jp)

# Low flower beds frame the landing and soften the foot of the shop.
group('B001_Hibiscus')
for j,(center,angle) in enumerate(((visitors,-.18+pi+.47),(stand_pos,stand_angle))):
    start('B001_FlowerBank_%02d'%j,center,angle)
    for s in (-1,1):
        x = (4.1 if not j else (7.26 if s>0 else 6.23))*s
        shrub(V((x,0,-.46)),1.21)
        for k in range(5):
            p = V((x+(k-2)*.369+rnd(-.07,.07),rnd(-1.35,-.77),-.38))
            garden(p,rnd(.83,1.36))
            bloom(p+up*rnd(.65,1.12),rnd(.43,.61),rnd(-.44,.44))
    if j:
        oval((5.04,-.34,-.63),(2.84,1.68,.97),['279447','78bf35','9cda4a'],18,7)
    finish()

start('B001_LandingBeds')
for s in (-1,1):
    for k in range(14):
        t = dock_t+s*(.076+.007*k)
        d = 14.9+rnd(-1.3,1.56)
        p = P(t,d,-.38)
        garden(p,rnd(1,2))
        bloom(p+up*rnd(.91,1.38),rnd(.45,.83),dock_t+rnd(-.74,.74))
finish()

# Decorative sky is separate from the game mesh.
group('B001_Sky')
start('B001_Clouds')
for i in range(17):
    t = i*tau/17
    c = local(t)*rnd(310,430)+up*rnd(33,92)
    for j in range(-3,4):
        r = rnd(7,13)*(2.1-abs(j)*.39)
        p = c+V((cos(t),sin(t),0))*14*j+up*r*.56
        oval(p,(r*1.65,r*1.15,r),['9aceff','e1f9ff','fffefa'],12,7,t)
    oval(c,(62,16,6),['b1dbff','eaffff'],14,6,t)
clouds = finish()
clouds.visible_shadow = False

# Measure widths perpendicular to the road, then sweep vehicle and camera clearance.
from mathutils.bvhtree import BVHTree
bpy.context.view_layer.update()
dirs = [(road[(i+1)%N]-road[i-1]).normalized() for i in range(N)]
widths = [2*5.15*abs(local(tau*i/N).dot(d.cross(up))) for i,d in enumerate(dirs)]
def clearance(w,h):
    vv,ff = [],[]
    for i,p in enumerate(road):
        for b in (-1,1):
            vv.extend([p+dirs[i].cross(up)*w*b+up*z for z in (.13,h)])
        for k,l in ((0,1),(1,3),(3,2),(2,0)):
            ff.append((4*i+k,4*i+l,4*((i-1)%N)+l,4*((i-1)%N)+k))
    swept = BVHTree.FromPolygons(vv,ff)
    hits = {}
    for ob in sc.objects:
        if ob.type!='MESH' or ob.name in ['B001_Ribbon','B001_Sea','B001_Clouds']:
            continue
        tree = BVHTree.FromPolygons([ob.matrix_world @ v.co for v in ob.data.vertices],
                                    [tuple(p.vertices) for p in ob.data.polygons])
        pairs = swept.overlap(tree)
        if pairs:
            hits[ob.name] = sorted(set(i//4 for i,j in pairs))
    return hits


print('MIN_WIDTH',min(widths),'MAX_GRADE',max(abs(d.z) for d in dirs))
hits = clearance(3.8,4.75)
print('CLEARANCE',hits)
assert not hits, hits

def export():
    import struct
    path = out/'Island.glb'
    renderables = [o for o in sc.objects if o.type=='MESH' and o!=clouds]
    for o in sc.objects:
        o.select_set(o in renderables)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB',use_selection=True,
        export_yup=True,export_cameras=False,export_lights=False,export_animations=False,
        export_materials='EXPORT',export_vertex_color='ACTIVE')
    with path.open('rb') as f:
        magic,version,total,size,kind = struct.unpack('<4sIIII',f.read(20))
        assert magic==b'glTF' and version==2 and total==path.stat().st_size
        gltf = json.loads(f.read(size))
    primitives = [p for m in gltf['meshes'] for p in m['primitives']]
    assert all('COLOR_0' in p['attributes'] and 'NORMAL' in p['attributes'] for p in primitives)
    tris = sum(gltf['accessors'][p['indices']]['count']//3 for p in primitives)
    expected = sum(len(o.data.loop_triangles) for o in renderables)
    print('GLB',tris,expected,len(gltf['meshes']),len(gltf['materials']))
    assert tris==expected and len(gltf['meshes'])==len(renderables)
    path.with_suffix('.json').write_text(json.dumps({
        'units':'m','coordinates':'glTF Y up','closed':True,
        'length':round(length,3),'minProjectedWidth':round(min(widths),3),
        'triangles':tris,'materials':len(gltf['materials']),
        'centerline':[[round(p.x,4),round(p.z,4),round(-p.y,4)] for p in road]
    },indent=2)+'\n',encoding='utf8',newline='\n')


if final or 'export' in sys.argv:
    export()

group('Lookdev')
sc.render.engine = 'CYCLES'
sc.cycles.samples = 10 if final else 4
sc.cycles.max_bounces = 3
sc.cycles.use_denoising = True
sc.render.resolution_percentage = 100
sc.render.resolution_x,sc.render.resolution_y = (1920,1080) if final else (960,540)
sc.view_settings.view_transform = 'Standard'
sc.view_settings.exposure = -.36
sc.world = bpy.data.worlds.new('Daylight')
if not sc.world.node_tree:
    sc.world.use_nodes = True
nt = sc.world.node_tree
bg = nt.nodes.get('Background')
bg.inputs[0].default_value = (.73,.84,1,1)
bg.inputs[1].default_value = .98
sky = nt.nodes.new('ShaderNodeBackground')
ramp = nt.nodes.new('ShaderNodeValToRGB')
ramp.color_ramp.elements[0].color = (.53,.91,1.32,1)
ramp.color_ramp.elements[1].color = (.01,.31,1.18,1)
ramp.color_ramp.elements[1].position = .43
sep = nt.nodes.new('ShaderNodeSeparateXYZ')
nt.links.new(nt.nodes.new('ShaderNodeTexCoord').outputs['Generated'],sep.inputs[0])
nt.links.new(sep.outputs[2],ramp.inputs[0])
nt.links.new(ramp.outputs[0],sky.inputs[0])
mix = nt.nodes.new('ShaderNodeMixShader')
nt.links.new(nt.nodes.new('ShaderNodeLightPath').outputs[0],mix.inputs[0])
nt.links.new(bg.outputs[0],mix.inputs[1])
nt.links.new(sky.outputs[0],mix.inputs[2])
nt.links.new(mix.outputs[0],nt.nodes.get('World Output').inputs[0])
sun = bpy.data.lights.new('Key',type='SUN')
sun.energy,sun.angle = 2.06,.19
sun.color = (1,.896,.742)
ob = bpy.data.objects.new('Sun',sun)
collection.objects.link(ob)
ob.location = (-46,-60,80)
ob.rotation_euler = (-ob.location).to_track_quat('-Z','Y').to_euler()


def cam(name, xyz, target, mm):
    data = bpy.data.cameras.new(name)
    data.lens = mm
    data.clip_end = 1450
    ob = bpy.data.objects.new(name,data)
    collection.objects.link(ob)
    ob.location = xyz
    ob.rotation_euler = (V(target)-V(xyz)).to_track_quat('-Z','Y').to_euler()
    return ob


def front(origin,a,d,z):
    return origin+local(a)*d+up*z


cams = [
    cam('Market',front(stand_pos,stand_angle,16,3.1),stand_pos+up*3.6,35),
    cam('Pier',front(visitors,-.18+pi+.47,13,3.3),visitors+up*2.74,33),
    cam('Trail',P(.79,0,2.65),P(1.12,7,2.98),23),
    cam('Meadow',P(-.47,0,2.34),P(-.145,1,1.94),22),
    cam('North',P(3.06,0,2.7),P(3.31,0,1.3),23),
    cam('Garden',P(0,-5,1.96),(0,0,11.6),26),
    cam('Lagoon',(0,-63,10),(0,0,12.5),28),
    cam('Coast',(-13,-326,259),(0,-9,0),49),
    cam('Arrival',dock+local(dock_t)*42+up*8,(0,0,9),31)]
sc.camera = next(c for c in cams if c.name=='Coast')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            space = area.spaces.active
            space.overlay.show_overlays = False
            space.shading.color_type = 'VERTEX'
            space.region_3d.view_perspective = 'CAMERA'
            space.clip_end = 1500
            space.region_3d.view_camera_zoom = 6
bpy.context.view_layer.update()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str((out if final else temp)/'Island.blend'),compress=True)
for camera in cams:
    if 'check' in sys.argv or 'export' in sys.argv:
        break
    if 'coast-update' in sys.argv and camera.name in ('Pier','Meadow','North'):
        continue
    sc.camera = camera
    sc.render.filepath = str((renders if final else temp)/(camera.name+'.png'))
    bpy.ops.render.render(write_still=True)
