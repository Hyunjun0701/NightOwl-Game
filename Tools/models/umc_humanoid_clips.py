# Quaternius Ultimate Modular Characters: the animated "Ind_" bodies keep their feet on IK bones parented to the
# root, so Unity cannot map them as Humanoid and their 24 clips only drive bodies on that exact skeleton. This copies
# every clip onto the pack's plain skeleton (feet under the lower legs), which Unity maps as Humanoid, so the clips
# retarget onto any humanoid body (the VRoid operatives).
#
#   blender -b --python Tools/models/umc_humanoid_clips.py -- <Anim/Ind_Swat.fbx> <Swat.fbx> <out.fbx>
import bpy, sys

src_path, rig_path, out_path = sys.argv[sys.argv.index('--') + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src_path)
S = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
src_objects = list(bpy.data.objects)
src_actions = list(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=rig_path)
H = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and o is not S)

RENAME = {'Hand.L': 'Wrist.L', 'Hand.R': 'Wrist.R'}
pairs = []   # (target pose bone, source pose bone) parents first
def walk(b):
    s = S.pose.bones.get(RENAME.get(b.name, b.name))
    if s is not None: pairs.append((H.pose.bones[b.name], s))
    for c in b.children: walk(c)
for b in H.data.bones:
    if b.parent is None: walk(b)

# both skeletons must rest in the same place, or "same offset from rest" is not the same pose
worst = max((H.data.bones[t.name].head_local - S.data.bones[s.name].head_local).length for t, s in pairs)
height = max(b.head_local.length for b in H.data.bones)
print(f'RETARGET bones={len(pairs)}/{len(H.data.bones)} rest mismatch={worst:.5f} of {height:.3f}')
if worst > height * 0.01: raise SystemExit('rest poses differ: retarget by offset from rest is not valid')

for t, _ in pairs: t.rotation_mode = 'QUATERNION'
H.animation_data_create()
S.animation_data_create()
scene = bpy.context.scene
made = []
for src in src_actions:
    name = src.name.split('|')[-1]
    S.animation_data.action = src
    if getattr(S.animation_data, 'action_slot', None) is None and getattr(src, 'slots', None): S.animation_data.action_slot = src.slots[0]
    act = bpy.data.actions.new(name)
    H.animation_data.action = act
    f0, f1 = int(round(src.frame_range[0])), int(round(src.frame_range[1]))
    for f in range(f0, f1 + 1):
        scene.frame_set(f)
        pose = {}
        for t, s in pairs:
            rest = t.bone.matrix_local
            # the source bone's move from its rest, applied to this bone's rest (armature space)
            pose[t.name] = m = s.matrix @ s.bone.matrix_local.inverted() @ rest
            if t.parent is not None and t.parent.name in pose:
                t.matrix_basis = (t.parent.bone.matrix_local.inverted() @ rest).inverted() @ (pose[t.parent.name].inverted() @ m)
            else:
                t.matrix_basis = rest.inverted() @ m
            t.keyframe_insert('location', frame=f)
            t.keyframe_insert('rotation_quaternion', frame=f)
            t.keyframe_insert('scale', frame=f)
    made.append((name, f1 - f0 + 1))
print('RETARGET clips', made)

for o in src_objects: bpy.data.objects.remove(o)
for a in src_actions: bpy.data.actions.remove(a)
H.animation_data.action = None
for t, _ in pairs: t.matrix_basis.identity()
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=out_path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
print('RETARGET wrote', out_path)
