"""Garment pieces fitted to the body by measuring it, for make_vietnam.py: skirts that hug the waist, collars that follow the neck,
belts, sash ends that lie on the skirt, and ornaments that lie flat on a breastplate. Angles: 0 is the front, pi the back."""
import math,bmesh
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
TAU=2*math.pi
HIP=.93                       # metres: the widest place of the hips; below it a skirt falls free
def away(a): a=a%TAU; return min(a,TAU-a)
def smooth(t): t=min(1,max(0,t)); return t*t*(3-2*t)
def solid(bm,thick):
    """gives a sheet its thickness, inwards. (Blender's own solidify throws spikes where two edges nearly meet.)"""
    bm.normal_update(); top=bm.faces[:]; edge=[(e,e.link_loops[0]) for e in bm.edges if e.is_boundary]; edge=[(l.vert,l.link_loop_next.vert) for _,l in edge]; twin={v:bm.verts.new(v.co-v.normal*thick) for v in bm.verts[:]}
    for f in top: bm.faces.new([twin[v] for v in reversed(f.verts)])
    for a,b in edge: bm.faces.new((b,a,twin[a],twin[b]))
def _body(c):
    if not hasattr(c,'_tree'):
        me=c.src.data; c._tree=BVHTree.FromPolygons([v.co.copy() for v in me.vertices],[tuple(p.vertices) for p in me.polygons])
        n={g.index:g.name for g in c.src.vertex_groups}; c._kd=KDTree(len(me.vertices)); c._w=[]
        for v in me.vertices: c._kd.insert(v.co,v.index); c._w.append({n[g.group]:g.weight for g in v.groups if g.weight>.01})
        c._kd.balance(); c._girth={}
    return c._tree
def _dressed(c):
    """everything the figure wears so far, the skin included"""
    if getattr(c,'_dn',0)!=len(c.objs):
        vs=[];fs=[]
        for o in c.objs:
            k=len(vs); vs+=[v.co.copy() for v in o.data.vertices]; fs+=[tuple(i+k for i in p.vertices) for p in o.data.polygons]
        c._dt=BVHTree.FromPolygons(vs,fs); c._dn=len(c.objs)
    return c._dt
def worn(c,p,n,reach=.09):
    """how far the clothes already stand off the skin at p, seen along the normal n"""
    h=_dressed(c).ray_cast(p+n*reach,-n,reach); return (h[0]-p).dot(n) if h[0] else 0
def surface(c,x,z):
    """the front of whatever is worn at this place: a button is sewn on here"""
    h=_dressed(c).ray_cast(V((x,-1,z)),V((0,1,0)),1.2); return h[0].y
def girth_worn(c,a,z):
    """as girth, over the clothes already made"""
    cy=c.h('pelvis').y; d=V((math.sin(a),-math.cos(a),0)); h=_dressed(c).ray_cast(V((0,cy,z))+d*.42,-d,.42); return max(girth(c,a,z,cy),(h[0]-V((0,cy,z))).length if h[0] else 0)
def skin_weights(c,p):
    """what the nearest skin does, so a fitted piece bends with the body under it"""
    _body(c); out={}; near=c._kd.find_n(p,6); far=near[-1][2]+1e-4
    for _,i,d in near:
        k=(1-d/far)**2+.02
        for b,w in c._w[i].items(): out[b]=out.get(b,0)+w*k
    s=sum(out.values()); return {b:w/s for b,w in out.items()}
def girth(c,a,z,cy=None):
    """distance from the middle of the hips to the outermost skin of the trunk or legs in one direction"""
    _body(c); t=c._tree; cy=c.h('pelvis').y if cy is None else cy; key=(round((a%TAU)*180/math.pi),round(z*200),round(cy*500))
    if key not in c._girth:
        a=key[0]*math.pi/180; z=key[1]/200; d=V((math.sin(a),-math.cos(a),0)); r=[]
        for q in(-.12,0,.12):
            e=V((math.sin(a+q),-math.cos(a+q),0)); h=t.ray_cast(V((0,cy,z))+e*.34,-e,.34)
            if h[0]: r.append(math.hypot(h[0].x,h[0].y-cy))
        c._girth[key]=max(r) if r else .10
    return c._girth[key]
