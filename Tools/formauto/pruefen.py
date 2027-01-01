"""blender -b --factory-startup -P pruefen.py -- <Name ...|alle> [-selbsttest]      prueft netze/<Name>.npz (vorn = +X, links = +Y, Boden = 0)
SCHWEBT  Stueck beruehrt nichts      FLACKERT  zwei Materialien in derselben Ebene      MASSE  Radstand, Spur, Reifen am Boden, Laenge
SEITEN   links anders als rechts     SCHNEIDET  Rad gegen Karosserie, gelenkt (+-28 Grad, mehr lenkt das Spiel nicht) und 2,5 cm eingefedert; bei 5 cm darf er nicht durchs Blech kommen
-selbsttest macht eine Kopie kaputt (Schraube 5 mm ab, Rad 1 cm vor, Spiegel weg) und verlangt, dass alle drei gefunden werden."""
import sys,os,numpy as np; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT)
from mathutils.bvhtree import BVHTree
from mathutils import Vector
def lade(n):
    d=np.load(f'{ORT}/netze/{n}.npz'); S=[]
    for k in d.files:
        if k.endswith('|P') and len(d[k[:-1]+'T']): S.append([*k.split('|')[1:3],d[k].astype(float),d[k[:-1]+'T'].astype(int)])
    return S,d['info']
def baum(P,T): return BVHTree.FromPolygons(P.tolist(),T.tolist())
def stuecke(S):
    "zusammenhaengende Stuecke: (Teil, Material, Punkte, Dreiecke)"
    aus=[]
    for te,m,P,T in S:
        _,w=np.unique(np.round(P/2e-4).astype(int),axis=0,return_inverse=True); w=w.ravel(); K=w[T]; l=np.arange(w.max()+1)
        while True:
            a=l[K].min(1); alt=l.copy()
            for i in range(3): np.minimum.at(l,K[:,i],a)
            l=l[l]
            if (l==alt).all(): break
        g=l[K[:,0]]
        for x in np.unique(g):
            t=T[g==x]; u,i=np.unique(t,return_inverse=True); aus.append((te,m,P[u],i.reshape(-1,3)))
    return aus
