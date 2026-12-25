"""Character building kit for RELIC RUN. Bodies, faces, hair: MakeHuman (CC0), see make_body.py. Outfit parts: Quaternius (CC0). Armour, robes, hats: grown or lathed here.
Material names carry their look, and CharacterFactory.cs turns them into URP materials:
  T_<texture>_<hex tint>              textured part of a pack
  P_<pattern>_<hex>_<metal>_<smooth>  tiling pattern from make_patterns.py (metal and smooth 0-9)"""
import bpy,bmesh,glob,math,os,sys
from mathutils import Vector as V, Matrix as M
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
ROOT=os.environ.get('RR_ROOT') or os.path.abspath(os.path.join(os.path.dirname(__file__),'../..')); IA=ROOT+'/itch-assets/'; TEX=os.environ.get('RR_TEX') or ROOT+'/Assets/LHAN/Art/Characters/Textures/'
g=lambda d,p: sorted(glob.glob(glob.escape(glob.glob(IA+d+'/x/*/')[0])+p))
def find(d,name): 
    r=[p for p in g(d,'**/') and glob.glob(glob.escape(glob.glob(IA+d+'/x/*/')[0])+'**/'+name,recursive=True) if 'Legacy' not in p]; return r
BODY={'M':'Superhero_Male_FullBody','F':'Superhero_Female_FullBody'}
TEXKEY={'Peasant1':'T_Peasant_BaseColor','Peasant2':'T_Peasant_2_BaseColor','Peasant3':'T_Peasant_3_BaseColor','Ranger1':'T_Ranger_BaseColor','Ranger2':'T_Ranger_2_BaseColor','Ranger3':'T_Ranger_3_BaseColor'}
# The bodies are MakeHuman's (CC0): make_body.py shapes them, poses them to our skeleton and saves Bodies/body_M.blend and body_F.blend.
BODIES=os.path.join(os.path.dirname(os.path.abspath(__file__)),'Bodies')
def hexrgb(h): return tuple((int(h[i:i+2],16)/255)**2.2 for i in(0,2,4))
class Char:
    def __init__(s,name,sex='M',skin='Light',build=None):
        bpy.ops.wm.read_factory_settings(use_empty=True); s.name=name; s.sex=sex; s.skin=skin; s.file=f"{BODIES}/body_{build or ('V' if skin=='Viet' else sex)}.blend"; s.mats={}
        with bpy.data.libraries.load(s.file) as (have,want): want.objects=[n for n in have.objects if not n.startswith('Hair_')]
        O={o.name:o for o in want.objects}; [bpy.context.scene.collection.objects.link(O[n]) for n in('Rig','Body','Eyes','Brows','Lashes')]; bpy.context.view_layer.update()
        s.arm=O['Rig']; s.body=O['Body']; s.eyes=[O['Eyes'],O['Brows'],O['Lashes']]; s._read_fit(O['Fit'])
        s.src=s.body.copy(); s.src.data=s.body.data.copy()                    # untouched copy to grow shells from (never linked)
        s.setmat(s.body,f'T_Body_{sex}_{skin}_FFFFFF'); s.setmat(s.eyes[0],'T_Eye_FFFFFF'); s.brows('5A4634'); s.setmat(s.eyes[2],'T_HairLash_201814')
        s.B=s.arm.data.bones; s.h=lambda n:s.arm.matrix_world@s.B[n].head_local
        s.dom=s._dom(s.src); hv=[s.src.matrix_world@v.co for v in s.src.data.vertices if s.dom[v.index]=='Head']
        s.hmin=V([min(c[i] for c in hv) for i in range(3)]); s.hmax=V([max(c[i] for c in hv) for i in range(3)]); s.hc=(s.hmin+s.hmax)/2
        s.objs=[s.body]+s.eyes; [s._bind(o) for o in s.objs]
    # outfit parts from the packs: made for the packs' own hero body, carried over to ours ----------------------------------
    SIDE=staticmethod(lambda b:'arm'+b[-1] if b.startswith(('upperarm','lowerarm','hand','index','middle','ring','pinky','thumb')) else 'leg'+b[-1] if b.startswith(('thigh','calf','foot','ball')) else 'head' if b=='Head' else 'trunk')
    def _read_fit(s,o):
        """Fit is the packs' body; its second shape says where every point of it lies on ours (see make_body.py)"""
        a,b=o.data.shape_keys.key_blocks[0].data,o.data.shape_keys.key_blocks[1].data; s.fit=[(a[i].co.copy(),b[i].co.copy()) for i in range(len(a))]; d=s._dom(o); s.fitside=[s.SIDE(d[i]) for i in range(len(a))]
        s.fitskin=BVHTree.FromPolygons([q for q,_ in s.fit],[tuple(p.vertices) for p in o.data.polygons]); s.fitkd=KDTree(len(a)); [s.fitkd.insert(q,i) for i,(q,_) in enumerate(s.fit)]; s.fitkd.balance()
        me=s.body.data; s.skin=BVHTree.FromPolygons([v.co.copy() for v in me.vertices],[tuple(p.vertices) for p in me.polygons]); s.skinkd=KDTree(len(me.vertices)); [s.skinkd.insert(v.co,v.index) for v in me.vertices]; s.skinkd.balance()
        n={g.index:g.name for g in s.body.vertex_groups}; s.skinw=[{n[g.group]:g.weight for g in v.groups} for v in me.vertices]; s.skinside=[s.SIDE(max(w,key=w.get)) for w in s.skinw]
    def human(s,o,gap=.003,sleeve=False):
        """moves a pack part from the packs' body to ours, keeps it outside the skin, and lets it bend with the skin below it"""
        dom=s._dom(o); new=[]
        for v in o.data.vertices:
            side=s.SIDE(dom[v.index]); near=[(i,d) for _,i,d in s.fitkd.find_n(v.co,40)]; same=[x for x in near if s.fitside[x[0]]==side or {s.fitside[x[0]],side}<={'head','trunk'}][:10] or near[:10]; far=same[-1][1]+1e-4
            w=[(i,(1-d/far)**2+.03) for i,d in same]; t=sum(k for _,k in w); new.append(v.co+sum(((s.fit[i][1]-s.fit[i][0])*(k/t) for i,k in w),V()))
        link=[[] for _ in new]
        for e in o.data.edges: a,b=e.vertices; link[a].append(b); link[b].append(a)
        move=[p-v.co for p,v in zip(new,o.data.vertices)]
        for _ in range(4): move=[m*.5+sum((move[j] for j in l),V())*(.5/len(l)) if l else m for m,l in zip(move,link)]
        for v,m in zip(o.data.vertices,move):
            q,n,_,d=s.fitskin.find_nearest(v.co); was=(v.co-q).dot(n); was=was if d<.06 else .06; want=gap+was if was>0 else gap*math.exp(was/.01)
            if sleeve: want-=.012*min(1,max(0,(.36-abs(v.co.x))/.05))            # its shoulder stays below the garment over it
            p=v.co+m; q,n,_,d=s.skin.find_nearest(p); out=(p-q).dot(n)             # every layer keeps its own distance from the skin, or the lower ones show through
            if d<.06: p=p+n*(want-out)*(1 if out<want else min(1,max(0,(.05-was)/.03)))
            v.co=p
        for g in list(o.vertex_groups): o.vertex_groups.remove(g)
        for v in o.data.vertices:
            [(o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([v.index],x,'REPLACE') for b,x in s.skin_weights(v.co,(lambda q:q if q[:3]=='leg' else None)(s.SIDE(dom[v.index]))).items()]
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
        if p[0]=='T': key='_'.join(p[1:-1]); f=(find('modular-character-outfits-fantasy',TEXKEY[key]+'.png') or find('universal-base-characters',TEXKEY[key]+'.png'))[0] if key in TEXKEY else TEX+'T_'+key+'.png'; col=p[-1]
        else: f=TEX+'P_'+p[1]+'.png'; col=p[2]
        c=hexrgb(col); m.diffuse_color=(*c,1); im=bpy.data.images.load(f,check_existing=True); t=nt.nodes.new('ShaderNodeTexImage'); t.image=im; mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(*c,1)
        nt.links.new(t.outputs[0],mx.inputs[6]); b=nt.nodes.get('Principled BSDF'); nt.links.new(mx.outputs[2],b.inputs['Base Color'])
        if p[0]=='P':
            b.inputs['Metallic'].default_value=int(p[3])/9; b.inputs['Roughness'].default_value=1-int(p[4])/9
            if os.path.exists(TEX+'P_'+p[1]+'_N.png'):
                ni=nt.nodes.new('ShaderNodeTexImage'); ni.image=bpy.data.images.load(TEX+'P_'+p[1]+'_N.png',check_existing=True); ni.image.colorspace_settings.name='Non-Color'; nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(ni.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],b.inputs['Normal'])
        else:
            b.inputs['Roughness'].default_value=.8
            if p[1].startswith('Hair'): nt.links.new(t.outputs[1],b.inputs['Alpha'])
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
            s.human(m,sleeve=name.endswith('_Arms'),gap=.001 if name.endswith('_Arms') else .005 if name.endswith('_Body') else .003); s.setmat(m,mat); s._bind(m); s.objs.append(m)
        for x in o:
            if x.type!='MESH': bpy.data.objects.remove(x)
        return ms
    def _apply(s,o): o.data.transform(o.matrix_world); o.matrix_world=M.Identity(4)
    HAIR={'Buzzed':'Short04','SimpleParted':'Short02','Long':'Long01','Buns':'Braid01'}
    def hair(s,name,tint='FFFFFF'):
        """MakeHuman's Short01-04, Long01, Ponytail01, Braid01 (or the older names in HAIR), or Beard"""
        name=name.replace('Hair_',''); name=s.HAIR.get(name,name)
        if name=='Beard':
            return s.beard(tint)
        else:
            with bpy.data.libraries.load(s.file) as (_,want): want.objects=['Hair_'+name.lower()]
            m=want.objects[0]; bpy.context.scene.collection.objects.link(m); key='Hair'+name
        s.setmat(m,f'T_{key}_{tint}'); s._bind(m); s.objs.append(m); return m
    def brows(s,tint): s.setmat(s.eyes[1],f'T_HairBrow{s.sex}_{tint}')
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
        bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); keep={v.index:pred(v.co,s.dom[v.index]) and not(name=='Shoes' and v.co.y<s.h('ball_l').y-.005 and v.co.z<.10) for v in bm.verts}; s._armpit(bm,keep)
        if name in s.WHOLE: s._whole(bm,keep)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not keep[v.index]],context='VERTS'); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0004)
        lay=bm.verts.layers.deform.active; names={gr.index:gr.name for gr in o.vertex_groups}; bm.normal_update()
        nm={v:v.normal.copy() for v in bm.verts}
        for _ in range(3): nm={v:(nm[v]+sum((nm[e.other_vert(v)] for e in v.link_edges),V())/max(1,len(v.link_edges))).normalized() for v in bm.verts}
        for v in bm.verts:
            b=names[max(v[lay].items(),key=lambda q:q[1])[0]] if v[lay] else ''; d=off(v.co,b) if callable(off) else off; p=v.co+nm[v]*d; v.co=warp(p,b) if warp else p
        for _ in range(relax): bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if not v.is_boundary],factor=.4,use_axis_x=True,use_axis_y=True,use_axis_z=True)
        edge={v:[e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in bm.verts if v.is_boundary}; edge={v:n for v,n in edge.items() if len(n)==2}
        for k in range(36):                                                       # the body's faces would leave a saw-tooth hem; the second pull undoes the shrinking
            f=.5 if k%2==0 else -.515
            for v,p in {v:v.co+((a.co+b_.co)*.5-v.co)*f for v,(a,b_) in edge.items()}.items(): v.co=p
        s._uv(bm,dens); bm.to_mesh(o.data); bm.free(); s.setmat(o,mat); [setattr(p,'use_smooth',smooth) for p in o.data.polygons]
        md=o.modifiers.new('S','SOLIDIFY'); md.thickness=thick; md.offset=-1; md.use_rim_only=name in('Gloves','Shoes','Trousers','Lining','Beard','Gambeson'); bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='S') if s._first(o) else None
        s._bind(o); s.objs.append(o); return o
    WHOLE=('Gambeson','Ao','AoNgan','AoGiap','BlueCoat','Coat','Robe','Mail','Vest','Trousers','Baggy','Lining')
    def _whole(s,bm,keep):
        """a garment has no small holes where the skin happens to follow another bone; its openings are all larger"""
        seen=set()
        for v in bm.verts:
            if keep[v.index] or v in seen: continue
            st=[v]; seen.add(v); part=[]
            while st:
                x=st.pop(); part.append(x)
                for e in x.link_edges:
                    y=e.other_vert(x)
                    if y not in seen and not keep[y.index]: seen.add(y); st.append(y)
            if len(part)<24 and any(keep[e.other_vert(x).index] for x in part for e in x.link_edges):
                for x in part: keep[x.index]=True
    def _armpit(s,bm,keep):
        """a garment with sleeves has no hole in the armpit, whichever bone the skin there follows"""
        zone=[v for v in bm.verts if .14<abs(v.co.x)<.28 and 1.16<v.co.z<1.45]
        if not any(keep[v.index] and s.dom[v.index].startswith('upperarm') for v in zone) or not any(keep[v.index] and s.dom[v.index].startswith('spine') for v in zone): return
        for _ in range(6):
            add=[v for v in zone if not keep[v.index] and sum(keep[e.other_vert(v).index] for e in v.link_edges)>=2]
            for v in add: keep[v.index]=True
            if not add: break
    def toecaps(s,mat,off):
        """a shoe has one toe cap, not five toes: a hull around them"""
        for sd in(1,-1):
            y=s.h('ball_l').y+.035; bm=bmesh.new(); pts=[v.co for v in s.src.data.vertices if v.co.x*sd>0 and v.co.z<.10 and v.co.y<y]; m=sum(pts,V())/len(pts)
            for p in pts: q=p+(p-m).normalized()*off; q.z=max(q.z,-.004); bm.verts.new(q)
            r=bmesh.ops.convex_hull(bm,input=bm.verts[:]); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.dissolve_limit(bm,angle_limit=.09,verts=bm.verts,edges=bm.edges); bmesh.ops.triangulate(bm,faces=bm.faces); bmesh.ops.subdivide_edges(bm,edges=[e for e in bm.edges if e.calc_length()>.025],cuts=1,use_grid_fill=True)
            for _ in range(3): bmesh.ops.smooth_vert(bm,verts=bm.verts,factor=.35,use_axis_x=True,use_axis_y=True,use_axis_z=True)
            bmesh.ops.recalc_face_normals(bm,faces=bm.faces); s._new('ToeCap',bm,mat,s.skin_weights)
    def skin_weights(s,p,side=None):
        """the weights of the nearest skin, of one limb when side is given: a boot must not hang on the other leg"""
        t={}; near=s.skinkd.find_n(p,6) if side is None else ([x for x in s.skinkd.find_n(p,160) if s.skinside[x[1]]==side] or s.skinkd.find_n(p,6))[:6]; far=near[-1][2]+1e-4
        for _,i,d in near:
            for b,x in s.skinw[i].items(): t[b]=t.get(b,0)+x*((1-d/far)**2+.02)
        k=sum(t.values()); return {b:x/k for b,x in t.items() if x/k>.01}
    def beard(s,tint,length=.012):
        """a trimmed full beard and moustache grown from the face"""
        lip=[s.src.data.vertices[i].co for i in s.body['lips']]; m=sum(lip,V())/len(lip); w=max(abs(p.x) for p in lip); up=max(p.z for p in lip); lo=min(p.z for p in lip); zc=s.hmin.z
        def side(p):                                                              # the upper edge runs from the ear down to the corner of the mouth
            t=min(1,max(0,(abs(p.x)-w)/.045)); return m.z+.004+.034*t*t
        def pred(p,b):
            if b not in('Head','neck_01') or p.y>s.hc.y-.012 or p.z<zc-.004 or (p.y>m.y+.075 and p.z<zc+.012): return False
            x=abs(p.x)
            if x<w+.004 and lo-.001<p.z<up+.001: return False                       # the lips stay free
            if x<w+.012: return p.z<up+.016 and p.y<m.y+.03 or p.z<m.z
            return p.z<side(p)
        def off(p,b): return .0015+length*min(1,max(0,(m.z+.006-p.z)/.035))*(1-.45*min(1,abs(p.x)/.07))*min(1,max(.1,(s.hc.y-.005-p.y)/.03))
        return s.shell('Beard',f'P_fur_{tint}_0_2',pred,off,thick=.002,dens=5,relax=1)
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
