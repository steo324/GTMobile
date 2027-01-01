"""python serie.py <Name> [Rasterweite-Faktor]  ->  netze/<Name>.npz: fertig vereinfachte Teile fuers Spiel (gelesen von Tools/blender/formwagen.py)"""
import sys,os,time; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT); import numpy as np; from netz import *; import autos,schnitt; from wagen import poly as poly_
from concurrent.futures import ProcessPoolExecutor
_w={}
def wagen(n):
    if n not in _w: _w[n]=autos.AUTOS[n]()
    return _w[n]
def rohr(P,r,n=6):
    P=np.array(P,float); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); u=np.cross(T,[0.,.3,1.]); u/=np.linalg.norm(u,axis=1,keepdims=True); v=np.cross(T,u); w=2*np.pi*np.arange(n)/n
    N=(u[:,None]*np.cos(w)[None,:,None]+v[:,None]*np.sin(w)[None,:,None]); V=P[:,None]+N*r; m=len(P); i,j=np.meshgrid(np.arange(m-1),np.arange(n),indexing='ij'); a=i*n+j; b=i*n+(j+1)%n; T3=np.concatenate([np.stack([a,b,b+n],-1).reshape(-1,3),np.stack([a,b+n,a+n],-1).reshape(-1,3)]); V=V.reshape(-1,3); N=N.reshape(-1,3)
    g=np.cross(V[T3[:,1]]-V[T3[:,0]],V[T3[:,2]]-V[T3[:,0]]); 
    if (g*N[T3].sum(1)).sum()<0: T3=T3[:,::-1]
    return V,T3,N[T3]
def fuge(w,p,P,b=.0032):
    r=w.auf(p,P,.03)
    if r is None: return None
    G,N=r; t=np.gradient(G,axis=0); s=np.cross(N,t); s/=np.linalg.norm(s,axis=1,keepdims=True)+1e-9; V=np.concatenate([G-s*b-N*.0008,G+N*.0012,G+s*b-N*.0008]); m=len(G); i=np.arange(m-1); T=[]
    for c in (0,1): a=c*m+i; T+=[np.stack([a,a+1,a+m+1],1),np.stack([a,a+m+1,a+m],1)]
    T=np.concatenate(T); NN=np.concatenate([N,N,N]); g=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]])
    if (g*NN[T].sum(1)).sum()<0: T=T[:,::-1]
    return V,T,NN[T]
