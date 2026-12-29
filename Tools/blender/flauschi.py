# Flauschi LMH: Katzen-Hypercar, eigene Figur und eigener Entwurf (keine geschuetzte Figur). Wird von build_cars.py eingebunden, Grundform aus lmp().
def flauschi():
    H=Haut(B(1.0,.86,.88),[(-2.5,.36),(-2.3,.45),(-2.0,.50),(-1.5,.50),(-.8,.51),(.4,.55),(1.4,.60),(2.48,.56)],[(-2.5,.38),(-2.3,.56),(-2.0,.70),(-1.5,.76),(-1.0,.66),(-.4,.50),(.2,.48),(.8,.66),(1.3,.79),(1.7,.80),(2.48,.64)],tal=(.34,.66),bug=.44,taille=.09,ecke=.16)
    r=lmp(H,1.575,.35,.815,(.50,1.04,0),([(.60,-2.15),(.64,-2.15),(.64,-2.10),(.60,-2.10)],[]),[((.40,.50),(.62,.58),.026),((.62,.58),(.84,.50),.026)],('schwan',1.0,.32,.90),None,schlitze=0,speichen=5,nase='glatt',canards=1)
    T={o.name.split('.')[0]:o for o in r}; body=T['Koerper']; lack=[i for i,m in enumerate(body.data.materials) if m.name.startswith('Lack')]
    bvh=BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices],[list(p.vertices) for p in body.data.polygons if p.material_index in lack])
    def auf(q,d,off):
        h,n,_,_=bvh.ray_cast(q-d*2,d)
        return None if h is None else h+(n if n.dot(d)<0 else -n)*off
    def fleck(c,rx,ry,d,m,off=.006,rot=0,n=32,K=6):
        "Ellipse entlang d auf den Lack gelegt; rx quer, ry hoch/laengs"
        d=d.normalized(); u=Vector((1,0,0)) if abs(d.x)<.7 else Vector((0,1,0)); u=(u-d*u.dot(d)).normalized(); w=d.cross(u); w=w if w.z>1e-4 or abs(w.z)<=1e-4 and w.y<0 else -w
        ro=math.radians(rot); u,w=u*math.cos(ro)+w*math.sin(ro),w*math.cos(ro)-u*math.sin(ro); v=[auf(c,d,off)]
        for k in range(1,K+1): v+=[auf(c+u*rx*k/K*math.cos(2*math.pi*i/n)+w*ry*k/K*math.sin(2*math.pi*i/n),d,off) for i in range(n)]
        if any(p is None for p in v): print('FLECK daneben',tuple(c),m); return None
        f=[(0,1+i,1+(i+1)%n) for i in range(n)]+[(1+k*n+i,1+(k+1)*n+i,1+(k+1)*n+(i+1)%n,1+k*n+(i+1)%n) for k in range(K-1) for i in range(n)]
        o=mesh('fl',v,f,m,60)
        if sum(p.normal.dot(d)*p.area for p in o.data.polygons)>0: o.data.flip_normals()
        return o
    def pfote(c,s,d,m='Weiss',rot=0):
        d=d.normalized(); u=Vector((0,1,0)) if abs(d.x)>.7 else Vector((1,0,0)); w=Vector((0,0,1)) if abs(d.x)>.7 else Vector((0,-1,0)); o=[fleck(c,s*.5,s*.4,d,m)]
        for a,b in ((-.62,.42),(-.22,.80),(.22,.80),(.62,.42)): o.append(fleck(c+u*a*s+w*b*s,s*.17,s*.23,d,m,K=3,n=18))
        return o
    # Bug: die flache Kappe durch ein gewoelbtes Gesicht in Wagenfarbe ersetzen
    bm=bmesh.new(); bm.from_mesh(body.data); bmesh.ops.delete(bm,geom=[f for f in bm.faces if len(f.verts)>30 and f.calc_center_median().y<-2.1],context='FACES'); bm.to_mesh(body.data); bm.free()
    w0=kurve(H.W,H.y0); us=[-1+2*i/40 for i in range(41)]; NZ=10; v=[]
    def bug(x,t):
        u=min(abs(x)/w0,1); zo=H.ort(x,H.y0+.002).z; return Vector((x,H.y0+H.bug*u**2.4-.055*math.sin(math.pi*t)*(1-u**4),H.z0+(zo-H.z0)*t))
    for t in range(NZ+1): v+=[bug(u*w0,t/NZ) for u in us]
    maske=mesh('mk',v,[(a*41+i,a*41+i+1,(a+1)*41+i+1,(a+1)*41+i) for a in range(NZ) for i in range(40)],'Lack',50)
    if sum(p.normal.y for p in maske.data.polygons)>0: maske.data.flip_normals()
    P=[maske]
    for s in (1,-1):
        a=Vector((s*.60,-2.06,.60)); neig=Vector((-s*.10,1,-.95))
        P+=[fleck(a,.235,.215,neig,'Schwarz',.004,s*12),fleck(a,.215,.195,neig,'Weiss',.008,s*12),fleck(a+Vector((-s*.015,0,0)),.170,.180,neig,'Auge',.012,s*12),fleck(a+Vector((-s*.02,0,0)),.055,.155,neig,'Pupille',.016)]
        P+=[fleck(a+Vector((s*.055,.05,.06)),.050,.050,neig,'Licht',.021),fleck(a+Vector((-s*.075,-.05,-.05)),.024,.024,neig,'Weiss',.021)]
        for k in (-1,0,1):      # Wimpern aussen, Schnurrhaare
            q=auf(a+Vector((s*.225,.03+k*.06,.03+k*.05)),neig,.0)
            if q: P.append(tube('wi',[q,q+Vector((s*.045,.03,.035+k*.01)),q+Vector((s*.075,.05,.075+k*.015))],.009,'Schwarz',5))
            P.append(tube('sh',[(s*.42,-2.44,.34+k*.035),(s*.72,-2.52,.35+k*.07),(s*1.06,-2.36,.34+k*.13)],.0075,'Weiss',5))
        P.append(fleck(Vector((s*.36,-2.36,.42)),.085,.05,Vector((0,1,-.6)),'Wange',.006))                      # rosige Wangen
        P+=pfote(Vector((s*.9,.05,.245)),.13,Vector((-s,0,0)))+pfote(Vector((s*.80,1.62,1)),.13,Vector((0,0,-1)))
    # Stupsnase und Maul
    n=auf(Vector((0,-2.40,.42)),Vector((0,1,-.7)),.0); print('NASE',n)
    P.append(loft('na',[(n.y-.10,.04,n.z-.05,n.z+.0),(n.y-.07,.095,n.z-.07,n.z+.03),(n.y+.06,.11,n.z-.05,n.z+.07)],'Nase',2.2,k=4))
    x=lambda sx,z: bug(sx,(z-H.z0)/(H.ort(sx,H.y0+.002).z-H.z0))+Vector((0,-.006,0)); P.append(tube('mu',[x(0,.345),x(0,.29)],.009,'Schwarz',6))
    for s in (1,-1): P.append(tube('mu',[x(0,.29),x(s*.06,.20),x(s*.20,.175),x(s*.30,.27)],.012,'Schwarz',6))
    P+=pfote(Vector((0,-1.45,1)),.17,Vector((0,0,-1)))
    # Ohren auf dem Dach: gebogen, innen weiss
    O={1:[],-1:[]}
    for s in (1,-1):
        def ohr(k,dy,m,z0,h):
            ringe=[]; 
            for t in (0,.25,.5,.75,.92,1):
                b=.165*k*(1-t**1.7)+.006; ringe.append([(s*(.265+.05*t)+b*math.cos(q),.02+dy+.10*t+max(.045*k*(1-t*.7),.004)*math.sin(q)+.03*k*(math.cos(q)**2)*(1-t),z0+h*t) for q in [2*math.pi*i/20 for i in range(20)]])
            fuss=[]      # unterer Ring folgt dem Dach, sonst haengt das Ohr ins Cockpit
            for p in ringe[0]:
                g=[h for h,n,_,_ in [bvh.ray_cast(Vector((p[0],p[1],2)),Vector((0,0,-1)))] if h is not None and h.z>.85]; fuss.append(g[0].z-.006 if g else None)
            print('OHR',k,[round(z,2) if z else None for z in fuss]); tief=min(z for z in fuss if z); fuss=[z or tief for z in fuss]; sp=z0+h
            ringe=[[(p[0],p[1],fuss[i]+(sp-fuss[i])*t) for i,p in enumerate(q)] for q,t in zip(ringe,(0,.25,.5,.75,.92,1))]
            v=[p for q in ringe for p in q]; f=[(a*20+i,a*20+(i+1)%20,(a+1)*20+(i+1)%20,(a+1)*20+i) for a in range(5) for i in range(20)]+[tuple(range(100,120))]
            return mesh('oh',v,f,m,60)
        O[s]=[ohr(1,0,'Lack',.90,.40),ohr(.66,-.034,'Weiss',.95,.26)]
    # Schleife am Heckfluegel
    S=[]; c=Vector((0,2.40,1.13))
    for s in (1,-1):
        v=[]; N=16
        for t in (0,.25,.55,.85,1):
            h=.035+.115*math.sin(min(t*1.25,1)*math.pi/2)*(1 if t<1 else .82); d=.03+.045*math.sin(t*math.pi); v+=[(s*(.03+.27*t),c.y+d*math.sin(2*math.pi*i/N),c.z+.03*t+h*math.cos(2*math.pi*i/N)) for i in range(N)]
        S.append(mesh('sl',v,[(a*N+i,a*N+(i+1)%N,(a+1)*N+(i+1)%N,(a+1)*N+i) for a in range(4) for i in range(N)]+[tuple(range(N)),tuple(range(4*N,5*N))],'Beere',50))
        S.append(tube('sb',[(s*.02,c.y+.03,c.z-.02),(s*.09,c.y+.08,c.z-.10),(s*.15,c.y+.09,c.z-.22)],.022,'Beere',8))
    S.append(box('sk',(-.05,c.y-.055,c.z-.05),(.05,c.y+.055,c.z+.05),'Weiss',.025))
    aus=[join([body]+[p for p in P if p],'Koerper'),join([T['TEIL_Fluegel']]+S,'TEIL_Fluegel'),join(O[1],'TEIL_OhrL'),join(O[-1],'TEIL_OhrR')]+[o for k,o in T.items() if k not in('Koerper','TEIL_Fluegel')]
    for o in aus:      # weisse Felgen
        if o.name.startswith('WHEEL'):
            for i,m in enumerate(o.data.materials):
                if m.name.startswith('FelgeDunkel'): o.data.materials[i]=mat('Weiss')
    return aus
