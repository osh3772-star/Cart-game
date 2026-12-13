"""Tour scenery, author in metres with the frontage along negative Y.
blender -b --factory-startup --python-exit-code 1 -P Tools/Coast/build.py -- [--qa <scripts>]
No runtime textures or third party scripts are required to import the resulting VUE1 files.
"""
import json
import math
import struct
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import intersect_ray_tri

root = Path(__file__).resolve().parents[2]
art = root / 'Art/Coast'
output = root / 'Assets/Tour/Architecture'
review = root / 'Builds/Models'
review.mkdir(parents=True, exist_ok=True)
Z = Vector((0, 0, 1))
V = Vector
tau = math.tau
sin, cos = math.sin, math.cos


def rgb(c):
    return ((c >> 16) & 255, (c >> 8) & 255, c & 255)


def tint(c, factor):
    return sum(min(255, round(channel * factor)) << (16 - i*8) for i, channel in enumerate(rgb(c)))


def to_unity(v):
    return v.x, v.z, v.y


class Sculpture:
    def __init__(self, label):
        self.name = label
        self.coords = []
        self.paint = []
        self.faces = []

    def add(self, co, colour):
        self.coords.append(tuple(co))
        self.paint.append(colour)
        return len(self.coords) - 1

    def link(self, lower, upper, count):
        for j in range(count):
            k = (j+1) % count
            self.faces.append((lower+j, lower+k, upper+k, upper+j))

    def oval(self, p, dim, c, rot=None, count=10, rings=6, shade=.17):
        p = V(p)
        def pt(x, y, z):
            q = V((dim[0]*x, dim[1]*y, dim[2]*z))
            if rot is not None:
                q = rot @ q
            self.add(p+q, tint(c, 1+shade*(z-.26)))
        first = len(self.coords)
        pt(0, 0, -1)
        for k in range(1, rings):
            a = math.pi*k/rings
            row = len(self.coords)
            for j in range(count):
                b = tau*j/count
                pt(sin(a)*cos(b), sin(a)*sin(b), -cos(a))
            if k == 1:
                for j in range(count):
                    self.faces.append((first, row+(j+1)%count, row+j))
            else:
                self.link(row-count, row, count)
        top = len(self.coords)
        pt(0, 0, 1)
        for j in range(count):
            self.faces.append((top, row+j, row+(j+1)%count))

    def pole(self, a, b, r1, r2, c, count=9):
        a, b = V(a), V(b)
        rot = (b-a).normalized().to_track_quat('Z', 'Y')
        start = len(self.coords)
        for o, r in [(a,r1), (b,r2)]:
            for j in range(count):
                theta = j*tau/count
                self.add(o + rot @ V((cos(theta)*r, sin(theta)*r, 0)), c)
        self.link(start, start+count, count)
        self.faces.append(tuple(range(start+count-1, start-1, -1)))
        self.faces.append(tuple(range(start+count, start+2*count)))

    def panel(self, p, size, c, rot=None):
        p = V(p)
        first = len(self.coords)
        for z in [-1, 1]:
            for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]:
                q = V((x*size[0]/2,y*size[1]/2,z*size[2]/2))
                self.add(p+(rot @ q if rot else q), tint(c, 1+z*.07))
        self.link(first, first+4, 4)
        self.faces.append(tuple(range(first+3, first-1, -1)))
        self.faces.append(tuple(range(first+4, first+8)))

    def import_painted(self, key, width, budget):
        # Recover base colours before simplification, including both sides of UV seams.
        # Vertex paint survives welding and decimation, avoiding texture/UV dependencies.
        bpy.ops.import_scene.gltf(filepath=str(art/(key+'.glb')))
        o = next(i for i in bpy.context.selected_objects if i.type=='MESH')
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply()
        mesh = o.data
        image = next(n.image for n in o.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE')
        w,h = image.size
        pixels = np.empty(4*w*h, dtype=np.float32)
        image.pixels.foreach_get(pixels)
        pixels = pixels.reshape(h,w,4)[:,:,:3]
        uv = np.array([v.uv[:] for v in mesh.uv_layers.active.data])
        x,y = (uv*[w,h]-.5).round().astype(int).T
        values = pixels[np.clip(y,0,h-1),np.clip(x,0,w-1)]
        colors = np.zeros((len(mesh.vertices),3))
        ids = np.array([loop.vertex_index for loop in mesh.loops])
        np.add.at(colors,ids,values)
        colors /= np.maximum(1,np.bincount(ids,minlength=len(colors)))[:,None]
        layer = mesh.color_attributes.new(name='Base',type='FLOAT_COLOR',domain='POINT')
        layer.data.foreach_set('color',np.column_stack((colors,np.ones(len(colors)))).astype('f').flatten())
        for layer in list(mesh.uv_layers):
            mesh.uv_layers.remove(layer)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00015)
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.00016)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        dec = o.modifiers.new('Silhouette', 'DECIMATE')
        dec.ratio = min(1,budget/len(mesh.polygons))
        bpy.ops.object.modifier_apply(modifier=dec.name)
        mesh = o.data
        mesh.calc_loop_triangles()
        floor = min(v.co.z for v in mesh.vertices)
        unit = width/o.dimensions.x
        first = len(self.coords)
        for v,entry in zip(mesh.vertices,mesh.color_attributes['Base'].data):
            p = (v.co-Z*floor)*unit
            c = np.array(entry.color_srgb[:3])*255
            if key=='Grotto':
                # Keep the carved grooves of the original stone and cool the river side.
                c = c*[.55,.83,.96]+[15,24,39]
            else:
                # The illustration has a muted yellow roof and warm rush-coloured walls.
                c = c*[1.09,1.005,.90]+[6,3,12]
                if p.z>3.7 and c[0]>172:
                    c = c*[1.06,.94,.78]
            rr,gg,bb = (int(n) for n in np.clip(c,0,255))
            self.add(p,(rr<<16)+(gg<<8)+bb)
        for tri in mesh.loop_triangles:
            self.faces.append(tuple(first+i for i in tri.vertices))
        bpy.data.objects.remove(o,do_unlink=True)

    def bake(self):
        mesh = bpy.data.meshes.new(self.name)
        floor = min(p[2] for p in self.coords)
        mesh.from_pydata([(x,y,z-floor) for x,y,z in self.coords],[],self.faces)
        mesh.update()
        colors = mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='POINT')
        for entry,colour in zip(colors.data,self.paint):
            entry.color_srgb = (*[val/255 for val in rgb(colour)],1)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.0004)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        mesh.calc_loop_triangles()
        if mesh.validate() or len(mesh.vertices)>=65536:
            raise ValueError(self.name+' failed the runtime mesh contract')
        o = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(o)
        mesh.materials.append(enamel)
        for face in mesh.polygons:
            face.use_smooth = True
        with (output/(self.name+'.bytes')).open('wb') as f:
            f.write(struct.pack('<4s4I', b'VUE1',len(mesh.vertices),3*len(mesh.loop_triangles),0,0))
            for v,entry in zip(mesh.vertices,mesh.color_attributes['Pigment'].data):
                r,g,b = [round(c*255) for c in entry.color_srgb[:3]]
                f.write(struct.pack('<6fIB',*to_unity(v.co),*to_unity(v.normal),(r<<16)+(g<<8)+b,0))
            for tri in mesh.loop_triangles:
                a,b,c = tri.vertices
                f.write(struct.pack('<3H',a,c,b))
        print('MESH',o.name,len(mesh.loop_triangles),'tris',len(mesh.vertices),'v',flush=True)
        return o


