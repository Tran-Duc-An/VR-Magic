"""Authors RELIC RUN's readable combat clips on the Quaternius universal skeleton (CC0 rig, original motion).
Each attack: frames 0-24 wind-up (pose reached by 16, then held), 24-30 strike, 30-36 follow-through, 36-60 recover, 30 fps.
Unity stretches each part to the design timing. Run:
  Blender -b --factory-startup -P make_combat_anims.py -- <UAL1_Standard.fbx> <out.fbx> [sheet_dir]"""
import bpy,sys,math,bmesh
from mathutils import Vector as V, Matrix as M, Quaternion as Q
a=sys.argv[sys.argv.index('--')+1:]; SRC,OUT=a[0],a[1]; SHEET=a[2] if len(a)>2 else None
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=SRC)
sc=bpy.context.scene; sc.render.fps=30
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
for act in list(bpy.data.actions): bpy.data.actions.remove(act)
arm.animation_data_clear(); arm.animation_data_create()
B=arm.data.bones; P=arm.pose.bones; REST={b.name:b.matrix_local.copy() for b in B}
hd=lambda n:B[n].head_local.copy()
U=V((0,0,1)); up_axis=(arm.matrix_world.to_3x3().inverted()@U).normalized()   # armature space may be Y-up
R=(hd('hand_r')-hd('hand_l')); R-=up_axis*R.dot(up_axis); R.normalize(); F=(hd('ball_r')-hd('foot_r')); F-=up_axis*F.dot(up_axis); F-=R*F.dot(R); F.normalize()
SC=(hd('Head')-hd('foot_l')).dot(up_axis)/1.50                                  # units per metre on this rig
O=(hd('foot_r')+hd('foot_l'))/2; O-=up_axis*(O.dot(up_axis)-hd('root').dot(up_axis))
def W(p): return O+(R*p[0]+F*p[1]+up_axis*p[2])*SC
def D(d): return (R*d[0]+F*d[1]+up_axis*d[2]).normalized()
def basis(x,y): x=x.normalized(); y=(y-x*y.dot(x)).normalized(); return M((x,y,x.cross(y))).transposed()
LOCAL={}  # rest local matrix relative to parent
for b in B: LOCAL[b.name]=(b.parent.matrix_local.inverted()@b.matrix_local) if b.parent else b.matrix_local.copy()
ORDER=[b.name for b in B]
def aim(rest_from,rest_to,rest_pole,frm,to,pole):
    """rotation taking the rest bone direction (with its pole) onto the wanted one"""
    return basis(to-frm,pole)@basis(rest_to-rest_from,rest_pole).inverted()
def two_bone(rootp,target,l1,l2,pole):
    d=target-rootp; L=min(d.length,(l1+l2)*.995); n=d.normalized(); a_=(l1*l1-l2*l2+L*L)/(2*L); h=math.sqrt(max(0,l1*l1-a_*a_))
    p=pole-n*pole.dot(n); p.normalize(); return rootp+n*a_+p*h, rootp+n*L