def plan(n,q=1.):
    w=wagen(n); h=w.h*q; X0,X1=-w.heck['x']-.40,w.nase['x']+.35; Y=w.breit(np.linspace(-2.4,2.4,50)).max()+.10; Z=w.dachz(np.linspace(-2.4,2.4,50)).max()+.12; f=max(.0028,h*.5); m=h*.75; T={}
    for b in w.beulen: Z=max(Z,b[2]+b[5]+.03)
    for P in w.platten: Z=max(Z,max(p[1] for p in P[1])+.03)
    def dazu(k,fn,lo,hi,hh,bud,mat,teil='Koerper'): T[k]=(fn,lo,hi,hh,bud,mat,teil)
    dazu('aussen',w.aussen,(X0,-2.5*h,.02),(X1,Y,Z),h,w.budget,None)
    def kasten(L,r=.05):
        x0,x1,z0,z1=9,-9,9,-9
        for p,P in L:
            P=np.array(P); 
            if p in 'vh': z0,z1=min(z0,P[:,1].min()),max(z1,P[:,1].max()); x0,x1=(min(x0,.9),X1) if p=='v' else (X0,max(x1,-.9))
            else: x0,x1=min(x0,P[:,0].min()),max(x1,P[:,0].max()); z0,z1=(min(z0,P[:,1].min()),max(z1,P[:,1].max())) if p=='s' else (.3,Z)
        return (x0-r,-.02,max(z0-r,.02)),(x1+r,Y,min(z1+r,Z))
    if w.scheiben: dazu('glas',w.glas,*kasten([q[:2] for q in w.scheiben]),h*.8,3200,'Glas')
    if w.glaeser: dazu('lampenglas',w.glas,*kasten([q[:2] for q in w.glaeser]),f,900,'Lampenglas')
    for m_ in sorted({q[0] for q in w.leds}): dazu('led_'+m_,w.led(m_),*kasten([(q[1],q[2]) for q in w.leds if q[0]==m_]),w.__dict__.get('ledfein',.0032)*q,5200 if 'ledfein' in w.__dict__ and m_!='Ruecklicht' else 2600,m_)
    if any(t.get('m') for t in w.taschen): dazu('gitter',w.gitter,*kasten([(t['p'],t['P']) for t in w.taschen if t.get('m')]),.0032*q,w.__dict__.get('gitterbudget',5000),'Kante')
    if w.splitter: dazu('splitter',w.f_splitter,(w.xv+.1,-.02,.04),(X1+.1,1.08,.26),f,1400,'Kante','TEIL_StossV' if w.stoss else 'Koerper')
    if w.schweller: dazu('schweller',w.f_schweller,(w.xh+.3,-.02,.04),(w.xv-.3,1.12,.30),f,1000,'Kante')
    if w.fluegel:
        q_=w.fluegel; a,b_=q_['x'],q_['z']; pl=np.array(q_['platte'])*[q_['t'],1]+[a,b_]
        dazu('fluegel',w.f_fluegel,(a-q_['t']*1.5,-.02,b_-.08),(a+.05,q_['b']+.03,b_+.24),.0036*q,1000,'Kante','TEIL_Fluegel'); dazu('endplatte',w.f_endplatte,(pl[:,0].min()-.02,q_['b']-.03,pl[:,1].min()-.02),(pl[:,0].max()+.02,q_['b']+.05,pl[:,1].max()+.02),.004,500,'Lack','TEIL_Fluegel')
        if q_.get('art','schwan')!='platte': S=np.array(w.stuetzform()); c=q_.get('sa',.36); dazu('stuetze',w.f_stuetze,(S[:,0].min()-.02,c-.03,S[:,1].min()-.02),(S[:,0].max()+.02,c+.03,S[:,1].max()+.02),.004,500,'Schwarz','TEIL_Fluegel')
    if w.finnen: dazu('finnen',w.f_finnen,(X0,-.02,.04),(-w.heck['x']+.75,.95,.5),.0036*q,900,'Kante','TEIL_StossH' if w.stoss else 'Koerper')
    if w.canards: dazu('canards',w.f_canards,(w.xv-.1,.4,.1),(X1,1.15,.75),.0034*q,900,'Kante','TEIL_StossV' if w.stoss else 'Koerper')
    if w.spiegel: x,a,z=w.spiegel['ort']; dazu('spiegel',w.f_spiegel,(x-.06,a-.36,z-.32),(x+.20,a+.16,z+.12),.0042*q,900,'Lack','TEIL_Spiegel*'); dazu('spiegelglas',w.f_spiegelglas,(x-.03,a-.13,z-.08),(x+.01,a+.13,z+.08),.0035,60,'Scheibe','TEIL_Spiegel*')
    if w.auspuff or w.rohr_seite:
        L=[(X,A,Zz,R,0) for A,Zz,R,X in w.auspuff]+[(X,A,Zz,R,1) for A,Zz,R,X in w.rohr_seite]; dazu('auspuff',w.f_auspuff,(min(l[0]-.13 for l in L),max(0,min(l[1]-l[3]-.09 for l in L))-.02,min(l[2]-l[3] for l in L)-.02),(max(l[0]+.13 for l in L),max(l[1]+l[3]+.09 for l in L),max(l[2]+l[3] for l in L)+.02),.0035*q,1200,'Felge')
    for e in w.__dict__.get('extra',[]): k,fn,lo,hi,hh,bud,mat,teil=e; dazu(k,fn,lo,hi,hh*q,bud,mat,teil)
    for k,R,B in (('v',w.rv,w.bv),('h',w.rh,w.bh)):
        Rr=R*w.__dict__.get('rim',.735); b=B/2+.02
        dazu('reifen_'+k,w.f_reifen(R,B,Rr),(-R-.02,-b,-R-.02),(R+.02,b,R+.02),.0055*q,1000,'Reifen','RAD_'+k); dazu('felge_'+k,w.f_felge(Rr,B),(-Rr-.03,-b,-Rr-.03),(Rr+.03,b,Rr+.03),.0036*q,2300,w.felgenfarbe,'RAD_'+k)
        dazu('scheibe_'+k,w.f_scheibe(Rr),(-Rr,-.04,-Rr),(Rr,.04,Rr),.0045 if not w.__dict__.get('bremsfein') else .0034,w.__dict__.get('bremsfein',220),'Bremse','RAD_'+k); dazu('sattel_'+k,w.f_sattel(Rr),(-.05,-.08,-Rr*.7),(Rr,.08,Rr*.7),.0045,360 if w.__dict__.get('bremsfein') else 160,'Zange','SATTEL_'+k)
    if w.radkasten:      # Anbauteile lassen dem Rad Platz, auch gelenkt
        def frei(fn):
            def f(x,y,z): a=np.abs(y); return np.maximum(fn(x,y,z),-np.minimum(w.raeder(x,a,z),w.schwenk(x,a,z,np.full(x.shape,-1.,np.float32))))
            return f
        for k in ('splitter','schweller','finnen','gitter','canards'):
            if k in T: T[k]=(frei(T[k][0]),*T[k][1:])
    return T
