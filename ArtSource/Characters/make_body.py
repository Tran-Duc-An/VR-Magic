"""Realistic base bodies from the MakeHuman data (CC0), posed to the T-pose of our skeleton.
Blender -b --factory-startup -P make_body.py -- <mpfb data dir> <system assets dir> <out dir> [MBVF]
Writes body_M, body_B (big), body_V (Vietnamese face) and body_F.blend: Rig, Body, Eyes, Brows, Lashes and Hair_* objects. charlib.py appends them."""
import bpy,gzip,json,os,re,sys,glob,math
from mathutils import Vector as V, Matrix as M, Quaternion as Q
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import charlib as L
DATA,ASSETS,OUT=sys.argv[sys.argv.index('--')+1:][:3]
LOOK={ # gender: height in metres, muscle 0..1 (0.5 = average), weight, share of ideal proportions, mix of face types
 'M':dict(sex='male',height=1.80,muscle=.84,weight=.56,ideal=.45,old=.22,race=dict(caucasian=.85,asian=.15)),
 'B':dict(sex='male',height=1.80,muscle=1.0,weight=.80,ideal=.35,old=.30,race=dict(caucasian=1)),
 'V':dict(sex='male',height=1.80,muscle=.80,weight=.54,ideal=.45,old=.22,race=dict(caucasian=.1,asian=.9)),
 'F':dict(sex='female',height=1.72,muscle=.66,weight=.48,ideal=.35,old=.08,race=dict(caucasian=.7,asian=.3))}
HAIR=('short01','short02','short03','short04','long01','ponytail01','braid01')
def obj(path):
    v,t,f,g=[],[],[],None
    for l in open(path):
        p=l.split()
        if not p: continue
        if p[0]=='v': v.append(V(map(float,p[1:4])))
        elif p[0]=='vt': t.append((float(p[1]),float(p[2])))
        elif p[0]=='g': g=p[1]
        elif p[0]=='f':
            q=[x.split('/') for x in p[1:]]; f.append((g,[int(x[0])-1 for x in q],[int(x[1])-1 for x in q]))
    return v,t,f
def target(co,name,k):
    if k<=0: return
    for l in gzip.open(f'{DATA}/targets/{name}.target.gz','rt'):
        p=l.split()
        if len(p)==4 and p[0][0]!='#': co[int(p[0])]+=V(map(float,p[1:]))*k
def shape(sx):
    P=LOOK[sx]; co,uv,fc=obj(DATA+'/3dobjs/base.obj'); s=P['sex']; mac='macrodetails/'
    def split(x,n): return {f'average{n}':1-abs(x-.5)*2,(f'max{n}' if x>.5 else f'min{n}'):abs(x-.5)*2}
    for age,y in(('young',1-P['old']),('old',P['old'])):
        for r,k in P['race'].items(): target(co,f'{mac}{r}-{s}-{age}',k*y)
        for m,a in split(P['muscle'],'muscle').items():
            for w,b in split(P['weight'],'weight').items():
                target(co,f'{mac}universal-{s}-{age}-{m}-{w}',a*b*y); target(co,f'{mac}proportions/{s}-{age}-{m}-{w}-idealproportions',a*b*y*P['ideal'])
    return co,uv,fc,P
def mhclo(path,co):
    """an asset fitted to the body: positions, and the body vertices each point hangs on"""
    ax={}; pts=[]; on=False
    for l in open(path):
        p=l.split()
        if not p or p[0][0]=='#': continue
        if p[0] in('x_scale','y_scale','z_scale'): a,b,d=int(p[1]),int(p[2]),float(p[3]); i='xyz'.index(p[0][0]); ax[i]=abs(co[a][i]-co[b][i])/d
        elif p[0]=='verts': on=True
        elif on and re.match(r'^-?\d',p[0]):
            if len(p)==1: i=int(p[0]); pts.append((co[i].copy(),[(i,1)]))
            else:
                ids=[int(x) for x in p[:3]]; w=[float(x) for x in p[3:6]]; o=V(float(x) for x in p[6:9])
                pts.append((sum((co[i]*k for i,k in zip(ids,w)),V())+V(o[j]*ax.get(j,1) for j in range(3)),list(zip(ids,w))))
        elif p[0]=='delete_verts': on=False
    return pts