FULL=dict(pel=(0,0,0),pyaw=0,pit=0,yaw=0,rol=0,rh=(.32,.32,1.12),bl=(0,.55,.83),lh=(-.30,.34,1.15),two=0,fl=(-.13,.16,0),fr=(.16,-.16,0),fly=0,fry=-35,hy=0)
def lerp(x,y,t): return tuple(p+(q-p)*t for p,q in zip(x,y)) if isinstance(x,tuple) else x+(y-x)*t
def solve(s,frame):
    rot=lambda ax,deg:Q(ax,math.radians(deg)).to_matrix()
    m={}
    def put(n,mat): m[n]=mat
    def child(n): return m[B[n].parent.name]@LOCAL[n]
    put('root',REST['root'].copy())
    pel=REST['pelvis'].copy(); pr=rot(up_axis,-s['pyaw']); pos=hd('pelvis')+(R*s['pel'][0]+F*s['pel'][1]+up_axis*s['pel'][2])*SC
    pel=M.Translation(pos)@(pr@REST['pelvis'].to_3x3()).to_4x4(); put('pelvis',pel)
    for n in ('spine_01','spine_02','spine_03'):
        c=child(n); r=rot(up_axis,-s['yaw']/3)@rot(R,-s['pit']/3)@rot(F,s['rol']/3); put(n,M.Translation(c.translation)@(r@c.to_3x3()).to_4x4())
    c=child('neck_01'); put('neck_01',c)
    # head looks where the character faces
    c=child('Head'); face=rot(up_axis,-s['hy'])@REST['Head'].to_3x3(); q=c.to_3x3().to_quaternion().slerp(face.to_quaternion(),.85); put('Head',M.Translation(c.translation)@q.to_matrix().to_4x4())
    body=M(((1,0,0),(0,1,0),(0,0,1)))
    bl=D(s['bl']); rh=W(s['rh'])
    for side in ('r','l'):
        sg=1 if side=='r' else -1; cl,ua,la,ha=[f'{n}_{side}' for n in('clavicle','upperarm','lowerarm','hand')]
        c=child(cl); tgt=rh if side=='r' else (rh-bl*.20*SC if s['two']>.5 else W(s['lh']))
        # the shoulder follows a high or far hand a little
        rel=(tgt-c.translation).normalized(); d0=(hd(ua)-hd(cl)).normalized(); cd=(c.to_3x3()@REST[cl].to_3x3().inverted()@d0); sw=cd.rotation_difference(rel); sw=Q((1,0,0,0)).slerp(sw,.16)
        put(cl,M.Translation(c.translation)@(sw.to_matrix()@c.to_3x3()).to_4x4()); c=child(ua); sh=c.translation
        l1=(hd(la)-hd(ua)).length; l2=(hd(ha)-hd(la)).length
        pole=(R*sg*.55-up_axis*.9-F*.35) if s['rh'][2]<1.7 else (R*sg*.9-F*.1-up_axis*.2)
        el,wr=two_bone(sh,tgt,l1,l2,pole.normalized()); rp=-F
        put(ua,M.Translation(sh)@(aim(hd(ua),hd(la),rp,sh,el,(el-(sh+wr)/2)+pole*1e-3)@REST[ua].to_3x3()).to_4x4())
        put(la,M.Translation(el)@(aim(hd(la),hd(ha),rp,el,wr,(el-(sh+wr)/2)+pole*1e-3)@REST[la].to_3x3()).to_4x4())
        a0=hd(f'index_01_{side}')-hd(f'pinky_01_{side}'); b0=hd(f'middle_01_{side}')-hd(ha)
        ax=bl if side=='r' or s['two']>.5 else D((0,.25,1)); fwd=(wr-el).normalized()
        if abs(fwd.dot(ax))>.93: fwd=(fwd+F*.4-up_axis*.3)
        h=basis(ax,fwd)@basis(a0,b0).inverted()@REST[ha].to_3x3()
        if side=='l' and s['two']<.5:  # relaxed free hand: keep in line with the forearm
            h=aim(hd(la),hd(ha),rp,el,wr,(el-(sh+wr)/2)+pole*1e-3)@REST[ha].to_3x3()
        put(ha,M.Translation(wr)@h.to_4x4())
    for side in ('r','l'):
        sg=1 if side=='r' else -1; th,ca,fo=[f'{n}_{side}' for n in('thigh','calf','foot')]; f=s['f'+side]; fy=s['f'+side+'y']
        c=child(th); hp=c.translation; ank=W((f[0],f[1],0))+up_axis*(hd(fo)-O).dot(up_axis)+up_axis*f[2]*SC
        l1=(hd(ca)-hd(th)).length; l2=(hd(fo)-hd(ca)).length; toe=rot(up_axis,-fy if side=='r' else fy)
        toe=rot(up_axis,fy)@F if True else F
        kn,an=two_bone(hp,ank,l1,l2,(toe+R*sg*.12).normalized())
        put(th,M.Translation(hp)@(aim(hd(th),hd(ca),F,hp,kn,(kn-(hp+an)/2)+toe*1e-3)@REST[th].to_3x3()).to_4x4())
        put(ca,M.Translation(kn)@(aim(hd(ca),hd(fo),F,kn,an,(kn-(hp+an)/2)+toe*1e-3)@REST[ca].to_3x3()).to_4x4())
        put(fo,M.Translation(an)@(rot(up_axis,fy)@REST[fo].to_3x3()).to_4x4())
    for n in ORDER:
        if n not in m: m[n]=child(n)
        if n.split('_')[0] in('index','middle','ring','pinky','thumb'):  # fist
            side=n[-1]
            if 'leaf' in n: pass
            elif side=='r' or s['two']>.5 or 1:
                amt=(62 if not n.startswith('thumb') else 22)*(1 if side=='r' or s['two']>.5 else .45)
                hr=m['hand_'+side].to_3x3()@REST['hand_'+side].to_3x3().inverted(); a0=(hd('index_01_'+side)-hd('pinky_01_'+side)).normalized(); axw=hr@a0
                c=child(n); 
                if n[-4:-2]=='01' and n.startswith('thumb'): amt=8
                m[n]=M.Translation(c.translation)@(Q(axw,math.radians(-amt if side=='r' else amt)*FLIP).to_matrix()@c.to_3x3()).to_4x4()
        b=P[n]; par=B[n].parent
        loc=LOCAL[n].inverted()@((m[par.name].inverted()@m[n]) if par else m[n])
        b.rotation_mode='QUATERNION'; q=loc.to_quaternion(); 
        if n in PREV and PREV[n].dot(q)<0: q=-q
        PREV[n]=q; b.rotation_quaternion=q; b.keyframe_insert('rotation_quaternion',frame=frame)
        if n in('pelvis','root'): b.location=loc.translation; b.keyframe_insert('location',frame=frame)
