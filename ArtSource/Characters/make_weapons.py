"""Weapons and shields, original meshes. Grip at the origin, blade along +Z, edge towards -Y; shields face -Y.
Blender -b --factory-startup -P make_weapons.py -- <out dir> [preview.png]"""
import sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from charlib import *
a=sys.argv[sys.argv.index('--')+1:]; OUT=a[0]; PRE=a[1] if len(a)>1 else None
bpy.ops.wm.read_factory_settings(use_empty=True); C=Char.__new__(Char); C.mats={}; PARTS=[]
ST='P_metal_C4C8D0_8_6'; RU='P_metal_9A8878_7_3'; DK='P_metal_4A4C54_8_5'; GD='P_metal_C89A40_9_6'; WD='P_wood_6B4424_0_2'; WL='P_wood_A07A48_0_2'; LE='P_leather_3A2616_0_2'; RD='P_cloth_9A2020_0_1'
def add(bm,mat,smooth=False,dens=2.5):
    C._uv(bm,dens); me=bpy.data.meshes.new('p'); bm.normal_update(); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new('p',me); bpy.context.scene.collection.objects.link(o); me.materials.append(C.mat(mat)); [setattr(p,'use_smooth',smooth) for p in me.polygons]; PARTS.append(o)
def rod(z0,z1,r0,mat,r1=None,x=0,y=0,seg=10,axis='Z',sx=1):
    r1=r0 if r1 is None else r1; bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=seg,radius1=r0,radius2=r1,depth=z1-z0); bmesh.ops.transform(bm,matrix=M.Diagonal((sx,1,1,1)),verts=bm.verts); bmesh.ops.translate(bm,vec=(0,0,(z0+z1)/2),verts=bm.verts)
    if axis=='Y': bmesh.ops.transform(bm,matrix=M.Rotation(math.pi/2,4,'X'),verts=bm.verts)
    if axis=='X': bmesh.ops.transform(bm,matrix=M.Rotation(math.pi/2,4,'Y'),verts=bm.verts)
    bmesh.ops.translate(bm,vec=(x,0,y) if axis!='Z' else (x,y,0),verts=bm.verts); add(bm,mat,True)
def ball(p,r,mat,s=(1,1,1)): bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=14,v_segments=10,radius=r); bmesh.ops.transform(bm,matrix=M.Translation(p)@M.Diagonal((*s,1)),verts=bm.verts); add(bm,mat,True)
def plate(pts,th,mat,edge=.45):
    """a blade: outline in (y,z), thickest in the middle, sharp outline"""
    n=len(pts); cy=sum(p[0] for p in pts)/n; cz=sum(p[1] for p in pts)/n; bm=bmesh.new(); rim=[bm.verts.new((0,p[0],p[1])) for p in pts]
    for s in(-1,1):
        inn=[bm.verts.new((s*th/2,p[0]+(cy-p[0])*edge*.5,p[1]+(cz-p[1])*edge*.12)) for p in pts]
        for i in range(n): f=(rim[i],rim[(i+1)%n],inn[(i+1)%n],inn[i]); bm.faces.new(f if s>0 else f[::-1])
        bm.faces.new(inn if s>0 else inn[::-1])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); add(bm,mat)
def cube(c,s,mat,rot=None): bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.transform(bm,matrix=M.Diagonal((*s,1)),verts=bm.verts); bmesh.ops.bevel(bm,geom=bm.edges[:],offset=min(s)*.18,segments=1,affect='EDGES'); (bmesh.ops.transform(bm,matrix=rot,verts=bm.verts) if rot else 0); bmesh.ops.translate(bm,vec=c,verts=bm.verts); add(bm,mat)
def blade(z0,z1,w,th,mat,tip=.12,curve=0,single=False):
    n=8; f=[];b=[]
    for i in range(n+1): t=i/n; z=z0+(z1-tip-z0)*t; c=curve*t*t; f.append((-w/2*(1-.15*t)+c,z)); b.append((w/2*(1-.15*t)+c,z))
    plate(f+[((-0 if not single else w*.42)+curve*1.12,z1)]+b[::-1],th,mat)
