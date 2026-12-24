"""Heroes, enemies, bosses, shopkeeper. Blender -b --factory-startup -P make_characters.py -- <out dir> <preview dir or -> [names]"""
import sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from charlib import *
a=sys.argv[sys.argv.index('--')+1:]; OUT,PRE,ONLY=a[0],(None if a[1]=='-' else a[1]),a[2:]
STEEL='P_metal_B8BCC4_8_6'; IRON='P_metal_6E7078_8_5'; DARK='P_metal_3A3C44_8_5'; GOLD='P_metal_C89A40_9_6'; MAIL='P_mail_9A9CA4_7_5'; LEA='P_leather_5A3A22_0_3'; LEAD='P_leather_2E2018_0_3'
def cloth(h): return f'P_cloth_{h}_0_1'
def gambeson(c,m,lo=.86,sleeve=.52): return c.shell('Gambeson',m,c.torso(lo,1.50,sleeve),.018)
def cuirass(c,m,off=.036,lo=1.02): return c.shell('Cuirass',m,lambda p,b:lo<p.z<1.44+.05*(abs(p.x)/.2) and abs(p.x)<.175 and not b.startswith(('upperarm','neck')),lambda p,b:off+.012*max(0,1-abs(p.x)/.12)*(p.y<c.h('spine_02').y),thick=.008)
def pauldrons(c,m,off=.045): return c.shell('Pauldrons',m,c.limb('upperarm',-.12,.42),lambda p,b:off,thick=.008)
def vamb(c,m,off=.018,a=.12,b=.92): return c.shell('Vambraces',m,c.limb('lowerarm',a,b),off)
def greaves(c,m,off=.024,a=.05,b=.92): return c.shell('Greaves',m,c.limb('calf',a,b),off)
def cuisses(c,m,off=.022): return c.shell('Cuisses',m,c.limb('thigh',.18,.92),off)
def trousers(c,m,off=.014): return c.shell('Trousers',m,lambda p,b:p.z<1.02 and p.z>.10 and b.startswith(('thigh','calf','pelvis','spine_01')),off)
def shoes(c,m,off=.012,top=.30): return c.shell('Shoes',m,lambda p,b:p.z<top and b.startswith(('foot','ball','calf')),lambda p,b:off+(.016 if b.startswith('ball') else 0),relax=14)
def gloves(c,m,off=.006): return c.shell('Gloves',m,lambda p,b:b.startswith(('hand','index','middle','ring','pinky','thumb')),off,thick=.002)
def belt(c,m,z=1.0,h=.05,off=.045): return c.shell('Belt',m,lambda p,b:z<p.z<z+h+.02 and abs(p.x)<.2 and b.startswith(('pelvis','spine')),off,thick=.01)
def robe(c,m,trim=None,flare=.10,hem=.10):
    hand=abs(c.h('hand_r').x); el=abs(c.h('lowerarm_r').x)
    def warp(p,b):
        t=max(0,(abs(p.x)-el)/(hand-el)); ax=c.h('hand_r'); return V((p.x,ax.y+(p.y-ax.y)*(1+t*1.0),ax.z+(p.z-ax.z)*(1+t*1.0)-t*flare*.6))
    c.shell('Robe',m,lambda p,b:(.95<p.z<1.50 and abs(p.x)<.19) or b.startswith(('clavicle','upperarm','lowerarm')) and p.z>1.2 and abs(p.x)<hand-.01,.026,warp=lambda p,b:warp(p,b) if b.startswith(('lowerarm','hand')) else p)
    c.skirt('RobeSkirt',m,1.03,hem,.205,.178,.34,.30,wave=.03,rows=12,thigh=.85); 
    if trim: belt(c,trim,.985,.06,.05); c.skirt('RobeHem',trim,hem+.05,hem-.01,.336,.296,.345,.305,wave=.03,rows=1,thigh=.85,top=1.03)
