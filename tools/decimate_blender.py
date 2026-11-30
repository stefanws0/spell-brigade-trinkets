# Decimate a high-poly Meshy OBJ (UVs kept) before prepare_model.py:
#   blender -b --python tools/decimate_blender.py -- <in.obj> <out.obj> 3000
import bpy, sys
argv = sys.argv[sys.argv.index("--")+1:]
src, dst, target = argv[0], argv[1], int(argv[2])
bpy.ops.wm.read_factory_settings(use_empty=True)
try:
    bpy.ops.wm.obj_import(filepath=src)
except AttributeError:
    bpy.ops.import_scene.obj(filepath=src)
ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = ob
n = len(ob.data.polygons)
m = ob.modifiers.new("dec", 'DECIMATE')
m.ratio = min(1.0, target / n)
bpy.ops.object.modifier_apply(modifier="dec")
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT')
print("FACES", n, "->", len(ob.data.polygons))
try:
    bpy.ops.wm.obj_export(filepath=dst, export_materials=False, export_normals=False, export_selected_objects=False)
except AttributeError:
    bpy.ops.export_scene.obj(filepath=dst, use_materials=False, use_normals=False)