def sword(mat,L=.86,w=.05,guard=.20,gm=DK,grip=.10,low=-.10): blade(.09,L,w,.012,mat); cube((0,0,.075),(.022,guard,.024),gm); rod(low,.065,.015,LE); ball((0,0,low-.02),.026,gm)
def axehead(z,w,h,mat,side=-1): plate([(side*.015,z-.03),(side*w*.55,z-h*.32),(side*w,z-h*.5),(side*w*1.10,z),(side*w,z+h*.5),(side*w*.55,z+h*.30),(side*.015,z+.03)],.026,mat,.3)
W={}
def w(f): W[f.__name__]=f; return f
@w
def w_rusty_sword(): sword(RU)
@w
def w_twin_daggers(): blade(.06,.40,.036,.010,ST,.10); cube((0,0,.05),(.02,.10,.018),DK); rod(-.06,.045,.013,LE); ball((0,0,-.07),.018,DK)
@w
def w_bonk_hammer(): rod(-.42,.72,.018,WD); cube((0,0,.74),(.13,.26,.15),DK); [cube((0,y,.74),(.15,.03,.17),ST) for y in(-.13,.13)]; rod(-.30,.05,.021,LE); ball((0,0,-.43),.028,DK)
@w
def w_halberd(): rod(-.75,1.10,.017,WD); axehead(1.04,.17,.24,ST); plate([(.01,1.0),(.13,1.03),(.01,1.09)],.02,ST); blade(1.10,1.48,.045,.014,ST,.16); rod(1.0,1.12,.024,DK)
@w
def w_greataxe(): rod(-.46,.74,.019,WD); axehead(.62,.21,.34,ST); axehead(.62,.21,.34,ST,1); rod(.52,.76,.027,DK); rod(-.32,.05,.022,LE)
@w
def w_appr_wand(): rod(-.08,.30,.012,WD,.007); ball((0,0,.32),.022,'P_plain_7AC8FF_0_8'); rod(-.06,.04,.015,LE)
@w
def w_crossbow():
    rod(-.10,.02,.016,WD); cube((0,-.18,.05),(.035,.56,.045),WD); 
    for s in(-1,1): plate([],.0,ST) if False else cube((s*.13,-.42,.06),(.27,.022,.022),DK,None)
    cube((0,-.30,.082),(.008,.34,.008),WL); rod(-.25,.25,.002,LE,axis='X',y=.08)
@w
def w_longbow():
    n=16; prev=None
    for i in range(n):
        f=lambda t:(-.02+.22*(abs(t)**2),t*.78); t0,t1=-1+2*i/n,-1+2*(i+1)/n; (y0,z0),(y1,z1)=f(t0),f(t1); d=V((0,y1-y0,z1-z0)); bm=bmesh.new(); r=.015*(1-.55*abs((t0+t1)/2)); bmesh.ops.create_cone(bm,cap_ends=True,segments=8,radius1=r,radius2=r,depth=d.length*1.05); bmesh.ops.transform(bm,matrix=M.Translation((0,(y0+y1)/2,(z0+z1)/2))@d.to_track_quat('Z','Y').to_matrix().to_4x4(),verts=bm.verts); add(bm,WL,True)
    rod(-.78,.78,.0025,LE,y=.20); rod(-.07,.07,.019,LE,y=-.02)
def staff(gem,cl): rod(-.70,.86,.016,WD,.019); ball((0,0,.96),.055,gem); [cube((math.cos(k*2.094)*.05,math.sin(k*2.094)*.05,.93),(.014,.014,.16),cl) for k in range(3)]; rod(-.12,.12,.020,LE)
@w
def w_ember_staff(): staff('P_plain_FF8030_0_8',GD)
@w
def w_frost_staff(): staff('P_plain_70D0FF_0_8',ST)
@w
def w_throw_axes(): rod(-.14,.34,.013,WD); axehead(.29,.12,.17,ST); rod(-.12,.02,.016,LE)
@w
def w_spellbook(): 
    for s in(-1,1): cube((s*.085,-.02,.12),(.17,.018,.24),'P_leather_5A2030_0_3',M.Rotation(s*.22,4,'Z')); cube((s*.082,-.035,.12),(.155,.022,.215),'P_plain_E8DCC0_0_1',M.Rotation(s*.22,4,'Z'))
