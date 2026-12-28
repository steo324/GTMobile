# Vier GT3-Rennwagen, komplett eigene Entwuerfe (keine fremden Modelle, keine Logos). Wird von build_cars.py eingebunden.
# Grundform = Karosse (Hoehenfeld mit runder Front und Heck) + Dachaufbau; Scheiben, Grills und Leuchten werden mit male() sauber ins Netz geschnitten.

class Karosse:
    """W: halbe Breite(y); mitte/kotf: Hoehe in Wagenmitte/ueber den Raedern(y); nase/end: (z, Versatz nach hinten/vorn) = Seitenansicht von Bug und Heck"""
    def __init__(s,W,mitte,kotf,nase,end,tal=(.42,.70),bug=.30,heck=.12,taille=.05,z0=.10,ecke=.12,mulde=0):
        s.W,s.mitte,s.kotf,s.nase,s.end,s.tal,s.bug,s.heck,s.taille,s.z0,s.ecke,s.mulde=W,mitte,kotf,nase,end,tal,bug,heck,taille,z0,ecke,mulde; s.y0,s.y1=W[0][0],W[-1][0]
    def oben(s,u,y): c,f=kurve(s.mitte,y),kurve(s.kotf,y); return c+(f-c)*stufe(s.tal[0],s.tal[1],u)
    def form(s,x,y,z):
        u=min(abs(x)/kurve(s.W,y),1); a=1-stufe(s.y0,s.y0+.80,y); b=stufe(s.y1-.60,s.y1,y)
        return (x,y+(s.bug*u**2.6+kurve(s.nase,z))*a-(s.heck*u**2.6+kurve(s.end,z))*b,z)
    def ort(s,x,y,off=0):
        def q(x,y):
            w=kurve(s.W,y); u=min(abs(x)/w,1); z=s.oben(u,y); e=1-s.ecke
            if u>e: z-=.6*s.ecke*w*(1-math.sqrt(max(0,1-((u-e)/s.ecke)**2)))
            return Vector(s.form(x,y,z))
        p=q(x,y); n=(q(x+.01,y)-q(x-.01,y)).cross(q(x,y+.01)-q(x,y-.01)); n.normalize(); n=n if n.z>0 else -n; return p+n*off
    def netz(s,ny=92,nt=16,nc=6,ns=9):
        R=[]; e=1-s.ecke; ym=(s.y0+s.y1)/2
        for i in range(ny):
            y=s.y0+(s.y1-s.y0)*i/(ny-1); w=kurve(s.W,y); h=[(e*k/nt*w,s.oben(e*k/nt,y)) for k in range(nt+1)]
            zt=s.oben(1,y); r=min(.6*s.ecke*w,(zt-s.z0)*.6)
            for k in range(1,nc+1): a=math.pi/2*k/nc; h.append(((e+s.ecke*math.sin(a))*w,zt-r*(1-math.cos(a))))
            t=s.taille*math.exp(-((y-ym)/.74)**6)      # Tuer: unter der Schulter eingezogen, unten wieder hinaus
            for k in range(1,ns+1): f=k/ns; h.append((w-t*(stufe(0,.42,f)-.75*stufe(.55,1,f))-(.02 if k==ns else 0),(zt-r)+(s.z0-zt+r)*f))
            R.append([s.form(x,y,z) for x,z in h]+[s.form(-x,y,z) for x,z in reversed(h[1:])])
        n=len(R[0]); H=nt+nc+ns; v=[p for q in R for p in q]; f=[(r*n+i,r*n+(i+1)%n,(r+1)*n+(i+1)%n,(r+1)*n+i) for r in range(ny-1) for i in range(n)]
        K=nt+nc      # Bug und Heck als Gitter: Spalten unter jedem Punkt der Oberkante, letzte Spalte = Seitenwand
        for r in (0,ny-1):
            y=s.y0 if r==0 else s.y1; w=kurve(s.W,y); idx={}
            for sx in (1,-1):
                for k in range(K+1):
                    oi=r*n+(k if sx>0 else (n-k)%n); 
                    if k<=nt: x=e*k/nt*w; zt=s.oben(e*k/nt,y)
                    else: a=math.pi/2*(k-nt)/nc; x=(e+s.ecke*math.sin(a))*w; q=s.oben(1,y); zt=q-min(.6*s.ecke*w,(q-s.z0)*.6)*(1-math.cos(a))
                    for j in range(ns+1):
                        if j==0: idx[sx,k,j]=oi
                        elif k==K: idx[sx,k,j]=r*n+(K+j if sx>0 else n-K-j)
                        elif k==0 and sx<0: idx[sx,k,j]=idx[1,0,j]
                        else: idx[sx,k,j]=len(v); v.append(s.form(sx*x,y,zt+(s.z0-zt)*j/ns))
                for k in range(K):
                    for j in range(ns): f.append((idx[sx,k,j],idx[sx,k+1,j],idx[sx,k+1,j+1],idx[sx,k,j+1]))
            f.append(tuple([idx[1,k,ns] for k in range(K,-1,-1)]+[idx[-1,k,ns] for k in range(1,K+1)]))
        return mesh('haut',v,f,'Lack',38)

