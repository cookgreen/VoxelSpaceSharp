import bpy, bmesh, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath("ScoutSub_3Layers.glb"),merge_vertices=False)
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert len(objects)==3
bounds=[]; count=0;hits=[]
for obj in objects:
 bm=bmesh.new();bm.from_mesh(obj.data);bm.transform(obj.matrix_world)
 total=sum(not e.is_manifold or not e.is_contiguous for e in bm.edges)
 print(obj.name,len(bm.verts),len(bm.faces),total,bm.calc_volume(signed=True),len(obj.data.color_attributes))
 assert total==0 and bm.calc_volume(signed=True)>0 and len(obj.data.color_attributes)
 count+=len(bm.faces)
 bounds.append((min(-v.co.y*160 for v in bm.verts),max(-v.co.y*160 for v in bm.verts)))
 tree=BVHTree.FromBMesh(bm)
 # glTF +Z maps to Blender -Y. Evaluate close to pixel center, away from triangle boundaries.
 start=Vector(((-15.5+.0001)/160,2,(-8.5+.0002)/160))
 dr=Vector((0,-1,0))
 for _ in range(10):
  loc,normal,face,dist=tree.ray_cast(start,dr)
  if loc is None:break
  hits.append(-loc.y*160);start=loc+dr*.00001
 bm.free()
hits.sort();bounds.sort()
print('bounds',bounds,'hits',hits,'triangles',count)
assert len(hits)==6 and count==138548
assert all(abs(a-b)<.002 for a,b in zip(hits,[-104.01255,-71.98745,-51.2,51.2,71.98745,104.01255]))
print('gaps',hits[2]-hits[1],hits[4]-hits[3])
assert all(a[1]<b[0] for a,b in zip(bounds,bounds[1:]))
print('PASS')