def lies_on(c,o):
    """ornaments made after this lie on the garment o; their distance is then measured from a layer .048 off the skin"""
    me=o.data; c._front=BVHTree.FromPolygons([v.co.copy() for v in me.vertices],[tuple(p.vertices) for p in me.polygons]); return o
def front(c,x,z):
    """the armour, or else the skin, of the chest or belly seen from the front"""
    if getattr(c,'_front',None):
        h=c._front.ray_cast(V((x,-1,z)),V((0,1,0)),1.1)
        if h[0] and h[1].y<-.15: return h[0]+V((0,.048,0))
    h=_body(c).ray_cast(V((x,-1,z)),V((0,1,0)),1.2); return h[0] if h[0] else V((x,-.10,z))
# ---- hanging pieces
INNER=('Ao','AoNgan','AoGiap','Coat','BlueCoat','Gambeson','Trousers','Baggy','Robe','Vest','Under','Loin','Mail')
def beneath(c,rx0):
    """a measure of what a skirt has to lie on: the clothes and the skirts made so far that belong under it, seen from outside"""
    vs=[];fs=[]
    for o in c.objs:
        n=o.name.split('.')[0]; base=n[:-3] if n.endswith(('Lid','Hem')) else n
        if not(n in INNER or getattr(c,'_rx',{}).get(base,9)<=rx0): continue
        k=len(vs); vs+=[v.co.copy() for v in o.data.vertices]; fs+=[tuple(i+k for i in p.vertices) for p in o.data.polygons]
    if not vs: return lambda a,z:0
    t=BVHTree.FromPolygons(vs,fs); cy=c.h('pelvis').y; seen={}
    def one(a,z):
        key=(round((a%TAU)*60/math.pi),round(z*100))
        if key not in seen: a=key[0]*math.pi/60; o=V((0,cy,key[1]/100)); d=V((math.sin(a),-math.cos(a),0)); h=t.ray_cast(o+d*.40,-d,.40); seen[key]=(h[0]-o).length if h[0] else 0
        return seen[key]
    return lambda a,z:max(one(a+q,z+e) for q in(-.09,0,.09) for e in(-.01,0,.01))
def drape(c,a,z,cy):
    """as girth, but like cloth: it bridges hollows, and below the waist it never goes back in"""
    key=('d',round((a%TAU)*180/math.pi),round(z*100))
    if key not in c._girth: c._girth[key]=max(girth(c,a+q,z+.02*k,cy)*math.cos(q) for q in(-.36,-.18,0,.18,.36) for k in range(max(1,int((1.03-z)/.02)+1)))
    return c._girth[key]
