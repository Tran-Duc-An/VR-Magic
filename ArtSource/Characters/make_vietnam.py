"""Six Vietnamese soldier skins, FIRST PASS (scripted, no hand sculpting). Sources and guesses per outfit: VIETNAM_SOURCES.md
Blender -b --factory-startup -P make_vietnam.py -- <out dir> <preview dir or -> [names]"""
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from make_characters import *
BRONZE='P_metal_B08A48_8_5'; IRONV='P_metal_7A7C82_8_4'; SKIN='E9CBAA'; BLACK='2A2624'
RV={}
def rec(f): RV[f.__name__]=f; return f
def man(name,bare=False,feet=False):
    c=Char(name,'M','Light'); c.setmat(c.body,f'T_Body_M_Light_{SKIN}')
    for e in c.eyes:
        for i,m in enumerate(e.data.materials):
            if 'Hair' in m.name: e.data.materials[i]=c.mat(f'T_Hair1_{BLACK}')
    c.head_only(hands=True,extra=lambda p,b:(bare and b.startswith(('lowerarm','upperarm'))) or (feet and b.startswith(('foot','ball','calf'))))
    c.keep(lambda p,b: b in('Head','neck_01') or p.z<1.36 or abs(p.x)<.07 or abs(p.x)>.3)   # no skin through the collar
    return c