def hood(c,m,off=.03): c.under_hood(); return c.shell('Hood',m,lambda p,b:(b=='Head' and (p.y>c.hc.y-.045 or p.z>c.hmax.z-.05)) or (b=='neck_01' and p.y>c.hc.y-.02) ,off,warp=lambda p,b:p+V((0,-.012 if p.z>c.hc.z else 0,.01)))
def kettle(c,m): r=max(c.hmax.x-c.hmin.x,c.hmax.y-c.hmin.y)/2; return c.lathe('Kettle',m,[(r*1.75,-.085),(r*1.62,-.075),(r*1.14,-.055),(r*1.12,-.02),(r*.98,.02),(r*.6,.045),(0,.055)],sx=.94,sy=1.06)
def nasal(c,m,g=GOLD): r=(c.hmax.y-c.hmin.y)/2; c.lathe('Nasal',m,[(r*1.12,-.09),(r*1.12,-.03),(r*.92,.02),(r*.5,.055),(0,.075)],sx=.88,sy=1.05); c.lathe('NasalBand',g,[(r*1.15,-.092),(r*1.15,-.068)],sx=.88,sy=1.05); c.box('NasalBar',g,V((c.hc.x,c.hmin.y-.012,c.hmax.z-.115)),(.018,.012,.075),'Head')
def greathelm(c,m,trim=GOLD,crest=False):
    r=(c.hmax.y-c.hmin.y)/2; z=c.hmax.z; H=c.hmax.z-c.hmin.z; dark='P_plain_08080A_0_1'
    c.lathe('Helm',m,[(r*.98,-H-.02),(r*1.16,-H*.55),(r*1.18,-H*.46)],sx=.90,sy=1.08); c.lathe('HelmSlit',dark,[(r*1.12,-H*.47),(r*1.12,-H*.38)],sx=.90,sy=1.08); c.lathe('HelmTop',m,[(r*1.18,-H*.39),(r*1.16,-.02),(r*.9,.025),(r*.4,.045),(0,.05)],sx=.90,sy=1.08)
    c.box('HelmBar',trim,V((c.hc.x,c.hc.y-r*1.29,z-H*.56)),(.022,.012,H*.95),'Head'); c.lathe('HelmBand',trim,[(r*1.20,-H*.39),(r*1.20,-H*.33)],sx=.90,sy=1.08)
    if crest: c.box('Crest','P_fur_8E1E1E_0_1',V((c.hc.x,c.hc.y+.02,z+.085)),(.03,.26,.10),'Head',bev=.014)
def ranger(c,sex,tex,tint,hoodon=True,skip=()):
    nz=c.h('neck_01').z; c.keep(lambda p,b:b=='Head' or p.z>nz+.012 or (abs(p.x)<.06 and p.y<c.hc.y))   # the outfit covers the nape and shoulders
    p={'M':['Male_Ranger_Body','Male_Ranger_Body_Belts','Male_Ranger_Arms','Male_Ranger_Arms_Bracer','Male_Ranger_Legs','Male_Ranger_Feet_Boots','Male_Ranger_Feet_KneePads','Male_Ranger_Acc_Pauldron'],'F':['Female_Ranger_Body','Female_Ranger_Body_Belts','Female_Ranger_Arms','Female_Ranger_Arms_Bracer','Female_Ranger_Legs','Female_Ranger_Feet_Boots','Female_Ranger_Feet_Kneepads','Female_Ranger_Acc_Pauldrons']}[sex]
    if hoodon: c.keep(lambda p,b:p.y<c.hc.y+.015 or (b=='Head' and p.z>c.hc.z))   # nor the nape under a hood
    for n in p:
        if not any(k in n for k in skip): c.part(n,f'T_{tex}_{tint}')
    if hoodon: c.under_hood(); c.part(('Male' if sex=='M' else 'Female')+'_Ranger_Head_Hood',f'T_{tex}_{tint}')
