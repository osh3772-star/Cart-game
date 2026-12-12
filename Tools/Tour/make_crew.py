"""Blender 5 script. Run in background with --python to rebuild the ten .crew meshes.
Uses an isolated BMesh per solid, leaving the open scene and its selection untouched.
Local front = -Y. Units are metres. Rigid parts rotate about shoulder and neck sockets.
"""
import bmesh
from mathutils import Vector as V, Matrix
from math import pi, cos, sin
import struct
from pathlib import Path

OUTPUT = Path(__file__).resolve().parents[2] / 'Assets/Tour/Resources/Crew'
OUTPUT.mkdir(parents=True,exist_ok=True)
WHITE,CREAM,INK,ROSE,RED,GOLD,TEAL,BLUE=0xFFFEF5,0xFFEBC7,0x322139,0xFF887C,0xED493D,0xFFBE2D,0x16B8A2,0x204580

def xyz(v):
    return v[0],v[2],v[1]

class Crew:
    def __init__(self,n):
        self.n=n
        self.groups=[[],[],[],[]]
        self.pivots=[V(p) for p in [(0,0,0),(0,0,.65),(-.29,0,.49),(.29,0,.49)]]
        self.part=0

    def emit(self,mesh,color,mat):
        mesh.transform(mat)
        mesh.normal_update()
        mesh.verts.index_update()
        assert all(e.is_manifold for e in mesh.edges)
        triangles=[(a.vert.index,c.vert.index,b.vert.index) for a,b,c in mesh.calc_loop_triangles()]
        verts=[(*xyz(v.co-self.pivots[self.part]),*xyz(v.normal),color) for v in mesh.verts]
        self.groups[self.part].append((verts,triangles))
        mesh.free()

    def ball(self,p,r,c,tilt=0,seg=12):
        mesh=bmesh.new()
        bmesh.ops.create_uvsphere(mesh,u_segments=seg,v_segments=max(5,seg//2),radius=1.)
        if isinstance(r,(int,float)):r=(r,r,r)
        mat=Matrix.Translation(p) @ Matrix.Rotation(tilt,4,'Y') @ Matrix.Diagonal((*r,1.0))
        self.emit(mesh,c,mat)

    def taper(self,a,b,r,s,c,count=12):
        mesh=bmesh.new()
        d=V(b)-V(a)
        bmesh.ops.create_cone(mesh,cap_ends=True,cap_tris=True,segments=count,radius1=r,radius2=s,depth=d.length)
        self.emit(mesh,c,Matrix.Translation((V(a)+V(b))*.5) @ d.to_track_quat('Z','Y').to_matrix().to_4x4())

    def export(self):
        tri_count=0
        with (OUTPUT/f'course{self.n:02d}.crew').open('wb') as out:
            out.write(b'FAN1')
            for pivot,parts in zip(self.pivots,self.groups):
                verts,indices=[],[]
                for v,t in parts:
                    indices.extend(i+len(verts) for face in t for i in face)
                    verts.extend(v)
                assert 0<len(verts)<65536
                tri_count+=len(indices)//3
                out.write(struct.pack('<3fii',*xyz(pivot),len(verts),len(indices)))
                for vert in verts: out.write(struct.pack('<6fI',*vert))
                out.write(struct.pack('<%dH'%len(indices),*indices))
        print(f'course{self.n:02d}: {tri_count} tris')

    def build(self):
        n=self.n
        ball,tube=self.ball,self.taper
        fur=[WHITE,WHITE,0xF47621,0xE6AC72,0x8976D7,0xFFB712,0xC24820,0x9585EE,0x583A42,0xE99344][n-1]
        coat=[GOLD,BLUE,TEAL,RED,0x543692,INK,0x133A72,0x503591,0x50AF68,TEAL][n-1]
        dark=[0xFFB7BA,0x30426C,0x71351D,0x703D24,0x492C77,0x502C22,0x3E2232,0x6241B4,0x412436,0x914025][n-1]
        self.part=0
        ball((0,.02,.426),(.344,.29,.358),coat if n in (7,8) else WHITE if n==9 else fur,0,16)
        ball((0,-.133,.39),(.26,.174,.254),CREAM if n!=7 else RED)
        for i in [-1,1]:
            ball((.18*i,-.07,.115),(.141,.197,.115),GOLD if n in (2,8) else dark if n in (3,4,6,7,9,10) else fur)
        if n==6:
            for z,r in [(.30,.302),(.482,.35)]:
                ball((0,.01,z),(r,.324,.084),dark)
        if n==3:
            ball((.34,.25,.41),(.20,.22,.43),fur,.86)
            ball((.617,.25,.655),(.14,.148,.172),CREAM,.84)
        if n==7:
            for j in range(6):
                ball((.24+j*.094,.251,.272+j*.07),.15,fur if j%2==0 else dark,0,10)
            tube((0,-.33,.18),(0,-.416,.528),.275,.275,RED,20)
            for z,y in [(.18,-.33),(.528,-.416)]:
                tube((0,y,z-.024),(0,y-.011,z+.024),.291,.291,GOLD,20)
            tube((0,-.42,.55),(0,-.425,.568),.257,.257,CREAM,20)
            for j in range(7):
                ball((.276*cos(j*pi/6),-.40-.269*sin(j*pi/6),.434-.058*sin(j*pi/6)),.025,INK,0,8)
        ball((0,-.008,.647),(.354,.322,.121),coat,0,16)
        if n not in (6,7):
            ball((0,-.31,.584),(.109,.078,.11),GOLD if n in (2,4,8,9) else coat)
            if n==5:
                tube((0,-.39,.39),(0,-.39,.53),.01,.106,0x5AF9EB,5)
                tube((0,-.39,.53),(0,-.39,.60),.106,.013,0xABFFEF,5)
            else: ball((-.03,-.382,.61),.023,CREAM,0,8)
        self.part=1
        ball((0,0,1.025),(.574,.46,.474),fur,0,24)
        for i in [-1,1]:
            if n==1:
                for y,r,c in [(0,.139,WHITE),(-.073,.083,ROSE)]:
                    ball((i*.224,y,1.667),(r,r*.8,r+.25),c,i*.19,16)
            if n in (3,5,7):
                tube((i*.332,0,1.248),(i*.544,0,1.634),.20,.059,WHITE if n==7 else fur)
                tube((i*.347,-.099,1.28),(i*.522,-.062,1.57),.122,.024,dark)
            if n in (4,9,10):
                ball((i*.517,.01,1.248),(.199,.115,.207 if n==10 else .109),fur,i*.64)
                ball((i*.565,-.075,1.272),(.11,.064,.121 if n==10 else .054),ROSE,i*.64)
            if n==4:
                a=(i*.21,0,1.34)
                for j in range(5):
                    b=(i*(.222+.055*j),.03*j,1.5+.079*j-.011*j*j)
                    tube(a,b,.102-j*.018,.084-j*.018,dark)
                    a=b
            if n==6:
                tube((i*.174,0,1.36),(i*.277,0,1.699),.024,.023,dark)
                ball((i*.277,0,1.699),.072,dark)
            if n in (3,7):
                ball((i*.34,-.188,.89),(.278,.226,.143),CREAM,-i*.19)
                ball((i*.25,-.391,1.247),(.082,.044,.043),CREAM,-i*.32)
            if n==7:
                ball((i*.24,-.363,1.042),(.134,.066,.141),dark)
            if n==8:
                ball((i*.217,-.39,1.076),(.231,.081,.229),GOLD)
                ball((i*.217,-.409,1.076),(.209,.089,.204),CREAM)
                tube((i*.293,0,1.30),(i*.573,.05,1.57),.205,.025,dark)
            y=-.514 if n==8 else -.431
            ball((i*.212,y,1.063),(.064,.045,.08),INK)
            ball((i*.212-.014,y-.037,1.093),.021,WHITE,0,8)
            ball((i*.334,-.39,.948),(.084,.04,.048),ROSE)
        if n in (2,8):
            ball((0,-.453,.944),(.142,.146,.088),GOLD)
        else:
            ball((0,-.419,.916),(.19,.081,.124),CREAM)
            ball((0,-.511,.957),(.065,.033,.044),INK)
            for i in [-1,1]:
                tube((0,-.51,.92),(i*.06,-.49,.875),.014,.013,INK,7)
                tube((i*.06,-.49,.875),(i*.094,-.494,.902),.013,.013,INK,7)
                if n==5: tube((i*.104,-.495,.91),(i*.098,-.504,.813),.038,.004,WHITE)
        if n==2:
            tube((0,0,1.402),(0,0,1.49),.316,.326,BLUE)
            tube((0,0,1.488),(0,0,1.629),.335,.39,WHITE,24)
            ball((0,0,1.643),.067,BLUE)
        if n==9:
            for j in range(15):
                a=2*pi*j/15
                ball((.424*cos(a),-.11,1.02+.36*sin(a)),.204,WHITE)
        if n==10:
            ball((0,0,1.36),(.576,.49,.29),dark,0,20)
            tube((0,0,1.59),(.042,0,1.795),.083,.046,0x613024)
            ball((.18,0,1.752),(.119,.073,.225),0x7CB530,1.15)
            for j in range(18):
                a=pi*2*j/18
                ball((.524*cos(a),.457*sin(a),1.326),.069,0xAA6025,0,8)
        if n in (6,8):
            x,z=(.329,1.434) if n==6 else (0,1.354)
            for j in range(5):
                a=j*2*pi/5
                ball((x+.10*sin(a),-.34,z+.10*cos(a)),(.064,.071,.11),WHITE if n==6 else GOLD,a)
            ball((x,-.408,z),.084,GOLD)
        for i in [-1,1]:
            self.part=2 if i<0 else 3
            if n==7:
                ball((i*.368,-.179,.51),(.11,.25,.106),BLUE)
                tube((i*.405,-.255,.472),(i*.121,-.538,.711),.031,.028,CREAM)
                ball((i*.121,-.538,.711),.063,GOLD)
            elif n in (2,5,6,8):
                for j in range(3):
                    ball((i*(.54-.062*j),.022,.48+.156*j),(.312,.103,.145),
                         [dark,fur,coat][j] if n!=6 else 0xAEEFEF,-i*(1.13-.31*j))
            else:
                ball((i*.413,-.04,.523),(.218,.127,.132),fur,-i*.26)
                ball((i*.55,-.072,.582),.112,dark if n in (3,4,9) else fur)
                if i==1 and n in (1,3):
                    tube((.5,-.171,.445),(.787,-.151,.938),.023,.021,0xAB6630)
                    for j in range(5):
                        a=j*pi*.349-.698 if n==3 else j*2*pi/5
                        ball((.78+.128*sin(a),-.145,.94+.128*cos(a)),(.072,.036,.158),RED,a)
                    ball((.78,-.192,.94),.049,GOLD)
        self.export()

for i in range(1,11):
    Crew(i).build()