class Source:
    """the packs' own body and skeleton: the animations and the outfit parts are made for it"""
    def __init__(s,sex):
        bpy.ops.wm.read_factory_settings(use_empty=True); objs=L.Char._imp(s,L.find('universal-base-characters',L.BODY['F' if sex=='F' else 'M']+'.fbx')[0]); s.arm=[o for o in objs if o.type=='ARMATURE'][0]; s.arm.name=s.arm.data.name='Rig'
        o=[o for o in objs if o.type=='MESH' and o.name.lower().startswith('superhero')][0]; n={g.index:g.name for g in o.vertex_groups}; s.co=[v.co.copy() for v in o.data.vertices]; s.fc=[tuple(p.vertices) for p in o.data.polygons]; s.w=[{n[g.group]:g.weight for g in v.groups if g.weight>.01} for v in o.data.vertices]
        for o in objs:
            if o is not s.arm: bpy.data.objects.remove(o)
        s.J={b.name:(b.head_local.copy(),b.tail_local.copy()) for b in s.arm.data.bones}; s.up={b.name:(b.parent.name if b.parent else None) for b in s.arm.data.bones}
    def rig(s,pos):
        """move the joints; every bone keeps its direction and roll, so the animations read the same"""
        bpy.context.view_layer.objects.active=s.arm; bpy.ops.object.mode_set(mode='EDIT'); E=s.arm.data.edit_bones
        for b in E: b.use_connect=False
        for b in E:
            r=b.roll; h,t=s.J[b.name]
            if b.name in pos: b.head=pos[b.name]; b.tail=pos[b.name]+(t-h); b.roll=r
        bpy.ops.object.mode_set(mode='OBJECT'); return s.arm
