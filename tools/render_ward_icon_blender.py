import bpy, bmesh, math, sys
out = sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
def shield_pts(w,h,n=40):
    pts=[]
    # top edge flat-ish with rounded corners, sides curve to a point at bottom
    for i in range(n+1):
        t=i/n
        x=-w/2+w*t; y=h*0.5+0.04*math.sin(math.pi*t)
        pts.append((x,y))
    for i in range(1,n+1):
        t=i/n
        x=w/2*(1-t**1.6); y=h*0.5-h*t
        pts.append((x,y))
    for i in range(1,n):
        t=1-i/n
        x=-w/2*(1-t**1.6); y=h*0.5-h*t
        pts.append((x,y))
    return pts
def make(name,pts,depth,z,color,rough=0.6,metal=0.0,bevel=0.03):
    me=bpy.data.meshes.new(name); bm=bmesh.new()
    vs=[bm.verts.new((x,0,y)) for x,y in pts]
    f=bm.faces.new(vs)
    r=bmesh.ops.extrude_face_region(bm,geom=[f])
    for v in [e for e in r['geom'] if isinstance(e,bmesh.types.BMVert)]: v.co.y-=depth
    bm.to_mesh(me); ob=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(ob)
    ob.location.y=z
    m=ob.modifiers.new("b",'BEVEL'); m.width=bevel; m.segments=1
    mat=bpy.data.materials.new(name); mat.use_nodes=True
    p=mat.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value=color; p.inputs["Roughness"].default_value=rough; p.inputs["Metallic"].default_value=metal
    me.materials.append(mat); return ob
gold=(0.85,0.5,0.08,1); silver=(0.42,0.52,0.70,1); pale=(0.68,0.76,0.90,1)
make("rim",shield_pts(1.0,1.15),0.16,0.0,gold,0.45,0.6,0.05)
make("face",shield_pts(0.84,0.98),0.08,-0.12,silver,0.55,0.2)
make("inner",shield_pts(0.5,0.6),0.05,-0.19,pale,0.5,0.1)
bpy.ops.mesh.primitive_torus_add(major_radius=0.1,minor_radius=0.035,location=(0,-0.08,0.68),rotation=(0,math.radians(90),0))
t=bpy.context.object; mat=bpy.data.materials.new("ring"); mat.use_nodes=True; p=mat.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value=gold; p.inputs["Metallic"].default_value=0.6; p.inputs["Roughness"].default_value=0.45; t.data.materials.append(mat)
cam=bpy.data.cameras.new("c"); cam.type='ORTHO'; cam.ortho_scale=1.55
co=bpy.data.objects.new("c",cam); bpy.context.scene.collection.objects.link(co)
co.location=(0.8,-3,1.2); co.rotation_euler=(math.radians(72),0,math.radians(15)); 
import mathutils
d=mathutils.Vector((0,-0.1,0))-co.location; co.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
bpy.context.scene.camera=co
sun=bpy.data.lights.new("s",'SUN'); sun.energy=3.5
so=bpy.data.objects.new("s",sun); bpy.context.scene.collection.objects.link(so); so.rotation_euler=(math.radians(50),math.radians(-25),math.radians(-30))
w=bpy.data.worlds.new("w"); bpy.context.scene.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(0.42,0.42,0.48,1)
s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=64; s.cycles.use_denoising=False
s.render.film_transparent=True; s.render.resolution_x=s.render.resolution_y=256; s.view_settings.view_transform='Standard'
s.render.filepath=out; bpy.ops.render.render(write_still=True)