def teahouse():
    m = Sculpture('ReedInn')
    m.import_painted('Straw',10,5900)
    # A split noren, hanging paper lanterns and wooden serving counter sit inside
    # the generated open porch. The cloth stops at the sill rather than the floor.
    brown,red,cream = 0x864033,0xD83D56,0xFFF0C4
    m.panel((0,-1.16,3.29),(7.12,.15,.16),brown)
    m.panel((0,-.48,1.54),(5.7,.78,.71),0xB86234)
    m.panel((0,-.56,1.91),(5.91,1.02,.135),0xEDAD56)
    for j in range(-2,3):
        x = j*1.24
        for i in [-1,1]:
            m.panel((x+i*.36,-1.2,3.16),(.14,.067,.34),cream)
        m.panel((x,-1.26,2.84),(1.176,.092,.77),red if j%2 else 0xF06072)
        m.panel((x,-1.309,2.54),(1.12,.024,.042),cream)
        for i in range(5):
            a = i*tau/5
            m.oval((x+.146*sin(a),-1.314,2.89+.146*cos(a)),(.086,.041,.093),cream,count=7,rings=4)
        m.oval((x,-1.353,2.89),(.074,.044,.074),0xFFC649,count=7,rings=4)
        if j!=0:
            m.pole((x,-.62,1.97),(x,-.62,2.17),.11,.19,0x643649)
            m.pole((x,-.62,2.15),(x,-.62,2.192),.191,.195,cream)
    for i in [-1,1]:
        x = i*3.73
        m.pole((x,-1.41,2.7),(x,-1.41,3.82),.023,.023,brown)
        m.oval((x,-1.41,2.57),(.32,.32,.46),0xF45332)
        for z in (2.13,2.94):
            m.pole((x,-1.41,z),(x,-1.41,z+.094),.216,.221,0x463137)
        m.pole((x,-1.41,2.49),(x,-1.41,2.65),.337,.337,cream,14)
        m.panel((x*.8,-3.51,1.42),(.19,.19,.89),brown)
        m.panel((x*.8,-2.42,1.75),(.17,2.52,.16),0xB95744)
    for j in range(3):
        m.panel((0,-3.97-.38*j,.82-.31*j),(3.42+.16*j,.52,.332),0xB86439)
    return m.bake()