def skirt(c,name,mat,z0,z1,rx0,ry0,rx1,ry1,cy=None,gap=None,seg=64,rows=10,dens=2.2,thick=.006,wave=0,thigh=.92,top=None,folds=0):
    """Same call as Char.skirt, but the waist is measured on the body: rx0 only says how many layers lie beneath (.206 = none).
    z1 may be a function of the angle, for scalloped or cut-away hems. folds: depth of pleats at the hem, in metres."""
    cy=c.h('pelvis').y if cy is None else cy; low=z1 if callable(z1) else (lambda a:z1); base=min(low(TAU*k/72) for k in range(72)); lift=max(.014,min(.036,getattr(c,'base',0)+.007),getattr(c,'leg',0)+.007)+max(0,rx0-.206)*.9
    under=beneath(c,rx0); c._rx={**getattr(c,'_rx',{}),name:rx0}; snug=.008+max(0,rx0-.206)*.15      # at the waist it lies on the clothes, over the hips it stands off
    def radius(a,z):
        t=min(1,max(0,(z0-z)/max(.001,z0-base))); s,q=math.sin(a),math.cos(a); rx=rx0+(rx1-rx0)*t; ry=ry0+(ry1-ry0)*t; e=1/math.sqrt((s/rx)**2+(q/ry)**2)
        fit=drape(c,a,max(z,HIP),cy)+snug+(lift-snug)*smooth((1.05-z)/(1.05-HIP)); k=smooth((HIP+.03-z)/.32); r=max(fit+(max(e,fit)-fit)*k,(girth(c,a,z,cy)+lift*.8) if .62<z<HIP else 0,under(a,z)+thick+.005 if z>.62 else 0)
        return r+(folds*math.sin(a*22+.6*math.sin(a*5))+wave*e*math.sin(a*9))*smooth((z0-z)/max(.05,z0-base))
    surf=lambda a,z,off=0:V((math.sin(a)*(radius(a,z)+off),cy-math.cos(a)*(radius(a,z)+off),z))
    if not hasattr(c,'surf'): c.surf={}
    c.surf[name]=(surf,low,gap,z0); bm=bmesh.new(); vs={}
    for r in range(rows+1):
        for k in range(seg): a=TAU*k/seg; vs[r,k]=bm.verts.new(surf(a,z0+(low(a)-z0)*r/rows))
    for r in range(rows):
        for k in range(seg):
            if gap and gap((k+.5)/seg*TAU,(r+.5)/rows): continue
            bm.faces.new((vs[r,k],vs[r+1,k],vs[r+1,(k+1)%seg],vs[r,(k+1)%seg]))
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); solid(bm,thick)
    c.hang=hang_weights(c,top or z0,thigh)
    if top is None:                                                               # close the waist: a ring inwards, or you look down into the skirt
        lid=bmesh.new(); ri=[[lid.verts.new(surf(TAU*k/seg,z,-.002-inside*(radius(TAU*k/seg,z0)*.42))) for k in range(seg)] for inside,z in((0,z0-.010),(1,z0+.002))]
        for k in range(seg):
            if gap and gap((k+.5)/seg*TAU,0): continue
            lid.faces.new((ri[0][k],ri[0][(k+1)%seg],ri[1][(k+1)%seg],ri[1][k]))
        bmesh.ops.delete(lid,geom=[v for v in lid.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(lid,faces=lid.faces); solid(lid,.004); c._new(name+'Lid',lid,mat,lambda p:{'pelvis':1},dens)
    return c._new(name,bm,mat,c.hang,dens)
def hang_weights(c,top,thigh=.92):
    rr='r' if c.h('thigh_r').x>0 else 'l'; ll='l' if rr=='r' else 'r'; knee=c.h('calf_r').z
    def W(p):
        t=min(1,max(0,(top-p.z)/(top-knee))); sd=min(1,max(0,.5+p.x/.16)); th=thigh*min(1,t*2.2); lo=min(1,max(0,(knee+.05-p.z)/.4))*.55; d={'pelvis':1-th}
        for side,w in((rr,sd),(ll,1-sd)): d['thigh_'+side]=th*w*(1-lo); d['calf_'+side]=th*w*lo
        return d
    return W
def hem(c,of,mat,w=.028,name=None,off=.004,sides=False,thick=.006,seg=64):
    """a border sewn on the lower edge of a skirt, and on the upright edges of its openings when sides is on"""
    surf,low,gap,z0=c.surf[of]; bm=bmesh.new(); vs={}
    for r in range(3):
        for k in range(seg): a=TAU*k/seg; vs[r,k]=bm.verts.new(surf(a,low(a)+w*(1-r/2)-.003,off))
    for r in range(2):
        for k in range(seg):
            if gap and gap((k+.5)/seg*TAU,.98): continue
            bm.faces.new((vs[r,k],vs[r+1,k],vs[r+1,(k+1)%seg],vs[r,(k+1)%seg]))
    if sides and gap:
        for k in range(seg):
            a0,a1=(k-.5)/seg*TAU,(k+.5)/seg*TAU
            for t0 in(.5,.98):
                if gap(a0,t0)==gap(a1,t0) or(t0==.98 and gap(a0,.5)!=gap(a1,.5)): continue
                e=TAU*k/seg; s=1 if gap(a0,t0) else -1; g=w/.24; prev=None
                for r in range(13):
                    z=(z0-.03)+(low(e)-z0+.03)*r/12
                    if gap(e+s*.01,(z0-z)/max(.01,z0-low(e))): prev=None; continue
                    row=[bm.verts.new(surf(e+s*g*q,z,off)) for q in(0,1)]
                    if prev: bm.faces.new((prev[0],row[0],row[1],prev[1]))
                    prev=row
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); solid(bm,thick)
    return c._new(name or of+'Hem',bm,mat,c.hang)
def tail(c,mat,a=0,w=.05,l=.36,z=1.0,off=.012,on=None,name='SashTail',rows=9):
    """a loose end of a sash lying on the outermost skirt; it bends with the skirt instead of cutting through it"""
    S=c.surf; pick=[S[on]] if on else [s for s in S.values()]; bm=bmesh.new(); prev=None; r0=.2
    for r in range(rows+1):
        y=z-l*r/rows; live=[s for s in pick if s[1](a)-.02<y] or pick; best=max(((s[0](a,min(y,s[3]),off)-V((0,c.h('pelvis').y,y))).length,i) for i,s in enumerate(live)); s=live[best[1]][0]; row=[]
        for q in(-1,-.4,.4,1): p=s(a+q*w/2/max(.12,best[0]),min(y,1.04),off+(.002 if abs(q)<1 else 0)); p.z=y; row.append(bm.verts.new(p))
        if prev: [bm.faces.new((prev[i],row[i],row[i+1],prev[i+1])) for i in range(3)]
        prev=row
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); solid(bm,.005); return c._new(name,bm,mat,hang_weights(c,1.04))
# ---- bands around the body
def band(c,name,mat,z0,z1,off,bulge=.004,rows=4,seg=64,thick=.006,dens=2.2,ripple=0):
    """a belt or a wide sash with clean edges"""
    bm=bmesh.new(); vs=[]; cy=c.h('pelvis').y; at=[[girth_worn(c,TAU*k/seg,z0+(z1-z0)*r/rows) for k in range(seg)] for r in range(rows+1)]
    n=max(1,math.ceil(.014/((z1-z0)/rows)))      # pulled tight it spans a groove, such as the one between a skirt's top and the armour above
    at=[[max(at[q][(k+i)%seg] for q in range(max(0,r-n),min(rows,r+n)+1) for i in(-1,0,1)) for k in range(seg)] for r in range(rows+1)]
    for _ in range(3): at=[[row[k]*.5+(row[k-1]+row[(k+1)%seg])*.25 for k in range(seg)] for row in at]
    off=thick+.003; G=lambda a,z:at[round((z-z0)/(z1-z0)*rows)][round(a/TAU*seg)%seg]
    for r in range(rows+1):
        z=z0+(z1-z0)*r/rows; o=off+bulge*math.sin(math.pi*r/rows)+ripple*math.cos(r*math.pi); vs.append([bm.verts.new((math.sin(a)*(G(a,z)+o),cy-math.cos(a)*(G(a,z)+o),z)) for a in(TAU*k/seg for k in range(seg))])
    inner=[max(girth_worn(c,TAU*(k+i)/seg,z1+.014) for i in(-1,0,1)) for k in range(seg)]      # the upper edge turns in to the garment above, or you look down behind the belt
    for _ in range(2): inner=[inner[k]*.5+(inner[k-1]+inner[(k+1)%seg])*.25 for k in range(seg)]
    for o,z in((.55,z1+.005),(0,z1+.007)): vs.append([bm.verts.new((math.sin(a)*(r:=(inner[k]+.002)*(1-o)+(at[rows][k]+off)*o),cy-math.cos(a)*r,z)) for k,a in((k,TAU*k/seg) for k in range(seg))])
    for p,q in zip(vs,vs[1:]):
        for k in range(seg): bm.faces.new((p[k],p[(k+1)%seg],q[(k+1)%seg],q[k]))
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); solid(bm,thick); return c._new(name,bm,mat,lambda p:skin_weights(c,p),dens)
def _neck(c,a,z):
    n,h=c.h('neck_01'),c.h('Head'); k=(z-n.z)/(h.z-n.z); o=V((0,n.y+(h.y-n.y)*k,z)); d=V((math.sin(a),-math.cos(a),0)); q=_body(c).ray_cast(o,d,.16); return o,d,min(.105,(q[0]-o).length if q[0] else .105)
