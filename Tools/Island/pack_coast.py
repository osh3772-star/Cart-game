"""Package the editable island for the racer. Python 3 + NumPy, from repository root.

Keep the original Blender scene and glTF untouched. Use their shoreline, plants,
shop, pier, rock reliefs and colour data. The driveable road and bay are built
from the new centreline by the kartmap importer, including the two sea cuts.
"""
import gzip
import json
import struct
from pathlib import Path
import numpy as np

source = Path("Art/Island/Island.glb")
root = Path("Assets/Meadow")
scale = np.array([1.3, 1.10, -1.3])
with source.open("rb") as f:
    magic, version, size, length, fmt = struct.unpack("<4sIII4s", f.read(20))
    assert (magic, version, fmt) == (b"glTF", 2, b"JSON")
    scene = json.loads(f.read(length))
    size, tag = struct.unpack("<I4s", f.read(8))
    assert tag == b"BIN\0"
    data = f.read(size)

def values(index):
    a = scene["accessors"][index]
    b = scene["bufferViews"][a["bufferView"]]
    assert "byteStride" not in b
    dtype = {5126:"<f4",5123:"<u2",5125:"<u4",5121:"u1"}[a["componentType"]]
    dim = {"SCALAR":1,"VEC3":3,"VEC4":4}[a["type"]]
    arr = np.frombuffer(data, dtype, a["count"] * dim, b.get("byteOffset",0)+a.get("byteOffset",0)).reshape(-1,dim)
    return arr/np.iinfo(arr.dtype).max if a.get("normalized") else arr

def section(points):
    v = np.diff(points[:,[0,2]], axis=0)
    return np.r_[0, np.linalg.norm(v,axis=1).cumsum()]

def interp(a, s, p):
    return np.stack([np.interp(a, s, col) for col in p.T], axis=1)

# The glTF guide is uniform in angle. Sample it on a horizontal metre scale.
# A periodic Catmull-Rom pass removes kinks between adjacent angular samples.
raw = np.array(json.loads(source.with_suffix(".json").read_text())["centerline"])*scale
t = np.linspace(0,len(raw),len(raw)*12+1)
i = t.astype(int)
u = (t-i)[:,None]
a,b,c,d = [raw[(i+j)%len(raw)] for j in (-1,0,1,2)]
path = .5*(2*b + u*(c-a + u*(2*a-5*b+4*c-d + u*(3*(b-c)+d-a))))
distance = section(path)
s = np.linspace(0,distance[-1],len(path))
p = interp(s,distance,path)
def ease(a,b):
    return .5-.5*np.cos(np.pi*np.clip((s-a)/(b-a),0,1))
def hill(a,b,c,d):
    return ease(a,b)-ease(c,d)
# Sweep through the open lagoon, under the water and then high onto the
# forest ridge. A second cove is cut away below the glider, with a low boardwalk.
radial = p[:,[0,2]]/np.linalg.norm(p[:,[0,2]],axis=1)[:,None]
pan = -16.2*hill(115,166,175,232) + 5.1*hill(191,230,233,267)
pan += 5.2*hill(312,335,344,376)-12.6*hill(384,425,433,485)
p[:,[0,2]] += radial*pan[:,None]
depth = hill(114,163,190,252)
p[:,1] = p[:,1]*(1-depth)-5.65*depth
p[:,1] += 5.4*hill(341,404,410,455)-2.2*hill(412,445,457,486)
# Instead of a second blind left around the rim, let the cart climb a
# cape and turn towards the carved figures in the lagoon. A broad S bends
# back to the original last pier; keep at least a kart lane beyond the apex.
ctrl=np.array([[-48,63],[-63,55],[-93,46],[-113,15],[-112,-39],
               [-82,-39],[-48,-27],[-42,-50],[-38,-68],[-25,-73]])
t = np.clip((s-363)/165,0,.99999999)*(len(ctrl)-3)
i=t.astype(int)
a,b,c,d=[ctrl[i+j] for j in range(4)]
u=(t-i)[:,None]
v=1-u
coast=(a*v**3 + b*(4-6*u*u+3*u**3) + c*(4-6*v*v+3*v**3) + d*u**3)/6
p[:,::2]+=hill(363,389,495,528)[:,None]*(coast-p[:,::2])
# Round the steering transition into the last S, leaving the pier untouched.
x=np.arange(-464,465)*(s[1]-s[0])
kernel=np.exp(-.5*(x/12)**2)
kernel/=kernel.sum()
for j in (0,2):
    p[:,j]+=hill(350,400,502,548)*(np.convolve(p[:,j],kernel,"same")-p[:,j])