def peasant(c,sex,tex,tint,skip=()):
    for k in('Body','Arms','Legs','Feet'):
        if k not in skip: c.part(('Male' if sex=='M' else 'Female')+'_Peasant_'+k,f'T_{tex}_{tint}')
def mask(c,m): return c.shell('Mask',m,lambda p,b:b in('Head','neck_01') and c.hmin.z-.06<p.z<c.hc.z-.022,.008)
R={}
def rec(f): R[f.__name__]=f; return f
@rec
def h_knight():
    c=Char('h_knight'); c.head_only(); trousers(c,cloth('2C3448')); gambeson(c,cloth('27407A')); gloves(c,LEAD); shoes(c,DARK,.016); cuirass(c,STEEL); c.skirt('MailSkirt',MAIL,1.04,.72,.20,.17,.24,.21,dens=3); c.skirt('Tabard',cloth('1F3C86'),1.03,.60,.215,.185,.258,.228,gap=lambda a,t:.42<a<2.72 or 3.56<a<5.86); belt(c,LEA)
    pauldrons(c,STEEL); vamb(c,STEEL); greaves(c,STEEL); cuisses(c,MAIL); greathelm(c,STEEL); return c
@rec
def h_barbarian():
    c=Char('h_barbarian',skin='Light'); c.keep(lambda p,b:p.z>.92); trousers(c,'P_leather_5E4630_0_2',.018); shoes(c,'P_fur_6B5138_0_1',.03,.42); c.skirt('FurKilt','P_fur_7A5C3E_0_1',1.05,.66,.195,.165,.25,.22,dens=3,gap=lambda a,t:t>.55 and int(a*6)%3==0); belt(c,LEA,1.0,.08,.055)
    c.shell('FurMantle','P_fur_8A7358_0_1',lambda p,b:p.z>1.33 and abs(p.x)<.27 and b!='Head' and not(b=='neck_01' and p.z>1.52),.055,dens=3,thick=.02); vamb(c,LEA,.014); c.box('Strap',LEA,V((0,c.h('spine_03').y-.155,1.22)),(.05,.012,.44),'spine_03',rot=M.Rotation(math.radians(38),4,'Y')); c.hair('Hair_Beard','B5793C'); c.hair('Hair_SimpleParted','B5793C'); return c
@rec
def h_mage():
    c=Char('h_mage','M','Light'); c.head_only(hands=True); shoes(c,LEAD); trousers(c,cloth('2A2036')); robe(c,cloth('4C2C7C'),'P_cloth_C89A40_3_4'); c.shell('Mantle',cloth('35205A'),lambda p,b:p.z>1.34 and abs(p.x)<.25 and b!='Head' and not(b=='neck_01' and p.z>1.54),.05); c.hair('Hair_Beard','D8D4CC'); c.hair('Hair_SimpleParted','D8D4CC'); r=(c.hmax.y-c.hmin.y)/2
    c.lathe('Cap',cloth('4C2C7C'),[(r*1.14,-.075),(r*1.12,-.03),(r*.98,.03),(r*.6,.10),(0,.15)],sx=.86,sy=1.02); c.lathe('CapBand','P_cloth_C89A40_3_4',[(r*1.17,-.078),(r*1.17,-.045)],sx=.86,sy=1.02); return c
@rec
def h_ranger():
    c=Char('h_ranger'); c.head_only(); ranger(c,'M','Ranger1','C8D8B8'); return c
@rec
def h_rogue():
    c=Char('h_rogue','F','Light'); c.head_only(); ranger(c,'F','Ranger3','9A9AA8',False); c.hair('Hair_Buns','6A3A2A'); mask(c,cloth('5E1F28')); return c
@rec
def e_bonelet():
    c=Char('e_bonelet',skin='Dark'); c.head_only(hands=True,extra=lambda p,b:b.startswith('lowerarm')); peasant(c,'M','Peasant2','B8A890'); c.hair('Hair_Buzzed','4A3A2E'); r=(c.hmax.y-c.hmin.y)/2; c.lathe('Coif',cloth('9A8A6C'),[(r*1.10,-.09),(r*1.12,-.03),(r*.9,.02),(r*.5,.035),(0,.04)],sx=.86,sy=1.02); return c
