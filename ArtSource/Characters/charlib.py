"""Character building kit for RELIC RUN. Bodies, outfits, hair: Quaternius (CC0). Armour, robes, hats: grown or lathed here.
Material names carry their look, and CharacterFactory.cs turns them into URP materials:
  T_<texture>_<hex tint>              textured part of a pack
  P_<pattern>_<hex>_<metal>_<smooth>  tiling pattern from make_patterns.py (metal and smooth 0-9)"""
import bpy,bmesh,glob,math,os,sys
from mathutils import Vector as V, Matrix as M
ROOT=os.environ.get('RR_ROOT') or os.path.abspath(os.path.join(os.path.dirname(__file__),'../..')); IA=ROOT+'/itch-assets/'; TEX=ROOT+'/Assets/LHAN/Art/Characters/Textures/'
g=lambda d,p: sorted(glob.glob(glob.escape(glob.glob(IA+d+'/x/*/')[0])+p))
def find(d,name): 
    r=[p for p in g(d,'**/') and glob.glob(glob.escape(glob.glob(IA+d+'/x/*/')[0])+'**/'+name,recursive=True) if 'Legacy' not in p]; return r
BODY={'M':'Superhero_Male_FullBody','F':'Superhero_Female_FullBody'}
TEXKEY={'Body_M_Light':'T_Superhero_Male_Ligh','Body_M_Dark':'T_Superhero_Male_Dark','Body_F_Light':'T_Superhero_Female_Light_BaseColor','Body_F_Dark':'T_Superhero_Female_Dark_BaseColor','Eye':'T_Eye_Brown','Hair1':'T_Hair_1_BaseColor','Hair2':'T_Hair_2_BaseColor',
 'Peasant1':'T_Peasant_BaseColor','Peasant2':'T_Peasant_2_BaseColor','Peasant3':'T_Peasant_3_BaseColor','Ranger1':'T_Ranger_BaseColor','Ranger2':'T_Ranger_2_BaseColor','Ranger3':'T_Ranger_3_BaseColor'}
# The source bodies are comic-book heroes. These tables bring them to an ordinary fit adult (1.81 m man, 1.77 m woman):
# torso rows are (height, width factor, depth factor); limbs are (length factor, girth at the joint, girth at the far end).
PROPORTIONS={
 'M':dict(torso=((.90,1,1),(1.05,.97,.98),(1.12,.95,1.0),(1.25,.95,.94),(1.33,.87,.88),(1.42,.89,.90),(1.47,.90,.90),(1.53,.90,.92)),
          upperarm=(1.13,.72,.76),lowerarm=(1.06,.76,.94),hand=.88,thigh=(1,.86,.86),calf=(1,.86,.95)),
 'F':dict(torso=((.90,.95,1),(1.05,1,1.02),(1.12,1.08,1.10),(1.25,1.04,1.02),(1.33,1,.94),(1.42,1.05,1),(1.47,1.05,1),(1.53,1,1)),
          upperarm=(1.04,.90,.94),lowerarm=(1.02,.92,1),hand=.95,thigh=(1,.90,.92),calf=(1,.93,1))}