def tunic(c,m,hem=.55,sleeve=None,trim=None,off=.022,flare=.06,slits=True,thigh=.9):
    """ao: body, sleeves to the wrist or to x=sleeve, and skirts slit at both sides"""
    hand=abs(c.h('hand_r').x); end=sleeve or hand-.02
    c.shell('Ao',m,lambda p,b:(1.0<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and .1<abs(p.x)<end,lambda p,b:off+(.012*max(0,(abs(p.x)-.45)/.25) if b.startswith('lowerarm') else 0))
    side=lambda a,t:slits and t>.18 and (abs(a-math.pi/2)<.10 or abs(a-3*math.pi/2)<.10)
    c.skirt('AoSkirt',m,1.04,hem,.198,.170,.235+flare,.205+flare,gap=side,thigh=thigh,wave=.012,rows=9)
    if trim: c.skirt('AoHem',trim,hem+.035,hem-.008,.232+flare,.202+flare,.238+flare,.208+flare,gap=lambda a,t:side(a,1),thigh=thigh,top=1.04,rows=1)
def sash(c,m,z=1.0,tail=True):
    belt(c,m,z,.055,.052)
    if tail:
        for x,l in((-.035,.34),(.03,.27)): c.box('SashTail',m,V((x,c.h('pelvis').y-.205,z-l/2+.02)),(.045,.012,l),'pelvis',rot=M.Rotation(math.radians(-7),4,'X'))
def collar(c,m,z=1.44): c.shell('Collar',m,lambda p,b:z-.02<p.z<z+.10 and abs(p.x)<.115 and b in('neck_01','spine_03','clavicle_l','clavicle_r'),.026)
def leg_wrap(c,m): c.shell('LegWrap',m,c.limb('calf',.12,.97),.012); 
def hr(c): return (c.hmax.y-c.hmin.y)/2
def headwrap(c,m,n=3):
    r=hr(c); c.lathe('Wrap',m,[(r*1.02,-.085),(r*1.16,-.075),(r*1.19,-.05),(r*1.13,-.028),(r*.86,.012),(r*.4,.03),(0,.034)],sx=.86,sy=1.03); c.lathe('WrapBand',m,[(r*1.13,-.072),(r*1.23,-.055),(r*1.12,-.036)],sx=.88,sy=1.03,rot=M.Rotation(math.radians(8),4,'X'))
def helmet(c,m,trim,plume=None,guard=None,point=.0):
    r=hr(c); c.lathe('Mu',m,[(r*1.15,-.085),(r*1.15,-.05),(r*1.02,.01),(r*.68,.052+point*.3),(r*.22,.078+point),(0,.09+point)],sx=.88,sy=1.05); c.lathe('MuBand',trim,[(r*1.19,-.090),(r*1.20,-.060)],sx=.88,sy=1.05); c.box('MuRidge',trim,V((c.hc.x,c.hc.y,c.hmax.z+.035+point*.4)),(.014,r*1.9,.018),'Head'); c.box('MuBrow',trim,V((c.hc.x,c.hmin.y-.020,c.hmax.z-.062)),(.05,.012,.05),'Head',rot=M.Rotation(math.pi/4,4,'Y'))
    if plume: c.lathe('Plume',plume,[(.008,.07+point),(.030,.105+point),(.034,.15+point),(.016,.19+point),(0,.20+point)],seg=12)
    if guard: c.shell('NeckGuard',guard,lambda p,b:(b=='Head' and p.z<c.hmax.z-.085 and p.y>c.hc.y-.035) or (b=='neck_01' and p.y>c.hc.y-.02),.030,thick=.008,dens=4); c.lathe('NeckFlare',guard,[(r*1.18,-.10),(r*1.28,-.17),(r*1.50,-.235)],sx=.92,sy=1.05,cut=lambda a,z:a<62 or a>298,dens=4)
def disc(c,m,x,z,r,y=-.0):
    fy=min((s_.y for s_ in(v.co for v in c.src.data.vertices) if abs(s_.x-x)<.03 and abs(s_.z-z)<.03),default=-.12); c.lathe('Disc',m,[(0,.026),(r*.22,.026),(r*.30,.014),(r*.82,.012),(r,.004),(r*1.02,-.012)],bone='spine_03',c=V((x,fy-.050,z)),rot=M.Rotation(math.pi/2,4,'X'),seg=24)
@rec
def v_ly():
    c=man('v_ly'); G=cloth('24443C'); L='P_lamellar_7A5234_3_4'; RT=cloth('8A1E1E')
    trousers(c,cloth('CDBB98'),.02); tunic(c,G,.50,flare=.05); shoes(c,LEAD,.016,.16); c.shell('GiapThan',L,lambda p,b:1.0<p.z<1.44 and abs(p.x)<.185 and not b.startswith(('upperarm','neck')),.044,dens=3.2,thick=.01); c.skirt('GiapVay',L,1.05,.60,.228,.198,.29,.258,gap=lambda a,t:a<.10 or a>6.18 or (t>.15 and abs(a-math.pi)<.08),dens=3.2,thigh=.9,thick=.012); c.skirt('VienGiap',RT,.625,.585,.291,.259,.295,.263,gap=lambda a,t:a<.10 or a>6.18,thigh=.9,top=1.05,rows=1)
    disc(c,BRONZE,-.072,1.315,.062); disc(c,BRONZE,.072,1.315,.062); disc(c,BRONZE,0,1.09,.048); collar(c,RT,1.43); pauldrons(c,BRONZE,.060); c.shell('VaiVien',RT,c.limb('upperarm',.36,.46),.060,thick=.012); sash(c,LEA,1.0,False); vamb(c,RT,.030,.40,.96); greaves(c,BRONZE,.026); helmet(c,BRONZE,GOLD,'P_fur_9A1C1C_0_1',RT); c.hair('Hair_Beard',BLACK); return c
@rec
def v_tran():
    c=man('v_tran'); I=cloth('23304E'); trousers(c,cloth('3A3226'),.02); tunic(c,I,.56,flare=.04); shoes(c,LEAD,.016,.20); c.shell('GiapThan','P_lamellar_8A8C92_7_4',lambda p,b:1.0<p.z<1.45 and abs(p.x)<.185 and not b.startswith(('upperarm','neck')),.042,dens=3,thick=.01); c.skirt('NguLan','P_scale_84868E_7_5',1.05,.64,.226,.196,.285,.252,gap=lambda a,t:t>.12 and (abs(a-math.pi/2)<.12 or abs(a-3*math.pi/2)<.12),dens=2.6,thick=.012); c.shell('TayGiap','P_scale_84868E_7_5',c.limb('upperarm',-.10,.80),.034,dens=2.6)
    collar(c,cloth('6A1C1C'),1.43); disc(c,IRONV,0,1.30,.070); sash(c,cloth('6A1C1C')); vamb(c,LEA,.028,.30,.95); greaves(c,LEA,.022); helmet(c,IRONV,BRONZE,None,'P_scale_84868E_7_5',.045); return c
@rec
def v_letrunghung():
    c=man('v_letrunghung'); trousers(c,cloth('34343A'),.03); tunic(c,cloth('4E3A78'),.60,flare=.0); c.shell('AoGiap',cloth('A8283A'),lambda p,b:1.0<p.z<1.47 and abs(p.x)<.185 and not b.startswith(('upperarm','neck')),.036,thick=.012); c.skirt('AoGiapVay',cloth('A8283A'),1.05,.50,.216,.186,.292,.262,gap=lambda a,t:t>.35 and (abs(a-math.pi/2)<.10 or abs(a-3*math.pi/2)<.10),wave=.012); collar(c,cloth('E0D6BC'),1.45); sash(c,cloth('D0A860')); leg_wrap(c,cloth('A09E98')); shoes(c,LEAD,.014,.13); headwrap(c,cloth('1E1C22')); c.hair('Hair_Buzzed',BLACK); return c
@rec
def v_trinh():
    c=man('v_trinh'); G=cloth('49592E'); Y='P_cloth_C8963C_1_3'; trousers(c,cloth('9A3428'),.02); tunic(c,G,.44,trim=Y,flare=.07); c.shell('AoNgan',G,c.torso(1.0,1.47,.34),.040,thick=.01); c.shell('VienTay',Y,lambda p,b:b.startswith('upperarm') and .315<abs(p.x)<.355,.044,thick=.012); c.skirt('LopNgoai',G,1.05,.72,.222,.192,.285,.252,gap=lambda a,t:t>.2 and (abs(a-math.pi/2)<.12 or abs(a-3*math.pi/2)<.12)); c.skirt('VienNgoai',Y,.745,.71,.283,.250,.288,.255,top=1.05,rows=1,gap=lambda a,t:abs(a-math.pi/2)<.12 or abs(a-3*math.pi/2)<.12)
    disc(c,GOLD,0,1.27,.085); collar(c,Y,1.44); sash(c,'P_leather_5A2A1A_0_3',1.0,False); vamb(c,Y,.036,.72,.96); shoes(c,'P_leather_9A5A20_0_3',.026,.36)
    helmet(c,'P_metal_B8702C_6_4',GOLD,None,cloth('B4402C'),.035); c.hair('Hair_Beard',BLACK); return c
@rec
def v_nguyen():
    c=man('v_nguyen',feet=True); r=hr(c); trousers(c,cloth('26262C'),.03); c.shell('GauQuan',cloth('26262C'),c.limb('calf',.20,.34),.050,thick=.012); tunic(c,cloth('9C2620'),.62,trim=cloth('D8B060'),flare=.03); c.shell('AoCheo',cloth('2A3A5C'),lambda p,b:1.0<p.z<1.46 and abs(p.x)<.18 and not b.startswith(('upperarm','neck')),.034,thick=.01); collar(c,cloth('D8B060'),1.44); sash(c,cloth('2A3A5C')); vamb(c,cloth('26262C'),.030,.55,.97); c.hair('Hair_Buzzed',BLACK)
    c.lathe('NonDau','P_wicker_9C6A34_1_5',[(r*2.05,-.085),(r*1.62,-.045),(r*1.0,.020),(r*.42,.075),(0,.105)],seg=32,dens=5); c.lathe('NonVien',GOLD,[(r*2.09,-.092),(r*2.06,-.078)],seg=32); c.lathe('NonChop',GOLD,[(r*.34,.080),(r*.16,.112),(.010,.150),(0,.155)],seg=16); c.lathe('NguNon','P_fur_B02020_0_1',[(.012,.135),(.034,.115),(.040,.085),(.030,.075)],seg=12)
    for s_ in(-1,1): c.box('QuaiNon',LEAD,V((c.hc.x+s_*r*.86,c.hc.y-.01,c.hc.z-.015)),(.006,.010,.20),'Head')
    return c
@rec
def v_bau():
    c=man('v_bau',feet=False); I=cloth('1E2A44'); trousers(c,cloth('1A2236'),.04); tunic(c,I,.66,flare=.02,trim=cloth('9A3A34')); c.shell('GiapDa','P_lamellar_4E3420_0_4',lambda p,b:1.0<p.z<1.45 and abs(p.x)<.182 and not b.startswith(('upperarm','neck')),.040,dens=2.4,thick=.012); c.skirt('GiapDaVay','P_lamellar_4E3420_0_4',1.05,.76,.224,.194,.268,.236,gap=lambda a,t:t>.1 and int(a/(math.pi/4)+.5)%1==0 and abs((a+math.pi/8)%(math.pi/4)-math.pi/8)<.05,dens=2.4); c.shell('VaiDa','P_leather_4A3018_0_4',c.limb('upperarm',-.10,.34),.042,thick=.012); collar(c,cloth('9A3A34'),1.44); sash(c,cloth('9A3A34')); leg_wrap(c,cloth('2A3654')); shoes(c,LEA,.012,.11); vamb(c,LEA,.028,.35,.95); headwrap(c,cloth('1C2438')); c.hair('Hair_Beard',BLACK); return c
if __name__=='__main__':
    for n,f in RV.items():
        if ONLY and n not in ONLY: continue
        f().finish(f'{OUT}/{n}.fbx',f'{PRE}/{n}' if PRE else None)