@rec
def e_rattle_guard():
    c=Char('e_rattle_guard'); c.head_only(); trousers(c,cloth('3E3A34')); gambeson(c,cloth('7A2E26')); gloves(c,LEA); shoes(c,LEAD,.016); c.shell('Mail',MAIL,c.torso(1.0,1.46,.36),.028,dens=3); c.skirt('MailSkirt',MAIL,1.04,.66,.195,.165,.25,.22,dens=3); belt(c,LEA); vamb(c,LEA); greaves(c,IRON); c.shell('Coif',MAIL,lambda p,b:b in('Head','neck_01') and (p.y>c.hc.y-.055 or p.z<c.hmin.z+.02 or p.z>c.hmax.z-.05),.012,dens=3); kettle(c,IRON); return c
@rec
def e_sneak_bones():
    c=Char('e_sneak_bones','F','Dark'); c.head_only(); ranger(c,'F','Ranger2','6E6460'); mask(c,cloth('241C20')); return c
@rec
def e_bone_archer():
    c=Char('e_bone_archer'); c.head_only(); ranger(c,'M','Ranger2','A89878',False,('Pauldron',)); c.hair('Hair_SimpleParted','3A2A20'); nasal(c,IRON,IRON); return c
@rec
def e_hex_skull():
    c=Char('e_hex_skull',skin='Dark'); c.head_only(hands=True); shoes(c,LEAD); trousers(c,cloth('1C1820')); robe(c,cloth('2E2438'),cloth('6A3C84')); hood(c,cloth('241C2E'),.034); c.shell('BoneMask','P_plain_CFC4A6_0_4',lambda p,b:b=='Head' and p.y<c.hc.y-.045 and p.z<c.hmax.z-.045 and p.z>c.hmin.z+.02 and not(abs(p.z-c.hc.z-.004)<.013 and .015<abs(p.x)<.05),.012); return c
@rec
def e_barrel_mimic():
    c=Char('e_barrel_mimic',skin='Light'); c.head_only(hands=True,extra=lambda p,b:b.startswith('lowerarm')); peasant(c,'M','Peasant3','A08870'); c.hair('Hair_Buzzed','2A2220'); mask(c,cloth('8A3A20')); y=c.h('spine_02').y+.30
    P=[(0,-.30),(.17,-.30),(.215,-.12),(.22,0),(.215,.12),(.17,.30),(0,.30)]; k=dict(bone='spine_03',c=V((0,y,1.24))); c.lathe('Keg','P_wood_8A5A32_0_2',P,**k)
    for z in(-.2,.2): c.lathe('Hoop',IRON,[(.205,z-.018),(.208,z+.018)],**k)
    c.lathe('Fuse','P_plain_FF7A20_0_1',[(0,.30),(.012,.30),(.012,.38),(0,.38)],**k); 
    for x in(-.11,.11): c.box('Strap',LEA,V((x,c.h('spine_03').y-.02,1.45)),(.04,.34,.014),'spine_03')
    return c
@rec
def e_bone_brute():
    c=Char('e_bone_brute',skin='Light'); c.keep(lambda p,b:p.z>.92); trousers(c,cloth('2E2A28'),.02); shoes(c,LEAD,.02,.42); c.shell('ExecHood',cloth('1A1618'),lambda p,b:(b in('Head','neck_01') or p.z>1.44 and abs(p.x)<.2) and not(b=='Head' and p.y<c.hc.y-.04 and abs(p.z-c.hc.z-.004)<.012 and .012<abs(p.x)<.055),.016); c.shell('Apron',LEA,lambda p,b:.98<p.z<1.34 and p.y<c.h('spine_02').y+.01 and abs(p.x)<.17,.03,thick=.01); c.skirt('ApronSkirt',LEA,1.0,.55,.20,.17,.26,.24,gap=lambda a,t:.85<a<5.43); belt(c,LEAD,1.0,.08,.055); vamb(c,IRON,.02); return c
