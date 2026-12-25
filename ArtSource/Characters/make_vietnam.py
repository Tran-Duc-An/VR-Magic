"""Twenty-five Vietnamese skins, FIRST PASS (scripted, no hand sculpting). Sources and guesses: Assets/LHAN/Docs/DOMESTIC_SKINS_SOURCES.md
Blender -b --factory-startup -P make_vietnam.py -- <out dir> <preview dir or -> [names]"""
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from make_characters import *
import tailor as T; Char.skirt=T.skirt; Char.shot=T.shot          # skirts, belts and collars are measured on the body here
_shell=Char.shell
def shell(c,name,mat,pred,off,warp=None,**k):
    """Char.shell, but robes and coats run up to the neck and end there in a clean edge under the collar"""
    if name not in('Ao','AoNgan','Robe','Under','Coat','AoGiap','Vest','BlueCoat','PurpleHalf','Yoke','Lining'): return _shell(c,name,mat,pred,off,warp,**k)
    n=c.h('neck_01'); slit={'Coat':lambda p:abs(p.x)<.052,'Vest':lambda p:abs(p.x)<.012+(p.z-1.32)*.22,'BlueCoat':lambda p:abs(p.x)<(p.z-1.40)*.4}.get(name,lambda p:False)
    near=lambda p,b:T.by_neck(c,p,.17) and p.z<n.z+.055 and b.startswith(('neck','spine','clavicle')) and not(p.y<n.y-.01 and slit(p))
    o=lambda p,b:(off(p,b) if callable(off) else off)*(1-(k_:=T.smooth((p.z-n.z+.05)/.05) if T.by_neck(c,p) else 0))+{'Lining':.001,'Yoke':.016}.get(name,.009)*k_
    if not callable(off) and name not in('Lining','Yoke'): c.base=max(getattr(c,'base',0),off)
    bare_arm=name in('AoGiap','Vest','BlueCoat') or k.pop('armhole',False)
    def shape(p,b):
        if warp: p=warp(p,b)
        if bare_arm: p=T.to_armhole(p,.216 if name=='BlueCoat' else .192)
        return T.to_neck(c,p,b,{'Lining':.002,'Yoke':.016}.get(name,.009))
    return _shell(c,name,mat,lambda p,b:pred(p,b) or near(p,b),o,shape,**k)
Char.shell=shell
def pauldrons(c,m,off=.045): return c.shell('Pauldrons',m,c.limb('upperarm',-.12,.42),off,thick=.008,relax=6)
def trousers(c,m,off=.014): c.leg=off; return c.shell('Trousers',m,lambda p,b:p.z<1.02 and p.z>.10 and b.startswith(('thigh','calf','pelvis','spine_01')),off)
def shoes(c,m,off=.012,top=.30):
    """the shaft goes over the trousers"""
    up=max(off,getattr(c,'leg',0)+.016); return c.shell('Shoes',m,lambda p,b:p.z<top and b.startswith(('foot','ball','calf')),lambda p,b:off+(up-off)*T.smooth((p.z-.06)/.05)+(.016 if b.startswith('ball') else 0),relax=14)
BRONZE='P_metal_B08A48_8_5'; IRONV='P_metal_7A7C82_8_4'; SKIN='E9CBAA'; BLACK='2A2624'
RV={}
def rec(f): RV[f.__name__]=f; return f
def lining(c,bare=False,m=cloth('3A332E')):
    """a thin undershirt and drawers where the body was cut away, so no gap between two garments shows an empty shell"""
    hand=abs(c.h('hand_r').x); arm=('upperarm','lowerarm','clavicle')
    c.shell('Lining',m,lambda p,b:.78<p.z<1.55 and abs(p.x)<hand-.08 and b.startswith(arm+('spine','pelvis','thigh')) and not(bare and b.startswith(arm) and abs(p.x)>.205),-.003,thick=.002,relax=0)
def man(name,bare=False,feet=False):
    c=Char(name,'M','Light'); c.setmat(c.body,f'T_Body_M_Light_{SKIN}')
    for e in c.eyes:
        for i,m in enumerate(e.data.materials):
            if 'Hair' in m.name: e.data.materials[i]=c.mat(f'T_Hair1_{BLACK}')
    c.head_only(hands=True,extra=lambda p,b:(b.startswith('lowerarm') and abs(p.x)>abs(c.h('hand_r').x)-.10) or (bare and b.startswith(('lowerarm','upperarm','clavicle')) and abs(p.x)>.14) or (feet and b.startswith(('foot','ball','calf'))))
    c.keep(lambda p,b: b=='Head' or T.by_neck(c,p,.10) or p.z<1.36 or abs(p.x)>(.14 if bare else .3))   # no skin through the collar
    lining(c,bare); return c
