import bpy, bmesh, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath("Kestrel101.glb"),merge_vertices=False)
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert len(objects)==8
pivot=bpy.data.objects['TurretPivot']
assert {o.name for o in pivot.children}=={'炮塔','主炮','舱盖及观瞄'}
rays={(139,116):[],(139,134):[],(93,60):[],(93,74):[]}
count=verts=0
for obj in objects:
 bm=bmesh.new();bm.from_mesh(obj.data);bm.transform(obj.matrix_world)
 total=sum(not e.is_manifold or not e.is_contiguous for e in bm.edges)
 print(obj.name,len(bm.verts),len(bm.faces),'bad edges',total,'volume',bm.calc_volume(signed=True),'colors',len(obj.data.color_attributes))
 assert total==0 and bm.calc_volume(signed=True)>0 and len(obj.data.color_attributes)
 count+=len(bm.faces);verts+=len(bm.verts)
 tree=BVHTree.FromBMesh(bm)
 for (x,y),hits in rays.items():
  start=Vector(((x-159.5+.0001)/160,2,(79.5-y+.0002)/160))
  dr=Vector((0,-1,0))
  for _ in range(10):
   loc,normal,face,dist=tree.ray_cast(start,dr)
   if loc is None:break
   hits.append((-loc.y*160,obj.name));start=loc+dr*.00001
 bm.free()
for (x,y),hits in rays.items():
 hits.sort()
 print((x,y),hits)
assert count==188976
assert [n for z,n in rays[139,116]]==['远侧履带']*2+['车体']*2+['近侧履带']*2
assert len(rays[139,134])==4
assert [n for z,n in rays[93,60]]==['主炮']*2 and not rays[93,74]
print('triangles',count,'verts',verts)
before=bpy.data.objects['主炮'].matrix_world.copy()
pivot.rotation_mode='XYZ'
pivot.rotation_euler.z+=0.52
bpy.context.view_layer.update()
assert before!=bpy.data.objects['主炮'].matrix_world
print('PASS')