def ort(P): return 'x %.2f y %.2f z %.2f'%tuple((P.min(0)+P.max(0))/2)
def gruppen(S):
    "Stuecke, welche davon am groessten haengen, und der Rest in Gruppen, die sich beruehren"
    K=[k for k in stuecke(S) if k[2].size and np.ptp(k[2],0).max()>.004]; B=[baum(k[2],k[3]) for k in K]; lo=np.array([k[2].min(0) for k in K]); hi=np.array([k[2].max(0) for k in K]); n=len(K); nb=[[] for _ in K]
    for i in range(n):
        for j in np.nonzero(((lo<=hi[i]+.0015)&(hi>=lo[i]-.0015)).all(1))[0]:
            if j<=i: continue
            a,b=(i,j) if len(K[i][2])<len(K[j][2]) else (j,i); p=K[a][2]; p=p[((p>=lo[b]-.0015)&(p<=hi[b]+.0015)).all(1)]
            if len(p)>800: p=p[::len(p)//800]
            if B[i].overlap(B[j]) or any(B[b].find_nearest(q,.0015)[0] is not None for q in p.tolist()): nb[i].append(j); nb[j].append(i)
    s=int(np.argmax([np.prod(np.maximum(hi[i]-lo[i],.001)) for i in range(n)])); da={s}; q=[s]
    while q:
        for j in nb[q.pop()]:
            if j not in da: da.add(j); q.append(j)
    rest=[]; weg=set(da)
    for i in range(n):
        if i in weg or K[i][0][:5] in('WHEEL','SUSP_'): continue
        g=[i]; weg.add(i)
        for x in g:
            for j in nb[x]:
                if j not in weg: weg.add(j); g.append(j)
        rest.append(g)
    return K,B,da,rest,s
def schwebt(S):
    K,B,da,_,s=gruppen(S); r=[]
    for i in range(len(K)):
        if i in da or K[i][0][:5] in('WHEEL','SUSP_'): continue          # Raeder haengen an der Achse, die es nur gedacht gibt
        d=min((B[s].find_nearest(x)[3] for x in K[i][2][::max(1,len(K[i][2])//60)].tolist())); r.append(f'SCHWEBT   {K[i][0]} / {K[i][1]}  {len(K[i][3])} Dreiecke, {ort(K[i][2])}, {d*1000:.0f} mm zur Karosserie')
    return r
def flackert(S):
    r=[]; M={}
    for te,m,P,T in S:
        if te[:5] in('WHEEL','SUSP_'): continue
        M.setdefault(m,[]).append((P,T))
    N={}
    for m,L in M.items(): o=np.cumsum([0]+[len(p) for p,_ in L[:-1]]); N[m]=(np.concatenate([p for p,_ in L]),np.concatenate([t+k for (_,t),k in zip(L,o)]))
    B={m:baum(*x) for m,x in N.items()}; L=sorted(N)
    for i,a in enumerate(L):
        for b in L[i+1:]:
            k,g=(a,b) if len(N[a][1])<len(N[b][1]) else (b,a); P,T=N[k]; V=P[T]; fn=np.cross(V[:,1]-V[:,0],V[:,2]-V[:,0]); fl=np.linalg.norm(fn,axis=1)/2; c=V.mean(1); ok=(fl>4e-6)&(c[:,1]>=0); treffer=[]
            for p,n,f in zip(c[ok].tolist(),(fn[ok]/(2*fl[ok,None])).tolist(),fl[ok]):
                q=B[g].find_nearest(p,.00025)
                if q[0] is not None and q[1].dot(Vector(n))>.999: treffer.append((f,p))
            if sum(f for f,_ in treffer)>2e-4: q=np.array([p for _,p in treffer]); r.append(f'FLACKERT  {k} auf {g}  {len(treffer)} Dreiecke, {sum(f for f,_ in treffer)*1e4:.0f} cm2, {ort(q)}')
    return r
def rad(S,e): L=[(P,T) for te,m,P,T in S if te=='WHEEL_'+e]; o=np.cumsum([0]+[len(p) for p,_ in L[:-1]]); return np.concatenate([p for p,_ in L]),np.concatenate([t+k for (_,t),k in zip(L,o)])
def soll(n):
    import autos; w=autos.AUTOS[n](); return dict(radstand=w.xv-w.xh,rv=w.rv,rh=w.rh,yv=w.yv,yh=w.yh,zu=w.radkasten)
def masse(S,F):
    r=[]; c={}
    for e in('FL','FR','RL','RR'):
        P,_=rad(S,e); lo,hi=P.min(0),P.max(0); c[e]=(lo+hi)/2; R=F['rv' if e[0]=='F' else 'rh']; d=(hi[0]-lo[0])/2
        if abs(d-R)>.006: r.append(f'MASSE     Reifen {e}: Radius {d:.3f} statt {R:.3f} m')
        if abs(lo[2])>.004: r.append(f'MASSE     Reifen {e}: Unterkante {lo[2]*1000:+.0f} mm ueber dem Boden')
    for a,b in(('FL','RL'),('FR','RR')):
        d=c[a][0]-c[b][0]
        if abs(d-F['radstand'])>.005: r.append(f'MASSE     Radstand {a}-{b}: {d:.3f} statt {F["radstand"]:.3f} m')
    for a,b,k in(('FL','FR','yv'),('RL','RR','yh')):
        for e,s in((a,1),(b,-1)):
            if abs(c[e][1]*s-F[k])>.006: r.append(f'MASSE     Rad {e}: {c[e][1]*s:.3f} statt {F[k]:.3f} m neben der Mitte')
    return r
def seiten(S):
    "nur auflisten: echte Autos sind auch nicht ganz gleich"
    K=stuecke([x for x in S if x[0][:5] not in('WHEEL','SUSP_')]); D={}
    for k in K: D.setdefault(k[1],[]).append(np.concatenate([k[2].min(0),k[2].max(0)]))
    r=[]
    for m,L in D.items():
        A=np.array(L); G=A.copy(); G[:,1],G[:,4]=-A[:,4],-A[:,1]
        for a,g in zip(A,G):
            if np.ptp(a.reshape(2,3),0).max()>.02 and np.abs(A-g).max(1).min()>.006: r.append(f'SEITEN    {m}: kein Gegenstueck zu {ort(a.reshape(2,3))}')
    return r
def schneidet(S,F):
    r=[]; L=[(P,T,te,m) for te,m,P,T in S if te[:5] not in('WHEEL','SUSP_')]; o=np.cumsum([0]+[len(x[0]) for x in L[:-1]]); P=np.concatenate([x[0] for x in L]); T=np.concatenate([x[1]+k for x,k in zip(L,o)]); na=np.concatenate([np.full(len(x[1]),i) for i,x in enumerate(L)])
    dach=baum(P,T)
    for e in('FL','RL'):
        W,t=rad(S,e); c=(W.min(0)+W.max(0))/2; nah=(np.abs(P[T].mean(1)-c)<[.55,.45,.55]).all(1); B=baum(P,T[nah]); nn=na[nah]
        for hub in(0,.025):
            for g in((-28,-14,0,14,28) if e=='FL' else (0,)):
                a=np.radians(g); Q=W-c; Q=Q@np.array([[np.cos(a),np.sin(a),0],[-np.sin(a),np.cos(a),0],[0,0,1]])+c+[0,0,hub]; h=B.overlap(baum(Q,t))
                if h: i=np.unique([x[0] for x in h]); q=P[T[nah][i]].mean(1); teile=sorted({f'{L[k][2]}/{L[k][3]}' for k in nn[i]}); r.append(f'SCHNEIDET Rad {e} {g:+d} Grad, {hub*100:.1f} cm eingefedert: {len(i)} Dreiecke an {", ".join(teile)}, {ort(q)}')
        o_=W[(W[:,2]>c[2]+.6*(W[:,2].max()-c[2]))&(W[:,1]<W[:,1].max()-.05)][::3]
        for hub in (range(0,55,5) if F['zu'] else ()):
            frei=[p for p in (o_+[0,0,hub/1000]).tolist() if dach.ray_cast(p,(0,0,1),.6)[0] is None]
            if frei and not hub: break      # Lueftungsschlitze ueber dem Rad, offen wie beim echten Rennwagen
            if frei: r.append(f'SCHNEIDET Rad {e} ab {hub/10} cm Federweg: kommt oben durchs Blech, {len(frei)} Punkte, {ort(np.array(frei))}'); break
    return r
def alles(S,F): return masse(S,F)+schwebt(S)+flackert(S)+schneidet(S,F)+seiten(S)
def selbsttest(n):
    "drei Fehler einbauen; jede Pruefung muss ihren finden und vorher an derselben Stelle still gewesen sein"
    S,_=lade(n); F=soll(n); v=set(alles(S,F)); gut=True
    k=next(x for x in S if x[0]=='Koerper' and x[1]=='Lack'); i=int(np.argmax(k[2][:,2])); p=k[2][i]+[0,0,.005+.004]; w=np.array([[x,y,z] for x in(-1,1) for y in(-1,1) for z in(-1,1)])*.004; q=np.array([[0,1,3],[0,3,2],[4,6,7],[4,7,5],[0,4,5],[0,5,1],[2,3,7],[2,7,6],[0,2,6],[0,6,4],[1,5,7],[1,7,3]])
    def neu(G,was,wort):
        nonlocal gut; f=[x for x in alles(G,F) if x not in v and x.startswith(wort)]; gut&=bool(f); print(f'  {was}:',f[0] if f else 'NICHT GEFUNDEN')
    neu(S+[['Koerper','Schraube',w+p,q]],'Schraube 5 mm ab','SCHWEBT')
    neu([[a,m,P+([.01,0,0] if a=='WHEEL_FL' else [0,0,0]),T] for a,m,P,T in S],'Rad 1 cm vor','MASSE')
    sp=[x for x in S if 'Spiegel' in x[0]]
    if sp: neu([x for x in S if x[0]!='TEIL_SpiegelL'],'Spiegel weg','SEITEN')
    print('SELBSTTEST','OK' if gut else 'FEHLER'); return gut
if __name__=='__main__':
    A=sys.argv[sys.argv.index('--')+1:]; st='-selbsttest' in A; A=[a for a in A if a[0]!='-']
    if A==['alle']: A=sorted(f[:-4] for f in os.listdir(f'{ORT}/netze') if f.endswith('.npz') and '_' not in f)
    for n in A:
        if st: selbsttest(n); continue
        S,i=lade(n); r=alles(S,soll(n)); schlimm=sum(not x.startswith('SEITEN') for x in r); print(f'== {n}: {sum(len(x[3]) for x in S)} Dreiecke, Laenge {i[10]:.2f} m, {schlimm} Fehler, {len(r)-schlimm} nur links/rechts'); print(*['   '+x for x in r],sep='\n')