def cloud_tree():
    m = Sculpture('SugarLinden')
    m.pole((0,0,0),(.06,-.12,2.28),.43,.26,0xE0A167)
    m.pole((.06,-.12,2.20),(-.12,0,4.36),.28,.19,0xFFD688)
    for j in range(6):
        a = j*tau/6+.36
        p = V((cos(a),sin(a),0))
        h = 2.08+.26*(j%3)
        m.pole((0,0,h),p*1.54+Z*(h+.84),.17,.08,0xF2B372)
        m.pole(p*1.32+Z*(h+.7),p*1.48+Z*3.95,.094,.09,0xFFE19D)
    for j in range(7):
        a = j*tau/7
        m.oval((1.34*cos(a),1.22*sin(a),3.91+.16*cos(3*a)),(1.23,1.22,1.16),
               [0x57A34D,0x319653,0x53AC62][j%3],count=10,rings=6)
    for j in range(8):
        a = j*tau/8+.13
        m.oval((1.53*cos(a),1.44*sin(a),4.58+.27*sin(2*a)),(1.4,1.33,1.32),
               [0x6DC956,0x87D755,0x78D959][j%3],count=12,rings=7)
    for j in range(5):
        a = j*tau/5+.45
        m.oval((1.03*cos(a),1.05*sin(a),5.61+.22*sin(a)),(1.28,1.29,1.33),
               0xA5E771 if j%2 else 0x9FE56C,count=12,rings=7)
    m.oval((0,.14,6.13),(1.27,1.18,1.25),0xBDF183,count=12,rings=7)
    return m.bake()