def dachaufbau(zr,wb,zb,neig=.24,bow=.10,p=3.0,yd=0,ny=64,nx=36):
    """Kabine: zr = Dachlinie(y), wb = halbe Breite unten(y), neig = Einzug nach oben, bow = Woelbung der Frontscheibe, yd = Oberkante der Frontscheibe.
    Frontscheibe und A-Saeule folgen dem Gitter; die Flanken sind bis nach dem Bemalen 'Weiss' (nur dort duerfen Seitenscheiben hin)."""
    v=[]; f=[]; y0,y1=zr[0][0],zr[-1][0]
    for i in range(ny+1):
        y=y0+(y1-y0)*i/ny; h=kurve(zr,y)-zb; w=kurve(wb,y); b=bow*(1-stufe(y0+.2,y0+1.3,y))
        for j in range(nx+1):
            t=math.pi*j/nx; c,q=math.cos(t),math.sin(t); g=max(q,0)**(2/p); x=math.copysign(abs(c)**(2/p),c)*w*(1-neig*(max(h,0)*g/.75)**1.25); v.append((x,y+b*(x/w)**2*2,zb+h*g*(1-.0*abs(c))))
    N=nx+1; f=[(i*N+j,i*N+j+1,(i+1)*N+j+1,(i+1)*N+j) for i in range(ny) for j in range(nx)]+[(i*N,(i+1)*N,(i+1)*N+nx,i*N+nx) for i in range(ny)]+[tuple(range(N)),tuple(range(ny*N,(ny+1)*N))]
    o=mesh('kab',v,f,'Lack',38); o.data.materials.append(mat('Glas')); o.data.materials.append(mat('Weiss'))
    for k in range(ny*nx):      # die Reihenfolge der Flaechen bleibt beim Bauen erhalten
        i,j=divmod(k,nx); w=(j+.5)*180/nx; y=y0+(y1-y0)*(i+.5)/ny
        if 50<w<130 and y<yd: o.data.polygons[k].material_index=1
        elif w<40 or w>140: o.data.polygons[k].material_index=2
    return o

def male(o,poly,achse,m,test,tief=0,wand='Schwarz',beide=True,nur=None):
    """Konvexes Vieleck in Projektion einschneiden und einfaerben. achse 0: (y,z) von der Seite, 1: (x,z) von vorn/hinten, 2: (x,y) von oben. tief: Vertiefung nach innen (m)."""
    if achse and beide and abs(sum(p[0] for p in poly))>1e-6: male(o,[(-a,b) for a,b in poly],achse,m,test,tief,wand,False,nur)
    A,B=((1,2),(0,2),(0,1))[achse]; me=o.data; namen=[x.name for x in me.materials]
    for q in (m,wand):
        if q not in namen: me.materials.append(mat(q)); namen.append(q)
    fl=sum(poly[i][0]*poly[(i+1)%len(poly)][1]-poly[(i+1)%len(poly)][0]*poly[i][1] for i in range(len(poly))); poly=poly if fl>0 else poly[::-1]
    lo=[min(p[i] for p in poly) for i in (0,1)]; hi=[max(p[i] for p in poly) for i in (0,1)]; bm=bmesh.new(); bm.from_mesh(me); bm.normal_update()
    def nah():
        r=[]
        for q in bm.faces:
            if nur and namen[q.material_index]!=nur or not test(q.normal,q.calc_center_median()): continue
            a=[v.co[A] for v in q.verts]; b=[v.co[B] for v in q.verts]
            if max(a)>lo[0]-1e-5 and min(a)<hi[0]+1e-5 and max(b)>lo[1]-1e-5 and min(b)<hi[1]+1e-5: r.append(q)
        return r
    n=len(poly); E=[]
    for i in range(n):
        p,q=poly[i],poly[(i+1)%n]; co=[0,0,0]; no=[0,0,0]; co[A],co[B]=p; no[A],no[B]=-(q[1]-p[1]),q[0]-p[0]; no=Vector(no).normalized(); co=Vector(co); E.append((co,no)); g=nah()
        if not g: bm.free(); return
        bmesh.ops.bisect_plane(bm,geom=list({x for f in g for x in (*f.verts,*f.edges,f)}),plane_co=co,plane_no=no,dist=1e-5)
    bm.normal_update(); drin=[f for f in nah() if all((f.calc_center_median()-c).dot(k)>0 for c,k in E)]
    for f in drin: f.material_index=namen.index(m)
    if tief and drin:
        d=Vector((0,0,0))
        for f in drin: d-=f.normal*f.calc_area()
        r=bmesh.ops.extrude_face_region(bm,geom=drin); vs=[x for x in r['geom'] if isinstance(x,bmesh.types.BMVert)]; cap={x for x in r['geom'] if isinstance(x,bmesh.types.BMFace)}; k=namen.index(wand)
        if achse==0:
            for x in vs: x.co.x-=math.copysign(tief,x.co.x)
        else: bmesh.ops.translate(bm,verts=vs,vec=d.normalized()*tief)
        for x in vs:
            for f in x.link_faces:
                if f not in cap: f.material_index=k
        bmesh.ops.delete(bm,geom=[f for f in drin if f.is_valid],context='FACES')
    bm.to_mesh(me); bm.free()
VORN=lambda n,c: n.y<-.30 and c.y<-1.2
HINTEN=lambda n,c: n.y>.30 and c.y>1.2
SEITE=lambda n,c: abs(n.x)>.45
OBEN=lambda n,c: n.z>.35

def oval(x,z,a,b,rot=0,n=18): c,s=math.cos(rot),math.sin(rot); return [(x+a*math.cos(t)*c-b*math.sin(t)*s,z+a*math.cos(t)*s+b*math.sin(t)*c) for t in [2*math.pi*i/n for i in range(n)]]
def schraeg(x0,x1,z0,z1,d=0): return [(x0,z0),(x1,z0+d),(x1,z1+d),(x0,z1)]