def neck_line(c,a): z=c.h('neck_01').z; return z+.008+.026*(1-math.cos(a))/2+.010*math.sin(a)**2      # where the neck leaves the shoulders: lower in front than at the nape
def by_neck(c,p,r=.135):
    n=c.h('neck_01'); return math.hypot(p.x,p.y-n.y)<r and p.z>n.z-.09
def rigid(c,o,bone):
    """a plate: every point of it follows one bone. bone may be a function of the point, for a left and a right piece"""
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    for v in o.data.vertices: b=bone(v.co) if callable(bone) else bone; (o.vertex_groups.get(b) or o.vertex_groups.new(name=b)).add([v.index],1,'REPLACE')
    return o
def to_neck(c,p,b,gap=.009):
    """ends a garment in a clean edge around the neck, where the collar covers it"""
    if not by_neck(c,p): return p
    n=c.h('neck_01'); a=math.atan2(p.x,-(p.y-n.y)); z=neck_line(c,a)+.004
    if p.z<=z: return p
    O,d,r=_neck(c,a,z); q=O+d*(r+gap); q.z=z; return q
def to_armhole(p,x=.192):
    """ends a sleeveless garment in a clean edge at the shoulder instead of a saw-tooth"""
    lim=x+max(0,min(1,(1.42-p.z)/.09))*.055; return V((max(-lim,min(lim,p.x)),p.y,p.z))