def hexrgb(h): return tuple((int(h[i:i+2],16)/255)**2.2 for i in(0,2,4))
class Char:
    def __init__(s,name,sex='M',skin='Light'):
        bpy.ops.wm.read_factory_settings(use_empty=True); s.name=name; s.sex=sex; s.skin=skin; s.mats={}
        objs=s._imp(find('universal-base-characters',BODY[sex]+'.fbx')[0]); s.arm=[o for o in objs if o.type=='ARMATURE'][0]; s.arm.name='Rig'; s.arm.data.name='Rig'
        s.body=[o for o in objs if o.type=='MESH' and o.name.lower().startswith('superhero')][0]; s.eyes=[o for o in objs if o.type=='MESH' and o is not s.body]
        s._measure(); [s.human(o) for o in [s.body]+s.eyes]; s._move_joints()
        s.src=s.body.copy(); s.src.data=s.body.data.copy()                    # untouched copy to grow shells from (never linked)
        s.setmat(s.body,f'T_Body_{sex}_{skin}_FFFFFF')
        for e in s.eyes:
            for i,m in enumerate(e.data.materials): e.data.materials[i]=s.mat('T_Eye_FFFFFF' if 'Eye' in m.name else 'T_Hair1_FFFFFF')
        s.B=s.arm.data.bones; s.h=lambda n:s.arm.matrix_world@s.B[n].head_local
        s.dom=s._dom(s.src); hv=[s.src.matrix_world@v.co for v in s.src.data.vertices if s.dom[v.index]=='Head']
        s.hmin=V([min(c[i] for c in hv) for i in range(3)]); s.hmax=V([max(c[i] for c in hv) for i in range(3)]); s.hc=(s.hmin+s.hmax)/2
        s.objs=[s.body]+s.eyes; [s._bind(o) for o in s.objs]
    # ordinary human proportions ------------------------------------------------------------------------------------------
    def _measure(s):
        """remember the source skeleton: every mesh from the packs is made for it"""
        s.J={b.name:(b.head_local.copy(),b.tail_local.copy()) for b in s.arm.data.bones}; s.up={b.name:(b.parent.name if b.parent else None) for b in s.arm.data.bones}
    def _torso(s,p):
        t=PROPORTIONS[s.sex]['torso']; z=min(max(p.z,t[0][0]),t[-1][0]); i=max(j for j in range(len(t)-1) if t[j][0]<=z); a,b=t[i],t[i+1]; k=(z-a[0])/(b[0]-a[0]); k=k*k*(3-2*k)
        spine=[s.J[n][0] for n in('pelvis','spine_01','spine_02','spine_03','neck_01','Head')]; c=spine[0].y
        for q,r in zip(spine,spine[1:]):
            if p.z>=q.z: c=q.y+(r.y-q.y)*min(1,(p.z-q.z)/(r.z-q.z))
        return V((p.x*(a[1]+(b[1]-a[1])*k),c+(p.y-c)*(a[2]+(b[2]-a[2])*k),p.z))
    def _place(s,b,p):
        """where the point p goes when it hangs on bone b"""
        n,_,sd=b.partition('_'); P=PROPORTIONS[s.sex]
        if n in('Head','root','foot','ball') or sd not in('l','r') and n not in('spine','pelvis','neck'):
            q=b
            while q and q.split('_')[0] not in('index','middle','ring','pinky','thumb','hand'): q=s.up.get(q)
            if not q: return p.copy()
        if n in('spine','pelvis','neck','clavicle'): return s._torso(p)
        if n in('upperarm','lowerarm','thigh','calf'):
            sd=sd[-1]; f=P[n]; A=s.J[n+'_'+sd][0]; nxt={'upperarm':'lowerarm','lowerarm':'hand','thigh':'calf','calf':'foot'}[n]; d=s.J[nxt+'_'+sd][0]-A; L=d.length; d/=L
            A1={'upperarm':lambda:s._torso(A),'lowerarm':lambda:s._place('upperarm_'+sd,A),'thigh':lambda:A,'calf':lambda:A}[n]()
            k=(p-A).dot(d); t=min(1,max(0,k/L)); return A1+d*(k*f[0])+(p-A-d*k)*(f[1]+(f[2]-f[1])*t)
        while not b.startswith('hand'): b=s.up[b]
        A=s.J[b][0]; return s._place('lowerarm_'+b[-1],A)+(p-A)*P['hand']
    def human(s,o):
        n={g.index:g.name for g in o.vertex_groups}
        for v in o.data.vertices:
            w=[(n[g.group],g.weight) for g in v.groups if g.weight>0 and n[g.group] in s.J]; k=sum(x for _,x in w)
            if k>0: p=v.co.copy(); v.co=sum((s._place(b,p)*(x/k) for b,x in w),V())
    def _move_joints(s):
        bpy.context.view_layer.objects.active=s.arm; bpy.ops.object.mode_set(mode='EDIT')
        for b in s.arm.data.edit_bones: b.use_connect=False
        for b in s.arm.data.edit_bones: r=b.roll; h,t=s.J[b.name]; b.head=s._place(b.name,h); b.tail=s._place(b.name,t); b.roll=r
        bpy.ops.object.mode_set(mode='OBJECT')
    def _imp(s,f):
        """import into the skeleton's own space (faces -Y, Z up, metres): the packs carry a 180 degree root rotation"""
        pre=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f); bpy.context.view_layer.update(); new=list(set(bpy.data.objects)-pre); A=[o for o in new if o.type=='ARMATURE'][0]; inv=A.matrix_world.inverted()
        for o in new:
            if o.type!='MESH': continue
            if o.data.shape_keys: o.shape_key_clear()
            mw=inv@o.matrix_world; o.parent=None; o.data.transform(mw); o.matrix_world=M.Identity(4)
        A.parent=None; A.matrix_world=M.Identity(4); bpy.context.view_layer.update(); return new
    def _dom(s,o):
        n={gr.index:gr.name for gr in o.vertex_groups}; return {v.index:(n[max(v.groups,key=lambda q:q.weight).group] if v.groups else '') for v in o.data.vertices}
    def mat(s,name):
        if name in s.mats: return s.mats[name]
        m=bpy.data.materials.new(name); m.use_nodes=True; p=name.split('_'); f=None; nt=m.node_tree
        if p[0]=='T': key='_'.join(p[1:-1]); r=find('modular-character-outfits-fantasy',TEXKEY[key]+'.png') or find('universal-base-characters',TEXKEY[key]+'.png'); f=r[0]; col=p[-1]
        else: f=TEX+'P_'+p[1]+'.png'; col=p[2]
        c=hexrgb(col); m.diffuse_color=(*c,1); im=bpy.data.images.load(f,check_existing=True); t=nt.nodes.new('ShaderNodeTexImage'); t.image=im; mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(*c,1)
        nt.links.new(t.outputs[0],mx.inputs[6]); b=nt.nodes.get('Principled BSDF'); nt.links.new(mx.outputs[2],b.inputs['Base Color'])
        if p[0]=='P':
            b.inputs['Metallic'].default_value=int(p[3])/9; b.inputs['Roughness'].default_value=1-int(p[4])/9
            if os.path.exists(TEX+'P_'+p[1]+'_N.png'):
                ni=nt.nodes.new('ShaderNodeTexImage'); ni.image=bpy.data.images.load(TEX+'P_'+p[1]+'_N.png',check_existing=True); ni.image.colorspace_settings.name='Non-Color'; nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(ni.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],b.inputs['Normal'])
        else: b.inputs['Roughness'].default_value=.8
        s.mats[name]=m; return m
    def setmat(s,o,name): o.data.materials.clear(); o.data.materials.append(s.mat(name)); [setattr(p,'material_index',0) for p in o.data.polygons]
    def _bind(s,o):
        o.parent=s.arm; o.matrix_parent_inverse=M.Identity(4); o.matrix_basis=M.Identity(4)
        for m in [m for m in o.modifiers if m.type=='ARMATURE']: o.modifiers.remove(m)
        o.modifiers.new('A','ARMATURE').object=s.arm
    def keep(s,pred):
        """keep only the body vertices for which pred(world position, dominant bone) is true"""
        bm=bmesh.new(); bm.from_mesh(s.body.data); bm.verts.ensure_lookup_table(); mw=s.body.matrix_world; d=s._dom(s.body)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not pred(mw@v.co,d[v.index])],context='VERTS'); bm.to_mesh(s.body.data); bm.free()
    def head_only(s,hands=False,extra=lambda p,b:False): s.keep(lambda p,b: b in('Head','neck_01') or p.z>s.h('neck_01').z-.03 and abs(p.x)<.13 or hands and (b.startswith(('hand','index','middle','ring','pinky','thumb'))) or extra(p,b))
    def under_hood(s):
        """drop the scalp that a hood or helmet covers"""
        s.keep(lambda p,b: not(b=='Head' and (p.z>s.hmax.z-.045 or p.y>s.hc.y+.035)))
    def part(s,name,mat):
        """a modular outfit part, rebound to this rig"""
        o=[x for x in s._imp(find('modular-character-outfits-fantasy',name+'.fbx')[0])]; ms=[x for x in o if x.type=='MESH']
        for m in ms:
            s.human(m); s.setmat(m,mat); s._bind(m); s.objs.append(m)
        for x in o:
            if x.type!='MESH': bpy.data.objects.remove(x)
        return ms
    def _apply(s,o): o.data.transform(o.matrix_world); o.matrix_world=M.Identity(4)
    def hair(s,name,tint='FFFFFF',tex='Hair1'):
        o=s._imp(find('universal-base-characters',f'Rigged to Head Bone/FBX (Unity)/{name}.fbx')[0])
        for m in [x for x in o if x.type=='MESH']:
            s.setmat(m,f'T_{tex}_{tint}'); s._bind(m); s.objs.append(m)
        for x in o:
            if x.type!='MESH': bpy.data.objects.remove(x)
    def _uv(s,bm,dens=2.2):
        bm.normal_update(); uv=bm.loops.layers.uv.verify()
        for f in bm.faces:
            n=f.normal; c=f.calc_center_median(); arm=abs(c.x)>.24 and c.z>1.15
            for l in f.loops:
                p=l.vert.co
                if arm: a=(p.y if abs(n.z)>abs(n.y) else p.z, abs(p.x))
                else: a=(p.y,p.z) if abs(n.x)>max(abs(n.y),abs(n.z)) else (p.x,p.z) if abs(n.y)>abs(n.z) else (p.x,p.y)
                l[uv].uv=(a[0]*dens,a[1]*dens)
    def _new(s,name,bm,mat,weights=None,dens=2.2,smooth=True):
        s._uv(bm,dens); me=bpy.data.meshes.new(name); bm.normal_update(); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o)
        me.materials.append(s.mat(mat)); [setattr(p,'use_smooth',smooth) for p in me.polygons]
        if weights:
            for v in me.vertices:
                for b,w in weights(v.co).items():
                    if w>.001: (o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([v.index],w,'REPLACE')
        s._bind(o); s.objs.append(o); return o
    def shell(s,name,mat,pred,off,warp=None,thick=.006,dens=2.2,smooth=True,relax=2):
        """a layer grown from the body: pred(p,bone) picks the region, off (number or f(p,bone)) is its distance from the skin"""
        o=s.src.copy(); o.data=s.src.data.copy(); o.name=name; bpy.context.scene.collection.objects.link(o); 
        bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); keep={v.index:pred(v.co,s.dom[v.index]) for v in bm.verts}; dm=dict(s.dom)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not keep[v.index]],context='VERTS'); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0004)
        lay=bm.verts.layers.deform.active; names={gr.index:gr.name for gr in o.vertex_groups}; bm.normal_update()
        nm={v:v.normal.copy() for v in bm.verts}
        for _ in range(3): nm={v:(nm[v]+sum((nm[e.other_vert(v)] for e in v.link_edges),V())/max(1,len(v.link_edges))).normalized() for v in bm.verts}
        for v in bm.verts:
            b=names[max(v[lay].items(),key=lambda q:q[1])[0]] if v[lay] else ''; d=off(v.co,b) if callable(off) else off; p=v.co+nm[v]*d; v.co=warp(p,b) if warp else p
        for _ in range(relax): bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if not v.is_boundary],factor=.4,use_axis_x=True,use_axis_y=True,use_axis_z=True)
        for _ in range(8):                                                        # the body's triangles would leave a saw-tooth hem
            at={}
            for v in bm.verts:
                n=[e.other_vert(v) for e in v.link_edges if e.is_boundary]
                if len(n)==2: at[v]=v.co*.5+(n[0].co+n[1].co)*.25
            for v,p in at.items(): v.co=p
        s._uv(bm,dens); bm.to_mesh(o.data); bm.free(); s.setmat(o,mat); [setattr(p,'use_smooth',smooth) for p in o.data.polygons]
        md=o.modifiers.new('S','SOLIDIFY'); md.thickness=thick; md.offset=-1; bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='S') if s._first(o) else None
        s._bind(o); s.objs.append(o); return o
    def _first(s,o):
        for m in [m for m in o.modifiers if m.type=='ARMATURE']: o.modifiers.remove(m)
        return True
    def skirt(s,name,mat,z0,z1,rx0,ry0,rx1,ry1,cy=None,gap=None,seg=36,rows=8,dens=2.2,thick=.008,wave=0,thigh=.92,top=None):
        """an open cone from the waist down; follows the thighs more towards the hem. gap(angle)->True leaves a slit (0 = front)"""
        cy=s.h('pelvis').y if cy is None else cy; bm=bmesh.new(); vs={}
        for r in range(rows+1):
            t=r/rows
            for k in range(seg):
                a=2*math.pi*k/seg; w=1+wave*math.sin(a*9)*t; vs[r,k]=bm.verts.new((math.sin(a)*(rx0+(rx1-rx0)*t)*w,cy-math.cos(a)*(ry0+(ry1-ry0)*t)*w,z0+(z1-z0)*t))
        for r in range(rows):
            for k in range(seg):
                if gap and gap((k+.5)/seg*2*math.pi,(r+.5)/rows): continue
                bm.faces.new((vs[r,k],vs[r+1,k],vs[r+1,(k+1)%seg],vs[r,(k+1)%seg]))
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=thick)
        rr='r' if s.h('thigh_r').x>0 else 'l'; ll='l' if rr=='r' else 'r'; knee=s.h('calf_r').z
        def W(p):
            t=min(1,max(0,((top or z0)-p.z)/((top or z0)-knee))); sd=min(1,max(0,.5+p.x/.16)); th=thigh*min(1,t*2.2); lo=min(1,max(0,(knee+.05-p.z)/.4))*.55
            d={'pelvis':1-th}
            for side,w in((rr,sd),(ll,1-sd)): d['thigh_'+side]=th*w*(1-lo); d['calf_'+side]=th*w*lo
            return d
        if top is None:                                                           # close the waist: a ring inwards, or you look down into the skirt
            lid=bmesh.new(); ri=[]
            for q,z in((.995,z0-.012),(.62,z0)): ri.append([lid.verts.new((math.sin(2*math.pi*k/seg)*rx0*q,cy-math.cos(2*math.pi*k/seg)*ry0*q,z)) for k in range(seg)])
            for k in range(seg):
                if gap and gap((k+.5)/seg*2*math.pi,0): continue
                lid.faces.new((ri[0][k],ri[0][(k+1)%seg],ri[1][(k+1)%seg],ri[1][k]))
            bmesh.ops.delete(lid,geom=[v for v in lid.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(lid,faces=lid.faces); bmesh.ops.solidify(lid,geom=lid.faces[:],thickness=.004)
            s._new(name+'Lid',lid,mat,lambda p:{'pelvis':1},dens)
        return s._new(name,bm,mat,W,dens)
    def lathe(s,name,mat,prof,bone='Head',c=None,sx=1,sy=1,seg=28,cut=None,dens=2.2,rot=None,smooth=True,cap=True):
        """a turned shape, rigid on one bone; prof is [(radius, height)] from the centre c"""
        c=c or V((s.hc.x,s.hc.y,s.hmax.z)); bm=bmesh.new(); rg=[]
        for r,z in prof: rg.append([bm.verts.new((math.sin(2*math.pi*k/seg)*max(r,.0005)*sx,-math.cos(2*math.pi*k/seg)*max(r,.0005)*sy,z)) for k in range(seg)])
        for i,(p,q) in enumerate(zip(rg,rg[1:])):
            for k in range(seg):
                if cut and cut((k+.5)/seg*360,(prof[i][1]+prof[i+1][1])/2): continue
                bm.faces.new((p[k],p[(k+1)%seg],q[(k+1)%seg],q[k]))
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=.004)
        if rot: bmesh.ops.transform(bm,matrix=rot,verts=bm.verts)
        bmesh.ops.translate(bm,vec=c,verts=bm.verts); return s._new(name,bm,mat,lambda p:{bone:1},dens,smooth)
    def box(s,name,mat,c,size,bone,rot=None,bev=.006,dens=2.2,weights=None):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.transform(bm,matrix=M.Diagonal((*size,1)),verts=bm.verts)
        if bev: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=bev,segments=2,affect='EDGES')
        if rot: bmesh.ops.transform(bm,matrix=rot,verts=bm.verts)
        bmesh.ops.translate(bm,vec=c,verts=bm.verts); return s._new(name,bm,mat,weights or (lambda p:{bone:1}),dens,False)
    def cape(s,name,mat,w0=.17,w1=.34,z0=None,z1=.45,back=.21,dens=2.2):
        z0=z0 or s.h('neck_01').z-.04; bm=bmesh.new(); n,mr=10,12; vs={}
        for r in range(mr+1):
            t=r/mr
            for k in range(n+1):
                u=k/n*2-1; vs[r,k]=bm.verts.new((u*(w0+(w1-w0)*t**.7),s.h('spine_03').y+back*(1-.55*u*u*(1-t))+.05*t+.02*math.sin(u*9)*t,z0+(z1-z0)*t))
        for r in range(mr):
            for k in range(n): bm.faces.new((vs[r,k],vs[r,k+1],vs[r+1,k+1],vs[r+1,k]))
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=.008); a,b=s.h('spine_03').z,s.h('pelvis').z
        def W(p):
            if p.z>a: return {'spine_03':1}
            if p.z>b: t=(a-p.z)/(a-b); return {'spine_03':1-t,'pelvis':t}
            return {'pelvis':1}
        return s._new(name,bm,mat,W,dens)
    # region predicates -------------------------------------------------------------------------------------------------
    TORSO=('spine_01','spine_02','spine_03','pelvis','clavicle_l','clavicle_r','neck_01'); 
    def torso(s,lo,hi,sleeve=0): 
        """torso between two heights, with optional sleeves out to x"""
        return lambda p,b: (lo<p.z<hi and abs(p.x)<.19) or (b.startswith(('upperarm','clavicle','lowerarm')) and .10<abs(p.x)<max(.20,sleeve) and p.z>1.2)
    def limb(s,bone,a=0,b=1):
        """part of a limb: fractions along the bone"""
        def f(p,bn):
            sd='l' if (p.x>0)==(s.h('hand_l').x>0) else 'r'; B0=s.h(f'{bone}_{sd}'); nxt={'upperarm':'lowerarm','lowerarm':'hand','thigh':'calf','calf':'foot'}[bone]; B1=s.h(f'{nxt}_{sd}'); d=B1-B0; t=(p-B0).dot(d)/d.length_squared
            return a<=t<=b and bn.split('_')[0] in(bone,nxt,{'lowerarm':'upperarm','calf':'thigh','upperarm':'clavicle','thigh':'pelvis'}[bone]) and (p-(B0+d*t)).length<.17
        return f
    def helm_pred(s,z=0,face=True): return lambda p,b: b=='Head' and p.z>s.hmin.z+z
    def finish(s,out,preview=None,front=-1):
        for o in s.objs:
            for p in o.data.polygons: pass
        bpy.ops.object.select_all(action='DESELECT')
        keep=set(s.objs)|{s.arm}
        for o in list(bpy.data.objects):
            if o not in keep: bpy.data.objects.remove(o)
        bm=[o for o in s.objs]; 
        for o in bm: o.select_set(True)
        bpy.context.view_layer.objects.active=s.objs[0]
        for o in bm:
            if o.parent and o.type=='MESH' and o.matrix_world!=M.Identity(4): mw=o.matrix_world.copy(); o.parent=None; o.data.transform(mw); o.matrix_world=M.Identity(4); s._bind(o)
        for x in bm:                                                              # one shared UV layer, or joined parts lose theirs
            u=x.data.uv_layers; keepuv=u.active or u[0]; kn=keepuv.name
            for n in [q.name for q in u if q.name!=kn]: u.remove(u[n])
            u[0].name='UVMap'
        bpy.ops.object.join(); o=bpy.context.view_layer.objects.active; o.name=s.name+'_Mesh'; o.data.name=s.name; o.parent=s.arm
        ms=[m for m in o.modifiers if m.type=='ARMATURE']; [o.modifiers.remove(m) for m in ms[1:]]
        o.data.validate(); bpy.ops.object.vertex_group_limit_total(limit=4); bpy.ops.object.vertex_group_normalize_all(lock_active=False)
        for u in [u for u in o.data.uv_layers][1:]: pass
        if preview: s.shot(preview)
        o.data.uv_layers.active_index=0; s.arm.select_set(True)
        bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE',path_mode='STRIP')
        print('CHAR',s.name,len(o.data.vertices),'verts',len(o.data.materials),'mats')
    def shot(s,path):
        sc=bpy.context.scene; cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.lens=60; L=[]
        arms=s.arm.pose.bones                                                     # drop the arms for the picture
        for sd in('l','r'):
            b=arms['upperarm_'+sd]; b.rotation_mode='QUATERNION'; from mathutils import Quaternion as Q; ax=(s.arm.matrix_world.to_3x3()@s.B['upperarm_'+sd].matrix_local.to_3x3()).inverted()@V((0,1,0)); b.rotation_quaternion=Q(ax,math.radians(58 if s.h('hand_'+sd).x>0 else -58))
        for loc,e in(((2.5,-3,3.2),260),((-3,-2,2),120),((0,3.5,2.6),160)): l=bpy.data.objects.new('l',bpy.data.lights.new('l','AREA')); l.data.energy=e; l.data.size=1.5; l.location=loc; l.rotation_euler=(V((0,0,1))-V(loc)).to_track_quat('-Z','Y').to_euler(); sc.collection.objects.link(l); L.append(l)
        w=bpy.data.worlds.new('w'); w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.35,.36,.4,1); w.node_tree.nodes['Background'].inputs[1].default_value=.7; sc.world=w
        sc.render.engine='BLENDER_EEVEE_NEXT' if bpy.app.version<(5,0,0) else 'BLENDER_EEVEE'; sc.eevee.taa_render_samples=8; sc.render.resolution_x=300; sc.render.resolution_y=620; sc.view_settings.view_transform='AgX'
        for i,(x,y) in enumerate(((1.7,-4.3),(-1.9,4.2))):
            cam.location=(x,y,1.35); cam.rotation_euler=(V((0,0,.96))-cam.location).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f'{path}_{i}.png'; bpy.ops.render.render(write_still=True)
        for sd in('l','r'): arms['upperarm_'+sd].rotation_quaternion=(1,0,0,0)
        for x in L+[cam]: bpy.data.objects.remove(x)