def trenne(haut,yv,yh,zs,zh):
    "Stossstangen als eigene Teile loesen: Bug vor dem Radhaus bis Hoehe zs, Heck bis zh"
    bm=bmesh.new(); bm.from_mesh(haut.data); r=[]
    for name,y,z,s in (('sv',yv-.47,zs,-1),('sh',yh+.49,zh,1)):
        for co,no in (((0,y,0),(0,1,0)),((0,0,z),(0,0,1))):
            g=[f for f in bm.faces if any((v.co.y-y)*s>-.05 for v in f.verts)]; bmesh.ops.bisect_plane(bm,geom=list({x for f in g for x in (*f.verts,*f.edges,f)}),plane_co=co,plane_no=no,dist=1e-5)
        weg=[f for f in bm.faces if (f.calc_center_median().y-y)*s>0 and f.calc_center_median().z<z]; b2=bm.copy(); bm.faces.index_update(); idx={f.index for f in weg}; b2.faces.ensure_lookup_table()
        bmesh.ops.delete(b2,geom=[f for i,f in enumerate(b2.faces) if i not in idx],context='FACES'); me=bpy.data.meshes.new(name); b2.to_mesh(me); b2.free()
        for m in haut.data.materials: me.materials.append(m)
        r.append(smooth(link(bpy.data.objects.new(name,me)),38)); bmesh.ops.delete(bm,geom=weg,context='FACES')
    bm.to_mesh(haut.data); bm.free(); smooth(haut,38); return r