def neckband(c,mat,off=.014,h=.026,skirtw=.034,name='Neckband',thick=.006,seg=48,open_=0):
    """a collar that stands around the neck; its lower edge lies on whatever is worn and covers the cut edge of it"""
    bm=bmesh.new(); vs=[]; T_=_body(c)
    for r,dz in enumerate((-skirtw,-skirtw*.75,-skirtw*.5,-skirtw*.25,h*.25,h*.6,h)):
        row=[]
        for k in range(seg):
            a=TAU*k/seg; z=neck_line(c,a)+max(0,dz); O,d,rad=_neck(c,a,z); p=O+d*(rad+off)
            if dz<0:
                f=(d+V((0,0,-.55))).normalized(); q=T_.find_nearest(O+d*rad+f*-dz*1.15)       # walk down the slope of the shoulder
                n=(q[1]+d*.4+V((0,0,.5))).normalized(); p=q[0]+n*(min(.075,max(.010,worn(c,q[0],n)))+thick+.004)
            row.append(p)
        for _ in range(4): row=[row[i]*.5+(row[i-1]+row[(i+1)%seg])*.25 for i in range(seg)]
        vs.append(row)
    for k in range(seg): vs[3][k]=vs[3][k]*.5+(vs[2][k]+vs[4][k])*.25
    vs=[[bm.verts.new(p) for p in row] for row in vs]
    for p,q in zip(vs,vs[1:]):
        for k in range(seg):
            if open_ and away((k+.5)/seg*TAU)<open_: continue
            bm.faces.new((p[k],p[(k+1)%seg],q[(k+1)%seg],q[k]))
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); solid(bm,thick); return c._new(name,bm,mat,lambda p:skin_weights(c,p))
def ribbon(c,name,mat,pts,nrm,w,thick=.005,round_=0,weights=None,closed=False,dens=2.2):
    """a strip along a line on the body; round_ makes it a raised cord or rib"""
    bm=bmesh.new(); prev=first=None; n=len(pts); cut=((-1,0),(-.5,.75),(0,1),(.5,.75),(1,0)) if round_ else ((-1,-.25),(-.5,.1),(.5,.1),(1,-.25))
    for i,(p,m) in enumerate(zip(pts,nrm)):
        t=(pts[(i+1)%n if closed else min(n-1,i+1)]-pts[i-1 if closed else max(0,i-1)]).normalized(); s=t.cross(m).normalized(); row=[bm.verts.new(p+s*(q*w/2)+m*(round_*h if round_ else .004*h)) for q,h in cut]
        if prev: [bm.faces.new((prev[j],row[j],row[j+1],prev[j+1])) for j in range(len(cut)-1)]
        prev=row; first=first or row
    if closed: [bm.faces.new((prev[j],first[j],first[j+1],prev[j+1])) for j in range(len(cut)-1)]
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); f=min(bm.faces,key=lambda f:(f.calc_center_median()-pts[0]).length)
    if f.normal.dot(nrm[0])<0: bmesh.ops.reverse_faces(bm,faces=bm.faces[:])
    if not round_: solid(bm,thick)
    return c._new(name,bm,mat,weights or (lambda p:skin_weights(c,p)),dens)
