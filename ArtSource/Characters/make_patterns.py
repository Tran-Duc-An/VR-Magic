"""Tileable material patterns (grey albedo + normal), original, drawn with numpy. python3 ArtSource/Characters/make_patterns.py"""
import numpy as np
from PIL import Image
N=512; OUT='Assets/LHAN/Art/Characters/Textures/'; rng=np.random.default_rng(3)
y,x=np.mgrid[0:N,0:N]/N
def noise(c,seed):
    g=np.random.default_rng(seed).random((c,c)); g=np.pad(g,1,mode='wrap'); yy,xx=np.mgrid[0:N,0:N]*c/N; i,j=yy.astype(int),xx.astype(int); fy,fx=yy-i,xx-j; fy=fy*fy*(3-2*fy);fx=fx*fx*(3-2*fx); i+=1;j+=1
    g=np.pad(g[1:-1,1:-1],((1,2),(1,2)),mode='wrap'); return (g[i,j]*(1-fx)+g[i,j+1]*fx)*(1-fy)+(g[i+1,j]*(1-fx)+g[i+1,j+1]*fx)*fy
def fbm(c,s): return sum(noise(c*2**k,s+k)/2**k for k in range(4))/1.875
def save(name,alb,h,strength):
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*strength; dy=(np.roll(h,-1,0)-np.roll(h,1,0))*strength; n=np.dstack([-dx,dy,np.ones_like(h)]); n/=np.linalg.norm(n,axis=2,keepdims=True)
    Image.fromarray((np.clip(alb,0,1)*255).astype('uint8')).convert('RGB').save(OUT+f'P_{name}.png'); Image.fromarray(((n*.5+.5)*255).astype('uint8')).save(OUT+f'P_{name}_N.png')
w=np.sin(x*2*np.pi*64)*.5+.5; v=np.sin(y*2*np.pi*64)*.5+.5; chk=((np.floor(x*64)+np.floor(y*64))%2); h=np.where(chk>0,w,v)
save('cloth',.80+.10*h+.16*(fbm(4,1)-.5),h*.5+fbm(5,2)*1.2,2.2)
f=fbm(6,10); cr=np.abs(fbm(14,20)-.5); save('leather',.80+.30*(f-.5)+.10*np.clip(cr*6,0,1),f*.6+np.clip(cr*8,0,1)*.35,1.6)
f=fbm(5,30); sc=np.zeros((N,N)); 
for _ in range(90):
    a=rng.random()*np.pi; cx,cy=rng.integers(0,N,2); L=rng.integers(20,90); t=np.arange(L); sc[(cy+t*np.sin(a)).astype(int)%N,(cx+t*np.cos(a)).astype(int)%N]=1
save('metal',.80+.28*(f-.5)-.18*sc,f*.8-sc*.4,2.5)
def rings():
    h=np.zeros((N,N)); n=20
    for ox,oy in((0,0),(.5,.5)):
        u=(x*n+ox)%1-.5; q=(y*n+oy)%1-.5; r=np.hypot(u,q); h=np.maximum(h,np.clip(1-np.abs(r-.38)/.13,0,1)*(1 if ox else .85))
    return h
h=rings(); save('mail',.22+.70*h,h,3.5)
def scales(n,sharp):
    h=np.zeros((N,N)); e=np.zeros((N,N))
    for row in range(n+2):           # rows overlap downwards
        oy=(row)/n; u=((x*n+(row%2)*.5)%1)-.5
        for wrap in(0,1):
            q=(y+wrap-oy)*n; ins=(q>-.1)&(q<1.35)&(np.abs(u)<.5)&((q<.75)|((u/.5)**2+((q-.75)/.6)**2<1) if sharp==0 else (q<1.2))
            hh=.35+.45*np.clip(q/1.3,0,1)-(u*u)*.8; edge=np.clip(1-np.maximum(np.abs(u)/.5,(q/1.35))**8,0,1)
            pick=ins&(q>=0)&(q<1.35)
            h=np.where(pick&(e<=row+1),hh,h); e=np.where(pick,row+1,e)
    return h
h=scales(14,0); save('scale',.45+.75*h+.10*(fbm(6,50)-.5),h,5)
u=(x*12)%1; q=(y*8)%1; plate=np.clip(np.minimum(np.minimum(u,1-u)/.08,np.minimum(q,1-q)/.06),0,1); lace=((np.abs(u-.5)<.13)&((np.abs(q-.22)<.05)|(np.abs(q-.78)<.05)))
save('lamellar',np.where(lace,.35,.42+.5*plate+.1*(fbm(6,60)-.5)),plate-(lace*.3),4)
s=np.zeros((N,N)); f=fbm(4,70); st=np.sin((x*60+f*8)*2*np.pi)*.5+.5; save('fur',.55+.35*st*fbm(8,75)+.3*(f-.5),st*fbm(10,78)*1.5,4)
a=np.hypot(x-.5,y-.5); st=np.sin(a*2*np.pi*40)*.5+.5; save('wicker',.55+.4*(np.sin(y*2*np.pi*32+np.where(np.floor(x*16)%2,np.pi,0))*.5+.5),np.sin(y*2*np.pi*32+np.where(np.floor(x*16)%2,np.pi,0))*.5+.5,4)
f=np.sin((x*14+fbm(3,80)*2.2)*2*np.pi)*.5+.5; save('wood',.62+.25*f+.2*(fbm(8,85)-.5),f*.6,2)
Image.fromarray(np.full((4,4,3),255,'uint8')).save(OUT+'P_plain.png')
f=fbm(4,90); g=np.abs(np.sin(f*2*np.pi*4.5)); ink=np.clip((.34-g)/.12,0,1)*np.clip((fbm(3,95)-.36)*9,0,1); alb=(.93+.06*(fbm(6,91)-.5))*(1-.72*ink); save('tattoo',alb,-ink*.15,1.0)