@rec
def b_rattlebones():
    c=Char('b_rattlebones'); c.head_only(); trousers(c,cloth('1E1C22')); gambeson(c,cloth('2A1414')); gloves(c,DARK,.01); shoes(c,DARK,.02); cuirass(c,DARK,.04); c.shell('Fauld',DARK,lambda p,b:.94<p.z<1.08 and abs(p.x)<.2 and b.startswith(('pelvis','spine')),.05,thick=.01); c.skirt('Tassets',DARK,1.0,.70,.20,.17,.265,.235,gap=lambda a,t:int(a/(math.pi/6)+.5)%2==0 and t>.25,rows=6); c.skirt('Tabard',cloth('6A1218'),1.0,.42,.19,.16,.26,.23,gap=lambda a,t:.40<a<5.88)
    belt(c,GOLD,1.0,.035,.06); pauldrons(c,DARK,.062); c.shell('PauldronTrim',GOLD,c.limb('upperarm',.34,.44),.068,thick=.01); vamb(c,DARK,.026); greaves(c,DARK,.03); cuisses(c,DARK,.028); greathelm(c,DARK,GOLD,True); c.cape('Cape',cloth('6A1218')); return c
@rec
def b_hexley():
    c=Char('b_hexley',skin='Light'); c.head_only(hands=True); shoes(c,LEAD); trousers(c,cloth('141218')); robe(c,cloth('1C1826'),'P_cloth_C89A40_3_4'); c.shell('Mantle','P_cloth_7A1A3A_0_2',lambda p,b:p.z>1.30 and abs(p.x)<.27 and b!='Head' and not(b=='neck_01' and p.z>1.54),.055); c.skirt('Stole','P_cloth_7A1A3A_0_2',1.06,.35,.205,.175,.30,.26,gap=lambda a,t:.42<a<5.86 or a<.14 or a>6.14); c.hair('Hair_Beard','C8C8C8'); r=(c.hmax.y-c.hmin.y)/2
    c.lathe('Mitre',cloth('1C1826'),[(r*1.13,-.07),(r*1.22,.05),(r*1.24,.15),(r*1.0,.17),(0,.16)],sx=.86,sy=1.02); 
    for z in(-.07,.13): c.lathe('MitreBand',GOLD,[(r*(1.16+.5*(z+.07)),z),(r*(1.17+.5*(z+.07)),z+.025)],sx=.86,sy=1.02)
    c.lathe('Chain',GOLD,[(.155,0),(.165,.012),(.155,.024)],bone='spine_03',c=V((0,c.h('spine_03').y-.02,1.40)),sy=.95,rot=M.Rotation(math.radians(24),4,'X')); return c
@rec
def n_shopkeeper():
    c=Char('n_shopkeeper',skin='Light'); c.head_only(hands=True,extra=lambda p,b:b.startswith('lowerarm')); peasant(c,'M','Peasant1','D8C8B0'); hood(c,cloth('5A4A34'),.03); c.shell('Cowl',cloth('5A4A34'),lambda p,b:p.z>1.36 and abs(p.x)<.23 and b!='Head' and not(b=='neck_01' and p.z>1.54),.045); c.shell('Apron',LEA,lambda p,b:.98<p.z<1.34 and p.y<c.h('spine_02').y+.01 and abs(p.x)<.16,.034); c.skirt('ApronSkirt',LEA,1.0,.62,.20,.17,.25,.23,gap=lambda a,t:.9<a<5.38); c.hair('Hair_Beard','6A5238'); return c
if __name__=='__main__':
    for n,f in R.items():
        if ONLY and n not in ONLY: continue
        f().finish(f'{OUT}/{n}.fbx',f'{PRE}/{n}' if PRE else None)