def flowerbank():
    m = Sculpture('ConfettiHedge')
    m.oval((0,0,.53),(1.34,1.09,.53),0x378F59)
    for j in range(7):
        a = j*tau/7
        m.oval((1.0*cos(a),.75*sin(a),.71+.18*cos(2*a)),(.78,.72,.65),0x68BD59 if j%2 else 0x74D057)
    m.oval((0,0,1.19),(1.25,.94,.69),0x99DB61, count=12)
    base=len(m.faces)
    for j in range(18):
        a = 2.399963*j
        z = .19+.77*j/17
        u = math.sqrt(1-z*z)
        direction = V((u*cos(a),u*sin(a),z))
        # Project every flower onto the rounded shrub surface.
        q = V((0,0,.64))
        pos = None
        for f in m.faces[:base]:
            hit = intersect_ray_tri(*(V(m.coords[k]) for k in f[:3]),direction,q)
            if hit and (pos is None or (hit-q).length>(pos-q).length):
                pos=hit
            if len(f)==4:
                hit=intersect_ray_tri(*(V(m.coords[k]) for k in (f[2],f[3],f[0])),direction,q)
                if hit and (pos is None or (hit-q).length>(pos-q).length):
                    pos=hit
        if pos is None:
            continue
        c = (0xFD6791,0xFFF8DD,0xFFCF39,0xB2AFFE,0xFFB3DB)[j%5]
        path = direction.to_track_quat('Z','Y')
        for i in range(5):
            b=i*tau/5
            d=path @ V((cos(b),sin(b),0))
            m.oval(pos+.105*d,(.087,.087,.081),c,count=6,rings=4,shade=.065)
        m.oval(pos+direction*.055,(.077,.077,.078),0xFFE06B if j%5!=2 else 0xFF7654,count=6,rings=4)
    return m.bake()


bpy.ops.wm.read_factory_settings(use_empty=True)
enamel = bpy.data.materials.new('Painted sugar')
if enamel.node_tree is None:
    enamel.use_nodes = True
tree = enamel.node_tree
vertex = tree.nodes.new('ShaderNodeVertexColor')
vertex.layer_name = 'Pigment'
bsdf = next(node for node in tree.nodes if node.type=='BSDF_PRINCIPLED')
tree.links.new(vertex.outputs['Color'],bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = .82
vertex.location=(-570,320)
assets = [teahouse(), cloud_tree(), flowerbank()]
stone = Sculpture('StreamStone')
stone.import_painted('Grotto',2.6,540)
assets.append(stone.bake())

# Workbench contact sheet uses actual game vertex paint. Review meshes at origin
# before laying out the source scene for later hand edits.
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.view_settings.view_transform='Standard'
sc.display.shading.light='STUDIO'
sc.display.shading.color_type='VERTEX'
sc.display.shading.show_specular_highlight=False
sc.display.shading.show_cavity=True
sc.render.resolution_x=608
sc.render.resolution_y=486
sc.render.resolution_percentage=100
bpy.ops.object.camera_add()
camera=sc.camera=bpy.context.object
camera.data.type='ORTHO'
for obj in assets:
    for solid in assets:
        solid.hide_render=solid!=obj
    camera.data.ortho_scale = max(obj.dimensions)*1.61
    for j,v in enumerate(((0,-1,.19),(.8,-1,.58),(-.93,.78,.31))):
        camera.location=Z*obj.dimensions.z*.5 + V(v)*22
        camera.rotation_euler=(-V(v)).to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=str(review/(obj.name+str(j)+'.png'))
        bpy.ops.render.render(write_still=True)
bpy.data.objects.remove(camera,do_unlink=True)
for o in assets:
    o.hide_render=False
if '--qa' in sys.argv:
    sys.path.insert(0,sys.argv[sys.argv.index('--qa')+1])
    import qa_check,review_shots
    for obj in assets:
        result=qa_check.run(objects=[obj.name], profile='game',uv=False)
        print('CHECK',obj.name,result['pass'],result['errors'][:3],result['warnings'][:2],flush=True)
        (review/(obj.name+'.json')).write_text(json.dumps(result,indent=2,default=str))
        review_shots.run(objects=[obj.name],mode='wire',out=str(review/(obj.name+'-wire.png')),
                         res=324,views=['front','right','three_quarter'])
for i,solid in enumerate(assets):
    solid.location.x = [0,10,-8,-11.6][i]
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active=assets[0]
assets[0].select_set(True)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(art/'CoastKit.blend'),compress=True)