@w
def w_spear(): rod(-.85,1.0,.015,WD); blade(1.02,1.34,.055,.016,ST,.16); rod(.94,1.04,.02,DK); [cube((math.cos(k)*.03,math.sin(k)*.03,.93),(.012,.012,.10),RD) for k in range(0,6)]
@w
def w_dao(): blade(.08,.80,.052,.011,ST,.12,.10,True); plate([(-.045,.065),(.045,.065),(.045,.085),(-.045,.085)],.075,GD); rod(-.16,.065,.015,LE); ball((0,0,-.175),.022,GD)
@w
def w_truong_dao(): rod(-.80,.62,.016,WD); blade(.64,1.24,.085,.014,ST,.16,.16,True); rod(.56,.68,.024,GD); [cube((math.cos(k)*.03,math.sin(k)*.03,.55),(.012,.012,.12),RD) for k in range(0,6)]
@w
def p_club(): rod(-.10,.56,.018,WD,.042); [rod(z,z+.02,.041,DK) for z in(.36,.46)]
@w
def p_axe(): rod(-.16,.52,.014,WD); axehead(.46,.14,.22,RU); rod(-.12,.04,.017,LE)
@w
def p_execaxe(): rod(-.50,.86,.021,WD); axehead(.74,.27,.44,DK); rod(.60,.90,.030,DK); rod(-.36,.05,.024,LE)
@w
def p_bossword(): blade(.13,1.32,.075,.016,DK,.16); cube((0,0,.115),(.03,.34,.03),GD); rod(-.32,.10,.018,LE); ball((0,0,-.35),.034,GD); rod(.10,.55,.004,GD)
@w
def p_shield():
    bm=bmesh.new(); rows=9; g=[]
    for r in range(rows+1):
        t=r/rows; z=.40-.95*t; hw=.27*(1 if t<.35 else math.cos((t-.35)/.65*math.pi/2)**.8); g.append([bm.verts.new((u*hw,-.10+.10*u*u*(hw/.27),z)) for u in(-1,-.6,-.2,.2,.6,1)])
    for p,q in zip(g,g[1:]): [bm.faces.new((p[i],p[i+1],q[i+1],q[i])) for i in range(5)]
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=.018); add(bm,'P_wood_7A2E26_0_2',True); ball((0,-.115,.06),.06,DK,(1,.5,1)); cube((0,-.108,-.02),(.03,.012,.78),DK)
@w
def p_khien_may():
    bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=28,v_segments=14,radius=.52); bmesh.ops.transform(bm,matrix=M.Rotation(math.pi/2,4,'X'),verts=bm.verts); bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.y>-.36],context='VERTS'); bmesh.ops.translate(bm,vec=(0,.36,0),verts=bm.verts); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=.012); add(bm,'P_wicker_B08A50_0_2',True)
    bm=bmesh.new(); bmesh.ops.create_circle(bm,segments=28,radius=.375); e=bm.edges[:]; bmesh.ops.transform(bm,matrix=M.Rotation(math.pi/2,4,'X'),verts=bm.verts); r=bmesh.ops.extrude_edge_only(bm,edges=e); vs=[v for v in r['geom'] if isinstance(v,bmesh.types.BMVert)]; bmesh.ops.scale(bm,vec=(.92,1,.92),verts=vs); bmesh.ops.solidify(bm,geom=bm.faces[:],thickness=.03); add(bm,RD); ball((0,-.165,0),.05,GD,(1,.5,1))
ALL=[]
for n,f in W.items():
    PARTS.clear(); f(); bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in PARTS]; bpy.context.view_layer.objects.active=PARTS[0]; bpy.ops.object.join(); o=bpy.context.view_layer.objects.active; o.name=n; o.data.name=n
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{n}.fbx',use_selection=True,object_types={'MESH'},bake_space_transform=True,bake_anim=False,mesh_smooth_type='FACE',path_mode='STRIP'); ALL.append(o)
print('WEAPONS',len(ALL),'verts',sum(len(o.data.vertices) for o in ALL))
if PRE:
    for i,o in enumerate(ALL): o.location=(i%11*.62,0,-(i//11)*2.5); o.rotation_euler=(0,0,math.radians(0 if n and o.name in('p_shield','p_khien_may','w_spellbook') else 65))
    sc=bpy.context.scene; cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=7.2; cam.location=(3.1,-6,-.9); cam.rotation_euler=(math.pi/2,0,0)
    l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); l.data.energy=3; l.rotation_euler=(.7,.3,0); sc.collection.objects.link(l); wo=bpy.data.worlds.new('w'); wo.use_nodes=True; wo.node_tree.nodes['Background'].inputs[0].default_value=(.4,.4,.44,1); sc.world=wo
    sc.render.engine='BLENDER_EEVEE_NEXT'; sc.eevee.taa_render_samples=8; sc.render.resolution_x=1500; sc.render.resolution_y=1050; sc.render.filepath=PRE; bpy.ops.render.render(write_still=True)