PREV={}; FLIP=1
# curl direction: fingertips must move toward the palm (which faces down in the T pose)
_a=(hd('index_01_r')-hd('pinky_01_r')).normalized(); _v=(hd('index_02_r')-hd('index_01_r')); FLIP=1 if (Q(_a,math.radians(-60)).to_matrix()@_v).dot(up_axis)<_v.dot(up_axis) else -1
def ease(t,k): return {'o':1-(1-t)**2.4,'i':t**2,'l':t,'s':t*t*(3-2*t)}[k]
def clip(name,keys,loop=False):
    act=bpy.data.actions.new(name); act.use_fake_user=True; arm.animation_data.action=act; PREV.clear()
    ks=[]; cur=dict(FULL)
    for fr,e,ch in keys: cur=dict(cur); cur.update(ch); ks.append((fr,e,cur))
    for f in range(ks[0][0],ks[-1][0]+1):
        for (f0,_,s0),(f1,e,s1) in zip(ks,ks[1:]):
            if f0<=f<=f1:
                t=ease((f-f0)/(f1-f0),e); s={k:(lerp(s0[k],s1[k],t) if k!='two' else s1[k]) for k in s0}; break
        solve(s,f)
    return act
G1=dict(pel=(0,0,-.07),yaw=18,pit=6,rh=(.30,.34,1.14),bl=(-.10,.62,.78),lh=(-.26,.36,1.22),two=0)
G2=dict(pel=(0,0,-.07),yaw=22,pit=6,rh=(.20,.36,1.16),bl=(-.12,.50,.86),two=1)
HU=lambda **k:k
def attacks(g,sfx):
    two=g['two']; T=dict(two=two)
    w=dict
    clip('Overhead'+sfx,[(0,'l',g),
      (16,'o',w(pel=(0,-.10,-.02),yaw=14,pit=-16,rh=(.17,.02,1.98),bl=(0,-.72,.50),lh=(-.34,.42,1.42),fl=(-.13,.24,0),fr=(.17,-.24,0))),
      (24,'l',w(pel=(0,-.12,-.03),pit=-20,rh=(.17,-.03,1.99),bl=(0,-.82,.40))),
      (27,'i',w(pel=(0,.10,-.12),yaw=2,pit=14,rh=(.10,.52,1.62),bl=(0,.62,.78),lh=(-.36,.10,1.15),fl=(-.13,.42,0))),
      (30,'o',w(pel=(0,.20,-.22),yaw=-6,pit=34,rh=(.04,.60,.98),bl=(0,.96,-.28),lh=(-.40,-.05,1.05),fl=(-.13,.50,0))),
      (38,'l',w(pel=(0,.20,-.23),pit=35,rh=(.03,.58,.94),bl=(0,.95,-.32))),
      (60,'s',dict(FULL,**g))])
    clip('Slash'+sfx,[(0,'l',g),
      (16,'o',w(pel=(.04,-.08,-.10),pyaw=22,yaw=52,pit=4,rh=(.62,-.06,1.36),bl=(.58,-.80,.16),lh=(-.12,.42,1.25),fl=(-.14,.24,0),fr=(.20,-.22,0))),
      (24,'l',w(yaw=58,rh=(.62,-.12,1.37),bl=(.50,-.86,.14))),
      (27,'i',w(pel=(0,.10,-.14),pyaw=-4,yaw=4,pit=8,rh=(.30,.60,1.28),bl=(.42,.90,.02),lh=(-.42,.14,1.18),fl=(-.14,.40,0))),
      (30,'o',w(pel=(-.05,.14,-.15),pyaw=-22,yaw=-46,pit=8,rh=(-.36,.42,1.24),bl=(-.97,.22,-.02),lh=(-.48,-.18,1.10) if not two else g.get('lh',(-.3,.3,1.1)))),
      (38,'l',w(yaw=-50,rh=(-.40,.36,1.23),bl=(-.99,.05,-.02))),
      (60,'s',dict(FULL,**g))])
    clip('Thrust'+sfx,[(0,'l',g),
      (16,'o',w(pel=(.02,-.16,-.12),pyaw=30,yaw=40,pit=2,rh=(.36,-.26,1.28),bl=(-.10,.99,.06),lh=(-.14,.50,1.30),fl=(-.12,.22,0),fr=(.18,-.34,0))),
      (24,'l',w(pel=(.02,-.20,-.14),yaw=46,rh=(.36,-.32,1.28))),
      (27,'i',w(pel=(0,.22,-.18),pyaw=0,yaw=2,pit=12,rh=(.12,.60,1.30),bl=(-.02,1,.0),lh=(-.42,.02,1.15),fl=(-.12,.62,0))),
      (30,'o',w(pel=(0,.32,-.24),pyaw=-12,yaw=-18,pit=16,rh=(.06,.98,1.28),bl=(0,1,-.03),lh=(-.46,-.20,1.10),fl=(-.12,.72,0))),
      (38,'l',w(rh=(.06,.96,1.26))),
      (60,'s',dict(FULL,**g))])
    clip('Sweep'+sfx,[(0,'l',g),
      (16,'o',w(pel=(.02,-.06,-.36),pyaw=20,yaw=48,pit=28,rh=(.60,-.02,.80),bl=(.68,-.68,-.20),lh=(-.20,.44,.95),fl=(-.18,.30,0),fr=(.24,-.30,0))),
      (24,'l',w(pel=(.02,-.08,-.38),yaw=54,rh=(.60,-.08,.79),bl=(.62,-.76,-.20))),
      (27,'i',w(pel=(0,.08,-.40),pyaw=-4,yaw=2,pit=34,rh=(.28,.62,.58),bl=(.36,.92,-.16),lh=(-.44,.10,.95))),
      (30,'o',w(pel=(-.04,.10,-.40),pyaw=-20,yaw=-44,pit=34,rh=(-.38,.46,.56),bl=(-.96,.22,-.14),lh=(-.50,-.14,.95))),
      (38,'l',w(yaw=-48,rh=(-.42,.40,.57))),
      (60,'s',dict(FULL,**g))])
    clip('Guard'+sfx,[(0,'s',g),(30,'s',dict(pel=(0,0,-.085),pit=8,rh=(g['rh'][0],g['rh'][1],g['rh'][2]-.012))),(60,'s',dict(FULL,**g))])
    blk=dict(pel=(0,-.05,-.12),yaw=6,pit=-2,rh=(.34,.44,1.34) if not two else (.30,.46,1.36),bl=(-.90,.10,.42),lh=(-.22,.50,1.34),fl=(-.14,.24,0),fr=(.18,-.22,0))
    clip('Block'+sfx,[(0,'l',g),(5,'o',blk),(30,'l',dict(pel=(0,-.05,-.13)))])
    clip('BlockHit'+sfx,[(0,'l',dict(FULL,**dict(g,**blk))),(4,'o',dict(pel=(0,-.16,-.16),pit=-10,rh=(.32,.28,1.32))),(14,'s',blk)])
    duck=dict(pel=(0,.02,-.52),yaw=14,pit=44,rh=(.30,.44,.78),bl=(-.2,.75,.62),lh=(-.26,.44,.80),fl=(-.18,.24,0),fr=(.22,-.26,0))
    clip('Duck'+sfx,[(0,'l',g),(5,'o',duck),(30,'l',dict(pel=(0,.02,-.53)))])