def gt3neu(K,achsen,dach,sitz_,malen,fluegel,rad=(.350,.356),speichen=10,wide=.026,zstoss=(.50,.52),heckrohr=((.10,.34),),seitenrohr=False,canards=2,hutze=False,finne=False,schwan=True,hauben=(),spiegel=None,felge=True):
    yv,yh=achsen; zr,wb,zb,dk=dach; o=[]; haut=K.netz(); kab=dachaufbau(zr,wb,zb,**dk); br=(.30,.315)
    spv=kurve(K.W,yv)-br[0]/2-.018; sph=kurve(K.W,yh)-br[1]/2-.018
    malen(haut,kab); w=[m.name for m in kab.data.materials].index('Weiss')
    for q in kab.data.polygons:
        if q.material_index==w: q.material_index=0
    male(haut,[(yv+.36,.08),(yh-.36,.08),(yh-.36,.215),(yv+.36,.215)],0,'Kante',SEITE)
    ys=[y for y,_ in zr]; hoch=max(z for _,z in zr); yg=max(zr,key=lambda q:q[1])[0]; sx,sy,sz=sitz_       # Lenkrad
    # Radhaeuser und Fahrgastzelle
    for y,r,sp in ((yv,rad[0],spv),(yh,rad[1],sph)):
        for s in (1,-1): v,f,m=lathe([(-.185,.001),(-.185,r+.04),(.40,r+.04),(.40,.001)],'Innen',44); c=mesh('c',[(s*(a+sp),b+y,d+r) for a,b,d in v],f,m); cut(haut,c); bpy.data.objects.remove(c)
    c=box('c',(-.62,sy-.36,.13),(.62,sy+1.02,1.5),'Innen',0); cut(haut,c); bpy.data.objects.remove(c)
    haut.data.materials.append(mat('Kante')); k=len(haut.data.materials)-1; nm=[m.name for m in haut.data.materials]
    for p in haut.data.polygons:
        if p.center.z<.15 and nm[p.material_index]=='Lack': p.material_index=k
    smooth(haut,38); smooth(kab,38); o+=[haut,kab]
    # Himmel und Saeulen von innen
    v=[]; f=[]; gl=[i for i,m in enumerate(kab.data.materials) if m.name=='Glas']
    for p in kab.data.polygons:
        if p.material_index not in gl and p.center.z>K.oben(.7,p.center.y)-.06 and sy-1.0<p.center.y<sy+1.05: q=len(v); v+=[kab.data.vertices[i].co-p.normal*.014 for i in reversed(p.vertices)]; f.append(tuple(range(q,q+len(p.vertices))))
    me=bpy.data.meshes.new('hm'); me.from_pydata(v,[],f); me.materials.append(mat('Innen')); o.append(link(bpy.data.objects.new('hm',me)))
    P=[]; F=[]
    for q in (haut,kab):
        n0=len(P); P+=[x.co.copy() for x in q.data.vertices]; F+=[[n0+i for i in p.vertices] for p in q.data.polygons]
    T=BVHTree.FromPolygons(P,F)
    def ob(x,y): h=T.ray_cast(Vector((x,y,3)),Vector((0,0,-1))); return h[0].z if h[0] else .8
    def sei(s,y,z): h=T.ray_cast(Vector((s*2,y,z)),Vector((-s,0,0))); return abs(h[0].x) if h[0] else 1
    def fr(x,z,d=1): h=T.ray_cast(Vector((x,-4*d,z)),Vector((0,d,0))); return h[0].y if h[0] else (K.y0 if d>0 else K.y1)
    def flick(e,m,off=.004,nu=5,nv=2,name='sl'):
        r=[]
        for s in (1,-1):
            v=[]
            for i in range(nu+1):
                for j in range(nv+1): a,b=i/nu,j/nv; x=(e[0][0]*(1-a)+e[1][0]*a)*(1-b)+(e[3][0]*(1-a)+e[2][0]*a)*b; y=(e[0][1]*(1-a)+e[1][1]*a)*(1-b)+(e[3][1]*(1-a)+e[2][1]*a)*b; v.append((s*x,y,ob(s*x,y)+off))
            q=mesh(name,v,[(i*(nv+1)+j,(i+1)*(nv+1)+j,(i+1)*(nv+1)+j+1,i*(nv+1)+j+1) for i in range(nu) for j in range(nv)],m,60); b=bmesh.new(); b.from_mesh(q.data); b.normal_update()
            if sum(g.normal.z for g in b.faces)<0: bmesh.ops.reverse_faces(b,faces=b.faces)
            b.to_mesh(q.data); b.free(); r.append(smooth(q,60))
        return r
    y0,y1=K.y0,K.y1; bv=kurve(K.W,yv)
    # Splitter, Unterboden, Diffusor
    n=24; bw=bv*.985; vl=[]
    for i in range(n+1): x=-bw+2*bw*i/n; u=abs(x)/bw; vl.append((x,y0+kurve(K.nase,.12)-.085+K.bug*u**2.6))
    v=[(x,y,z) for z in (.055,.075) for x,y in vl]+[(x*.95,yv-.30,z) for z in (.055,.075) for x,_ in vl]; N=n+1; f=[]
    for i in range(n): f+=[(i,i+1,N+i+1,N+i),(2*N+i,2*N+i+1,i+1,i),(N+i,N+i+1,3*N+i+1,3*N+i),(2*N+i,3*N+i,3*N+i+1,2*N+i+1)]
    o.append(mesh('sp',v,f,'Schwarz',30)); o.append(box('ub',(-.72,yv-.35,.055),(.72,yh+.5,.10),'Schwarz',.004))
    yd=fr(.55,.2,-1); o.append(loft('di',[(yh+.30,.62,.06,.11),(yd-.05,.64,.12,.22),(yd+.02,.64,.15,.235)],'Schwarz',9,k=1))
    for x in (-.56,-.34,-.12,.12,.34,.56): o.append(platte('dl',x,[(yh+.45,.06),(yd+.035,.10),(yd+.045,.23),(yd-.1,.22)],'Kante',.012))
    for x in (-.45,.45): yy=fr(x,.22); o.append(tube('ab',[(x,yy-.075,.075),(x,yy+.02,.24)],.006,'Felge',5))
    for s in (1,-1):
        # Schweller, Bugfluegelchen, Kuehlschlitze, Haken, Spiegel
        a0,a1=yv+.44,yh-.44; xs=max(sei(s,(a0+a1)/2,.16),sei(s,a0,.16)*.98); o.append(mesh('sw',[(s*(xs-.10),a0,.06),(s*(xs+.055),a0+.03,.06),(s*(xs+.055),a1,.06),(s*(xs-.10),a1,.06),(s*(xs-.10),a0,.19),(s*(xs+.03),a0+.03,.085),(s*(xs+.03),a1,.085),(s*(xs-.10),a1,.21)],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Kante',30))
        for i in range(canards):
            zz=.26+.15*i; yy=yv-.66+.06*i; a,b=sei(s,yy,zz),sei(s,yy+.20,zz+.07); o.append(mesh('ca',[(s*(a-.05),yy,zz),(s*(a+.045),yy+.05,zz+.012),(s*(b+.055),yy+.21,zz+.075),(s*(b-.05),yy+.21,zz+.08),(s*(a-.05),yy,zz-.008),(s*(a+.045),yy+.05,zz+.004),(s*(b+.055),yy+.21,zz+.067),(s*(b-.05),yy+.21,zz+.072)],[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Kante',30))
        if seitenrohr:
            for dy in (0,.10): o.append(tube('ex',[(s*(xs-.12),yv+.70+dy,.155),(s*(xs+.045),yv+.76+dy,.150)],.034,'Felge',10))
        # Tuerfuge, Griff, Kante der Schulter
        def flanke(pt,r=.003,m='Schwarz'): Q=catmull([Vector((0,a,b)) for a,b in pt],4); o.append(tube('fu',[(s*(sei(s,q[1],q[2])+.0005),q[1],q[2]) for q in Q],r,m,4))
        zb1=K.oben(1,sy)-.05; flanke([(sy-.60,zb1-.02),(sy-.66,zb1-.18),(sy-.64,.40),(sy-.60,.25)]); flanke([(sy+.60,zb1),(sy+.66,zb1-.14),(sy+.60,.42),(sy+.46,.25)]); flanke([(sy-.60,.25),(sy-.1,.245),(sy+.46,.25)]); xg=sei(s,sy+.46,zb1-.13); o.append(box('gr',tuple(sorted((s*(xg-.004),s*(xg+.007))))[:1]+(sy+.36,zb1-.145),tuple(sorted((s*(xg-.004),s*(xg+.007))))[1:]+(sy+.54,zb1-.115),'Schwarz',.003))
        o.append(tube('ha',[(s*.60,fr(.60,.30)-.045,.30),(s*.60,fr(.60,.30)+.05,.30)],.015,'Zange',8))
        ym,zm=spiegel or (sy-.30,ob(.80,sy-.30)+.065); xm=.88; o.append(tube('mt',[(s*.72,ym+.03,ob(s*.72,ym+.03)-.01),(s*.80,ym,zm-.01),(s*xm,ym-.01,zm+.03)],.011,'Schwarz',6)); o.append(loft('mi',[(ym-.07,.045,zm+.01,zm+.07),(ym-.03,.088,zm-.015,zm+.095),(ym+.035,.094,zm-.02,zm+.10)],'Lack',3,k=2,xc=s*(xm+.03))); o.append(box('mg',(s*(xm+.03)-.08,ym+.034,zm-.008),(s*(xm+.03)+.08,ym+.040,zm+.088),'Scheibe',.004))
    for y,r in ((yv,rad[0]),(yh,rad[1])):
        w=kurve(K.W,y)
        for i in range(5): yy=y-.14+i*.07; o+=flick([(w*.76,yy),(w*.90,yy+.01),(w*.90,yy+.040),(w*.76,yy+.030)],'Schwarz',nu=4,nv=1)
    for e,m in hauben: o+=flick(e,m,nv=4,off=.005 if m=='Schwarz' else .012)
    for x in (-.50,.50):
        for yy in (yv-.22,yh+.50): o.append(lathe_punkt(x,yy,ob(x,yy)))
    # Fugen: Fronthaube und Heck
    for s in (1,-1): o.append(tube('fu',[(s*x,y,ob(s*x,y)+.0005) for x,y in ((0,yv-.42),(.35,yv-.40),(.58,yv-.30),(.62,yv+.10),(.64,yv+.42))],.003,'Schwarz',4))
    # Dach: Antennen, Hutze, Wischer
    for x in (-.20,.20): o.append(tube('an',[(x,yg+.22,ob(x,yg+.22)-.01),(x,yg+.27,ob(x,yg+.22)+.13)],.004,'Schwarz',4))
    if hutze: z=ob(0,yg+.10); o.append(loft('hu',[(yg+.0,.12,z-.05,z+.045),(yg+.08,.15,z-.05,z+.085),(yg+.5,.13,ob(0,yg+.5)-.05,ob(0,yg+.5)+.075),(yg+1.1,.07,ob(0,yg+1.1)-.05,ob(0,yg+1.1)+.03)],'Lack',3.4,k=4)); o.append(loft('hi',[(yg-.006,.10,z+.006,z+.042),(yg+.02,.11,z+.0,z+.05)],'Schwarz',3.4,k=1))
    yw=sy-.62; wi=[Vector((x,y,ob(x,y)+.014)) for x,y in ((.10,sy-.58),(-.02,sy-.42),(-.10,sy-.24))]; o.append(tube('wi',wi,.006,'Schwarz',5))
    for x,z in heckrohr:
        for s in ((1,-1) if x else (1,)): yy=fr(s*x,z,-1); o.append(tube('ex',[(s*x,yy-.14,z),(s*x,yy+.055,z)],.048,'Felge',14)); q,g,h=lathe([(0,.001),(0,.040)],'Schwarz',14); o.append(mesh('ei',[(s*x+b,yy+.0565,z+d) for a,b,d in q],g,h,30))
    o.append(box('rm',(-.035,fr(0,.29,-1)-.01,.262),(.035,fr(0,.29,-1)+.02,.318),'Ruecklicht',.004))
    # Heckfluegel mit Schwanenhals
    zw,bf,ti,yf=fluegel; yf=y1+yf; o.append(wing('w0',-bf,bf,yf,zw,ti,'Kante',.12)); o.append(wing('w1',-bf,bf,yf+ti*.91,zw+.048,.085,'Lack',.65))
    for s in (1,-1):
        o.append(platte('e',s*bf,[(yf-.04,zw-.10),(yf+.05,zw-.19),(yf+ti*1.10,zw-.20),(yf+ti*1.22,zw+.09),(yf+ti*1.05,zw+.13),(yf+.0,zw+.075)],'Lack',.014)); xs=.36; a=yf-.20; za,zb2=ob(s*xs,a),ob(s*xs,a+.17)
        if schwan: o.append(platte('st',s*xs,[(a-.05,za-.04),(a+.17,zb2-.04),(yf-.045,zw+.03),(yf+.02,zw+.072),(yf+ti*.48,zw+.072),(yf+ti*.48,zw+.02),(yf+ti*.56,zw+.02),(yf+ti*.58,zw+.112),(yf-.03,zw+.112),(yf-.11,zw+.06)],'Schwarz',.016))
        else: o.append(platte('st',s*xs,[(a+.05,za-.04),(a+.30,ob(s*xs,min(a+.3,y1-.1))-.04),(yf+ti*.62,zw),(yf+ti*.16,zw)],'Schwarz',.016))
    if finne: o.append(platte('fi',0,[(yg+.55,ob(0,yg+.55)-.03),(y1-.25,ob(0,y1-.25)-.03),(y1-.30,zw-.08),(yg+.9,ob(0,yg+.55)+.0)],'Lack',.014))
    # Innenraum und Kaefig (von aussen durch die Scheiben zu sehen; das Cockpit des Spielers baut innen.py)
    dz=sz-.66; o.append(box('da',(-.60,sy-.40,.44+dz),(.60,sy-.08,.60+dz),'Cockpit',.05)); o+=seat(sx,sy+.52,.16)
    L=sy+.86; zd=min(ob(.42,L),ob(0,L))-.05
    for s in (1,-1): o.append(tube('ka',[(s*.60,L,.45),(s*.56,L,zd-.24),(s*.44,L,zd-.03),(0,L,zd-.01)],.019,'Schwarz',6)); o.append(tube('kd',[(s*.52,L+.02,zd-.12),(-s*.50,L+.02,.50)],.017,'Schwarz',6)); o.append(tube('kl',[(s*.47,L,zd-.05),(s*.46,sy+.62,ob(.46,sy+.62)-.045),(s*.46,sy+.42,ob(.46,sy+.42)-.035)],.017,'Schwarz',6))
    o+=trenne(haut,yv,yh,*zstoss)
    r=teile(o,{'w0':'Fluegel','w1':'Fluegel','e':'Fluegel','st':'Fluegel','sv':'StossV','sp':'StossV','ca':'StossV','ab':'StossV','ha':'StossV','sh':'StossH','dl':'StossH','di':'StossH','mi':'Spiegel*','mt':'Spiegel*','mg':'Spiegel*'})
    r+=[steering(sx,sy,sz,.14,True)]+wheels4(spv,sph,yv,yh,rad[0],rad[1],br[0],br[1],rim=.72,spokes=speichen,dark=felge,slick=True,wide=wide)
    # Lage der Leuchten fuer Lichter.Orte (x rechts, y hoch, z vorn ab Radmitte)
    z=[]
    for name,h in (('Licht',-1),('Ruecklicht',1)):
        p=[q.data.vertices[i].co for q in r for f in q.data.polygons if q.data.materials and q.data.materials[f.material_index].name==name for i in f.vertices if q.data.vertices[i].co.x>.12]
        a=[min(q[i] for q in p) for i in range(3)]; b=[max(q[i] for q in p) for i in range(3)]; z+=[(a[0]+b[0])/2,(a[2]+b[2])/2,-(a[1] if h<0 else b[1])+(yv+yh)/2,(b[0]-a[0])/2,(b[2]-a[2])/2]
    print('ORTE '+', '.join('%.3ff'%q for q in z)); print('GT3NEU Radius %.3f %.3f Achsen %.2f %.2f'%(*rad,yv,yh)); return r

def isar():        # Frontmotor-Coupe: lange Haube, zwei hohe Luftschaechte, Stufenheck
    K=Karosse([(-2.38,.86),(-2.0,.975),(-1.42,1.01),(-.7,.965),(.2,.955),(.9,.985),(1.44,1.02),(2.0,.985),(2.42,.88)],
      [(-2.38,.66),(-2.1,.735),(-1.4,.82),(-.6,.895),(.5,.92),(1.4,.96),(2.1,.99),(2.42,1.00)],[(-2.38,.60),(-2.1,.735),(-1.7,.825),(-1.42,.855),(-1.0,.835),(-.5,.83),(.3,.86),(1.0,.92),(1.44,.95),(2.0,.95),(2.42,.94)],
      [(.08,.05),(.22,.0),(.50,.0),(.66,.07),(.8,.12)],[(.1,.14),(.35,.02),(.7,.0),(.85,.05),(1.0,.0)],bug=.22,heck=.10,taille=.09,ecke=.10)
    def m(h,k):
        for a in (.0,.022): male(h,[(.045+a,.225+a),(.265-a,.20+a),(.315-a,.59-a),(.065+a,.625-a)],1,'Schwarz' if a else 'Kante',VORN,.05 if a else 0)
        for z in (.30,.36,.42,.48,.54): male(h,[(.08,z),(.27,z-.012),(.272,z),(.08,z+.012)],1,'Kante',VORN)
        male(h,[(-.42,.115),(.42,.115),(.36,.185),(-.36,.185)],1,'Schwarz',VORN,.05); male(h,[(.52,.14),(.80,.17),(.78,.37),(.56,.33)],1,'Schwarz',VORN,.06)
        male(h,[(.36,.50),(.80,.525),(.815,.62),(.40,.605)],1,'Schwarz',VORN,.012); male(h,[(.38,.512),(.56,.522),(.565,.545),(.385,.535)],1,'Licht',VORN); male(h,[(.62,.527),(.79,.537),(.795,.560),(.625,.549)],1,'Licht',VORN); male(h,[(.40,.575),(.80,.592),(.80,.606),(.40,.590)],1,'Licht',VORN)
        male(h,[(.62-1.6,.30),(-.80,.32),(-.72,.60),(-.92,.66)],0,'Schwarz',SEITE,.05)                                      # Luftauslass hinter dem Vorderrad
        male(h,[(-.80,.56),(.80,.56),(.80,.86),(-.80,.86)],1,'Schwarz',HINTEN,.02); male(h,[(.40,.75),(.79,.77),(.79,.80),(.40,.78)],1,'Ruecklicht',HINTEN); male(h,[(.74,.62),(.79,.62),(.79,.77),(.74,.77)],1,'Ruecklicht',HINTEN); male(h,[(.52,.24),(.80,.27),(.78,.44),(.56,.42)],1,'Schwarz',HINTEN,.05)

        male(k,[(-.34,.885),(.62,.885),(.62,1.215),(.18,1.215)],0,'Glas',SEITE,nur='Weiss'); male(k,[(.69,.90),(1.18,.93),(1.02,1.10),(.69,1.20)],0,'Glas',SEITE,nur='Weiss'); male(k,[(-.52,1.06),(.52,1.06),(.46,1.64),(-.46,1.64)],2,'Glas',lambda n,c:n.y>.15 and n.z>.3,beide=False)
    return gt3neu(K,(-1.42,1.44),([(-.88,.74),(-.62,.89),(-.25,1.10),(.08,1.245),(.45,1.29),(.9,1.245),(1.3,1.12),(1.7,.99),(1.98,.87)],[(-.88,.66),(-.4,.76),(.3,.80),(1.0,.79),(1.6,.70),(1.98,.58)],.62,dict(neig=.25,bow=.09,p=4.0,yd=.04)),
      (.36,.02,.80),m,(1.24,.93,.33,-.22),speichen=10,seitenrohr=True,heckrohr=(),hauben=[([(.08,-1.30),(.42,-1.22),(.38,-.98),(.08,-1.04)],'Schwarz'),([(.10,-1.19),(.40,-1.12),(.40,-1.09),(.10,-1.16)],'Kante')],zstoss=(.46,.50))

def cinghiale():   # Keil: flache Nase, Kanten, Dreieckseinlaesse, Dachhutze
    K=Karosse([(-2.28,.84),(-1.95,.975),(-1.36,1.01),(-.7,.955),(.1,.955),(.7,1.0),(1.30,1.03),(1.9,1.0),(2.24,.92)],
      [(-2.28,.40),(-1.95,.50),(-1.36,.64),(-.9,.755),(0,.78),(1.0,.86),(1.9,.93),(2.24,.95)],[(-2.28,.43),(-2.0,.60),(-1.65,.755),(-1.36,.785),(-1.0,.755),(-.4,.71),(.2,.77),(.75,.88),(1.3,.905),(1.9,.905),(2.24,.90)],
      [(.08,.10),(.2,.02),(.33,.0),(.45,.07),(.6,.14)],[(.1,.22),(.35,.10),(.6,.02),(.85,.0),(.95,.03)],tal=(.40,.585),bug=.25,heck=.10,taille=.10,ecke=.07)
    def m(h,k):
        male(h,[(.13,.13),(.80,.13),(.74,.30),(.30,.34)],1,'Schwarz',VORN,.07); male(h,[(-.16,.12),(.16,.12),(0,.30)],1,'Kante',VORN,.02,beide=False)
        A=lambda n,c:n.y<-.10 and c.y<-1.8
        male(h,[(.42,.375),(.80,.425),(.81,.56),(.60,.50)],1,'Schwarz',A)
        for q in ([(.46,.392),(.62,.418),(.625,.440),(.50,.420)],[(.62,.418),(.695,.500),(.670,.508),(.600,.434)],[(.685,.488),(.80,.515),(.80,.540),(.690,.512)]): male(h,q,1,'Licht',A)
        male(h,[(.30,.40),(.84,.66),(.86,.72),(.52,.74)],0,'Schwarz',SEITE,.10); male(h,[(.38,.24),(.80,.26),(.80,.42),(.60,.42)],0,'Schwarz',SEITE,.06); male(h,[(-.93,.28),(-.72,.30),(-.80,.58),(-.93,.60)],0,'Schwarz',SEITE,.04)
        male(h,[(-.82,.56),(.82,.56),(.76,.84),(-.76,.84)],1,'Schwarz',HINTEN,.03); male(h,[(.18,.22),(.80,.28),(.72,.48),(.30,.48)],1,'Schwarz',HINTEN,.05)
        for q in ([(.32,.70),(.54,.735),(.54,.785),(.34,.745)],[(.54,.735),(.62,.62),(.66,.645),(.58,.785)],[(.62,.62),(.80,.655),(.80,.70),(.655,.668)]): male(h,q,1,'Ruecklicht',HINTEN)
        male(k,[(-.66,.80),(.42,.82),(.36,1.05),(-.02,1.08)],0,'Glas',SEITE,nur='Weiss'); male(k,[(.49,.83),(.95,.88),(.44,1.03)],0,'Schwarz',SEITE,nur='Weiss')
        for i in range(4): y=.82+i*.19; male(k,[(.0,y),(.34-i*.03,y+.07),(.34-i*.03,y+.17),(0,y+.10)],2,'Schwarz',OBEN,.03)
    return gt3neu(K,(-1.36,1.30),([(-1.28,.60),(-.98,.735),(-.48,.98),(-.05,1.125),(.22,1.155),(.7,1.11),(1.3,1.005),(1.85,.91),(2.05,.84)],[(-1.28,.58),(-.7,.735),(0,.785),(.6,.74),(1.3,.55),(2.05,.44)],.52,dict(neig=.27,bow=.07,p=4.2,yd=-.12)),
      (.35,-.28,.70),m,(1.14,.94,.33,-.20),speichen=6,wide=.045,hutze=True,heckrohr=((.13,.55),),canards=3,hauben=[([(.10,-1.62),(.44,-1.52),(.40,-1.22),(.10,-1.30)],'Schwarz'),([(.12,-1.50),(.42,-1.41),(.42,-1.375),(.12,-1.465)],'Kante')],zstoss=(.37,.52))

def neckar():      # Heckmotor: runde Augen auf hohen Kotfluegeln, abfallendes Dach, breite Hueften, Lichtband
    K=Karosse([(-2.22,.80),(-1.9,.955),(-1.25,1.00),(-.6,.945),(.2,.94),(.8,.99),(1.26,1.03),(1.8,1.0),(2.30,.86)],
      [(-2.22,.52),(-1.95,.615),(-1.5,.71),(-1.0,.80),(-.6,.86),(.3,.87),(1.2,.89),(1.9,.87),(2.30,.80)],[(-2.22,.56),(-2.0,.725),(-1.7,.825),(-1.35,.855),(-1.0,.835),(-.5,.805),(.1,.81),(.7,.895),(1.25,.945),(1.8,.915),(2.30,.80)],
      [(.08,.05),(.22,.0),(.42,.02),(.6,.12),(.85,.26)],[(.1,.16),(.35,.03),(.6,.0),(.8,.04)],tal=(.40,.62),bug=.30,heck=.24,taille=.085,ecke=.14)
    def m(h,k):
        male(h,[(-.46,.13),(.46,.13),(.40,.31),(-.40,.31)],1,'Schwarz',VORN,.06); male(h,[(.54,.14),(.82,.17),(.80,.35),(.52,.32)],1,'Schwarz',VORN,.06)
        A=lambda n,c:n.y<-.10 and c.y<-1.4
        male(h,oval(.655,.655,.125,.105),1,'Schwarz',A); male(h,oval(.655,.655,.108,.090),1,'Scheibe',A)
        for a,b in ((-.045,.036),(.045,.036),(-.045,-.036),(.045,-.036)): male(h,oval(.655+a,.655+b,.030,.024,0,10),1,'Licht',A)
        male(h,[(.52,.385),(.80,.41),(.80,.425),(.52,.40)],1,'Licht',VORN)
        male(h,[(-.86,.32),(-.70,.34),(-.66,.62),(-.80,.66)],0,'Schwarz',SEITE,.05); male(h,[(.52,.52),(.72,.55),(.74,.74),(.62,.74)],0,'Schwarz',SEITE,.07)
        male(h,[(-.80,.665),(.80,.665),(.80,.735),(-.80,.735)],1,'Schwarz',HINTEN,beide=False); male(h,[(.10,.688),(.79,.688),(.79,.712),(.10,.712)],1,'Ruecklicht',HINTEN); male(h,[(.58,.665),(.79,.665),(.79,.735),(.62,.735)],1,'Ruecklicht',HINTEN)
        male(h,[(.44,.26),(.80,.30),(.78,.48),(.50,.48)],1,'Schwarz',HINTEN,.05); male(h,[(-.36,.42),(.36,.42),(.32,.58),(-.32,.58)],1,'Schwarz',HINTEN,.05,beide=False)

        male(k,[(-.42,.865),(.52,.865),(.52,1.18),(.30,1.18),(.02,1.13)],0,'Glas',SEITE,nur='Weiss'); male(k,[(.58,.87),(1.12,.90),(.92,1.05),(.58,1.17)],0,'Glas',SEITE,nur='Weiss'); male(k,[(-.46,.98),(.46,.98),(.38,1.42),(-.38,1.42)],2,'Glas',lambda n,c:n.y>.12 and n.z>.3,beide=False)
        for i in range(3): y=1.50+i*.12; male(k,[(-.33+i*.02,y),(.33-i*.02,y),(.33-i*.02,y+.075),(-.33+i*.02,y+.075)],2,'Schwarz',OBEN,.03,beide=False)
    return gt3neu(K,(-1.25,1.26),([(-1.0,.72),(-.74,.845),(-.34,1.06),(.02,1.215),(.36,1.262),(.8,1.225),(1.3,1.09),(1.8,.94),(2.14,.80)],[(-1.0,.60),(-.4,.735),(.2,.775),(.9,.72),(1.5,.60),(2.14,.46)],.58,dict(neig=.27,bow=.11,p=3.7,yd=-.02)),
      (.36,-.06,.78),m,(1.23,.93,.33,-.20),rad=(.342,.356),speichen=5,wide=.05,heckrohr=((.09,.36),),hauben=[([(.08,-1.42),(.38,-1.34),(.34,-1.12),(.08,-1.18)],'Schwarz')],zstoss=(.46,.62))

def kea():         # Tropfenkabine, Augenhoehlen-Leuchten, tiefe Luftkanaele in den Tueren, Mittelrohre
    K=Karosse([(-2.32,.80),(-2.0,.955),(-1.36,1.00),(-.75,.94),(0,.93),(.65,.985),(1.32,1.025),(1.85,.985),(2.26,.86)],
      [(-2.32,.36),(-2.0,.47),(-1.36,.62),(-.95,.735),(0,.76),(1.2,.82),(1.9,.86),(2.26,.86)],[(-2.32,.40),(-2.08,.60),(-1.75,.785),(-1.4,.82),(-1.0,.74),(-.4,.665),(.2,.71),(.75,.865),(1.3,.91),(1.8,.88),(2.26,.80)],
      [(.08,.09),(.2,.01),(.32,.0),(.45,.08),(.7,.24)],[(.1,.22),(.35,.08),(.6,.0),(.85,.04)],tal=(.36,.575),bug=.30,heck=.20,taille=.14,ecke=.13)
    def m(h,k):
        A=lambda n,c:n.y<-.08 and c.y<-1.5
        male(h,[(-.34,.12),(.34,.12),(.26,.24),(-.26,.24)],1,'Schwarz',VORN,.06,beide=False); male(h,[(.42,.13),(.82,.16),(.80,.33),(.52,.29)],1,'Schwarz',VORN,.07)
        A=lambda n,c:n.y<-.08 and c.y<-1.8
        male(h,[(.46,.41),(.64,.40),(.81,.50),(.80,.62),(.68,.60),(.53,.52)],1,'Schwarz',A)
        for q in ([(.49,.420),(.64,.412),(.64,.436),(.505,.444)],[(.64,.412),(.795,.505),(.785,.530),(.64,.436)],[(.70,.545),(.78,.570),(.78,.600),(.70,.580)]): male(h,q,1,'Licht',A)
        male(h,[(-.70,.44),(.42,.52),(.62,.72),(.10,.66)],0,'Schwarz',SEITE,.07); male(h,[(.30,.24),(.80,.28),(.82,.46),(.55,.44)],0,'Schwarz',SEITE,.09); male(h,[(-.92,.26),(-.74,.28),(-.80,.56),(-.92,.62)],0,'Schwarz',SEITE,.04)
        male(h,[(-.80,.50),(.80,.50),(.79,.745),(-.79,.745)],1,'Schwarz',HINTEN,.012,beide=False)
        for q in ([(.34,.700),(.62,.700),(.62,.730),(.34,.730)],[(.62,.700),(.75,.610),(.785,.620),(.62,.730)],[(.75,.53),(.785,.53),(.785,.620),(.75,.610)]): male(h,q,1,'Ruecklicht',HINTEN)

        male(k,[(-.62,.80),(.46,.80),(.40,1.06),(.16,1.10),(-.10,1.07)],0,'Glas',SEITE,nur='Weiss'); male(k,[(.54,.82),(.98,.86),(.52,1.04)],0,'Glas',SEITE,nur='Weiss'); male(k,[(-.32,.86),(.32,.86),(.22,1.42),(-.22,1.42)],2,'Scheibe',lambda n,c:n.y>.08 and n.z>.3,beide=False)
    return gt3neu(K,(-1.36,1.32),([(-1.34,.58),(-1.02,.74),(-.52,1.0),(-.10,1.15),(.20,1.182),(.7,1.14),(1.3,1.01),(1.85,.88),(2.08,.80)],[(-1.34,.50),(-.7,.71),(-.1,.765),(.5,.69),(1.2,.47),(2.08,.28)],.50,dict(neig=.27,bow=.13,p=3.7,yd=-.14)),
      (.35,-.30,.71),m,(1.15,.93,.32,-.20),speichen=9,heckrohr=((.10,.61),),canards=2,hauben=[([(.09,-1.66),(.36,-1.56),(.33,-1.28),(.09,-1.36)],'Schwarz')],zstoss=(.36,.46))
