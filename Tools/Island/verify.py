"""Reopen the exported GLB independently. Run with Blender from the repository root."""
import bpy
import json
from pathlib import Path

root = Path.cwd() / 'Art/Island'
stats = json.loads((root / 'Island.json').read_text('utf8'))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root / 'Island.glb'))
objects = [o for o in bpy.context.scene.objects if o.type == 'MESH']
names = {o.name for o in objects}
assert {'B001_Ribbon','B001_Sea','C018','C019_A','C019_B','C042_A','C042_B',
        'C047','S009_Front','S011_Breakers'} <= names
assert all(o.data.color_attributes and len(o.data.materials)==1 for o in objects)
counts = {o.name:len(o.data.loop_triangles) for o in objects}
assert sum(counts.values())==stats['triangles']
assert len({m.name for o in objects for m in o.data.materials})==stats['materials']
from mathutils import Vector
from mathutils.bvhtree import BVHTree

road = bpy.data.objects['B001_Ribbon']
surface = BVHTree.FromObject(road,bpy.context.evaluated_depsgraph_get())
error = max(surface.find_nearest(Vector((x,-z,y)))[3] for x,y,z in stats['centerline'])
print('Round trip',len(objects),'meshes',sum(counts.values()),'triangles',error,'m centerline deviation')
assert error < .001
print('GLB VERIFIED')