attacks(G1,'_1H'); attacks(G2,'_2H')
def step(n,d,g):
    """guard-stance walking loop, 24 frames = 0.8 s, 0.56 m per step: 1.4 m/s"""
    ks=[]; S=.28; T=24
    for f in range(0,T+1,2):
        t=f/T; ch={}
        for side,ph,home in(('l',0.,(-.13,.10)),('r',.5,(.15,-.10))):
            u=(t+ph)%1
            if u<.5: k=1-4*u; lift=0                                   # planted: slides back under the body
            else: v=(u-.5)*2; k=-1+2*(v*v*(3-2*v)); lift=.09*math.sin(math.pi*v)
            ch['f'+side]=(home[0]+d[0]*S*k,home[1]+d[1]*S*k,lift)
        ch['pel']=(.012*math.sin(2*math.pi*t),0,-.085+.018*math.cos(4*math.pi*t)); ch['yaw']=g['yaw']+4*math.sin(2*math.pi*t); ch['pit']=6+3*d[1]; ch['rol']=4*d[0]
        ks.append((f,'l',dict(FULL,**dict(g,**ch))))
    clip(n,ks)
for sfx,g_ in(('_1H',G1),('_2H',G2)):
    for n,d in(('Step_F',(0,1)),('Step_B',(0,-1)),('Step_L',(-1,0)),('Step_R',(1,0))): step(n+sfx,d,g_)
