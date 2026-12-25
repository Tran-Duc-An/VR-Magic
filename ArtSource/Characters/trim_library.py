"""Keeps only the Universal Animation Library clips the game uses (CC0, Quaternius), skeleton only, in one FBX.
Blender -b --factory-startup -P trim_library.py -- <UAL1.fbx> <UAL2.fbx> <out.fbx>"""
import bpy,sys
a=sys.argv[sys.argv.index('--')+1:]
KEEP='Idle_Loop Walk_Loop Jog_Fwd_Loop Sprint_Loop Idle_Talking_Loop Idle_FoldArms_Loop Hit_Chest Hit_Head Death01 Spell_Simple_Enter Spell_Simple_Idle_Loop Spell_Simple_Shoot OverhandThrow Pistol_Idle_Loop Pistol_Shoot Roll LayToIdle Consume Interact PickUp_Table Yes Dance_Loop Hit_Knockback'.split()
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=a[0]); arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; first=set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=a[1])
for o in list(bpy.data.objects):
    if o is not arm: bpy.data.objects.remove(o)
for act in list(bpy.data.actions):
    n=act.name.split('|')[-1].split('.')[0]
    if n in KEEP and n not in [x.name for x in bpy.data.actions if x is not act]: act.name=n; act.use_fake_user=True
    else: bpy.data.actions.remove(act)
arm.animation_data.action=None
for _b in arm.pose.bones: _b.matrix_basis.identity()
arm.name='Rig'; arm.data.name='Rig'; bpy.context.view_layer.update()
from mathutils import Matrix as _M
arm.parent=None; arm.matrix_world=_M.Identity(4)
# A speck of skinned mesh keeps the root node and the T-pose bind data in the file, so Unity can use the characters' avatar.
_m=bpy.data.meshes.new('Speck'); _v=[]
for _b in arm.data.bones: _h=_b.head_local; _v+=[_h[:],(_h[0]+.001,_h[1],_h[2]),(_h[0],_h[1]+.001,_h[2])]
_m.from_pydata(_v,[],[(i,i+1,i+2) for i in range(0,len(_v),3)]); _o=bpy.data.objects.new('Speck',_m); bpy.context.scene.collection.objects.link(_o)
for _i,_b in enumerate(arm.data.bones): _o.vertex_groups.new(name=_b.name).add([_i*3,_i*3+1,_i*3+2],1,'REPLACE')
_o.parent=arm; _o.modifiers.new('A','ARMATURE').object=arm
bpy.ops.export_scene.fbx(filepath=a[2],object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0.0,bake_anim_force_startend_keying=True)
print('LIB',len(bpy.data.actions),sorted(x.name for x in bpy.data.actions),'missing',set(KEEP)-{x.name for x in bpy.data.actions})
