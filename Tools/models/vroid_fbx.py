# One VRoid avatar (VRM 0.x, a glTF binary) to an FBX Unity can read: meshes with their material slots and face
# shape keys on the VRoid skeleton, in the T-pose the file ships in. Textures and the bone map are written by vroid.py.
#
#   blender -b --python Tools/models/vroid_fbx.py -- <in.vrm> <out.fbx>
import bpy, sys, os, shutil, tempfile, math, json, struct
from mathutils import Matrix

src, dst = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
glb = os.path.join(tempfile.gettempdir(), 'vroid_src.glb')
shutil.copyfile(src, glb)
bpy.ops.import_scene.gltf(filepath=glb)
os.remove(glb)
# VRM 0.x names a mesh's shape keys on its primitives (extras.targetNames), where the importer does not look: it
# leaves them target_0, target_1... The game finds the blink by its name (NOBodyRig).
with open(src, 'rb') as f:
    f.seek(12)
    size = struct.unpack('<I', f.read(4))[0]
    f.seek(20)
    gltf = json.loads(f.read(size))
for mesh in gltf['meshes']:
    named = (mesh['primitives'][0].get('extras') or {}).get('targetNames') or []
    for o in bpy.data.objects:
        keys = o.data.shape_keys.key_blocks if o.type == 'MESH' and o.data.shape_keys else []
        if named and len(keys) == len(named) + 1 and keys[1].name == 'target_0':
            for key, name in zip(keys[1:], named): key.name = name
            print('VROID shapes', o.name, len(named))
for o in list(bpy.data.objects):
    # the importer's bone-shape icosphere
    if o.type == 'MESH' and len(o.material_slots) == 0: bpy.data.objects.remove(o)
# VRM 0.x faces glTF -Z (Blender +Y); Unity wants the T-pose facing +Z (Blender -Y). Turned in the data, so no
# object carries a rotation into the export.
turn = Matrix.Rotation(math.pi, 4, 'Z')
for o in bpy.data.objects:
    if o.type == 'MESH': o.data.transform(turn, shape_keys=True)
    elif o.type == 'ARMATURE': o.data.transform(turn)
names = [m.name for o in bpy.data.objects if o.type == 'MESH' for m in o.data.materials]
print('VROID', os.path.basename(src), 'meshes', [(o.name, len(o.data.polygons)) for o in bpy.data.objects if o.type == 'MESH'], 'materials', len(names))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=False, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', path_mode='STRIP')
print('VROID wrote', dst)
