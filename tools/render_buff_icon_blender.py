import bpy, sys, math, mathutils
argv = sys.argv[sys.argv.index("--")+1:]
obj_path, png_path, out_path, pitch = argv[0], argv[1], argv[2], float(argv[3])
bpy.ops.wm.read_factory_settings(use_empty=True)
try:
    bpy.ops.wm.obj_import(filepath=obj_path)
except Exception:
    bpy.ops.import_scene.obj(filepath=obj_path)
ob = [o for o in bpy.context.scene.objects if o.type=='MESH'][0]
# centre and normalise
bpy.context.view_layer.objects.active = ob
ob.select_set(True)
bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
ob.location = (0,0,0)
d = max(ob.dimensions); ob.scale = (1/d,)*3
bpy.ops.object.transform_apply(scale=True)
mat = bpy.data.materials.new("m"); mat.use_nodes=True
nt = mat.node_tree; nt.nodes.clear()
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(png_path)
bsdf = nt.nodes.new("ShaderNodeBsdfDiffuse")
em = nt.nodes.new("ShaderNodeEmission"); em.inputs[1].default_value = 0.75
add = nt.nodes.new("ShaderNodeAddShader")
out = nt.nodes.new("ShaderNodeOutputMaterial")
nt.links.new(tex.outputs[0], bsdf.inputs[0]); nt.links.new(tex.outputs[0], em.inputs[0])
nt.links.new(bsdf.outputs[0], add.inputs[0]); nt.links.new(em.outputs[0], add.inputs[1])
nt.links.new(add.outputs[0], out.inputs[0])
ob.data.materials.clear(); ob.data.materials.append(mat)
# blender import: OBJ Y-up -> Z-up. Model front faces -Y after import? rotate to taste
ob.rotation_euler = (math.radians(pitch), 0, math.radians(float(argv[4]) if len(argv)>4 else 0))
cam = bpy.data.cameras.new("c"); cam.type='ORTHO'; cam.ortho_scale = 1.25
co = bpy.data.objects.new("c", cam); bpy.context.scene.collection.objects.link(co)
co.location = (0, -3, 1.6); co.rotation_euler = (math.radians(62), 0, 0)
bpy.context.scene.camera = co
sun = bpy.data.lights.new("s", 'SUN'); sun.energy = 2.5
so = bpy.data.objects.new("s", sun); bpy.context.scene.collection.objects.link(so); so.rotation_euler=(math.radians(40), math.radians(-30), math.radians(-20))
w = bpy.data.worlds.new("w"); bpy.context.scene.world = w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(0.35,0.35,0.4,1)
s = bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=48; s.cycles.use_denoising=False; s.cycles.device='CPU'
s.render.film_transparent=True; s.render.resolution_x=s.render.resolution_y=256
s.view_settings.view_transform='Standard'
s.render.filepath=out_path; bpy.ops.render.render(write_still=True)