_p={}
def hol(n,q,k):
    if (n,q) not in _p: _p[n,q]=plan(n,q)
    return _p[n,q][k]
def s1(n,q,k,g): f,lo,hi,h=hol(n,q,k)[:4]; return teil(f,g,lo,hi,h)
def s2(n,q,k,P):
    f,lo,hi,h=hol(n,q,k)[:4]; P,N=ziehe(f,P,h); w=wagen(n); return P,N,(np.stack([v for _,v in w.farben(*P.T.astype(np.float64))],1) if k=='aussen' else None)
def fertig(n,q,k,P,Q,N,G):
    f,lo,hi,h,bud,mat,teil_=hol(n,q,k); w=wagen(n); u=[P[Q[:,i]] for i in range(4)]; g=np.cross(u[2]-u[0],u[3]-u[1]); fl=(g*N[Q].sum(1)).sum(1)<0; Q=Q.copy(); Q[fl]=Q[fl][:,::-1]
    d=np.linalg.norm(P[Q[:,0]]-P[Q[:,2]],axis=1)<=np.linalg.norm(P[Q[:,1]]-P[Q[:,3]],axis=1); T=np.concatenate([Q[d][:,[0,1,2]],Q[d][:,[0,2,3]],Q[~d][:,[0,1,3]],Q[~d][:,[1,2,3]]]); rad=teil_[:3] in('RAD','SAT'); P=P.astype(np.float64); n0=len(T); namen=[mat]; stk=np.zeros(len(T),int)
    if not rad:
        A=np.concatenate([P,P[:,1:2]]+([G] if G is not None else []),1); st=w.stoss if k=='aussen' else None; gl=k in('glas','lampenglas')
        if gl: A=np.concatenate([A,w.rand(k,P)[:,None]],1)
        if st: xv,zv,xh,zh=st; A=np.concatenate([A,np.maximum(xv-A[:,:1],A[:,2:3]-zv),np.maximum(A[:,:1]-xh,A[:,2:3]-zh)],1)
        pa=w.__dict__.get('paneele',[]) if k=='aussen' else []; c_pa=A.shape[1]      # Tueren, Hauben: an ihren Fugen ausgeschnitten, eigene Teile
        for _,p_,V_,g_ in pa: x_,a_,z_=P[:,0],np.abs(P[:,1]),P[:,2]; A=np.concatenate([A,np.maximum(np.maximum(poly_(*w.proj(p_,x_,a_,z_),V_),w.wache(p_,x_,a_,z_,g_)),-9)[:,None]],1)
        A,T=schnitt.teile(A,T,3); T=T[A[T][:,:,3].mean(1)>0]; A,T=schnitt.aufraeumen(A,T)
        for c in range(4,A.shape[1]): A,T=schnitt.teile(A,T,c)
        if gl: T=T[A[T][:,:,4].mean(1)<0]; A,T=schnitt.aufraeumen(A,T)
        P=A[:,:3].copy(); P[np.abs(A[:,3])<1e-9,1]=0; M=np.zeros(len(T),int)
        if G is not None:
            fz=[x for x,_ in w.farben(*np.zeros((3,1)))]; namen=['Lack']+sorted(set(fz)-{'Lack'}); m=A[T].mean(1); offen=np.ones(len(T),bool)
            for j,x in enumerate(fz): t=offen&(m[:,4+j]<0); M[t]=namen.index(x); offen&=~t
            if st: c=4+len(fz); s=np.where(m[:,c]<0,1,np.where(m[:,c+1]<0,2,0)); s[M==namen.index('Innen')]=0; M=M+len(namen)*s
            for j,_ in enumerate(pa): t=(m[:,c_pa+j]<0)&(M<len(namen)); M[t]+=len(namen)*(3+j)
        T,M=(T[M%len(namen)!=namen.index('_weg')],M[M%len(namen)!=namen.index('_weg')]) if '_weg' in namen else (T,M); P,T,M=schnitt.schweisse(P,T,M); bud=bud//2 if k!='aussen' else bud//2
    else: M=np.zeros(len(T),int)
    P,T,M=schnitt.qem(P,T,M,bud)
    if not rad: P[np.abs(P[:,1])<1e-6,1]=0
    fn=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); fl=np.linalg.norm(fn,axis=1); fn/=fl[:,None]+1e-15
    # Normale je Ecke: Gradient ein Stueck in der Flaeche gemessen, damit Kanten nicht verschmieren
    e=.0012; V=P[T]; zi=V.mean(1,keepdims=True)-V; l=np.linalg.norm(zi,axis=2,keepdims=True); E=(V+zi*np.minimum(.3,.005/np.maximum(l,1e-9))).reshape(-1,3)
    gr=np.stack([f(*((E+d).T))-f(*((E-d).T)) for d in np.eye(3)*e],1).astype(float); gr/=np.linalg.norm(gr,axis=1,keepdims=True)+1e-12; C=gr.reshape(-1,3,3)
    if not rad: C[V[:,:,1]==0,1]=0; C/=np.linalg.norm(C,axis=2,keepdims=True)+1e-12
    if k in('endplatte','stuetze','finnen','spiegelglas'): C=np.repeat(fn[:,None],3,1)       # ebene Bleche: glatte Flaechen
    C=np.where(((C*fn[:,None]).sum(2)>.86)[:,:,None],C,fn[:,None]); ok=fl>1e-11; T,M,C=T[ok],M[ok],C[ok]; r=[]
    for m in np.unique(M):
        t=M==m; na=namen[m%len(namen)]; te=teil_ if m<len(namen) else ('TEIL_StossV' if m<2*len(namen) else 'TEIL_StossH' if m<3*len(namen) else 'TEIL_'+pa[m//len(namen)-3][0]); p,tt=schnitt.aufraeumen(P,T[t]); r.append((te,na,p,tt,C[t]))
    return r,n0
def spiegele(p,t,c,naht=True):
    p2=p*[1,-1,1]; c2=(c*[1,-1,1])[:,::-1]; return np.concatenate([p,p2]),np.concatenate([t,t[:,::-1]+len(p)]),np.concatenate([c,c2])
def baue(n,q,pool):
    t0=time.time(); T=plan(n,q); w=wagen(n); a={}; b={}; O=[]; info=[]
    for k in T: g=bloecke(*T[k][:4]); g=g[np.random.RandomState(1).permutation(len(g))]; a[k]=[pool.submit(s1,n,q,k,x) for x in np.array_split(g,max(1,len(g)//30))] if len(g) else []
    for k in T:
        r=fuege([x.result() for x in a[k]]) if a[k] and any(x.result() is not None for x in a[k]) else None
        if r is None: print('  LEER:',k); continue
        P,Q=r; b[k]=(Q,[pool.submit(s2,n,q,k,x) for x in np.array_split(P,max(1,len(P)//15000))])
    f={}
    for k,(Q,r) in b.items():
        R=[x.result() for x in r]; P=np.concatenate([x[0] for x in R]); N=np.concatenate([x[1] for x in R]); G=np.concatenate([x[2] for x in R]).astype(np.float64) if R[0][2] is not None else None; f[k]=pool.submit(fertig,n,q,k,P,Q,N,G)
    for k in f:
        r,n0=f[k].result(); info.append(f'{k} {n0//1000}k>{sum(len(x[3]) for x in r)}')
        for te,m,p,t,c in r:
            if te[:3] in('RAD','SAT'):
                v=te[-1]=='v'; X=w.xv if v else w.xh; R=w.rv if v else w.rh; yy=w.yv if v else w.yh; art='WHEEL_' if te[0]=='R' else 'SUSP_'
                dreh=np.eye(3) if art=='WHEEL_' else np.diag([-1.,1,1]) if v else np.eye(3)
                if m=='Bremse' or art=='SUSP_': p=p-[0,.0,0]
                L=(p@dreh+[X,yy,R],t if np.linalg.det(dreh)>0 else t[:,::-1],c@dreh if np.linalg.det(dreh)>0 else (c@dreh)[:,::-1]); O.append((art+('F' if v else 'R')+'L',m,*L)); O.append((art+('F' if v else 'R')+'R',m,L[0]*[1,-1,1],L[1][:,::-1],(L[2]*[1,-1,1])[:,::-1]))
            elif te.endswith('*'): O.append((te[:-1]+'L',m,p,t,c)); O.append((te[:-1]+'R',m,p*[1,-1,1],t[:,::-1],(c*[1,-1,1])[:,::-1]))
            else: O.append((te,m,*spiegele(p,t,c)))
    for p,P,*x in w.fugen:
        r=fuge(w,p,P,x[0] if x else .0032)
        if r is not None: O.append(('Koerper','Schwarz',*spiegele(*r)))
    for te,m,P,rr,*x in w.rohre:
        r=rohr(P,rr,x[0] if x else 6)
        if te.endswith('*'): O+=[(te[:-1]+'L',m,*r),(te[:-1]+'R',m,r[0]*[1,-1,1],r[1][:,::-1],(r[2]*[1,-1,1])[:,::-1])]
        elif abs(np.array(P)[:,1]).max()<1e-6: O.append((te,m,*r))
        else: O.append((te,m,*spiegele(*r)))
    d={}; 
    for i,(te,m,p,t,c) in enumerate(O): d[f'{i}|{te}|{m}|P']=p.astype(np.float32); d[f'{i}|{te}|{m}|T']=t.astype(np.int32); d[f'{i}|{te}|{m}|N']=c.astype(np.float32)
    z=[]
    for m in('Licht','Ruecklicht'):
        p=np.concatenate([x[2] for x in O if x[1]==m] or [np.zeros((1,3))]); p=p[p[:,1]>.06] if (p[:,1]>.06).any() else p;
        if m=='Licht' and w.glaeser and w.glaeser[0][0]=='v': i_=poly_(p[:,1],p[:,2],w.glaeser[0][1],9)<.01; p=p[i_] if i_.any() else p      # Lichtschein sitzt im Scheinwerfer, nicht in den Zierleisten
        lo,hi=p.min(0),p.max(0); mx=(w.xv+w.xh)/2; z+=[(lo[1]+hi[1])/2,(lo[2]+hi[2])/2,(hi[0] if m=='Licht' else lo[0])-mx,(hi[1]-lo[1])/2,(hi[2]-lo[2])/2]
    al=np.concatenate([x[2] for x in O]); d['info']=np.array([*z,al[:,0].max()-al[:,0].min(),w.rv]); d['lenk']=np.array(w.lenk or (0,0,0)); d['art']=np.array(w.art); np.savez(os.path.join(ORT,'netze',n+'.npz'),**d)
    print(f'{n}: {sum(len(x[3]) for x in O)} Dreiecke, {time.time()-t0:.0f}s, Laenge {d["info"][10]:.2f} Radius {w.rv}\n  '+', '.join(info)+'\n  ORTE ["'+n+'"] = new[] { '+', '.join('%.3gf'%v for v in z)+' }',flush=True)
if __name__=='__main__':
    A=sys.argv[1:]; q=float(A.pop()) if A[-1].replace('.','').isdigit() else 1.
    with ProcessPoolExecutor(12) as pool:
        for n in (list(autos.AUTOS) if A==['alle'] else A): baue(n,q,pool)