def _on_front(c,xz,off):
    P=[front(c,x,z) for x,z in xz]; n=len(P)
    for _ in range(3): P=[P[0]]+[V((P[i].x,P[i].y*.5+(P[i-1].y+P[i+1].y)*.25,P[i].z)) for i in range(1,n-1)]+[P[-1]]
    N=[]
    for p in P:
        e=.02; gx=(front(c,p.x+e,p.z).y-front(c,p.x-e,p.z).y)/(2*e); gz=(front(c,p.x,p.z+e).y-front(c,p.x,p.z-e).y)/(2*e); N.append(V((max(-1.2,min(1.2,gx)),-1,max(-.6,min(.6,gz)))).normalized())
    if getattr(c,'_front',None): return [p+V((0,-.048,0))+m*(off-.048) for p,m in zip(P,N)],N
    return [p+m*off for p,m in zip(P,N)],N
def crossed(c,mat,off=.030,w=.034,end=1.02,name='Lapel'):
    """the crossed collar of the giao linh robe: one band from the nape down to the side of the waist, the wearer's left lapel on top"""
    L=1 if c.h('hand_l').x>0 else -1; out=[]
    for s,over,stop in((-L,0,.30),(L,.005,1)):
        P,N=[],[]
        for i in range(9):
            a=math.pi-(math.pi-.62)*i/8; a=a if s>0 else TAU-a; z=neck_line(c,a)+.004; O,d,r=_neck(c,a,z); P.append(O+d*(r+off*.62+over)); N.append((d+V((0,0,.55))).normalized())
        x0,z0=P[-1].x,P[-1].z; xz=[(x0+(-s*.125-x0)*(t:=k/16*stop),z0-.012+(end-z0+.012)*t**.95) for k in range(1,17)]; F,M_=_on_front(c,xz,off+over); P+=F; N+=M_
        for _ in range(4): P=[P[0]]+[P[i]*.5+(P[i-1]+P[i+1])*.25 for i in range(1,len(P)-1)]+[P[-1]]; N=[N[0]]+[(N[i]*2+N[i-1]+N[i+1]).normalized() for i in range(1,len(N)-1)]+[N[-1]]
        out.append(ribbon(c,name,mat,P,N,w))
    return out
# ---- ornaments that lie on a breastplate, in low relief
def roundel(c,mat,x,z,r,off=.052,rim=.007,dome=.006,name='Roundel',bone=None,seg=32,sz=1):
    """a round plate or patch following the chest"""
    bm=bmesh.new(); prof=((.0,dome),(.35,dome*.9),(.70,dome*.35),(.84,.001),(.88,rim),(.97,rim),(1,-.004)); y=None; ring=[]
    P=[[front(c,x+r*q*math.sin(TAU*k/seg),z-r*q*sz*math.cos(TAU*k/seg)) for k in range(seg)] for q,_ in prof]; mean=sum(p.y for p in P[4])/seg; gx=sum((p.y-mean)*(p.x-x) for p in P[4])/max(1e-6,sum((p.x-x)**2 for p in P[4])); gz=sum((p.y-mean)*(p.z-z) for p in P[4])/max(1e-6,sum((p.z-z)**2 for p in P[4])); lift=min(p.y-(mean+gx*(p.x-x)+gz*(p.z-z)) for row in P for p in row)
    if not bone and 'metal' in mat: bone='spine_03'                                 # a metal boss does not bend
    n=V((gx,-1,gz)).normalized(); d=.048 if getattr(c,'_front',None) else 0
    for (q,h),row in zip(prof,P): ring.append([bm.verts.new(V((p.x,mean+gx*(p.x-x)+gz*(p.z-z)+lift*.6-d,p.z))+n*(off-d+h)) for p in row])
    for p,q in zip(ring,ring[1:]):
        for k in range(seg): bm.faces.new((p[k],p[(k+1)%seg],q[(k+1)%seg],q[k]))
    bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0003); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    return c._new(name,bm,mat,(lambda p:{bone:1}) if bone else (lambda p:skin_weights(c,p)))
