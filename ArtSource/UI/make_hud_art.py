"""Draws the HUD parts the CC0 UI kit has no art for: the heraldic crest and the worn-edged bars.
Original art, drawn from scratch (layout idea: round crest left, two stacked bars). Run from the project root:
  python3 ArtSource/UI/make_hud_art.py"""
import numpy as np, math
from PIL import Image, ImageDraw, ImageFilter
OUT='Assets/LHAN/Resources/LHAN/UI/'
rng=np.random.default_rng(7)
def noise(h,w,cell):
    g=rng.random((h//cell+3,w//cell+3)); im=Image.fromarray((g*255).astype('uint8')).resize((w+cell*2,h+cell*2),Image.BICUBIC)
    return np.asarray(im)[cell:cell+h,cell:cell+w]/255.
def grunge(h,w): return .5*noise(h,w,3)+.3*noise(h,w,9)+.2*noise(h,w,27)
def bar(name,rgb,w=640,h=48,point=22):
    S=4; m=Image.new('L',(w*S,h*S),0); d=ImageDraw.Draw(m); p=point*S; W,H=w*S,h*S
    d.polygon([(0,0),(W-p,0),(W-1,H//2 if name!='bar_worn_stamina' else 0),(W-p,H-1),(0,H-1)],fill=255)
    a=np.asarray(m.resize((w,h),Image.LANCZOS))/255.
    y=np.linspace(0,1,h)[:,None]; x=np.linspace(0,1,w)[None,:]
    shade=(1.12-.34*y)*(1+.10*(grunge(h,w)-.5)*2)
    col=np.clip(np.array(rgb)[None,None]*shade[...,None],0,255)
    g=grunge(h,w); edge=np.minimum(y,1-y)*h
    a*=np.where((g<.36)&(edge<4.5),.12,1)                  # chipped top and bottom edges
    spots=(noise(h,w,4)>.955)|((noise(h,w,6)>.84)&(x<.22))  # dark flakes, denser near the crest
    col=np.where(spots[...,None],col*.22,col)
    Image.fromarray(np.dstack([col,a*255]).astype('uint8')).save(OUT+name+'.png')
bar('bar_worn_health',(112,176,62)); bar('bar_worn_stamina',(205,176,74)); bar('bar_worn_energy',(70,120,190)); bar('bar_worn_back',(30,27,30))
bar('bar_worn_boss',(176,42,40))

def crest(name,field,charge):
    S=1024; im=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(im); c=S//2
    d.ellipse((30,30,S-30,S-30),fill=(22,20,23,255)); d.ellipse((58,58,S-58,S-58),fill=(84,80,82,255)); d.ellipse((78,78,S-78,S-78),fill=(34,31,34,255))
    d.ellipse((100,100,S-100,S-100),fill=field+(255,))
    W=(226,226,220,255)
    ch=Image.new('RGBA',(S,S),(0,0,0,0)); e=ImageDraw.Draw(ch)
    def sword(dr):
        dr.polygon([(c,190),(c+34,250),(c+30,640),(c-30,640),(c-34,250)],fill=W); dr.rounded_rectangle((c-130,636,c+130,676),18,fill=W)
        dr.rectangle((c-20,676,c+20,790),fill=W); dr.ellipse((c-40,780,c+40,860),fill=W)
    def rot(fn,a,s=1.):
        t=Image.new('RGBA',(S,S),(0,0,0,0)); fn(ImageDraw.Draw(t)); return t.rotate(a,Image.BICUBIC,center=(c,c))
    def axe(dr):
        dr.rectangle((c-18,230,c+18,850),fill=W); dr.polygon([(c+18,300),(c+190,220),(c+230,360),(c+190,500),(c+18,420)],fill=W); dr.polygon([(c-18,300),(c-190,220),(c-230,360),(c-190,500),(c-18,420)],fill=W)
    if charge=='knight': # crank wheel over a sword
        ch.alpha_composite(rot(sword,0)); e=ImageDraw.Draw(ch)
        for k in range(12):
            a=k*math.pi/6; x,y=c+math.cos(a)*205,c-30+math.sin(a)*205; e.ellipse((x-30,y-30,x+30,y+30),fill=W)
        e.ellipse((c-205,c-235,c+205,c+175),outline=W,width=46)
    elif charge=='barbarian': ch.alpha_composite(rot(axe,0))
    elif charge=='mage': # eight-rayed star
        for k in range(8):
            a=k*math.pi/4; r=330 if k%2==0 else 230; q=.16
            e.polygon([(c+math.cos(a)*r,c+math.sin(a)*r),(c+math.cos(a+q*2)*90,c+math.sin(a+q*2)*90),(c,c),(c+math.cos(a-q*2)*90,c+math.sin(a-q*2)*90)],fill=W)
        e.ellipse((c-62,c-62,c+62,c+62),fill=field+(255,)); e.ellipse((c-40,c-40,c+40,c+40),fill=W)
    elif charge=='ranger': # bow and arrow
        e.arc((c-330,c-300,c+170,c+300),-72,72,fill=W,width=44); e.line((c+0,c-290,c+0,c+290),fill=W,width=10)
        e.line((c-250,c,c+280,c),fill=W,width=24); e.polygon([(c+340,c),(c+240,c-52),(c+240,c+52)],fill=W); e.polygon([(c-300,c-50),(c-190,c),(c-300,c+50),(c-260,c)],fill=W)
    elif charge=='rogue': ch.alpha_composite(rot(sword,42)); ch.alpha_composite(rot(sword,-42))
    a=np.asarray(ch).astype(float); g=noise(S,S,14)*.6+noise(S,S,40)*.4; a[...,3]*=np.where(g<.28,.25,1)
    im.alpha_composite(Image.fromarray(a.astype('uint8')))
    b=np.asarray(im).astype(float); yy,xx=np.mgrid[0:S,0:S]; r=np.hypot(xx-c,yy-c)/(S/2)
    b[...,:3]*=(1.12-.45*r**2)[...,None]*(1+.16*(grunge(S,S)-.5)*2)[...,None]
    Image.fromarray(np.clip(b,0,255).astype('uint8')).resize((256,256),Image.LANCZOS).save(OUT+name+'.png')
crest('crest_knight',(28,66,140),'knight'); crest('crest_barbarian',(140,34,30),'barbarian'); crest('crest_mage',(74,44,120),'mage')
crest('crest_ranger',(34,92,56),'ranger'); crest('crest_rogue',(44,44,52),'rogue')
# plain helpers
S=128; r=Image.new('RGBA',(S*4,S*4),(0,0,0,0)); ImageDraw.Draw(r).ellipse((6,6,S*4-6,S*4-6),fill=(255,255,255,255)); r.resize((S,S),Image.LANCZOS).save(OUT+'disc.png')
r=Image.new('RGBA',(S*4,S*4),(0,0,0,0)); ImageDraw.Draw(r).ellipse((8,8,S*4-8,S*4-8),outline=(255,255,255,255),width=44); r.resize((S,S),Image.LANCZOS).save(OUT+'ring.png')
def shield():
    S=512; r=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(r)
    def shape(k,fill):
        c=S/2; pts=[(c-190*k,c-200*k),(c,c-225*k),(c+190*k,c-200*k),(c+185*k,c+20*k),(c+120*k,c+140*k),(c,c+225*k),(c-120*k,c+140*k),(c-185*k,c+20*k)]; d.polygon(pts,fill=fill)
    shape(1,(40,38,42,255)); shape(.86,(255,255,255,255)); d.rectangle((S/2-16,60,S/2+16,440),fill=(200,200,204,255))
    r.resize((64,64),Image.LANCZOS).save(OUT+'pip_shield.png')
shield()
