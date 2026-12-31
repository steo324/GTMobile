# ======================= Einzelteile und gebackenes Licht fuer die Innenraeume (0.29) =======================
# Wird nach innen.py eingebunden. Die Teile schmiegen sich an die vorhandene Schale: Strahlen aus der Kabine suchen die Oberflaeche.
# Scheitelfarbe: R = Verdeckung (Ecken, Fugen), G = freier Himmel durch die Scheiben, B = Licht der Leuchtleisten (Entfernung und Winkel eingerechnet).
from mathutils.bvhtree import BVHTree
import random

def treffer(T,o,d,weit=2.):
    h=T.ray_cast(Vector(o),Vector(d).normalized(),weit); return h[0]
def schmieg(T,U,V,strahl,m,dick=.006,rund=.004,sprung=.05,nu=None,nv=None,name='sm'):
    "Flaeche auf der Schale: strahl(u,v) -> (Ursprung, Richtung). Nimmt das laengste zusammenhaengende Stueck, None wenn nichts passt"
    nu=nu or max(3,int(abs(U[1]-U[0])/.016)); nv=nv or max(2,int(abs(V[1]-V[0])/.03)); us=[U[0]+(U[1]-U[0])*i/nu for i in range(nu+1)]; vs=[V[0]+(V[1]-V[0])*j/nv for j in range(nv+1)]; S=[]
    for u in us:
        r=[]
        for v in vs:
            o,d=strahl(u,v); o=Vector(o); d=Vector(d).normalized(); h=treffer(T,o,d); r.append(None if h is None else (o,d,(h-o).length))
        S.append(None if any(q is None for q in r) or any(abs(a[2]-b[2])>sprung for a,b in zip(r,r[1:])) else r)
    best=(0,0); i=0
    while i<=nu:
        if S[i] is None: i+=1; continue
        k=i
        while k<nu and S[k+1] is not None and max(abs(a[2]-b[2]) for a,b in zip(S[k],S[k+1]))<sprung: k+=1
        if k-i>best[1]-best[0]: best=(i,k)
        i=k+1
    a,b=best
    if b-a<2: return None
    D=[[q[2] for q in S[i]] for i in range(a,b+1)]
    for _ in range(3): D=[[(D[max(i-1,0)][j]+D[min(i+1,len(D)-1)][j]+D[i][max(j-1,0)]+D[i][min(j+1,nv)]+2*D[i][j])/6 for j in range(nv+1)] for i in range(len(D))]
    for i in range(len(D)):      # Glaetten darf nie in die Schale druecken
        for j in range(nv+1): D[i][j]=min(D[i][j],S[a+i][j][2])
    R=[[S[a+i][j][0]+S[a+i][j][1]*(D[i][j]-dick) for j in range(nv+1)] for i in range(len(D))]; n1,n2=len(D),nv+1
    v=[p for r in R for p in r]; f=[(i*n2+j,(i+1)*n2+j,(i+1)*n2+j+1,i*n2+j+1) for i in range(n1-1) for j in range(nv)]
    um=[(i,0) for i in range(n1)]+[(n1-1,j) for j in range(1,n2)]+[(i,n2-1) for i in range(n1-2,-1,-1)]+[(0,j) for j in range(n2-2,0,-1)]; k=len(v)
    mi=sum(v,Vector())/len(v)
    for i,j in um:       # Rand: nach aussen gerundet und in die Schale hinein
        p=R[i][j]; d=S[a+i][j][1]; w=(p-mi); w=(w-d*w.dot(d)).normalized(); v+=[p+w*rund*.7+d*rund*.35,p+w*rund+d*(dick+.012)]
    N=len(um)
    for q in range(N):
        i,j=um[q]; i2,j2=um[(q+1)%N]; A,B=i*n2+j,i2*n2+j2; q2=(q+1)%N; f+=[(A,B,k+q2*2,k+q*2),(k+q*2,k+q2*2,k+q2*2+1,k+q*2+1)]
    o=mesh(name,[tuple(p) for p in v],f,m,50); o['bahn']=[c for r in R for c in r[nv//2]]; o['oben']=[c for r in R for c in r[nv]]; o['unten']=[c for r in R for c in r[0]]
    d=S[a][0][1]; g=sum((p.normal.dot(d)*p.area for p in o.data.polygons))
    if g>0: o.data.flip_normals()
    return o
def bahn(o,art='bahn'): q=list(o[art]); return [Vector(q[i:i+3]) for i in range(0,len(q),3)]
def linie(pts,r,m,ab=(0,0,0)):
    return tube('li',[p+Vector(ab) for p in pts],r,m,6) if len(pts)>2 else None

def wechsel(p,ak,art):
    "Schalthebel mit Balg und Knauf"
    x,y,z=p; o=[loft('ba',[(-.0,.034,-.036,.036),(.02,.030,-.032,.032),(.05,.018,-.02,.02),(.075,.009,-.010,.010)],'I_Leder_schwarz',3.2,n=24,k=3)]; setz(o,Matrix.Rotation(math.pi/2,4,'X'))
    r=[loft('ri',[(-.002,.044,-.050,.050),(.004,.044,-.050,.050),(.006,.038,-.044,.044)],'I_Metall_alu',4,n=32,k=1)]; setz(r,Matrix.Rotation(math.pi/2,4,'X')); o+=r
    o.append(tube('sh',[(0,0,.06),(0,.004,.10),(0,.006,.135)],.0055,'I_Metall_chrom',10)); v,fc,_=lathe([(0,.008),(.012,.017),(.030,.0215),(.046,.018),(.055,.009),(.057,.0005)],'x',20); k=mesh('kn',[(b,c+.006,a+.122) for a,b,c in v],fc,{'klassik':'I_Glanz_holz' if ak in('holz','braun','tan') else 'I_Glanz_schwarz','renn':'I_Metall_alu'}.get(art,'I_Leder_schwarz'),50); o.append(k)
    if art=='modern':
        k=ring(.0218,.0012,'I_Gurt_'+(ak if ak!='schwarz' else 'grau'),n=20,k=5); setz([k],Matrix.Translation((0,.006,.153))@Matrix.Rotation(math.pi/2,4,'X')); o.append(k)
    return setz([q for q in o if q],Matrix.Translation((x,y,z))@Matrix.Rotation(math.radians(8),4,'X'))
def pedale(x,y,z):
    o=[]
    for i,(dx,w,h) in enumerate(((-.085,.028,.05),(.0,.032,.055),(.085,.022,.095))):
        o.append(box('pe',(x+dx-w,y-.004,z),(x+dx+w,y+.004,z+h),'I_Metall_alu',.003)); o.append(tube('pa',[(x+dx,y-.004,z+h*.5),(x+dx,y-.06,z+.12),(x+dx,y-.10,z+.24)],.007,'I_Metall_dunkel',8))
        for j in range(4): o.append(box('gu',(x+dx-w*.8,y+.003,z+h*(.16+j*.2)),(x+dx+w*.8,y+.0062,z+h*(.16+j*.2)+.004),'I_Kunststoff_schwarz',0))
    return o
def lautsprecher(p,n,r,m='I_Metall_dunkel'):
    o=[ring(r,.004,'I_Metall_alu',n=32,k=6),zyl(r,.003,m,32,.1)]
    for a in range(1,4):
        for i in range(a*8): w=2*math.pi*i/(a*8)+a*.2; o.append(zyl(r*.045,.0042,'I_Kunststoff_schwarz',6,.1,(math.sin(w)*r*a*.27,0,math.cos(w)*r*a*.27)))
    q=Vector((0,1,0)).rotation_difference(Vector(n).normalized()); return setz(o,Matrix.Translation(p)@q.to_matrix().to_4x4())
def tuer(T,C,XM,zb,s,art,ak):
    "Tuerverkleidung auf der Seite s: Einsatz, Armlehne, Griff, Lautsprecher, Leuchtleiste"
    o=[]; st=lambda y,z:((s*.12,y,z),(s,0,0)); y0,y1=C.y+.02,C.y+.66
    if art=='renn':
        e=schmieg(T,(y0,y1),(zb+.22,C.z-.05),st,'I_Carbon_anthrazit',.008,.006,.09); 
        if e:
            o.append(e); q=bahn(e); i=len(q)//3; p=q[i]; g='I_Gurt_'+(ak if ak!='schwarz' else 'rot'); o.append(tube('zi',[p+Vector((0,-.05,.05)),p+Vector((-s*.035,-.02,.035)),p+Vector((-s*.04,.03,.02)),p+Vector((0,.07,.01))],.008,g,8))
            for y in (0,-1):
                for z in ('oben','unten'): w=bahn(e,z)[y]; k=zyl(.006,.003,'I_Metall_chrom',10); setz([k],Matrix.Translation(w+Vector((0,.02 if y==0 else -.02,-.02 if z=='oben' else .02)))@Matrix.Rotation(s*math.pi/2,4,'Z')); o.append(k)
        return o
    L='I_Leder_'+(ak if ak in('tan','braun','creme','rosa') else 'schwarz'); I=L if art=='klassik' else 'I_Alcantara_anthrazit'
    e=schmieg(T,(y0,y1),(C.z-.165,C.z-.055),st,I,.010,.007,.07)
    if e:
        o.append(e); na='I_Gurt_'+(ak if ak not in('schwarz','holz') else 'grau')
        for z,d in (('oben',-.010),('unten',.010)): o.append(naht([p+Vector((-s*.0012,0,d)) for p in bahn(e,z)],na))
        if art=='klassik':
            q=bahn(e,'oben'); u=bahn(e,'unten')
            for i in range(1,len(q)-1,1): o.append(linie([q[i]+Vector((0,0,-.006)),(q[i]+u[i])/2+Vector((-s*.001,0,0)),u[i]+Vector((0,0,.006))],.0016,'I_Kunststoff_schwarz'))
        else: o.append(linie([p+Vector((-s*.0005,0,-.011)) for p in bahn(e,'unten')],.0022,'I_Licht_'+(ak if ak in('rot','blau','orange','gruen','rosa') else 'eis')))
    t=schmieg(T,(y0,y1+.02),(C.z-.030,C.z-.012),st,'I_Glanz_holz' if art=='klassik' and ak in('holz','braun','tan') else 'I_Metall_alu' if art=='klassik' else 'I_Carbon_anthrazit',.006,.004,.07,nv=2)
    if t: o.append(t)
    a=schmieg(T,(C.y+.18,y1+.04),(C.z-.225,C.z-.185),st,L if art=='klassik' else 'I_Leder_schwarz',.050,.012,.08,nv=2)
    if a:
        o.append(a); q=bahn(a,'oben')
        if art=='modern':
            for i in range(4): p=q[1]+(q[2]-q[1])*(i*.9); o.append(box('fh',(p.x-.012 if s<0 else p.x-.002,p.y-.009,p.z+.004),(p.x+.002 if s<0 else p.x+.012,p.y+.009,p.z+.010),'I_Metall_dunkel',.002))
    h=treffer(T,(s*.12,C.y+.16,C.z-.085),(s,0,0))
    if h:
        x=h.x-s*.013; o.append(loft('gm',[(-.045,.004,-.017,.017),(.045,.004,-.017,.017)],'I_Kunststoff_schwarz',5,n=20,k=1,xc=0)); setz(o[-1:],Matrix.Translation((x,h.y,h.z))); o.append(tube('gr',[(x-s*.002,h.y-.035,h.z),(x-s*.020,h.y-.01,h.z),(x-s*.018,h.y+.03,h.z-.002)],.0055,'I_Metall_chrom',10))
    h=treffer(T,(s*.12,C.y+.04,zb+.27),(s,0,0))
    if h and art=='modern': o+=lautsprecher(h-Vector((s*.006,0,0)),(-s,0,.12),.070)
    if h and art=='klassik':
        k=[zyl(.016,.010,'I_Metall_chrom',20),tube('ku',[(0,.012,0),(.03,.018,.045),(.045,.020,.085)],.0045,'I_Metall_chrom',8),zyl(.010,.028,'I_Glanz_schwarz',14,.3,(.045,.018,.085))]; h2=treffer(T,(s*.12,C.y+.30,C.z-.27),(s,0,0))
        if h2: o+=setz(k,Matrix.Translation(h2-Vector((s*.002,0,0)))@Matrix.Rotation(s*math.pi/2,4,'Z'))
    return o
def kaefig(T,C,XM,zb,ak,R,P0):
    "Ueberrollkaefig an der Innenseite der Schale"
    o=[]; m='I_Glanz_'+{'rot':'weiss','schwarz':'grau'}.get(ak,'grau'); mi=Vector((0,C.y+.45,C.z+.02)); r=.019
    def dach(x,ya,yb,zu=.034):      # erster Punkt unter dem Dach von vorn gesehen
        for i in range(41):
            y=ya+(yb-ya)*i/40; h=treffer(T,(x,y,C.z+.08),(0,0,1),.8)
            if h and h.z>ZM-.10: return Vector((x,y+.02*(1 if yb>ya else -1),h.z-zu))
        return None
    ZM=max(p.z for p in P0)
    P={}
    for s in (1,-1):
        vo=hi=None
        for x in (.60,.57,.54,.51,.48,.45,.42,.38):
            vo=dach(s*x,C.y-.45,C.y+.55); hi=dach(s*x,C.y+.95,C.y+.4)
            if vo and hi and hi.y-vo.y>.3 and abs(vo.z-hi.z)<.10: break
            vo=None
        if not vo: print('KAEFIG fehlt',s); continue
        bv=treffer(T,(s*.15,C.y-.02,zb+.20),(s,0,0)); tv=treffer(T,(s*.20,C.y+.20,C.z-.02),(s,0,0)); bh=treffer(T,(s*.15,C.y+.98,zb+.20),(s,0,0))
        if not tv: continue
        tv.y=C.y+.02; tv.x=s*max(abs(tv.x),abs(C.x)+R+.10); bv=Vector((tv.x,C.y-.02,zb+.20))
        bv-=Vector((s*.04,0,.12)); tv-=Vector((s*.035,0,0)); bh=(bh-Vector((s*.05,0,.12))) if bh else Vector((s*.55,C.y+.98,zb+.06)); P[s]=(vo,hi)
        o.append(tube('ka',[bv,tv,tv+(vo-tv)*.55,vo,vo+(hi-vo)*.12,vo+(hi-vo)*.6,hi],r,m,24)); o.append(tube('kb',[hi,hi+(bh-hi)*.15,bh],r,m,14))
        a=tv+Vector((0,.02,-.16)); b=Vector((bh.x,C.y+.96,zb+.24)); c=bv+Vector((0,0,.18)); d=Vector((bh.x,C.y+.96,C.z-.10)); o.append(tube('kd',[a,(a+b)/2,b],r*.9,m,12)); o.append(tube('ke',[c,(c+d)/2,d],r*.9,m,12))
        o.append(tube('kp',[vo+(hi-vo)*.25,vo+(hi-vo)*.55,vo+(hi-vo)*.9],r*1.4,'I_Alcantara_schwarz',24))
        for t in (.27,.86): o.append(tube('ks',[vo+(hi-vo)*t,vo+(hi-vo)*(t+.018),vo+(hi-vo)*(t+.036)],r*1.47,'I_Gurt_'+(ak if ak!='schwarz' else 'rot'),12))
    if len(P)==2:
        # vorn kein Querholm: er laege genau in der Sicht
        o.append(tube('kh',[P[1][1],(P[1][1]+P[-1][1])/2,P[-1][1]],r*.9,m,12))
    return o

def kaefig_gt3(T,C,ak):
    "Kaefig der eigenen GT3: Streben an den A-Saeulen, unter der Dachkante nach hinten, Buegel und Kreuz hinter dem Sitz (Kopf bei etwa C.y+.55)"
    o=[]; m='I_Glanz_'+{'rot':'weiss'}.get(ak,'grau'); r=.017; H={}
    for s in (1,-1):
        q=[]
        for i in range(26):      # Dachkante von vorn nach hinten: so weit aussen, wie ueber der Strebe noch Platz ist
            y=C.y-.40+i*.055; b=None
            for x in (.56,.53,.50,.47,.44,.41,.38,.35):
                h=treffer(T,(s*x,y,C.z+.06),(0,0,1),.8)
                if h and h.z>C.z+.17: b=Vector((s*(x-.01),y,h.z-.034)); break
            if b is None:
                if q: break
                continue
            q.append(b)
        if len(q)<8: print('KAEFIG kurz',s,len(q)); continue
        for _ in range(6): q=[q[0]]+[(a+2*b+c)/4 for a,b,c in zip(q,q[1:],q[2:])]+[q[-1]]
        f=q[0]; fuss=Vector((s*.585,f.y-.10,C.z-.14)); o.append(tube('ka',[Vector((s*.585,f.y-.10,.16)),fuss,fuss+(f-fuss)*.6]+q[::3]+[q[-1]],r,m,40))
        k=min(q,key=lambda p:abs(p.y-C.y-.92)); H[s]=k if k.y>C.y+.80 else None
        if H[s]:
            u=Vector((s*.56,k.y+.03,.16)); o.append(tube('kb',[k,k+Vector((s*.03,.01,-.16)),u],r,m,16)); o.append(tube('kp',[p for p in q if C.y+.50<p.y<C.y+.90][::2],r*1.25,'I_Alcantara_schwarz',24))
    if H.get(1) and H.get(-1):
        a,b=H[1],H[-1]; o.append(tube('kh',[a,(a+b)/2,b],r,m,12))
        for p,q in ((a,-1),(b,1)): z=Vector((q*.54,a.y+.03,.45)); o.append(tube('kd',[p,(p+z)/2,z],r*.9,m,12))
    return [q for q in o if q]

def detail(id,art,ak,C,R,T,zhab,P,TG,sitze):
    "Alle Zusatzteile eines Autos"
    o=[]; vorn=lambda x,z:((x,C.y+.10,z),(0,-1,0)); lic='I_Licht_'+(ak if ak in('rot','blau','orange','gruen','rosa','gelb') else 'eis')
    if zhab:
        XM=max(p.x for p in P); zb=min(p.z for p in P); 
        for s in (1,-1): o+=tuer(T,C,XM,zb,s,art,ak)
        # Zierleiste am Armaturenbrett, links und rechts der Mitte
        zm={'klassik':'I_Glanz_holz' if ak in('holz','braun','tan','creme') else 'I_Metall_dunkel'}.get(art,'I_Carbon_anthrazit')
        for s in ((1,-1) if art=='klassik' else (-1,)):
            U=(s*.155,s*(XM-.10)); e=schmieg(T,U,(C.z-.030,C.z+.010),vorn,zm,.010,.004,.022,nv=3)
            if e and e.dimensions.x<=(.22 if s<0 else .34): bpy.data.objects.remove(e); e=None
            if e:
                o.append(e)
                if art!='klassik': o.append(linie([p+Vector((0,.0015,-.007)) for p in bahn(e,'unten')],.0020,lic))
                else: o.append(linie([p+Vector((0,.001,.004)) for p in bahn(e,'oben')],.0018,'I_Metall_chrom')); o.append(linie([p+Vector((0,.001,-.004)) for p in bahn(e,'unten')],.0018,'I_Metall_chrom'))
        # Doppelnaht auf der Oberkante
        if art!='renn':
            for dz in (0,.012):
                q=[]
                for i in range(49):
                    x=-XM+.10+(2*XM-.20)*i/48; kante=treffer(T,(x,C.y+.10,C.z+.005),(0,-1,0))
                    if kante is None: continue
                    h=treffer(T,(x,kante.y-.045-dz,C.z+.22),(0,0,-1))
                    if h and C.z-.02<h.z<C.z+.14: q.append(h+Vector((0,0,.0008)))
                    elif len(q)>8: o.append(naht(q,'I_Gurt_'+(ak if ak not in('schwarz','holz') else 'grau'))); q=[]
                    else: q=[]
                if len(q)>8: o.append(naht(q,'I_Gurt_'+(ak if ak not in('schwarz','holz') else 'grau')))
        # Mitteltunnel
        unten=lambda y,x:((x,y,C.z-.06),(0,0,-1)); t=treffer(T,(0,C.y+.20,C.z-.06),(0,0,-1)); zt=t.z if t else zb+.12
        if zt<C.z-.40 and art!='renn':       # kein Tunnel vorhanden: Konsole bauen
            zt=C.z-.36; o.append(loft('kt',[(C.y-.16,.085,zb,zt-.01),(C.y-.10,.095,zb,zt),(C.y+.55,.095,zb,zt),(C.y+.60,.085,zb,zt-.01)],'I_Leder_schwarz',7,n=36,k=2))
        else:
            e=schmieg(T,(C.y-.02,C.y+.40),(-.055,.055),unten,'I_Carbon_anthrazit' if art!='klassik' else 'I_Leder_schwarz',.006,.005,.05,nv=4)
            if e: o.append(e); zt=max(p.z for p in bahn(e))
        if art=='renn':
            zt=min(max(zt,zb+.10),C.z-.36); o.append(box('sk',(-.045,C.y+.02,zt-.01),(.045,C.y+.20,zt+.09),'I_Carbon_anthrazit',.01)); o.append(tube('sq',[(0,C.y+.10,zt+.08),(0,C.y+.105,zt+.20),(.0,C.y+.115,zt+.30)],.009,'I_Metall_alu',12)); o.append(zyl(.018,.05,'I_Alcantara_schwarz',18,.4,(0,0,0))); setz(o[-1:],Matrix.Translation((0,C.y+.117,zt+.29))@Matrix.Rotation(math.pi/2,4,'X'))
            if id=='Rallye': o.append(tube('hb',[(-.07,C.y+.16,zt+.05),(-.07,C.y+.18,zt+.22),(-.07,C.y+.20,zt+.36)],.010,'I_Metall_dunkel',12)); o.append(tube('hg',[(-.07,C.y+.186,zt+.26),(-.07,C.y+.195,zt+.31),(-.07,C.y+.20,zt+.37)],.016,'I_Gurt_rot',12))
            o.append(tube('sl',[(-.25,C.y-.08,C.z-.02),(-.16,C.y+.10,C.z-.16),(-.10,C.y+.40,C.z-.10),(.02,C.y+.72,C.z+.02)],.022,'I_Kunststoff_schwarz',12)); o+=pedale(C.x,C.y-.40,zb+.10); o+=kaefig(T,C,XM,zb,ak,R,P)
        else:
            o+=wechsel((0,C.y+.13,zt+.002),ak,art); k=[]
            if art=='modern':
                for i in range(4): k+=knopf(-.030+.020*i,.0,.0062,('schwarz','schwarz','schwarz',ak if ak in IF else 'rot')[i])
                k+=[ring(.030,.003,'I_Metall_alu',n=28,k=6)]; setz(k[-1:],Matrix.Translation((0,0,-.09))); k+=[zyl(.022,.012,'I_Metall_dunkel',24,.2,(0,0,-.09)),ring(.0225,.0009,lic,n=28,k=5)]; setz(k[-1:],Matrix.Translation((0,.0125,-.09)))
                o+=setz(k,Matrix.Translation((0,C.y+.21,zt+.003))@Matrix.Rotation(math.pi/2,4,'X'))
                o.append(loft('al',[(C.y+.36,.060,zt-.01,zt+.055),(C.y+.40,.075,zt-.01,zt+.075),(C.y+.62,.075,zt-.01,zt+.075),(C.y+.66,.065,zt-.01,zt+.06)],'I_Leder_schwarz',5,n=32,k=3))
                for s in (1,-1): o.append(naht([(s*.052,C.y+.385+i*.02,zt+.0757) for i in range(13)],'I_Gurt_'+(ak if ak!='schwarz' else 'grau')))
            else:
                o.append(tube('hb',[(.055,C.y+.44,zt+.0),(.055,C.y+.36,zt+.045),(.055,C.y+.27,zt+.075)],.008,'I_Metall_chrom',10)); o.append(tube('hg',[(.055,C.y+.35,zt+.049),(.055,C.y+.31,zt+.064),(.055,C.y+.265,zt+.077)],.013,'I_Leder_schwarz',12))
                h=treffer(T,(0,C.y+.10,C.z-.115),(0,-1,0))
                if h:          # Radio mit beleuchteter Skala
                    k=[box('ra',(-.088,-.03,-.026),(.088,.006,.026),'I_Metall_dunkel',.004),box('sk',(-.050,.005,-.004),(.050,.0068,.016),'I_Licht_creme',.001)]
                    for i in range(5): k.append(box('rt',(-.048+i*.0195,.004,-.020),(-.032+i*.0195,.012,-.010),'I_Kunststoff_creme',.002))
                    for s in (1,-1): k+=[zyl(.013,.018,'I_Metall_chrom',20,.2,(s*.070,.005,0))]
                    for i in range(1,12): k.append(box('st',(-.050+i*.0083,.0066,.002),(-.0494+i*.0083,.0072,.010 if i%2 else .014),'I_Kunststoff_schwarz',0))
                    o+=setz(k,Matrix.Translation((0,h.y+.012,h.z)))
            o+=pedale(C.x,C.y-.40,zb+.08)
        # Sonnenblenden, Dachkonsole
        for s in (1,-1):
            a=[treffer(T,(s*(.34+dx),C.y+dy,C.z+.10),(0,0,1)) for dx in (-.14,.14) for dy in (.12,.26)]
            if all(a) and art!='renn' and max(q.z for q in a)-min(q.z for q in a)<.12:
                v=[]; 
                for q,(sx,sy) in zip(a,((-1,-1),(-1,1),(1,-1),(1,1))): v+=[q-Vector((0,0,.010)),q-Vector((0,0,.024))]
                b=mesh('sb',[tuple(q) for q in v],[(0,2,6,4),(1,5,7,3),(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6)],'I_Alcantara_grau',30); md=b.modifiers.new('b','BEVEL'); md.width=.006; md.segments=2; apply(b); o.append(smooth(b,60))
        a=treffer(T,(0,C.y+.24,C.z+.10),(0,0,1))
        if a and art=='modern':
            k=[loft('dk',[(-.05,.050,-.012,.002),(.05,.055,-.014,.002)],'I_Kunststoff_anthrazit',5,n=28,k=1)]+[box('dl',(x-.012,-.02,-.0155),(x+.012,.02,-.012),'I_Licht_creme',.002) for x in (-.026,.026)]; o+=setz(k,Matrix.Translation(a))
    else:      # eigene Entwuerfe: Seitenwaende bis zur Scheibenkante, damit man nicht mehr von innen auf den Lack schaut
        for s in (() if id in ("Hyper","Nova") else (1,-1)):
            ys=[C.y-.30+i*.035 for i in range(36)]; v=[]; sp=[]
            for y in ys:
                o0=Vector((0,y,0)); zmax=None
                for j in range(60):
                    z=.16+j*.0125; hg=TG.ray_cast(Vector((s*.05,y,z)),Vector((s,0,0)),1.2) if TG else (None,)*4; hb=T.ray_cast(Vector((s*.05,y,z)),Vector((s,0,0)),1.2)
                    if hb[0] is None or (hg[0] is not None and hg[3]<hb[3]) or z>C.z+(.12 if art!='formel' else .06): break
                    zmax=z
                if zmax is None or zmax<.28: 
                    if len(sp)>5: break
                    sp=[]; continue
                sp.append((y,zmax-.004))
            if len(sp)<6: continue
            import numpy as np      # ruhige Kante: Parabel durch die gefundenen Punkte
            yy=np.array([q[0] for q in sp]); zq=np.array([q[1] for q in sp]); gut=np.ones(len(yy),bool)
            for _ in range(3): k=np.polyfit(yy[gut],zq[gut],2); d=zq-np.polyval(k,yy); gut=np.abs(d)<=max(.012,1.2*np.std(d[gut]))
            zz=[min(float(q),float(np.percentile(zq,60))+.012) for q in np.polyval(k,yy)]
            nv=9; X=[]
            for (y,_),zo in zip(sp,zz):
                r=[]
                for j in range(nv+1): z=.14+(zo-.14)*j/nv; h=T.ray_cast(Vector((s*.05,y,z)),Vector((s,0,0)),1.2)[0]; r.append(min(abs(h.x) if h else .6,.80)-.018)
                X.append(r)
            for _ in range(14): X=[[min(X[i][j]+.004,(X[max(i-1,0)][j]+X[min(i+1,len(X)-1)][j]+X[i][max(j-1,0)]+X[i][min(j+1,nv)]+2*X[i][j])/6) for j in range(nv+1)] for i in range(len(X))]
            if id in GT3NEU: X=[[min(q,.600) for q in r] for r in X]
            for i in range(len(X)): X[i]=[max(q,.17 if art=='formel' else .40) for q in X[i]]
            v=[(s*X[i][j],sp[i][0],.14+(zz[i]-.14)*j/nv) for i in range(len(X)) for j in range(nv+1)]; n2=nv+1; f=[(i*n2+j,(i+1)*n2+j,(i+1)*n2+j+1,i*n2+j+1) for i in range(len(X)-1) for j in range(nv)]
            for za,zb_,m in ((0,5,'I_Carbon_anthrazit'),(5,nv,'I_Alcantara_schwarz')):
                w=mesh('wa',v,[q for q in f if za<=q[0]%n2<zb_],m,60); g=sum(p.normal.x*s*p.area for p in w.data.polygons)
                if g>0: w.data.flip_normals()
                bm=bmesh.new(); bm.from_mesh(w.data); bmesh.ops.delete(bm,geom=[q for q in bm.verts if not q.link_faces],context='VERTS'); bm.to_mesh(w.data); bm.free(); o.append(w)
            k5=[Vector((s*(X[i][5]-.002),sp[i][0],.14+(zz[i]-.14)*5/nv)) for i in range(len(X))]; o.append(linie(k5,.0030,lic)); o.append(linie([Vector((s*(X[i][nv]-.003),sp[i][0],zz[i])) for i in range(len(X))],.009,'I_Alcantara_schwarz')); o.append(naht([p+Vector((-s*.0015,0,.012)) for p in k5],'I_Gurt_'+ak))
            i=min(range(len(X)),key=lambda i:abs(sp[i][0]-C.y-.18)); p=k5[i]; o.append(tube('zi',[p+Vector((s*.004,-.07,.04)),p+Vector((-s*.03,-.03,.035)),p+Vector((-s*.03,.03,.025)),p+Vector((s*.004,.07,.02))],.007,'I_Gurt_'+ak,8))
            if TG:      # Tuerbruestung: von der Wand bis zur Scheibe
                b=[]
                for (y,_),z,r in zip(sp,zz,X): h=TG.ray_cast(Vector((s*.05,y,z+.03)),Vector((s,0,0)),1.2)[0]; b.append((y,z,r[nv],min(max((abs(h.x) if h else r[nv]+.03)-.004,r[nv]+.01),r[nv]+.22)))
                for _ in range(4): b=[(q[0],q[1],q[2],(b[max(i-1,0)][3]+2*q[3]+b[min(i+1,len(b)-1)][3])/4) for i,q in enumerate(b)]
                v=[]
                for y,z,xa,xb in b: v+=[(s*xa,y,z),(s*(xa*.6+xb*.4),y,z+.012),(s*xb,y,z+.010)]
                w=mesh('br',v,[(i*3+j,i*3+3+j,i*3+4+j,i*3+1+j) for i in range(len(b)-1) for j in (0,1)],'I_Alcantara_schwarz',60)
                if sum(p.normal.z*p.area for p in w.data.polygons)<0: w.data.flip_normals()
                o.append(w)
        if id in GT3NEU:
            o+=kaefig_gt3(T,C,ak)
        if id=='Prototyp':
            e=schmieg(T,(C.y-.14,C.y+.60),(-.40,.40),lambda y,x:((x,y,C.z-.13),(0,0,-1)),'I_Carbon_anthrazit',.012,.004,.12)
            if e: o.append(e)
        if art!='formel': o+=pedale(C.x,C.y-.42,.13)
        else:
            o.append(box('bo',(-.20,C.y+.02,.27),(.20,C.y+1.0,.305),'I_Carbon_anthrazit',0)); o.append(mesh('bs',[(-.21,C.y-.21,.56),(.21,C.y-.21,.56),(.21,C.y+.04,.304),(-.21,C.y+.04,.304)],[(0,1,2,3)],'I_Carbon_anthrazit',30))
            if o[-1].data.polygons[0].normal.z<0: o[-1].data.flip_normals()
            o.append(box('bk',(-.13,C.y+.30,.29),(.13,C.y+.75,.36),'I_Alcantara_schwarz',.03)); o.append(box('mg',(-.03,C.y+.18,.30),(.03,C.y+.34,.44),'I_Gurt_rot',.008))
            o.append(loft('sp',[(C.y-.20,.205,.24,.655),(C.y-.17,.212,.24,.665),(C.y-.135,.205,.25,.655)],'I_Carbon_anthrazit',4,n=36,k=2)); o+=schalttafel((-.0,C.y-.125,.47),.17,.10,ak); o.append(tube('tr',[(.12,C.y-.13,.40),(.10,C.y+.0,.34),(.17,C.y+.25,.36)],.007,'I_Kunststoff_blau',8))
            o.append(tube('pk',[(s_*.20,C.y+.62,.64) for s_ in (1,)]+[(.19,C.y+.70,.66),(0,C.y+.73,.67),(-.19,C.y+.70,.66),(-.20,C.y+.62,.64)],.035,'I_Alcantara_schwarz',12))
    return [q for q in o if q]

def verfeinern(o,L=.085,runden=3):
    "Grosse Flaechen unterteilen; glatte Kanten werden dabei rund (Phong-Tessellierung), scharfe bleiben gerade"
    for _ in range(runden):
        me=o.data; cn=[Vector(c.vector) for c in me.corner_normals]; b=bmesh.new(); b.from_mesh(me); b.edges.ensure_lookup_table(); neu={}; E=[]
        for e in b.edges:
            if e.calc_length()<=L: continue
            p,q=e.verts[0].co.copy(),e.verts[1].co.copy(); m=(p+q)/2; z=m.copy()
            if e.smooth and len(e.link_faces)==2:
                n0=Vector();n1=Vector()
                for l in e.link_loops: a,c=cn[l.index],cn[l.link_loop_next.index]; (n0,n1)=(n0+a,n1+c) if l.vert==e.verts[0] else (n0+c,n1+a)
                n0.normalize(); n1.normalize(); d=((m-n0*(m-p).dot(n0))+(m-n1*(m-q).dot(n1)))/2-m
                if d.length<.007: z=m+d*.75
            E.append(e); neu[tuple(round(c*20000) for c in m)]=z
        if not E: b.free(); break
        bmesh.ops.subdivide_edges(b,edges=E,cuts=1,use_grid_fill=False)
        for v in b.verts:
            z=neu.get(tuple(round(c*20000) for c in v.co))
            if z is not None: v.co=z
        bmesh.ops.triangulate(b,faces=[f for f in b.faces if len(f.verts)>3]); b.to_mesh(me); b.free()

def backen(o,andere,n=44):
    "Verdeckung, freier Himmel und Licht der Leuchtleisten in die Scheitelfarbe"
    P=[];F=[]
    for q in [o]+andere:
        k=len(P)
        if isinstance(q,tuple): P+=q[0]; F+=[tuple(k+i for i in f) for f in q[1]]; continue
        P+=[q.matrix_world@v.co for v in q.data.vertices]; F+=[tuple(k+i for i in p.vertices) for p in q.data.polygons]
    T=BVHTree.FromPolygons(P,F); me=o.data; M=o.matrix_world; M3=M.to_3x3(); lam=[]
    for i,p in enumerate(me.polygons):
        if me.materials[p.material_index].name.startswith('I_Licht') and 'creme' not in me.materials[p.material_index].name: lam.append((M@p.center,p.area))
    G={}
    for c,a in lam: k=tuple(int(math.floor(x/.10)) for x in c); s=G.setdefault(k,[Vector(),0]); s[0]+=c*a; s[1]+=a
    lam=[(s/a,a) for s,a in G.values() if a>0]
    H=[]
    for i in range(n): u=(i+.5)/n; w=i*2.399963; r=math.sqrt(u); H.append((r*math.cos(w),r*math.sin(w),math.sqrt(1-u)))
    at=me.color_attributes.new('Licht','BYTE_COLOR','POINT'); col=[0.]*(4*len(me.vertices)); rc=T.ray_cast
    for i,v in enumerate(me.vertices):
        N=(M3@v.normal).normalized(); p=M@v.co+N*.0035; t=N.orthogonal().normalized(); b=N.cross(t); w=(i*.618)%1*6.283; cw,sw=math.cos(w),math.sin(w); ao=0; hi=0
        for x,y,z in H:
            d=t*(x*cw-y*sw)+b*(x*sw+y*cw)+N*z; h=rc(p,d,3.)
            if h[0] is None: hi+=max(0,min(1,d.z*2+.55)); ao+=1
            else: ao+=min(1,h[3]/.16)
        g=0
        for c,a in lam:
            d=c-p; l=d.length
            if l>.75: continue
            k=max(0,d.dot(N)/l*.85+.15) if l>1e-4 else 0
            if k>0 and (l<.02 or (lambda h:h[0] is None or h[3]>l-.012)(rc(p,d/l,l))): g+=k*a*26/(l*l+.0012)
        col[4*i:4*i+4]=[ao/n,hi/n,min(1,g*.10),1]
    at.data.foreach_set('color',col); me.color_attributes.active_color=at; me.color_attributes.render_color_index=me.color_attributes.active_color_index; return len(lam)