def whorl(c,mat,x,z,r,off=.052,turns=2.4,w=.013,h=.007,name='Whorl',bone='spine_03',turn=1):
    """a cloud spiral in low relief, as on the breasts of the Doi pagoda guardians"""
    n=int(26*turns); xz=[]
    for i in range(n+1): t=i/n; q=r*(1-.86*t); a=turn*(TAU*turns*t)+math.pi/2; xz.append((x+q*math.cos(a),z+q*math.sin(a)))
    P,N=_on_front(c,xz,off); return ribbon(c,name,mat,P,N,w,round_=h,weights=lambda p:{bone:1})
def line(c,mat,xz,off=.050,w=.012,h=.006,name='Rib',bone='spine_03',closed=False):
    """a raised line on the front of the body through the given (x, z) points"""
    pts=[]
    for (x0,z0),(x1,z1) in zip(xz,xz[1:]): pts+=[(x0+(x1-x0)*k/8,z0+(z1-z0)*k/8) for k in range(8)]
    P,N=_on_front(c,pts+[xz[-1]],off); return ribbon(c,name,mat,P,N,w,round_=h,weights=lambda p:{bone:1},closed=closed)
def on_skirt(c,mat,of,az,off=.008,w=.012,h=.006,name='Scroll'):
    """a raised line on a hanging piece through (angle, height) points; it swings with the piece"""
    s=c.surf[of][0]; cy=c.h('pelvis').y; P=[s(a,z,off) for a,z in az]; N=[V((p.x,p.y-cy,0)).normalized() for p in P]; return ribbon(c,name,mat,P,N,w,round_=h,weights=c.hang)

def shot(c,path):
    """preview: front and back, and with CLOSE set also the chest and the neck from close by"""
    import bpy,os
    from mathutils import Quaternion as Q
    sc=bpy.context.scene; cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.lens=60; made=[cam]; arms=c.arm.pose.bones
    for sd in('l','r'):
        b=arms['upperarm_'+sd]; b.rotation_mode='QUATERNION'; ax=(c.arm.matrix_world.to_3x3()@c.B['upperarm_'+sd].matrix_local.to_3x3()).inverted()@V((0,1,0)); b.rotation_quaternion=Q(ax,math.radians(58 if c.h('hand_'+sd).x>0 else -58))
    for loc,e in(((2.5,-3,3.2),260),((-3,-2,2),120),((0,3.5,2.6),160)): l=bpy.data.objects.new('l',bpy.data.lights.new('l','AREA')); l.data.energy=e; l.data.size=1.5; l.location=loc; l.rotation_euler=(V((0,0,1))-V(loc)).to_track_quat('-Z','Y').to_euler(); sc.collection.objects.link(l); made.append(l)
    w=bpy.data.worlds.new('w'); w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.35,.36,.4,1); w.node_tree.nodes['Background'].inputs[1].default_value=.7; sc.world=w
    sc.render.engine='BLENDER_EEVEE_NEXT' if bpy.app.version<(5,0,0) else 'BLENDER_EEVEE'; sc.eevee.taa_render_samples=8; sc.view_settings.view_transform='AgX'
    views=[((1.7,-4.3,1.35),(0,0,.96),300,620),((-1.9,4.2,1.35),(0,0,.96),300,620)]
    if os.environ.get('CLOSE'): views+=[((.35,-1.7,1.55),(0,0,1.27),620,620),((-.7,1.6,1.75),(0,0,1.30),620,620)]
    for i,(at,to,x,y) in enumerate(views): cam.location=at; cam.rotation_euler=(V(to)-V(at)).to_track_quat('-Z','Y').to_euler(); sc.render.resolution_x=x; sc.render.resolution_y=y; sc.render.filepath=f'{path}_{i}.png'; bpy.ops.render.render(write_still=True)
    for sd in('l','r'): arms['upperarm_'+sd].rotation_quaternion=(1,0,0,0)
    for x in made: bpy.data.objects.remove(x)