def fit(c,pos,body):
    """where every point of the packs' body lies on ours: carried along with the joints, then laid on the skin"""
    J={b:h for b,(h,t) in c.J.items()}; NEXT={'upperarm':'lowerarm','lowerarm':'hand','thigh':'calf','calf':'foot'}; FING=('hand','index','middle','ring','pinky','thumb')
    marks=[(0,0)]+[(J[b].z,pos[b].z) for b in('thigh_l','upperarm_l','Head')]; top=(max(p.z for p in c.co),max(v.co.z for v in body.data.vertices)); marks.append(top)
    def trunk(p):
        for (a,x),(b,y) in zip(marks,marks[1:]):
            if p.z<=b or b==marks[-1][0]:
                k=(p.z-a)/(b-a); r=[J['pelvis'],J['Head']]; q=[pos['pelvis'],pos['Head']]; t=min(1,max(0,(p.z-r[0].z)/(r[1].z-r[0].z))); return V((p.x,p.y+(q[0].y-r[0].y)*(1-t)+(q[1].y-r[1].y)*t,x+(y-x)*k))
    def along(b,p):
        n=b.split('_')[0]
        if n in NEXT:
            a,e=J[b],J[NEXT[n]+b[-2:]]; A,E_=pos[b],pos[NEXT[n]+b[-2:]]; d=e-a; k=(p-a).dot(d)/d.length_squared; return A+(E_-A)*k+(p-a-d*k)
        if n in FING or n in('foot','ball'): return pos[b]+(p-J[b])
        return trunk(p)
    new=[]
    for p,w in zip(c.co,c.w):
        w={b:x for b,x in w.items() if b in pos} or {'Head':1}; t=sum(w.values()); new.append(sum((along(b,p)*(x/t) for b,x in w.items()),V()))
    tree=BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices],[tuple(p.vertices) for p in body.data.polygons]); dom=[max(w,key=w.get) if w else 'Head' for w in c.w]; link=[set() for _ in new]
    for f in c.fc:
        for a,b in zip(f,f[1:]+f[:1]): link[a].add(b); link[b].add(a)
    base=[p.copy() for p in new]
    for step in range(6):
        at=[p if dom[i].split('_')[0] in FING[1:] else tree.find_nearest(p)[0] for i,p in enumerate(new)]; mv=[a-b for a,b in zip(at,base)]
        for _ in range(12-step*2): mv=[m*.4+sum((mv[j] for j in l),V())*(.6/len(l)) if l else m for m,l in zip(mv,link)]
        new=[b+m for b,m in zip(base,mv)]
    d=[(tree.find_nearest(p)[0]-p).length for i,p in enumerate(new) if dom[i].split('_')[0] not in FING]; print('  fit: mean',round(sum(d)/len(d)*1000,1),'mm, worst',round(max(d)*1000,1),'mm')
    me=bpy.data.meshes.new('Fit'); me.from_pydata(c.co,[],c.fc); o=bpy.data.objects.new('Fit',me); bpy.context.scene.collection.objects.link(o)
    for i,w in enumerate(c.w):
        for b,x in w.items(): (o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([i],x,'REPLACE')
    o.shape_key_add(name='pack'); k=o.shape_key_add(name='ours')
    for i,p in enumerate(new): k.data[i].co=p
    o.hide_render=True
def build(sx):
    co,uv,fc,P=shape(sx); G=json.load(open(DATA+'/mesh_metadata/basemesh_vertex_groups.json')); R=json.load(open(DATA+'/rigs/standard/rig.game_engine.json')); W=json.load(open(DATA+'/rigs/standard/weights.game_engine.json'))['weights']
    cube=lambda n: (lambda ids:sum((co[i] for i in ids),V())/len(ids))([i for a,b in G[n] for i in range(a,b+1)])
    body=set(i for a,b in G['body'] for i in range(a,b+1)); lo=min(co[i].y for i in body); hi=max(co[i].y for i in body); k=P['height']/(hi-lo)
    turn=lambda p: V((p.x*k,-p.z*k,(p.y-lo)*k)); name=lambda b:{'head':'Head','Root':'root'}.get(b,b)
    A={name(b):turn(cube(r['head']['cube_name'])) for b,r in R.items() if b!='Root'}; E={name(b):turn(cube(r['tail']['cube_name'])) for b,r in R.items() if b!='Root'}
    items=[('Eyes',glob.glob(ASSETS+'/eyes/low-poly/*.mhclo')[0]),('Brows',ASSETS+'/eyebrows/eyebrow%s/eyebrow%s.mhclo'%(('001',)*2 if sx!='F' else ('006',)*2)),('Lashes',ASSETS+'/eyelashes/eyelashes01/eyelashes01.mhclo')]+[('Hair_'+h,f'{ASSETS}/hair/{h}/{h}.mhclo') for h in HAIR]
    worn={n:mhclo(p,co) for n,p in items}
    # the game's skeleton: same names, same directions, the new body's lengths
    c=Source(sx); J,up=c.J,c.up; order=[b for b in J if b=='root' or up[b]]; nxt=lambda b:next((x for x in order if up[x]==b and x.split('_')[0] in({'upperarm':'lowerarm','lowerarm':'hand','thigh':'calf','calf':'foot','hand':'middle'}.get(b.split('_')[0],b.split('_')[0]),)),None)
    # MakeHuman has no fingertip joints: they are the tails of the last phalanges
    for b in order:
        if 'leaf' in b and up[b] in E: A[b]=E[up[b]]
    rot={'root':M.Identity(3)}; pos={'root':V()}
    LIMB=('upperarm','lowerarm','thigh','calf','index','middle','ring','pinky','thumb')
    def frame(x,y): x=x.normalized(); z=x.cross(y).normalized(); return M((x,z.cross(x),z)).transposed()
    handrot={}
    for sd in 'lr':
        s0=lambda T:frame(T['middle_01_'+sd]-T['hand_'+sd],T['pinky_01_'+sd]-T['index_01_'+sd]); src={n:J[n][0] for n in J}; handrot[sd]=s0(src)@s0(A).transposed()
    for b in order:
        if b=='root': continue
        p=up[b]; 
        if b not in A: continue
        pos[b]=A[b].copy() if p=='root' else pos[p]+rot[p]@(A[b]-A[p]); r=rot[p].copy(); n0,sd=b.split('_')[0],b[-1]
        if n0=='hand': r=handrot[sd]
        elif n0 in('foot','ball'): r=M.Identity(3)                              # the sole stays flat on the ground
        elif n0 in LIMB and nxt(b) and nxt(b) in A and 'leaf' not in b:
            q=nxt(b); have=(r@(A[q]-A[b])).normalized(); want=(J[q][0]-J[b][0]).normalized(); r=have.rotation_difference(want).to_matrix()@r
            if n0=='lowerarm':                                                    # half of the wrist's turn happens in the forearm
                d=(handrot[sd]@r.transposed()).to_quaternion(); ax=want; tw=2*math.atan2(V((d.x,d.y,d.z)).dot(ax),d.w); tw=(tw+math.pi)%(2*math.pi)-math.pi; r=Q(ax,tw*.5).to_matrix()@r; print('twist',b,round(math.degrees(tw)))
        rot[b]=r
    drop=(pos['foot_l'].z-A['foot_l'].z+pos['foot_r'].z-A['foot_r'].z)/2; print('drop',sx,round(drop,4))
    for b in pos:
        if b!='root': pos[b].z-=drop
    vw=[{} for _ in co]
    for b,l in W.items():
        b='pelvis' if b=='Root' else name(b)
        for i,w in l: vw[i][b]=vw[i].get(b,0)+w
    def pose(p,w):
        t=sum(w.values()); return sum(((pos[b]+rot[b]@(p-A[b]))*(x/t) for b,x in w.items()),V())
    rig=c.rig(pos)
    def mesh(n,verts,weights,faces,uvs):
        used=sorted({i for f in faces for i in f[1]}); ix={i:j for j,i in enumerate(used)}; me=bpy.data.meshes.new(n); me.from_pydata([verts[i] for i in used],[],[[ix[i] for i in f[1]] for f in faces]); ul=me.uv_layers.new(name='UVMap'); j=0
        for f in faces:
            for t in f[2]: ul.data[j].uv=uvs[t]; j+=1
        for p in me.polygons: p.use_smooth=True
        o=bpy.data.objects.new(n,me); bpy.context.scene.collection.objects.link(o)
        for j,i in enumerate(used):
            t=sum(weights[i].values())
            for b,w in weights[i].items():
                if w/t>.004: (o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([j],w/t,'REPLACE')
        o.parent=rig; o.modifiers.new('A','ARMATURE').object=rig; return o
    P3=[turn(p) for p in co]; bf=[f for f in fc if f[0]=='body']; out=[pose(P3[i],vw[i]) if i in body else V() for i in range(len(co))]; o=mesh('Body',out,vw,bf,uv)
    print('BODY',sx,len(o.data.vertices),'height',round(max(v.co.z for v in o.data.vertices),3),'min',round(min(v.co.z for v in o.data.vertices),3))
    lips=set()
    for t in('upperlip','lowerlip'): lips|={int(l.split()[0]) for l in gzip.open(f'{DATA}/targets/mouth/mouth-{t}-volume-incr.target.gz','rt') if l[:1].isdigit() and sum(abs(float(x)) for x in l.split()[1:])>.02}
    o['lips']=[i for i in sorted(lips) if i<len(o.data.vertices)]; fit(c,pos,o)
    for n,p in items:
        v2,t2,f2=obj(os.path.dirname(p)+'/'+re.search(r'^obj_file (\S+)',open(p).read(),re.M).group(1)); pts=[]; ws=[]
        if len(v2)!=len(worn[n]): print('  SKIP',n,len(v2),len(worn[n])); continue
        for q,on in worn[n]:
            w={}
            for i,x in on:
                for b,y in (vw[i] or {'Head':1}).items(): w[b]=w.get(b,0)+max(0,x)*y
            if n in('Eyes','Brows','Lashes') or not w: w={'Head':1}
            pts.append(pose(turn(q),w)); ws.append(w)
        print('  part',n,len(mesh(n,pts,ws,f2,t2).data.vertices))
    for b in('pelvis','spine_01','spine_02','spine_03','neck_01','Head','clavicle_l','upperarm_l','lowerarm_l','hand_l','middle_01_l','thigh_l','calf_l','foot_l','ball_l'): print('JN',sx,b,[round(x,3) for x in pos[b]])
    os.makedirs(OUT,exist_ok=True); bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/body_{sx}.blend',compress=True)
for sx in (sys.argv[-1] if sys.argv[-1].isupper() and '/' not in sys.argv[-1] else 'MBVF'): build(sx)