g=G1
def hop(n,mid,end): clip(n,[(0,'l',g),(4,'o',mid),(9,'l',end),(14,'s',dict(FULL,**g))])
hop('Dash_L',dict(pel=(-.10,0,-.20),rol=-14,fl=(-.42,.12,0),fr=(.10,-.10,.10)),dict(pel=(-.06,0,-.16),rol=-6,fl=(-.24,.14,0),fr=(.10,-.14,.02)))
hop('Dash_R',dict(pel=(.10,0,-.20),rol=14,fr=(.44,-.10,0),fl=(-.08,.10,.10)),dict(pel=(.06,0,-.16),rol=6,fr=(.28,-.14,0),fl=(-.10,.14,.02)))
hop('Dash_B',dict(pel=(0,-.14,-.18),pit=16,fr=(.16,-.46,0),fl=(-.13,.14,.12)),dict(pel=(0,-.10,-.16),pit=12,fr=(.16,-.30,0),fl=(-.13,.10,.02)))
hop('Dash_F',dict(pel=(0,.14,-.18),pit=22,fl=(-.13,.50,0),fr=(.16,-.20,.12)),dict(pel=(0,.10,-.14),pit=14,fl=(-.13,.34,0),fr=(.16,-.18,.02)))
clip('Jump',[(0,'l',g),(4,'o',dict(pel=(0,0,-.26),pit=24)),(9,'o',dict(pel=(0,0,.02),pit=8,fl=(-.13,.16,.30),fr=(.16,-.06,.36))),(18,'s',dict(pel=(0,0,.02),fl=(-.13,.18,.34),fr=(.16,-.04,.40))),(24,'s',dict(pel=(0,0,-.24),pit=22,fl=(-.13,.16,0),fr=(.16,-.16,0))),(32,'s',dict(FULL,**g))])
clip('Stagger',[(0,'l',g),(5,'o',dict(pel=(0,-.22,-.14),pit=-20,yaw=30,rh=(.62,.02,1.10),bl=(.75,.35,.4),lh=(-.55,.10,1.20),fr=(.18,-.46,0),fl=(-.14,.02,0))),(16,'l',dict(pel=(0,-.24,-.20),pit=-4,yaw=24)),(30,'s',dict(FULL,**g))])
clip('Bow_Draw',[(0,'l',dict(FULL,lh=(-.18,.62,1.42),rh=(.10,.40,1.40),bl=(0,.2,.98),yaw=40,pyaw=20)),(18,'o',dict(rh=(.26,-.02,1.46),yaw=62)),(24,'l',dict(rh=(.27,-.04,1.46)))])
clip('Bow_Loose',[(0,'l',dict(FULL,lh=(-.18,.62,1.42),rh=(.27,-.04,1.46),bl=(0,.2,.98),yaw=62,pyaw=20)),(3,'o',dict(rh=(.44,-.16,1.44))),(18,'s',dict(rh=(.32,.20,1.20),yaw=40))])
if SHEET:
    me=bpy.data.meshes.new('sw'); sw=bpy.data.objects.new('sw',me); sc.collection.objects.link(sw); bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bm.to_mesh(me)
    sw.parent=arm; sw.parent_type='BONE'; sw.parent_bone='hand_r'; i0,p0=hd('index_01_r'),hd('pinky_01_r'); ax=(i0-p0).normalized()
    sw.matrix_world=arm.matrix_world@(M.Translation((i0+p0)/2+ax*.38*SC)@ax.to_track_quat('Z','Y').to_matrix().to_4x4()@M.Diagonal((.035*SC,.035*SC,.95*SC,1)))
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=3.0
    f=(arm.matrix_world.to_3x3()@F).normalized(); r=(arm.matrix_world.to_3x3()@R).normalized()
    cam.location=f*4.2+r*3.0+U*1.7; cam.rotation_euler=(U*1.05-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.engine='BLENDER_WORKBENCH'; sc.display.shading.light='MATCAP'; sc.render.resolution_x=sc.render.resolution_y=190
    for act in bpy.data.actions:
        if act.name.endswith('_2H') and not act.name.startswith(('Overhead','Slash')): continue
        arm.animation_data.action=act
        fr=[0,8,20,27,30,38,48] if act.frame_range[1]>=59 else [round(act.frame_range[1]*k/6) for k in range(7)]
        for i,x in enumerate(fr): sc.frame_set(x); sc.render.filepath=f'{SHEET}/{act.name}_{i}.png'; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(sw)
for o in list(bpy.data.objects):
    if o.type not in('ARMATURE',): bpy.data.objects.remove(o)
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
bpy.ops.export_scene.fbx(filepath=OUT,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0.0,bake_anim_force_startend_keying=True)
print('OK',len(bpy.data.actions),'clips','SC',SC,'F',F[:],'R',R[:],'up',up_axis[:])
