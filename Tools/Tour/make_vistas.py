"""Blender background build for the ten course environments. No edits to the open scene.
Source geometry uses Blender Z up, -Y front. Export Y up and reverse triangle winding.
"""
from math import sin, cos, pi
from mathutils import Matrix, Vector
from pathlib import Path
import bmesh
import bpy
import struct

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/Tour/Architecture'
OUT.mkdir(exist_ok=True,parents=True)
C=0xffebbc
W=0xfffae6
R=0xd34133
T=0x76392a
D=0x293052
B=0x287986
G=0xffc344
L=0xffe476
P=0xf66786
TWO=2*pi

def color(c):return [(c>>16)&255,(c>>8)&255,c&255]
def paint(ch):return sum(max(0,min(255,round(v)))<<(16-i*8) for i,v in enumerate(ch))
def tone(a,b,t):return paint(x*(1-t)+y*t for x,y in zip(color(a),color(b)))
def bearing(a,r,z=0):return Vector((r*cos(a),r*sin(a),z))
def trs(v):return (v.x,v.z,v.y)

# One Blender mesh for each reusable solid. Larger facades share the same stone, trim
# and window components, using the sky and the garage painting as colour references.
def primitive(kind,count=8,taper=0):
    key=(kind,count,taper)
    if key in cache:return cache[key]
    bm=bmesh.new()
    if kind=='box': bmesh.ops.create_cube(bm,size=1.)
    elif kind=='oval': bmesh.ops.create_uvsphere(bm,u_segments=count,v_segments=max(4,count//2),radius=1.)
    else:bmesh.ops.create_cone(bm,cap_ends=True,cap_tris=True,segments=count,radius1=1.,radius2=taper,depth=1.)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.normal_update()
    assert all(e.is_manifold for e in bm.edges)
    val=[[(v.co.copy(),(v.normal if kind=='oval' else f.normal).copy()) for v in reversed(f.verts[:])] for f in bm.faces]
    bm.free()
    cache[key]=val
    return val

cache={}
def stamp(template,p,scale,c,rotation=None,glow=0):
    m=Matrix.Diagonal(Vector(scale))
    if rotation is not None:m=rotation@m
    n=m.inverted().transposed()
    for face in template:
        for v,no in face:
            w=Vector(p)+m@v
            normal=(n@no).normalized()
            # Bake bounced colour and local occlusion. Window lamps are unshaded.
            warm=normal.z*.5+.5
            tint=tone(low,high,warm)
            pigment=tone(c,tint,.045+.08*(1-warm)) if not glow else c
            rgb=paint(channel*(1 if glow else (.88+.12*warm)) for channel in color(pigment))
            key=(*trs(w),*trs(normal),rgb,glow)
            indices.append(verts.setdefault(key,len(verts)))

def box(p,scale,c,a=0,x=0):
    stamp(primitive('box'),p,scale,c,Matrix.Rotation(a,3,'Z')@Matrix.Rotation(x,3,'X'))
def egg(p,scale,c,n=10,glow=0):
    stamp(primitive('oval',n),p,scale,c,glow=glow)
def rod(p,b,r,q,c,n=10,glow=0):
    d=Vector(b)-Vector(p)
    stamp(primitive('rod',n,round(q/r,4)),(Vector(p)+Vector(b))*.5,(r,r,d.length),c,d.to_track_quat('Z','Y').to_matrix(),glow)
def post(x,y,z,h,r,c,q=None,n=12,glow=0):
    rod((x,y,z),(x,y,z+h),r,r if q==None else q,c,n,glow)
def ball(x,y,z,r,c,glow=0):
    egg((x,y,z),(r,r,r),c,10,glow)
def hoop(origin,r,w,c,vertical=False,k=24,glow=0):
    def pt(j):
        v=bearing(j*TWO/k,r)
        return Vector(origin)+(Vector((v.x,0,v.y)) if vertical else v)
    for j in range(k):rod(pt(j),pt(j+1),w,w,c,6,glow)
def window(x,y,z,w,h,frame=D,lamp=L):
    box((x,y,z),(w,.24,h),frame)
    stamp(primitive('box'),(x,y-.14,z),(.78*w,.1,.81*h),lamp,glow=1)
    box((x,y-.22,z),(.09*w,.12,h),frame)
    box((x,y-.21,z+.07*h),(w,.14,.07*h),frame)
def turret(x,y,z,r,h,base,roof):
    post(x,y,z,h,r,base,r*.87,16)
    for t in [.12,.77,.95]:
        post(x,y,z+h*t,.24,r+(.08-t*.15)*r,C)
    for a in range(8):
        t=TWO*a/8
        v=bearing(t,.89*r,z+.57*h)+Vector((x,y,0))
        stamp(primitive('box'),v,(.41*r,.22,.282*h),D,Matrix.Rotation(t+pi*.5,3,'Z'))
        stamp(primitive('box'),v+bearing(t,.13),(.26*r,.08,.214*h),L,Matrix.Rotation(t+pi*.5,3,'Z'),1)
    post(x,y,z+h,.32,r*1.27,roof)
    post(x,y,z+h+.32,r*1.81,r*1.24,roof,.08,16)
    post(x,y,z+h+r*1.8,.42,.143,G)
    ball(x,y,z+h+r*1.8+.44,.32,G)
def gable(x,y,z,w,deep,h,painted,roof):
    box((x,y,z+h*.5),(w,deep,h),painted)
    for sign in [-1,1]:
        yy=y+sign*deep*.246
        box((x,yy,z+h+deep*.135),(w+.87,deep*.71,.38),roof,x=-sign*.57)
        box((x,y+sign*deep*.51,z+h-.096),(w+.72,.26,.31),C)
    box((x,y,z+h+deep*.164),(w,deep*.53,deep*.34),roof)
    for j in [-1,0,1]:window(x+w*j*.298,y-deep*.5,z+.57*h,w*.182,h*.4)
    for sign in [-1,1]:
        box((x+sign*w*.476,y-deep*.51,z+h*.5),(.31,.43,h),T)
    box((x,y-deep*.51,z+h*.15),(w,.34,.31),T)
def banner(x,y,z,c):
    post(x,y,z,3,.07,D)
    for j in range(8):
        box((x+.18*j,y+.14*sin(j),z+2.47+.17*sin(j)),(.21,.07,1-.074*j),c)
def make(n):
    if n==1:
        # A hillside abbey with narrow belfries and a circular rose window.
        gable(0,0,-3,15,8,12,0xffdc91,R)
        for i in [-1,1]:
            turret(i*6,-3,-3,2.51,15,C,R)
            gable(i*10,2,-3,7,6,8,C,0xe96632)
        turret(0,1,3,3.4,14,C,0xcd3829)
        ball(0,-4.15,6.7,1.97,D)
        for j in range(8):
            a=TWO*j/8
            ball(1.28*cos(a),-5.68,6.7+1.28*sin(a),.36,L,1)
        banner(0,1,23,G)
    if n==2:
        # Canal houses on red stilts; handrails, tiled eaves and silk lanterns.
        for x in [-6,0,6]:
            for a in [-2.3,2.3]:
                post(x+a,-2.5,-6,13,.25,T)
                post(x+a,-4,-5,8,.18,R)
            box((x,0,1),(6,9,.4),T)
            for step in range(2 if x else 3):
                z=1+step*4.42
                box((x,0,z+1.92),(5.7,5,3.89),0xffb556 if x else C)
                for j in [-1,1]:window(x+1.26*j,-2.54,z+2,1.78,2.56,T)
                for a in [-1,1]:
                    box((x,a*1.55,z+4.08),(6.99,3.96,.42),0x176477,x=-a*.38)
                    box((x,a*3.35,z+3.47),(7.21,.34,.28),G)
                    ball(x+2.52*a,-3.18,z+2.62,.51,0xfb4930,1)
                    post(x+2.52*a,-3.18,z+1.91,.32,.115,G)
            box((x,-4,2.39),(6.1,.18,.19),R)
            for k in range(-4,5):post(x+.63*k,-4,1.2,1.16,.068,R,n=6)
    if n==3:
        # Cedar mill and millrace.
        gable(0,0,-4,17,9,12,0xc46835,0x5b332d)
        for x in [-6,6]:
            box((x,-4.64,4),(.43,.5,8),D)
            box((x,1,10),(1.6,1.8,6),T)
            box((x,1,13),(2,2,.5),C)
        for z in [1,6,8]:box((0,-4.78,z),(17.5,.39,.32),C)
    if n==13:
        o=Vector((0,0,0))
        for dy in [-.57,.57]:
            hoop(o+Vector((0,dy,0)),5.3,.28,T,True)
            hoop(o+Vector((0,dy,0)),4.48,.155,0xb7652a,True)
        for j in range(20):
            a=j*TWO/20
            d=Vector((cos(a),0,sin(a)))
            rod(o,o+d*5.41,.132,.11,T,6)
            stamp(primitive('box'),o+d*5.4,(1.36,1.7,.19),0xdf9547,Matrix.Rotation(-a,3,'Y'))
        rod(o+Vector((0,-1,0)),o+Vector((0,2,0)),.82,.82,D)
    if n==4:
        # Viaduct masonry. Each arch is built of individual tapered blocks.
        for i in [-1,0,1]:
            for a in [-1,1]:
                post(15*i+7.5*a,0,-24,32,2.2,0x917976,1.8,8)
            for j in range(19):
                a=pi*(j+.5)/19
                stamp(primitive('box'),(i*15+6.65*cos(a),0,7+6.65*sin(a)),(2.45,4.18,1.18),0xd49765 if j%3 else 0xf5c38b,Matrix.Rotation(-a,3,'Y'))
        for z,col in [(15,T),(15.7,0xe9bd8b),(16.4,D)]:
            box((0,0,z),(48,5,.82),col)
        for x in range(-23,24,2):box((x,-2.31,17.1),(.44,.45,1.57),T)
        box((0,-2.31,17.88),(48,.32,.23),D)
        for side in [-1,1]:
            x=side*23
            post(x,0,-18,40,8,0x827b72,5,9)
            egg((x,0,22),(6,5,2),0x72ab58)
            for k in range(4):
                xx=x+cos(k*1.7)*4
                post(xx,1+sin(k*1.7)*3,22,5+k,2.15,0x236843,.025,8)
            for k in range(4):
                post(x+side*1.32*k,-4.73,-14,26+k*2,3,0x9b866c,2.4,7)
    if n==14:
        # Short mountain rack railway with spoked wheels and cab.
        for j in range(3):
            x=7-7*j
            box((x,0,.94),(6.92,2.69,.72),D)
            for i in [-1,1]:
                for side in [-1,1]:
                    v=x+1.91*i
                    rod((v,1.19*side,.74),(v,1.63*side,.74),.75,.75,D,14)
                    rod((v,1.64*side,.74),(v,1.71*side,.74),.5,.5,G,12)
            if j==0:
                rod((x-1,0,2.55),(x+3.24,0,2.55),1.18,1.18,R,16)
                box((x-1.98,0,2.5),(2.93,2.78,3.05),R)
                box((x-1.98,0,4.23),(3.19,3.19,.34),D)
                window(x-2,-1.39,2.96,1.84,1.49)
                post(x+1.69,0,3.41,1.54,.47,D,.78)
                ball(x+3.22,0,2.77,.55,L,1)
            else:
                box((x,0,2.56),(6.51,2.69,2.93),R if j==2 else B)
                box((x,0,4.11),(6.79,3,.41),D)
                for k in [-2,0,2]:window(x+k,-1.38,2.96,1.57,1.5,C)
                box((x,-1.35,1.72),(6.42,.19,.23),G)
    if n==5:
        # Mining winch, steel bracing and jewel clusters.
        for sign in [-1,1]:
            rod((sign*2.42,0,-2),(sign*1.4,0,9),.32,.27,T,8)
            rod((sign*2,0,1),(-sign*1.64,0,6),.18,.18,G,6)
            for j in range(5):
                a=j*1.25
                top=(sign*(3.14+cos(a)),1.65*sin(a),1.5+1.62*(j%3))
                rod((sign*2,0,-1),top,.71,.1,0x7af8f2 if j%2 else 0xc977ff,5,1)
        hoop((0,-.5,7.4),2.41,.22,0xef822a,True)
        hoop((0,-.5,7.4),2.08,.084,L,True,24,1)
        for j in range(10):
            a=j*TWO/10
            rod((0,-.5,7.4),(2.47*cos(a),-.5,7.4+2.47*sin(a)),.1,.12,0xdc7649,6)
        box((0,0,5.4),(5.78,3,.44),T)
        ball(0,-.58,7.4,.68,G,1)
    if n==6:
        # A conservatory shaped like a peony with pearl ribs and a tea-room pavilion.
        post(0,0,-4,5,9.3,0xffac94,n=24)
        for j in range(14):
            a=TWO*j/14
            v=bearing(a,7.4)
            post(v.x,v.y,.86,6,.23,C)
            egg(bearing(a,8.38,6.56),(2.26,2.26,1.18),P if j%2 else 0xffb0a8)
            for k in range(7):
                def rib(l):return bearing(a,7.41*cos(pi*l/14),6+6.61*sin(pi*l/14))
                rod(rib(k),rib(k+1),.14,.14,W,6)
            egg(bearing(a,3.74,11.36),(1.92,1.92,1.34),0xffd3ba if j%2 else 0xff99aa)
        for z,r in [(1.85,7.5),(5.39,7.5),(9.6,6.31)]:hoop((0,0,z),r,.19,G)
        post(0,0,6,1,7.31,0xff668b,5.1,20)
        post(0,0,7,6,5.19,0xffbcce,.28,20)
        ball(0,0,13,1.99,G)
        banner(0,0,14,P)
    if n==7:
        # Scalloped big top with a string of fairground bulbs.
        for j in range(32):
            a=TWO*j/32
            wall=R if j%2 else C
            p=bearing(a,9.1,3)
            box(p,(1.83,.35,10),wall,a+pi/2)
            for k in range(6):
                def roof(l):return bearing(a,10*(1-l/6),8+9*(l/6)**2)
                def nextroof(l):return bearing(a+TWO/32,10*(1-l/6),8+9*(l/6)**2)
                mid=(roof(k)+nextroof(k)+roof(k+1)+nextroof(k+1))*.25
                box(mid,((6-k)*.345,(roof(k+1)-roof(k)).length+.1,.31),wall,a+pi/2+pi/32,Vector((10/6,3*(k+.5)/6)).angle(Vector((1,0))))
            egg(bearing(a,9.74,7.84),(1.02,1.02,1.04),0x9f2244 if j%2 else G)
            egg(bearing(a,9.97,6.79),(.33,.33,.35),L,8,1)
        hoop((0,0,6.24),9.4,.19,G)
        banner(0,0,16.9,G)
    if n==8:
        # A whole observatory floating on a tapered amethyst geode.
        post(0,0,-13,12,1.2,0x573c85,12,12)
        post(0,0,-1,1.2,12,0x56ddd6,12.5,16)
        for j in range(9):
            v=bearing(TWO*j/9,8.61)
            post(v.x,v.y,-8-j%4,9+j%4,.09,0x9e63d3,2.94,6)
            post(v.x,v.y,0,6,.54,W)
            post(v.x,v.y,5.42,.62,.78,G)
        post(0,0,0,6,6.7,0x55438b,n=20)
        post(0,0,6,1,9.74,C,n=24)
        egg((0,0,7),(8,8,7.8),0x5773df,24)
        for z,r in [(1,11),(7.13,8),(10,7.45),(14.46,2.42)]:hoop((0,0,z),r,.146,G)
        for i in range(4):
            rod((0,-i*3,8+i*2),(0,-i*3-3,10+i*2),1.1+i*.31,1.13+i*.29,G if i%2 else D)
        rod((0,-12,16),(0,-12.12,16.08),1.84,1.84,0x85feff,16,1)
        ball(0,0,15.24,1.22,L,1)
    if n==9:
        # Farm grain elevator with bins, banded roofs and a high transfer catwalk.
        gable(0,0,-4,10,7,19,0xb63224,D)
        gable(0,0,13.55,6,5,6,0x9d2821,D)
        for sign in [-1,1]:
            for j in range(2):
                x=sign*(8.43+j*5.74)
                post(x,0,-4,16,2.73,0xedc07e,n=18)
                for k in range(6):post(x,0,2*k+.45,.18,2.81,T,n=18)
                post(x,0,12,2.4,3,D,.24,18)
            rod((sign*2.8,0,18),(sign*14,0,14.58),.24,.24,D)
            for j in range(6):box((sign*(j*.8),-3.66,5),(.083,.23,17),C)
        banner(0,0,20,C)
    if n==10:
        # Tree dwellings on bracket fungi, joined by a curved wooden balcony.
        post(0,0,-12,39,4.33,0x6e3b2a,2.75)
        for i in range(9):
            a=TWO*i/9
            v=bearing(a,8.46)
            rod((0,0,3),(v.x,v.y,-5),2.11,.7,T,7)
            rod((0,0,12),v+Vector((0,0,23+i%3)),1.77,.92,T,8)
            egg(v+Vector((0,0,24+i%4)),(7,7,4),[0x187250,0x33983f,0x77ac2e][i%3],12)
        for x,y,z in [(-4,-2,7),(3,-2,13)]:
            post(x,y,z-1,1,2.41,T,5.65)
            post(x,y,z,4.8,4,0xdc8443,n=18)
            egg((x,y,z+5),(6.16,6.16,2.5),0xe34d26 if x<0 else 0x2ca6bf,18)
            for j in range(12):
                v=bearing(j*TWO/12,5.13,z+6.28)
                egg(v+Vector((x,y,0)),(.62,.62,.52),C,8)
            for j in [-1,0,1]:
                window(x+j*2,y-3.96+j*j*.48,z+2,1.52,2.69)
            for j in range(18):
                v=bearing(j*TWO/18,5.41)
                post(x+v.x,y+v.y,z,1.2,.11,C)
            hoop((x,y,z+1.2),5.46,.12,T)
            rod((0,0,z-7),(x,y,z),1.77,1.18,T)

def palette(path):
    img=bpy.data.images.load(str(path),check_existing=False)
    try:
        w,h=img.size
        def sample(v):
            cols=[img.pixels[4*(int(h*v)*w+w*j//20):4*(int(h*v)*w+w*j//20)+3] for j in range(1,20)]
            return paint((sum(c[k] for c in cols)/len(cols))**(1/2.2)*255 for k in range(3))
        return sample(.18),sample(.73)
    finally:bpy.data.images.remove(img)

for n in [*range(1,11),13,14]:
    key=f'course{n:02d}'
    ref=n if n<11 else n-10
    low,high=palette(ROOT/f'Assets/Tour/Resources/Scenery/course{ref:02d}.png')
    verts,indices={},[]
    make(n)
    assert len(verts)<65536 and len(indices)%3==0
    if n>10:key='MillRotor' if n==13 else 'Train'
    with (OUT/(key+'.bytes')).open('wb') as f:
        f.write(struct.pack('<4siiII',b'VUE1',len(verts),len(indices),low,high))
        for v in verts:f.write(struct.pack('<6fIB',*v))
        f.write(struct.pack('<%dH'%len(indices),*indices))
    print(key,len(indices)//3,hex(low),hex(high))