def tunic(c,m,hem=.55,sleeve=None,trim=None,off=.022,flare=.06,slits=True,thigh=.9):
    """ao: body, sleeves to the wrist or to x=sleeve, and skirts slit at both sides"""
    hand=abs(c.h('hand_r').x); end=sleeve or hand-.02; c.sleeve=off
    c.shell('Ao',m,lambda p,b:(1.0<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and .1<abs(p.x)<end,lambda p,b:off+(.012*max(0,(abs(p.x)-.45)/.25) if b.startswith('lowerarm') else 0))
    side=lambda a,t:slits and t>.18 and (abs(a-math.pi/2)<.10 or abs(a-3*math.pi/2)<.10)
    c.skirt('AoSkirt',m,1.04,hem,.212,.184,.235+flare,.205+flare,gap=side,thigh=thigh,wave=.012,rows=9)
    if trim: T.hem(c,'AoSkirt',trim,.038)
def sash(c,m,z=1.0,tail=True):
    belt(c,m,z,.055,.052)
    if tail: T.tail(c,m,-.16,.045,.34,z+.01); T.tail(c,m,.15,.042,.27,z+.01,.018)
def belt(c,m,z=1.0,h=.05,off=.045,**_): return T.band(c,'Belt',m,z-.004,z+h+.006,off,.003)
def collar(c,m,z=1.44,off=.026,h=.030): return T.neckband(c,m,.015,.028,.036)
def giao(c,m,off=.032,w=.036):
    """the crossed collar of most robes from the Ly to the Le"""
    T.neckband(c,m,.015,.020,.026); T.crossed(c,m,off,w)
def vamb(c,m,off=.018,a=.12,b=.92): return c.shell('Vambraces',m,c.limb('lowerarm',a,b),lambda p,_:max(off,getattr(c,'sleeve',0)+.012+.012*max(0,(abs(p.x)-.45)/.25)))
def leg_wrap(c,m): c.shell('LegWrap',m,c.limb('calf',.12,.97),.012); 
def hr(c): return (c.hmax.y-c.hmin.y)/2
def headwrap(c,m,n=3):
    r=hr(c); c.lathe('Wrap',m,[(r*1.02,-.085),(r*1.16,-.075),(r*1.19,-.05),(r*1.13,-.028),(r*.86,.012),(r*.4,.03),(0,.034)],sx=.86,sy=1.03); c.lathe('WrapBand',m,[(r*1.13,-.072),(r*1.23,-.055),(r*1.12,-.036)],sx=.88,sy=1.03,rot=M.Rotation(math.radians(8),4,'X'))
def helmet(c,m,trim,plume=None,guard=None,point=.0):
    r=hr(c); c.lathe('Mu',m,[(r*1.15,-.085),(r*1.15,-.05),(r*1.02,.01),(r*.68,.052+point*.3),(r*.22,.078+point),(0,.09+point)],sx=.88,sy=1.05); c.lathe('MuBand',trim,[(r*1.19,-.090),(r*1.20,-.060)],sx=.88,sy=1.05); c.box('MuRidge',trim,V((c.hc.x,c.hc.y,c.hmax.z+.035+point*.4)),(.014,r*1.9,.018),'Head'); c.box('MuBrow',trim,V((c.hc.x,c.hmin.y-.020,c.hmax.z-.062)),(.05,.012,.05),'Head',rot=M.Rotation(math.pi/4,4,'Y'))
    if plume: c.lathe('Plume',plume,[(.008,.07+point),(.030,.105+point),(.034,.15+point),(.016,.19+point),(0,.20+point)],seg=12)
    if guard: c.shell('NeckGuard',guard,lambda p,b:(b=='Head' and p.z<c.hmax.z-.085 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.008,dens=4); c.lathe('NeckFlare',guard,[(r*1.18,-.060),(r*1.28,-.17),(r*1.50,-.235)],sx=.92,sy=1.05,cut=lambda a,z:a<62 or a>298,dens=4)
def disc(c,m,x,z,r,y=-.0,off=.054): T.roundel(c,m,x,z,r,off,min(.008,r*.10),r*.13)
def strip(c,m,xz,w,off=.050,name='Strip'):
    """a flat band sewn on the front"""
    pts=[(x0+(x1-x0)*k/6,z0+(z1-z0)*k/6) for (x0,z0),(x1,z1) in zip(xz,xz[1:]) for k in range(6)]+[xz[-1]]; P,N=T._on_front(c,pts,off); return T.ribbon(c,name,m,P,N,w)
def beast(c,m,dark):
    """a tiger face in low relief on the outside of each shoulder plate"""
    for sd in('l','r'):
        a=c.h('upperarm_'+sd); d=c.h('lowerarm_'+sd)-a; d.z=0; d.normalize(); at=a+d*.052; at=T._dressed(c).ray_cast(at+V((0,0,.3)),V((0,0,-1)),.5)[0]; q=V((-d.y,d.x,0)); w=T.skin_weights(c,at-V((0,0,.06)))
        def lump(mat,x,down,r,h,sx=1,sy=1,turn=0,lift=0):
            """a flattened dome: x across the face, down towards the elbow"""
            R=M(((q.x,d.x,0),(q.y,d.y,0),(0,0,1))).to_4x4()@M.Rotation(math.radians(turn),4,'Z'); o=c.lathe('Beast',mat,[(r,-.010),(r*.92,h*.45),(r*.62,h*.85),(0,h)],bone='upperarm_'+sd,c=at+q*x+d*down+V((0,0,lift)),sx=sx,sy=sy,seg=14,rot=R)
            for g_ in list(o.vertex_groups): o.vertex_groups.remove(g_)
            for b,k in w.items(): o.vertex_groups.new(name=b).add(range(len(o.data.vertices)),k,'REPLACE')
        lump(m,0,.004,.058,.012,.95,1.05); lump(m,0,.030,.030,.026,1.15,.80); lump(dark,0,.022,.010,.030,1.2,.7); lump(dark,0,.047,.022,.018,1.1,.30)
        for k in(-1,1): lump(m,k*.024,-.018,.019,.024,1.2,.55,k*16); lump(dark,k*.022,-.003,.0085,.021,1.2,.8); lump(m,k*.046,-.040,.016,.018)
@rec
def v_ly():          # S1a, S10, S11: the stone guardians of Doi pagoda, 1121. The shapes follow the statues; colours and what the plates are made of are guessed
    c=man('v_ly'); G=cloth('24443C'); RT=cloth('8A1E1E'); LQ='P_metal_6E261C_2_6'; HD='P_leather_5A2A1E_0_4'; YE='P_cloth_B8923A_0_1'; hand=abs(c.h('hand_r').x)
    trousers(c,cloth('CDBB98'),.02); shoes(c,LEAD,.016,.24); c.shell('Ao',G,lambda p,b:(1.0<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and .1<abs(p.x)<hand-.02,.022)
    c.skirt('LongSkirt',G,1.04,.42,.212,.184,.268,.238,gap=lambda a,t:t>.45 and min(abs(a-math.pi/2),abs(a-3*math.pi/2))<.05,folds=.007,seg=132,rows=12); c.skirt('Tabs',YE,.69,.585,.268,.238,.280,.250,gap=lambda a,t:t>.12 and math.sin(a*40)>.55,seg=160,rows=6,top=1.05); c.skirt('ScaleSkirt',HD,1.05,lambda a:.672-.030*abs(math.sin(a*4)),.226,.196,.284,.252,gap=lambda a,t:t>.25 and abs(a-math.pi)<.06 or t>.35 and min(abs(a-math.pi/2),abs(a-3*math.pi/2))<.05,seg=96,thick=.010,dens=3); T.hem(c,'ScaleSkirt',BRONZE.replace('metal','leather'),.018,seg=96)
    c.skirt('Apron','P_leather_7A2A20_1_4',1.05,lambda a:.775+.045*math.sin(math.pi*min(1,T.away(a)/.80)),.246,.216,.286,.254,gap=lambda a,t:T.away(a)>.80,seg=96,thick=.010); T.hem(c,'Apron',YE,.020,sides=True,seg=96)
    half=[]
    for i in range(34): t=i/33; q=.052*(.18+.82*t); w_=math.pi*.2+2*math.pi*1.45*t; half.append((.42+q*math.cos(w_)/.21,.930+q*math.sin(w_)))
    half+=[(half[-1][0]*(1-k/7)**1.2,half[-1][1]+(.838-half[-1][1])*math.sin(math.pi/2*k/7)) for k in range(1,8)]; T.on_skirt(c,'P_leather_C09A48_2_4','Apron',[(-a,z) for a,z in half]+half[::-1][1:],.012,.013,.006,'ApronScroll')
    torso_armour(c,LQ,.044,1.07,1.455); [T.whorl(c,BRONZE,s*.080,1.315,.066,.054,turn=s) for s in(-1,1)]; T.line(c,BRONZE,[(-.150,1.425),(-.158,1.32),(-.150,1.20),(-.09,1.165),(0,1.150),(.09,1.165),(.150,1.20),(.158,1.32),(.150,1.425)],.052,.012,.006,'PlateRim')
    wide_belly(c,cloth('A8843C'),1.015,1.125,.056); T.neckband(c,RT,.016,.030,.060); pauldrons(c,BRONZE,.056); beast(c,BRONZE,'P_leather_2E2018_0_4'); c.shell('VaiVien',YE,c.limb('upperarm',.44,.54),.050,thick=.012); vamb(c,BRONZE,.030,.36,.94); greaves(c,BRONZE,.026,.10,.94); c.shell('Knee',BRONZE,c.limb('calf',-.10,.09),.034)
    helmet(c,BRONZE,GOLD,None,RT); r=hr(c); c.lathe('MuTop',BRONZE,[(r*.42,.066),(r*.40,.092),(r*.26,.112),(0,.118)],sx=.9,sy=1.0,seg=16); c.hair('Hair_Beard',BLACK); return c
@rec
def v_tran():        # S2: the guardian statue of Bao Thap: two rounds on the chest, fish scales below, a tall pointed helmet
    c=man('v_tran'); I=cloth('23304E'); SC='P_scale_84868E_7_5'; PL='P_metal_6A6E76_7_4'; RD=cloth('6A1C1C'); trousers(c,cloth('3A3226'),.02); tunic(c,I,.44,flare=.03); shoes(c,LEAD,.016,.20)
    c.skirt('NguLan',SC,1.05,lambda a:.60+.10*T.smooth(1-T.away(a)/.9),.228,.198,.285,.252,gap=lambda a,t:T.away(a)<.10+.22*t or (t>.12 and abs(a-math.pi)<.10),dens=2.6,thick=.012,seg=96); T.hem(c,'NguLan',LEA,.024,sides=True,seg=96)
    torso_armour(c,PL,.044,1.06,1.45); [disc(c,PL.replace('6A6E76','9A9EA6'),s*.080,1.315,.064) for s in(-1,1)]; T.line(c,BRONZE,[(0,1.42),(0,1.12)],.052,.014,.005,'PlateRib'); sleeves_armour(c,SC,-.10,.80,.036,2.6)
    collar(c,RD,1.43); sash(c,RD,1.02); vamb(c,LEA,.028,.30,.95); greaves(c,LEA,.022); helmet(c,IRONV,BRONZE,None,SC,.075); return c
@rec
def v_letrunghung():
    c=man('v_letrunghung'); trousers(c,cloth('34343A'),.03); tunic(c,cloth('4E3A78'),.60,flare=.0); c.shell('AoGiap',cloth('A8283A'),lambda p,b:1.0<p.z<1.56 and abs(p.x)<.24 and not b.startswith(('neck','Head')),.036,thick=.012); c.skirt('AoGiapVay',cloth('A8283A'),1.05,.50,.216,.186,.292,.262,gap=lambda a,t:t>.35 and (abs(a-math.pi/2)<.10 or abs(a-3*math.pi/2)<.10),wave=.012); giao(c,cloth('E0D6BC'),.046); sash(c,cloth('D0A860')); leg_wrap(c,cloth('A09E98')); shoes(c,LEAD,.014,.13); dinh_tu(c,cloth('2A2A30')); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_trinh():
    c=man('v_trinh'); G=cloth('49592E'); Y='P_cloth_C8963C_1_3'; trousers(c,cloth('9A3428'),.02); tunic(c,G,.44,trim=Y,flare=.07); c.shell('AoNgan',G,c.torso(1.0,1.47,.34),.040,thick=.01); c.shell('VienTay',Y,lambda p,b:b.startswith('upperarm') and .315<abs(p.x)<.355,.044,thick=.012); c.skirt('LopNgoai',G,1.05,.72,.222,.192,.285,.252,gap=lambda a,t:t>.2 and (abs(a-math.pi/2)<.12 or abs(a-3*math.pi/2)<.12)); T.hem(c,'LopNgoai',Y,.036)
    T.roundel(c,'P_cloth_C89A40_2_3',0,1.27,.080,.050,.002,.002,'Embroidery'); collar(c,Y,1.44); sash(c,'P_leather_5A2A1A_0_3',1.0,False); vamb(c,Y,.036,.72,.96); shoes(c,'P_leather_9A5A20_0_3',.026,.36)
    helmet(c,'P_metal_B8702C_6_4',GOLD,None,cloth('B4402C'),.035); c.hair('Hair_Beard',BLACK); return c
# ---- pieces for the characters drawn from An's links (sources N1-N16 in Assets/LHAN/Docs/DOMESTIC_SKINS_SOURCES.md)
FRONT=lambda c,p: p.y<c.h('spine_02').y
def chest_y(c,x,z): return min((q.y for q in(v.co for v in c.src.data.vertices) if abs(q.x-x)<.03 and abs(q.z-z)<.03),default=-.12)
def knot(c,m):
    c.hair('Hair_SimpleParted',m); H=f'P_fur_{m}_0_1'; c.lathe('Knot',H,[(.012,-.012),(.030,.004),(.034,.022),(.024,.040),(0,.046)],c=V((c.hc.x,c.hc.y+.02,c.hmax.z)),seg=16)
def cap(c,m,band=None,h=.055,lean=6):
    """soft round cap that widens above the band"""
    r=hr(c); R_=M.Rotation(math.radians(lean),4,'X'); c.lathe('Cap',m,[(r*1.10,-.080),(r*1.13,-.050),(r*1.27,-.010),(r*1.22,.022),(r*.80,h),(0,h+.006)],sx=.90,sy=1.06,rot=R_)
    c.lathe('CapBand',band or m,[(r*1.14,-.086),(r*1.17,-.066),(r*1.13,-.046)],sx=.90,sy=1.06,rot=R_)
def flat_hat(c,m):
    """the black hat with a turned-up brim of the scroll painting"""
    r=hr(c); c.lathe('Hat',m,[(r*1.12,-.078),(r*1.52,-.048),(r*1.56,-.022),(r*1.16,-.034),(r*1.06,.018),(r*.72,.046),(0,.054)],sx=.94,sy=1.04)
def brim_helm(c,m,trim,plume,cloth_=None):
    r=hr(c); c.lathe('Helm',m,[(r*1.66,-.084),(r*1.60,-.070),(r*1.17,-.052),(r*1.10,.012),(r*.78,.066),(r*.30,.096),(0,.102)],sx=.92,sy=1.05); c.lathe('HelmRim',trim,[(r*1.69,-.088),(r*1.70,-.076),(r*1.62,-.068)],sx=.92,sy=1.05); c.lathe('HelmTop',trim,[(.018,.094),(.012,.120),(0,.124)],seg=12)
    c.lathe('Plume',plume,[(.008,.112),(.034,.140),(.042,.180),(.022,.225),(0,.24)],seg=12,rot=M.Rotation(math.radians(-10),4,'X'))
    if cloth_: c.shell('NeckCloth',cloth_,lambda p,b:(b=='Head' and p.z<c.hmax.z-.085 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.008); c.lathe('NeckFall',cloth_,[(r*1.18,-.060),(r*1.30,-.17),(r*1.56,-.245)],sx=.94,sy=1.05,cut=lambda a,z:a<62 or a>298)
def headband(c,m,tails=True):
    r=hr(c); c.lathe('Band',m,[(r*1.05,-.098),(r*1.11,-.078),(r*1.11,-.052),(r*1.04,-.034)],sx=.89,sy=1.05)
    if tails:
        for x,l in((-.018,.17),(.020,.13)): c.box('BandTail',m,V((c.hc.x+x,c.hmax.y+.030,c.hmax.z-.075-l/2)),(.026,.006,l),'Head',rot=M.Rotation(math.radians(8),4,'X'))
def scarf(c,m): T.neckband(c,m,.024,.030,.075,'Scarf',.010); T.neckband(c,m,.034,.020,.020,'ScarfRoll',.012)
def yoke(c,m,off=.058,x=.29,z=1.345): return c.shell('Yoke',m,lambda p,b:p.z>z-.03 and abs(p.x)<(x if x>.2 else .24) and b!='Head' and not(b=='neck_01' and p.z>1.52),off,dens=3,thick=.010,relax=8,armhole=x<.2,warp=lambda p,b:V((p.x,p.y,max(p.z,z-.012))))
def torso_armour(c,m,off=.044,lo=1.0,hi=1.44,dens=3):
    hard='metal' in m; o=c.shell('Armour',m,lambda p,b:lo<p.z<hi+.022 and abs(p.x)<.185 and not b.startswith(('upperarm','neck')),off+.004*hard,warp=lambda p,b:V((p.x,p.y,min(p.z,hi))),dens=dens,thick=.010,relax=10 if hard else 3)
    return T.lies_on(c,T.rigid(c,o,'spine_03') if hard else o)
def sleeves_armour(c,m,a=-.10,b=.85,off=.036,dens=2.8): return c.shell('ArmArmour',m,c.limb('upperarm',a,b),off,dens=dens)
def panels(c,m,hem=.62,trim=None,front=.32,side=.10,dens=3,r=(.228,.198,.292,.258)):
    """armour skirt in two halves: open in front, slit behind"""
    g=lambda a,t:a<front or a>2*math.pi-front or (t>.15 and abs(a-math.pi)<side); c.skirt('Panels',m,1.05,hem,*r,gap=g,dens=dens,thick=.012)
    if trim: T.hem(c,'Panels',trim,.030,sides=True)
def hip_plates(c,m,trim=None,hem=.78):
    g=lambda a,t:min(abs(a-math.pi/2),abs(a-3*math.pi/2))>.62-.12*t; c.skirt('HipPlates',m,1.04,hem,.245,.215,.302,.268,gap=g,thick=.012,dens=2.4)
    if trim: T.hem(c,'HipPlates',trim,.026)
def baggy(c,m,lo=.40): c.leg=.022; c.shell('Baggy',m,lambda p,b:lo<p.z<1.02 and b.startswith(('thigh','calf','pelvis','spine_01')),lambda p,b:.022+.030*max(0,min(1,(.80-p.z)/.25)))
def wide_belly(c,m,lo=.985,hi=1.13,off=.060): T.band(c,'BellySash',m,lo,hi,off,.006,max(4,int((hi-lo)/.012)),ripple=.0022,thick=.008)
def fall(c,m,w=.075,l=.46,x=0,z=1.02): T.tail(c,m,x/.2,w,l,z,.014,name='SashFall')
def badge(c,m,inner,z=1.27,s=.150):
    """an embroidered square: cloth, so it is flat"""
    strip(c,m,[(-s/2,z),(s/2,z)],s,.046,'Badge'); T.roundel(c,inner,0,z,s*.40,.052,.001,.002,'BadgeIn')
def open_coat(c,m,hem=.20,wide=1.0):
    """long coat worn open: nothing meets in front"""
    hand=abs(c.h('hand_r').x); el=abs(c.h('lowerarm_r').x)
    def warp(p,b):
        if not b.startswith(('lowerarm','hand')): return p
        t=max(0,(abs(p.x)-el)/(hand-el)); ax=c.h('hand_r'); return V((p.x,ax.y+(p.y-ax.y)*(1+t*wide),ax.z+(p.z-ax.z)*(1+t*wide)-t*.06*wide))
    c.shell('Coat',m,lambda p,b:((.95<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and abs(p.x)<hand-.02) and not(FRONT(c,p) and abs(p.x)<.052),.034,warp=warp,thick=.008)
    c.skirt('CoatSkirt',m,1.03,hem,.222,.194,.318,.284,gap=lambda a,t:a<.26 or a>2*math.pi-.26,wave=.020,rows=12)
def under_robe(c,m,hem=.12):
    c.shell('Under',m,lambda p,b:.95<p.z<1.49 and abs(p.x)<.185 and not b.startswith('upperarm'),.020); c.skirt('UnderSkirt',m,1.03,hem,.206,.178,.285,.252,gap=lambda a,t:t>.30 and min(abs(a-math.pi/2),abs(a-3*math.pi/2))<.07,wave=.018,rows=12)
def rings(c,m,bone,at,r=.050):
    """bracelets or anklets on both sides"""
    for sd in('l','r'):
        a=c.h(f'{bone}_{sd}'); b=c.h({'lowerarm':'hand','calf':'foot'}[bone]+'_'+sd); d=(b-a).normalized(); c.lathe('Ring',m,[(r,-.010),(r+.007,0),(r,.010)],bone=f'{bone}_{sd}',c=a+(b-a)*at,rot=V((0,0,1)).rotation_difference(d).to_matrix().to_4x4(),seg=20)
def dinh_tu(c,m):
    """soft cap with the crown falling to the back (S3, groom statue and drawings)"""
    r=hr(c); c.lathe('CapBand',m,[(r*1.12,-.088),(r*1.16,-.066),(r*1.12,-.030)],sx=.90,sy=1.06); c.lathe('CapCrown',m,[(r*1.10,-.050),(r*1.20,-.012),(r*1.12,.026),(r*.70,.050),(0,.056)],sx=.92,sy=1.10,rot=M.Rotation(math.radians(-13),4,'X'))
def phoenix(c,m):
    """small wings at the ears of the helmet (S6, two early Le statues)"""
    r=hr(c)
    for sd in(-1,1):
        for i,(l,a) in enumerate(((.095,18),(.080,42),(.062,66))): c.box('Wing',m,V((c.hc.x+sd*(r*.98+.010*i),c.hc.y+.012+.014*i,c.hmax.z-.040+l*.32-.012*i)),(.008,.024,l),'Head',rot=M.Rotation(math.radians(sd*12),4,'Y')@M.Rotation(math.radians(-a),4,'X'),bev=.003)
def wide_robe(c,m,hem=.12,wide=1.5,off=.030):
    """long robe with wide sleeves and a V opening where the crossed collar meets"""
    hand=abs(c.h('hand_r').x); el=abs(c.h('lowerarm_r').x); ax=c.h('hand_r')
    def warp(p,b):
        if not b.startswith(('lowerarm','hand')): return p
        t=max(0,(abs(p.x)-el)/(hand-el)); return V((p.x,ax.y+(p.y-ax.y)*(1+t*wide*.8),ax.z+(p.z-ax.z)*(1+t*wide)-t*.07*wide))
    c.shell('Robe',m,lambda p,b:((.95<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and abs(p.x)<hand-.02),off,warp=warp,thick=.008); c.skirt('RobeSkirt',m,1.03,hem,.220,.192,.300,.268,gap=lambda a,t:t>.30 and min(abs(a-math.pi/2),abs(a-3*math.pi/2))<.07,wave=.020,rows=12)
def bare_man(name):
    c=Char(name,'M','Light'); c.setmat(c.body,f'T_Body_M_Light_{SKIN}')
    for e in c.eyes:
        for i,m in enumerate(e.data.materials):
            if 'Hair' in m.name: e.data.materials[i]=c.mat(f'T_Hair1_{BLACK}')
    return c
# ---- skins from the rest of the blog (S5-S9)
@rec
def v_dinh():        # S1: the hat of the year 974 as an old chronicle describes it: leather, flat top, four sewn sides, narrow above and wide below
    c=man('v_dinh',feet=True); K=cloth('2B2C30'); H='P_leather_6E3424_0_4'; trousers(c,cloth('B8AE96'),.020); tunic(c,K,.46,flare=.06); giao(c,cloth('6A4A38')); belt(c,LEA,1.0,.060,.052); vamb(c,LEA,.030,.35,.95); knot(c,BLACK); r=hr(c); Q=M.Rotation(math.pi/4,4,'Z')
    c.lathe('SquareHat',H,[(r*1.66,-.082),(r*1.52,-.020),(r*1.26,.088),(r*1.22,.092),(0,.093)],seg=4,rot=Q,smooth=False); c.lathe('HatEdge',LEAD,[(r*1.69,-.088),(r*1.70,-.070),(r*1.66,-.064)],seg=4,rot=Q,smooth=False); return c
@rec
def v_tran_tiger():  # S2: small clay warrior of the Tran in a tiger-head helmet; it is broken off below the waist
    c=man('v_tran_tiger'); F='P_fur_B8702C_0_3'; DK='P_fur_3A2416_0_3'; IV='P_leather_E8DCC0_0_1'; L='P_leather_5A3A28_0_4'; RD=cloth('7A2420'); trousers(c,cloth('3A3226'),.022); shoes(c,LEAD,.020,.30); tunic(c,RD,.50,flare=.05); torso_armour(c,L); panels(c,L,.58,LEAD,.14); sleeves_armour(c,L,-.08,.66,.040); pauldrons(c,F,.062); belt(c,LEAD,1.0,.075,.060); collar(c,RD,1.44); vamb(c,LEA,.032,.25,.95); greaves(c,LEA,.030,.10,.80); r=hr(c)
    c.lathe('TigerHead',F,[(r*1.16,-.074),(r*1.24,-.040),(r*1.20,.020),(r*.92,.072),(r*.45,.098),(0,.104)],sx=.94,sy=1.08); c.box('Muzzle',F,V((c.hc.x,c.hmin.y-.040,c.hmax.z-.030)),(.105,.070,.050),'Head',rot=M.Rotation(math.radians(12),4,'X'),bev=.016); c.box('Nose',DK,V((c.hc.x,c.hmin.y-.078,c.hmax.z-.010)),(.036,.016,.018),'Head',bev=.005)
    for i in range(6): c.lathe('Tooth',IV,[(.0075,0),(.005,-.014),(0,-.030 if i in(0,5) else -.021)],c=V((c.hc.x+(i-2.5)*.019,c.hmin.y-.056,c.hmax.z-.050)),seg=8)
    for sd in(-1,1):
        c.lathe('Ear',F,[(.030,0),(.027,.020),(.012,.038),(0,.042)],sy=.5,c=V((c.hc.x+sd*r*.74,c.hc.y,c.hmax.z+.056)),rot=M.Rotation(math.radians(sd*24),4,'Y'),seg=12); c.lathe('Eye',GOLD,[(0,.008),(.010,.004),(.012,0)],c=V((c.hc.x+sd*.036,c.hmin.y-.022,c.hmax.z+.018)),rot=M.Rotation(math.pi/2,4,'X'),seg=10); c.box('Brow',DK,V((c.hc.x+sd*.040,c.hmin.y-.014,c.hmax.z+.036)),(.040,.012,.010),'Head',rot=M.Rotation(math.radians(sd*-18),4,'Y'),bev=.003)
    for z,k in((.050,1.02),(.012,1.225),(-.026,1.255)): c.lathe('Stripe',DK,[(r*k,z-.005),(r*k+.004,z),(r*k-.002,z+.005)],sx=.94,sy=1.08,cut=lambda a,z_:a<38 or a>322 or 165<a<195)
    for z,k in((-.130,1.285),(-.175,1.36),(-.220,1.50)): c.lathe('Stripe',DK,[(r*k+.003,z-.006),(r*k+.007,z),(r*k-.001,z+.006)],sx=.96,sy=1.05,cut=lambda a,z_:a<74 or a>286 or 160<a<200)
    c.shell('HideFlap',F,lambda p,b:(b=='Head' and p.z<c.hmax.z-.080 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.010); c.lathe('HideFall',F,[(r*1.20,-.060),(r*1.32,-.17),(r*1.62,-.265)],sx=.96,sy=1.05,cut=lambda a,z:a<60 or a>300); c.hair('Hair_Beard',BLACK); return c
@rec
def v_le_tomb():     # S7: stone guards at the tomb of Pham Huy Dinh; colours are guessed
    c=man('v_le_tomb'); SC='P_scale_7A5A38_4_4'; LM='P_lamellar_6E5A44_4_4'; B_='P_leather_7A3226_0_4'; G=cloth('B08A44'); trousers(c,cloth('2E2A28'),.018); shoes(c,LEAD,.020,.26); tunic(c,cloth('7E3A28'),.14,flare=.07); torso_armour(c,SC,.046); c.skirt('CoatFall',SC,1.05,.66,.232,.202,.288,.254,gap=lambda a,t:a<.16 or a>2*math.pi-.16,dens=3,thick=.012); T.hem(c,'CoatFall',B_,.040); c.skirt('LongPanels',LM,.70,.22,.274,.240,.316,.284,gap=lambda a,t:a<.20 or a>2*math.pi-.20 or (t>.2 and abs(a-math.pi)<.08),dens=3.2,thick=.012,top=1.05,rows=10); T.hem(c,'LongPanels',B_,.040)
    strip(c,B_,[(0,1.44),(0,1.05)],.050,.056,'FrontBand'); sleeves_armour(c,SC,-.05,.96,.038); yoke(c,'P_leather_5A3A2A_1_4',.060,.27,1.37); c.shell('CapeEdge',G,c.limb('upperarm',.40,.50),.064,thick=.012); collar(c,B_,1.45); sash(c,cloth('B4352C')); vamb(c,G,.036,.30,.96)
    r=hr(c); ST='P_metal_5E6068_8_5'; W=cloth('CFC8B8'); c.lathe('Bowl',ST,[(r*1.18,-.074),(r*1.20,-.046),(r*1.10,.012),(r*.80,.058),(r*.34,.084),(0,.090)],sx=.90,sy=1.06); c.lathe('BowlRim',GOLD,[(r*1.22,-.082),(r*1.27,-.070),(r*1.20,-.054)],sx=.90,sy=1.06); c.lathe('Ribs',GOLD,[(r*1.205,-.050),(r*1.125,.012),(r*.825,.062),(r*.34,.090)],sx=.90,sy=1.06,seg=96,cut=lambda a,z:a%60>7.4); c.lathe('Knob',GOLD,[(.016,.082),(.018,.098),(.008,.112),(0,.114)],seg=12)
    c.shell('NeckCloth',W,lambda p,b:(b=='Head' and p.z<c.hmax.z-.080 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.008); c.lathe('NeckFall',W,[(r*1.18,-.060),(r*1.30,-.17),(r*1.60,-.262)],sx=.96,sy=1.05,cut=lambda a,z:a<58 or a>302); c.hair('Hair_Beard',BLACK); return c
@rec
def v_le_mace():     # S6: the two stone gate guards of Dinh Huong tomb: crossed collar, wide sleeves, low helmet with a narrow brim
    c=man('v_le_mace'); RB=cloth('5A2A2E'); trousers(c,cloth('CFC4AC'),.018); shoes(c,cloth('26242A'),.016,.14); under_robe(c,cloth('CFC4AC'),.10); wide_robe(c,RB,.15); giao(c,cloth('CFC4AC'),.040); belt(c,cloth('2E2C34'),1.0,.045,.050); fall(c,cloth('2E2C34'),.050,.40); r=hr(c); I='P_metal_5E6068_8_5'
    c.lathe('LowHelm',I,[(r*1.42,-.082),(r*1.38,-.070),(r*1.17,-.056),(r*1.12,-.010),(r*.86,.034),(r*.42,.056),(0,.060)],sx=.92,sy=1.05); c.lathe('HelmBand',BRONZE,[(r*1.19,-.060),(r*1.21,-.046),(r*1.17,-.034)],sx=.92,sy=1.05); c.lathe('Knob',BRONZE,[(.026,.050),(.024,.066),(.010,.076),(0,.077)],seg=12); c.hair('Hair_Beard',BLACK); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_giaochi():     # S8: 'Caupchy' soldier in the Boxer Codex, about 1590: bare chest and feet, white loincloth with loose ends, long loose hair
    c=bare_man('v_giaochi'); W=cloth('E4DECE'); c.shell('Loin',W,lambda p,b:.76<p.z<1.085 and abs(p.x)<.2 and b.startswith(('pelvis','spine','thigh')),.016,warp=lambda p,b:V((p.x,p.y,max(p.z,.80))),thick=.010); wide_belly(c,W,1.005,1.09,.028); c.skirt('LoinFlap',W,1.02,.60,.150,.176,.185,.215,gap=lambda a,t:.50<a<math.pi-.45 or math.pi+.45<a<2*math.pi-.50,seg=36,rows=7,wave=.012); c.hair('Hair_Long',BLACK); c.hair('Hair_SimpleParted',BLACK); return c
# ---- Nguyen lords (Dang Trong)
@rec
def v_nguyen():      # N2, a 17th century Japanese scroll: long open coat over a yellow garment, hair in a knot, no hat, no armour
    c=man('v_nguyen',feet=True); Y=cloth('B8923A'); trousers(c,cloth('B8A98A'),.016); under_robe(c,Y,.13); open_coat(c,cloth('5E7482'),.21,1.1); collar(c,cloth('E0D6C0'),1.445); belt(c,cloth('3A3A40'),1.0,.035,.030); knot(c,BLACK); c.hair('Hair_Beard',BLACK); return c
@rec
def v_ng_musket():   # N12 (whole figure) and N11
    c=man('v_ng_musket'); B_=cloth('26386E'); O='P_lamellar_B8642E_2_4'; RD=cloth('A02A24'); G='P_cloth_C89A40_3_4'; baggy(c,cloth('2B2B66'),.42); leg_wrap(c,cloth('DCD4BE')); shoes(c,LEAD,.014,.13); tunic(c,B_,.56,flare=.05,trim=G); torso_armour(c,O); sleeves_armour(c,O,-.05,.62); yoke(c,'P_leather_5A1C1C_1_4',.066,.27,1.40); panels(c,O,.66,G); c.skirt('RedFall',RD,1.03,.50,.238,.210,.292,.262,gap=lambda a,t:.30<a<2*math.pi-.30)
    disc(c,GOLD,0,1.28,.080); collar(c,G,1.455); belt(c,G,1.0,.045,.066); vamb(c,GOLD,.030,.25,.95); cap(c,B_,cloth('B03A2A'),.050); c.lathe('Plume','P_fur_6A1620_0_1',[(.008,.05),(.034,.08),(.040,.12),(.018,.17),(0,.18)],seg=12); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_ng_officer():  # N13, the old officer in the middle
    c=man('v_ng_officer'); G=cloth('3C7A46'); trousers(c,cloth('2A3040'),.018); shoes(c,'P_leather_26304A_0_4',.022,.34); tunic(c,G,.20,flare=.06,off=.030); c.skirt('RedFront',cloth('A8322A'),1.02,.42,.240,.212,.292,.260,gap=lambda a,t:.24<a<2*math.pi-.24); scarf(c,cloth('E8E2D2')); belt(c,LEA,1.0,.055,.052); belt(c,GOLD,1.015,.020,.066); vamb(c,cloth('C8A050'),.034,.70,.97); cap(c,cloth('24324C'),GOLD,.058); c.hair('Hair_Beard','D8D4CC'); c.hair('Hair_Buzzed','A8A49C'); return c
# ---- Trinh lords (Dang Ngoai)
@rec
def v_trinh_spear(): # N1, a 17th or 18th century scroll painting: plain knee-length coat, pale trousers, black hat
    c=man('v_trinh_spear'); trousers(c,cloth('D8CFBA'),.024); shoes(c,cloth('26242A'),.014,.13); tunic(c,cloth('A03028'),.50,flare=.045); giao(c,cloth('26242A'),.032,.026); belt(c,cloth('26242A'),1.0,.035,.040); flat_hat(c,cloth('1C1B20')); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_trinh_musket():# N11, left figure; below the waist is guessed
    c=man('v_trinh_musket'); RD=cloth('B23A26'); Y='P_cloth_D0A040_1_3'; trousers(c,cloth('3A3A40'),.024); shoes(c,LEAD,.018,.30); tunic(c,cloth('DEDACF'),.60,flare=.03); c.shell('Vest',RD,lambda p,b:1.0<p.z<1.56 and abs(p.x)<.24 and not b.startswith(('neck','Head')) and not(FRONT(c,p) and abs(p.x)<.012+(p.z-1.32)*.22 and p.z>1.32),.040,thick=.012); c.shell('VestArm',Y,lambda p,b:.168<abs(p.x)<.200 and p.z>1.22 and p.z<1.50,.044,thick=.010); c.skirt('VestSkirt',RD,1.05,.50,.226,.196,.284,.250,gap=lambda a,t:t>.2 and min(abs(a-math.pi/2),abs(a-3*math.pi/2))<.10)
    T.hem(c,'VestSkirt',Y,.034); collar(c,cloth('DEDACF'),1.45); wide_belly(c,cloth('44566E'),.99,1.07,.056); vamb(c,'P_cloth_B03A26_1_2',.032,.48,.97); cap(c,cloth('55565E'),cloth('3A3B42'),.040,10); c.hair('Hair_Beard',BLACK); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_trinh_lord():  # N10, Trinh Tac in armour
    c=man('v_trinh_lord'); SC='P_scale_33507E_5_5'; TL=cloth('1E5658'); trousers(c,TL,.018); shoes(c,'P_leather_4A4470_1_4',.024,.32); tunic(c,TL,.17,flare=.07); torso_armour(c,SC,.046); sleeves_armour(c,SC,-.08,.92); panels(c,SC,.50,GOLD,.22,r=(.232,.202,.312,.278)); hip_plates(c,'P_cloth_77739E_2_4',GOLD,.74); yoke(c,'P_leather_7A2A2A_2_4',.066,.17,1.36); pauldrons(c,GOLD,.074); disc(c,STEEL,0,1.31,.062); collar(c,cloth('6A2A2A'),1.45); wide_belly(c,cloth('3C5646'),.985,1.12,.066); vamb(c,SC,.032,.12,.95); vamb(c,GOLD,.044,.84,.97)
    brim_helm(c,'P_metal_5A3A34_6_5',GOLD,'P_fur_A01E22_0_1'); c.hair('Hair_Buzzed',BLACK); c.hair('Hair_Beard',BLACK); return c
# ---- Le
@rec
def v_le_guard():    # N3: the drawing and the old text it quotes (red hat, dark coat, one wide and one narrow sleeve, red edges)
    c=man('v_le_guard'); DK=cloth('2C2F38'); RD=cloth('B4472A'); W=cloth('D8D6CC'); trousers(c,W,.030); shoes(c,'P_leather_1E1C1E_0_4',.024,.40); tunic(c,DK,.50,flare=.08); side=1 if c.h('hand_r').x>0 else -1; hand=abs(c.h('hand_r').x); el=abs(c.h('lowerarm_r').x); ax=c.h('hand_r')
    c.shell('WideSleeve',DK,lambda p,b:b.startswith(('upperarm','lowerarm')) and p.x*side>.22 and abs(p.x)<hand-.03,.034,warp=lambda p,b:V((p.x,ax.y+(p.y-ax.y)*(1+1.5*max(0,(abs(p.x)-.30)/(hand-.30))),ax.z+(p.z-ax.z)*(1+1.9*max(0,(abs(p.x)-.30)/(hand-.30)))-.10*max(0,(abs(p.x)-.30)/(hand-.30)))))
    c.shell('Bracer','P_scale_5A7888_5_5',lambda p,b:b.startswith('lowerarm') and p.x*side<-el-.02 and abs(p.x)<hand-.04,.042,dens=3); c.skirt('Frill',W,1.03,.86,.238,.208,.300,.268,wave=.018,rows=4); g=lambda a,t:min(abs(a-.75),abs(a-(2*math.pi-.75)))>.17; c.skirt('Strips','P_lamellar_B8562E_3_4',1.03,.56,.262,.232,.318,.286,gap=g,dens=4)
    badge(c,'P_cloth_34507A_1_3','P_cloth_C8683A_1_3'); belt(c,cloth('4A5A8A'),1.0,.055,.060); fall(c,W,.085,.52); collar(c,DK,1.44); r=hr(c); c.lathe('RedHat',RD,[(r*1.12,-.080),(r*1.12,-.03),(r*.95,.02),(r*.5,.045),(0,.05)],sx=.90,sy=1.06); c.lathe('HatBand','P_metal_3A3C44_7_5',[(r*1.16,-.088),(r*1.17,-.050)],sx=.90,sy=1.06)
    c.shell('NeckCloth',RD,lambda p,b:(b=='Head' and p.z<c.hmax.z-.085 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.008); c.lathe('NeckFall',RD,[(r*1.18,-.060),(r*1.34,-.17),(r*1.66,-.255)],sx=.96,sy=1.05,cut=lambda a,z:a<58 or a>302)
    for t in(-24,0,24): c.box('Feather','P_fur_8A3A22_0_1',V((c.hc.x+math.sin(math.radians(t))*.075,c.hc.y,c.hmax.z+.045+math.cos(math.radians(t))*.075)),(.020,.006,.13),'Head',rot=M.Rotation(math.radians(t),4,'Y'))
    c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_le_armour():   # N9, painted by Dong Kinh
    c=man('v_le_armour'); SC='P_scale_8E9298_7_5'; O=cloth('B8622C'); BL=cloth('2C4676'); trousers(c,cloth('3A3634'),.022); shoes(c,LEAD,.020,.32); tunic(c,O,.44,flare=.05,trim=BL); torso_armour(c,SC,.048,1.0,1.40); sleeves_armour(c,SC,-.06,.90,.040); panels(c,cloth('B8622C'),.60,BL,.12); yoke(c,'P_leather_B8622C_1_4',.066,.18,1.33); c.shell('YokeEdge',BL,lambda p,b:1.325<p.z<1.352 and abs(p.x)<.185 and not b.startswith('upperarm'),.066,thick=.010); c.shell('ArmEdge',BL,c.limb('upperarm',.80,.96),.058,thick=.010,relax=0); collar(c,BL,1.45); wide_belly(c,BL,.99,1.06,.062); fall(c,BL,.040,.44,-.030); fall(c,BL,.040,.36,.034); vamb(c,O,.034,.20,.95)
    brim_helm(c,'P_metal_6A6E78_8_5',GOLD,'P_fur_C85A22_0_1','P_cloth_9A8A6A_0_1'); c.hair('Hair_Beard',BLACK); return c
@rec
def v_le_commander():# N5: armour after the guardian statue of Nhan Trai pagoda
    c=man('v_le_commander'); O=cloth('BE4A26'); SC='P_scale_35333A_6_5'; trousers(c,cloth('2C2A30'),.020); shoes(c,LEAD,.022,.34); tunic(c,O,.36,flare=.05); torso_armour(c,SC,.046); panels(c,SC,.46,GOLD,.10,r=(.230,.200,.304,.270)); hip_plates(c,'P_leather_5E5A7A_2_5',GOLD,.76); disc(c,GOLD,-.080,1.32,.064); disc(c,GOLD,.080,1.32,.064); wide_belly(c,cloth('5E5A7A'),1.03,1.13,.060); belt(c,'P_leather_7A2020_0_4',1.0,.040,.070); pauldrons(c,'P_metal_35333A_7_5',.060); collar(c,O,1.45); vamb(c,O,.036,.45,.96); vamb(c,GOLD,.046,.86,.96)
    helmet(c,'P_metal_35333A_8_5',GOLD,None,SC,.030); phoenix(c,'P_metal_B8502A_7_5'); c.hair('Hair_Beard',BLACK); return c
# ---- Tran, N4: Am Che's six soldiers
@rec
def v_tran_archer():
    c=man('v_tran_archer',feet=True); PU=cloth('40327A'); TL=cloth('2C7478'); L='P_lamellar_3A3E50_5_4'; baggy(c,cloth('E8E0CA'),.34); c.shell('Cuffs',cloth('5A86B0'),c.limb('calf',.20,.36),.050,thick=.012); tunic(c,TL,.80,flare=.02); c.shell('PurpleHalf',PU,lambda p,b:1.0<p.z<1.56 and abs(p.x)<.30 and b not in('Head','neck_01'),.032); torso_armour(c,L); c.skirt('PurpleSkirt',PU,1.04,.54,.222,.192,.292,.258,wave=.015); panels(c,L,.70,cloth('B03A2A'),.36,r=(.236,.206,.300,.266)); sleeves_armour(c,L,-.08,.42,.046); collar(c,cloth('B03A2A'),1.45); sash(c,cloth('B03A2A'),1.0,False); vamb(c,LEAD,.032,.40,.96); headwrap(c,cloth('1E1C22')); r=hr(c); c.lathe('RedBack',cloth('B03A2A'),[(r*1.14,-.08),(r*1.24,-.15),(r*1.32,-.22)],sx=.92,sy=1.05,cut=lambda a,z:a<75 or a>285); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_tran_shield():
    c=man('v_tran_shield',feet=True); PU=cloth('463A84'); trousers(c,PU,.026); tunic(c,PU,.40,flare=.07,off=.028); giao(c,cloth('E0DACA'),.036); wide_belly(c,cloth('2E7E7E'),1.0,1.055,.050); fall(c,cloth('2E7E7E'),.040,.34,.06); knot(c,BLACK); return c
@rec
def v_tran_polearm():
    c=man('v_tran_polearm',feet=True); BR=cloth('57392E'); trousers(c,cloth('3E2C26'),.016); tunic(c,BR,.17,flare=.07,off=.030); giao(c,cloth('B8A890'),.038); wide_belly(c,cloth('2E7E7E'),1.0,1.05,.050); fall(c,cloth('2E7E7E'),.045,.42,-.05); r=hr(c); c.lathe('TallCap',BR,[(r*1.10,-.080),(r*1.12,-.03),(r*1.10,.03),(r*1.02,.075),(r*.5,.092),(0,.095)],sx=.90,sy=1.05); c.lathe('CapBand',cloth('3A2620'),[(r*1.15,-.086),(r*1.16,-.055)],sx=.90,sy=1.05); c.lathe('RedBack',cloth('B8322A'),[(r*1.13,-.09),(r*1.22,-.16),(r*1.34,-.25)],sx=.92,sy=1.05,cut=lambda a,z:a<80 or a>280); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_tran_oarsman():# N4; tattoos on belly, back and thighs and the bare loincloth: old texts and a Tran jar in S5
    c=Char('v_tran_oarsman','M','Light'); c.setmat(c.body,f'T_Body_M_Light_{SKIN}')
    for e in c.eyes:
        for i,m in enumerate(e.data.materials):
            if 'Hair' in m.name: e.data.materials[i]=c.mat(f'T_Hair1_{BLACK}')
    T='P_tattoo_AD7850_0_3'; c.shell('TattooArm',T,c.limb('upperarm',-.12,.98),.0025,thick=.001,dens=3.4,relax=0); c.shell('TattooLeg',T,c.limb('thigh',.25,.98),.0025,thick=.001,dens=3.4,relax=0); c.shell('TattooBody',T,lambda p,b:1.02<p.z<1.40 and abs(p.x)<.17 and b.startswith('spine'),.0025,thick=.001,dens=3.4,relax=0)
    BR=cloth('6A3A2A'); c.shell('Loin',BR,lambda p,b:.76<p.z<1.085 and abs(p.x)<.2 and b.startswith(('pelvis','spine','thigh')),.016,warp=lambda p,b:V((p.x,p.y,max(p.z,.80))),thick=.010); wide_belly(c,BR,1.005,1.09,.026); c.skirt('LoinFlap',BR,1.02,.66,.150,.176,.165,.205,gap=lambda a,t:.42<a<math.pi-.40 or math.pi+.40<a<2*math.pi-.42,seg=36,rows=6); return c
# ---- Ly and Ly-Tran
@rec
def v_ly_ungchau():  # N8
    c=man('v_ly_ungchau'); OL=cloth('5F6248'); W=cloth('E6DEC8'); SC='P_scale_74787E_6_5'; trousers(c,cloth('3A3A34'),.022); shoes(c,LEAD,.018,.26); tunic(c,OL,.24,flare=.07,off=.028); c.skirt('SideScale',SC,1.03,.52,.226,.196,.290,.258,gap=lambda a,t:min(abs(a-math.pi/2),abs(a-3*math.pi/2))>.55,dens=3); torso_armour(c,'P_metal_2A2E3C_3_5',.044,1.12,1.44); disc(c,GOLD,-.078,1.31,.050); disc(c,GOLD,.078,1.31,.050)
    for k in(-1,1): strip(c,cloth('BCA784'),[(-.13*k,1.42),(.12*k,1.15)],.022,.060+.004*(k>0),'Strap')
    sleeves_armour(c,SC,-.12,.40,.052); c.shell('SleeveTie',W,c.limb('upperarm',.80,.98),.062,thick=.010,relax=0); vamb(c,SC,.036,.18,.92); wide_belly(c,W,.985,1.16,.064); fall(c,W,.090,.62); scarf(c,W); headwrap(c,cloth('7E604A')); r=hr(c); c.lathe('WrapTop',cloth('7E604A'),[(r*1.10,-.03),(r*1.20,.012),(r*1.02,.055),(r*.4,.075),(0,.078)],sx=.88,sy=1.02); c.hair('Hair_Beard',BLACK); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_ly_scale():    # N6 and N7, two modern replicas
    c=man('v_ly_scale'); SC='P_scale_C8C8C0_4_4'; BK='P_leather_1E1C20_1_5'; RD=cloth('641A20'); trousers(c,cloth('26242A'),.022); shoes(c,LEAD,.022,.34); tunic(c,RD,.42,flare=.05); torso_armour(c,SC,.046); panels(c,SC,.56,BK,.14); sleeves_armour(c,SC,.10,.60,.044); yoke(c,BK,.060,.24,1.37); pauldrons(c,BK,.072); c.shell('ShoulderEdge',SC,c.limb('upperarm',.40,.60),.060,dens=3); disc(c,STEEL,-.105,1.40,.016,off=.066); disc(c,STEEL,.105,1.40,.016,off=.066); belt(c,BK,1.0,.055,.066); vamb(c,BK,.034,.20,.95); collar(c,BK,1.45); headband(c,cloth('1A191E')); c.hair('Hair_SimpleParted',BLACK); return c
# ---- Chua Bau
@rec
def v_bau():         # N15, a modern drawing of Vu Van Mat himself: a follower dressed like him is imagined
    c=man('v_bau',bare=True,feet=True); BL='P_leather_2C4468_0_3'; WR=cloth('6A2230'); O=cloth('B0562A'); baggy(c,WR,.47); leg_wrap(c,cloth('D8D4C8')); c.shell('BlueCoat',BL,lambda p,b:1.0<p.z<1.56 and abs(p.x)<.25 and not b.startswith(('neck','lowerarm','Head')) and not(FRONT(c,p) and abs(p.x)<(p.z-1.40)*.4),.030,thick=.012); c.shell('Flaps',BL,c.limb('upperarm',-.20,.34),.040,thick=.012); c.skirt('RedSkirt',WR,1.02,.38,.214,.184,.272,.240,wave=.03,rows=9); c.skirt('CoatSkirt',BL,1.04,.52,.226,.196,.294,.260,gap=lambda a,t:a<.22 or a>2*math.pi-.22,wave=.012)
    for s_ in(-1,1):
        for z in(1.10,1.18,1.26,1.34): c.lathe('Stud',GOLD,[(0,.010),(.008,.006),(.010,0)],bone='spine_03' if z>1.15 else 'spine_02',c=V((s_*.095,chest_y(c,s_*.095,z)-.046,z)),rot=M.Rotation(math.pi/2,4,'X'),seg=10)
    scarf(c,cloth('E0DACC')); belt(c,LEA,1.0,.050,.056); wide_belly(c,O,1.045,1.085,.052); fall(c,O,.060,.40,.09); fall(c,O,.050,.32,-.10); rings(c,GOLD,'lowerarm',.80,.046); rings(c,GOLD,'calf',.93,.052); c.hair('Hair_SimpleParted',BLACK); return c
if __name__=='__main__':
    for n,f in RV.items():
        if ONLY and n not in ONLY: continue
        f().finish(f'{OUT}/{n}.fbx',f'{PRE}/{n}' if PRE else None)