station = section(p)
length = station[-1]
at = np.linspace(0,length,800,endpoint=False)
road = interp(at,station,p)
bank = (.071*hill(232,253,284,310)-.097*hill(310,333,350,375)+.072*hill(462,482,503,520))
route = np.column_stack([road,np.interp(at,station,bank)])
with (root/"CoastPath.bytes").open("wb") as f:
    f.write(struct.pack("<If", len(route),length))
    f.write(route.astype("<f4").tobytes())
print("length",length,"height",road[:,1].min(),road[:,1].max())
print("water",at[road[:,1]<0][[0,-1]],"steepest grade",np.max(abs(np.diff(road[:,1])))*800/length)
print("stations",[(k,round(np.interp(k,s,station),1)) for k in (100,115,160,180,215,252,278,310,368,372,396,422,442,485,546)])
turn=np.unwrap(np.arctan2(np.diff(road[:,0]),np.diff(road[:,2])))
print("min curve radius",length/800/np.max(abs(np.diff(turn))))
# The game's left-handed Y-up frame mirrors Z. Bake transforms and reverse
# winding once. Colours in the GLB are normalized linear UNORM16.
def converted(node):
    pr=scene["meshes"][node["mesh"]]["primitives"][0]
    attr=pr["attributes"]
    assert "matrix" not in node and "scale" not in node
    x,y,z,w = node.get("rotation",[0,0,0,1])
    rotation = np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                         [2*(x*y+z*w),1-2*(z*z+x*x),2*(y*z-x*w)],
                         [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    pos=(values(attr["POSITION"]) @ rotation.T + node.get("translation", [0,0,0]))*scale
    nor=values(attr["NORMAL"]) @ rotation.T/scale
    if node["name"].startswith(("C018","C019","S011")):
        yaw=np.deg2rad(61)
        cy,sy=np.cos(yaw),np.sin(yaw)
        turn=np.array([[cy,0,sy],[0,1,0],[-sy,0,cy]])
        pos = pos@turn.T + [0,0,-6]
        nor = nor@turn.T
    nor/=np.maximum(np.linalg.norm(nor,axis=1)[:,None],1e-7)
    col=values(attr["COLOR_0"])[:,:3]
    col=np.where(col<=.0031308,col*12.92,1.055*col**(1/2.4)-.055)
    tri=values(pr["indices"]).reshape(-1,3)[:,::-1]
    if node["name"].startswith(("B001_Grove","B001_Canopy","B001_Border","B001_Surf")):
        # Remove whole connected plant clusters on the new sea cuts. Do not
        # slice through individual leaves or leave isolated tops over the sea.
        angle = np.arctan2(pos[:,0],-pos[:,2]) % (np.pi*2)
        at_vertex = np.interp(angle, np.linspace(0,np.pi*2,len(distance)),distance)
        cut = ((at_vertex>112)&(at_vertex<255))|((at_vertex>302)&(at_vertex<527))
        # Course 11's first open edge cuts a narrow tidal inlet on the
        # outside only. Keep the opposite bank and grove on the far lip.
        if node["name"].startswith("B001_Border"):
            radius = np.linalg.norm(pos[:,[0,2]],axis=1)
            centre = np.interp(at_vertex,distance,np.linalg.norm(path[:,[0,2]],axis=1))
            cut |= (at_vertex>31)&(at_vertex<73)&(radius>centre)
        mask = ~cut
        while True:
            old = mask.sum()
            mask[tri[~mask[tri].all(axis=1)].flatten()] = False
            if mask.sum()==old: break
        tri = tri[mask[tri].all(axis=1)]
    if not len(tri): return
    idx,order=np.unique(tri.reshape(-1),return_inverse=True)
    assert len(idx)<65536
    # centimetres are enough for vegetation, but retain full precision for
    # layered letters and the fine ink lines on the scene's carved reliefs.
    blob = bytearray(struct.pack("<II",len(idx),len(order)))
    blob += pos[idx].astype("<f4").tobytes()
    blob += np.round(nor[idx]*127).astype("i1").tobytes()
    blob += np.round(col[idx]*255).astype("u1").tobytes()
    blob += order.astype("<u2").tobytes()
    return blob

out={}
for node in scene["nodes"]:
    key=node["name"]
    if key in {"B001_Ribbon","B001_Sea"}: continue
    b=converted(node)
    if b: out[key]=b
with (root/"CoastArt.bytes").open("wb") as stream, gzip.GzipFile(fileobj=stream,mode="wb",mtime=0) as f:
    f.write(b"BAY1"+struct.pack("<I",len(out)))
    for key,b in out.items():
        name=key.encode("ascii")
        f.write(bytes([len(name)])+name+b)
print(len(out),"scenery meshes",sum(len(i) for i in out.values()),"unpacked bytes")
