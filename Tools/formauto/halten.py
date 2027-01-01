"""blender -b --factory-startup -P halten.py -- <Name ...>     nach serie.py: raeumt netze/<Name>.npz auf
Krumen vom Vereinfachen (hoechstens 24 Dreiecke, frei in der Luft) fallen weg; was sonst nichts beruehrt (Leuchten, Splitter, Fluegel), bekommt Halter zum naechsten Blech."""
import sys,os; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT); import numpy as np; from pruefen import *
def stab(a,b,r=.006,n=5):
    a,b=np.array(a),np.array(b); d=b-a; l=np.linalg.norm(d); d=d/l if l>1e-6 else np.array([0,0,1.]); a=a-d*.008; b=b+d*.010; u=np.cross(d,[.3,1,.2]); u/=np.linalg.norm(u); v=np.cross(d,u); w=2*np.pi*np.arange(n)/n; N=u*np.cos(w)[:,None]+v*np.sin(w)[:,None]
    P=np.concatenate([a+N*r,b+N*r]); i=np.arange(n); j=(i+1)%n; T=np.concatenate([np.stack([i,j,j+n],1),np.stack([i,j+n,i+n],1)]); return P,T,np.concatenate([N,N])[T]
if __name__=='__main__':
    for n in sys.argv[sys.argv.index('--')+1:]:
        f=f'{ORT}/netze/{n}.npz'; d=dict(np.load(f)); S,_=lade(n); K,B,da,rest,_=gruppen(S); krumen=0; halter=0; weg={}; neu=[]; L=sorted(da); o=np.cumsum([0]+[len(K[i][2]) for i in L[:-1]]); fest=baum(np.concatenate([K[i][2] for i in L]),np.concatenate([K[i][3]+k for i,k in zip(L,o)]))
        for g in rest:
            if sum(len(K[i][3]) for i in g)<=24:
                for i in g: weg.setdefault(K[i][:2],[]).append(K[i][2])
                krumen+=1; continue
            Q=np.concatenate([K[i][2] for i in g]); te=K[g[0]][0]; b=np.ptp(Q[:,1]); M=[np.abs(Q[:,1]-s*.3*b)<.06*b for s in(-1,1)] if b>.5 and abs(Q[:,1].mean())<.05 else [np.ones(len(Q),bool)]
            for m in M:
                q=Q[m]; q=q[::max(1,len(q)//1500)]; e=[(*fest.find_nearest(p),p) for p in q.tolist()]; a=min((x for x in e if x[0] is not None),key=lambda x:x[3]); neu.append((te,*stab(a[4],a[0]))); halter+=1
        if weg:
            for k in [k for k in d if k.endswith('|P')]:
                te,m=k.split('|')[1:3]
                if (te,m) not in weg: continue
                T=d[k[:-1]+'T']; X={tuple(x) for p in weg[te,m] for x in np.round(p/1e-6).astype(np.int64).tolist()}; j=np.array([tuple(x) in X for x in np.round(d[k].astype(float)/1e-6).astype(np.int64).tolist()]); b=~j[T].all(1); d[k[:-1]+'T']=T[b]; d[k[:-1]+'N']=d[k[:-1]+'N'][b]
        for k in [k[:-1] for k in d if k.endswith('|T') and not len(d[k])]: del d[k+'P'],d[k+'T'],d[k+'N']      # ganz leere Stuecke stoeren beim Laden
        z=1+max(int(k.split('|')[0]) for k in d if '|' in k)
        for i,(te,P,T,N) in enumerate(neu): d[f'{z+i}|{te}|Schwarz|P']=P.astype(np.float32); d[f'{z+i}|{te}|Schwarz|T']=T.astype(np.int32); d[f'{z+i}|{te}|Schwarz|N']=N.astype(np.float32)
        np.savez(f,**d); print(f'{n}: {krumen} Krumen weg, {halter} Halter')
