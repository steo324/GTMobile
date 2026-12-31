"""Kamerastandpunkte aus Fotos: aus denselben Punkten in mehreren Bildern werden Ort, Blickrichtung und Brennweite jeder Kamera
und zugleich die 3D-Lage der Punkte berechnet (Ausgleichsrechnung). x vorn, y links, z oben, Meter; Massstab ueber die Naben.
Punkte rechts am Auto werden an y=0 gespiegelt. Aufruf: kamera.py punkte.json ergebnis.json"""
import json, sys, numpy as np
def dreh(az,el,ro,pan,til):
    v=-np.array([np.cos(el)*np.cos(az),np.cos(el)*np.sin(az),np.sin(el)]); r=np.cross(v,[0,0,1.]); r/=np.linalg.norm(r); u=np.cross(r,v)
    v=v+pan*r+til*u; v/=np.linalg.norm(v); r=np.cross(v,[0,0,1.]); r/=np.linalg.norm(r); u=np.cross(r,v); c,s=np.cos(ro),np.sin(ro)
    return np.array([c*r+s*u,-s*r+c*u,v])
def kamera(p):  # az, el, rollen, log Abstand, log Brennweite, Schwenk, Neigung
    az,el,ro,ld,lf,pan,til=p; o=np.exp(ld)*np.array([np.cos(el)*np.cos(az),np.cos(el)*np.sin(az),np.sin(el)])+[0,0,.6]; return dreh(az,el,ro,pan,til),o,np.exp(lf)
def bild(p,P,b,h): R,o,f=kamera(p); q=(np.atleast_2d(P)-o)@R.T; t=np.maximum(q[:,2],.05); return np.stack([b/2+f*q[:,0]/t,h/2-f*q[:,1]/t],1)
def loese(D):
    nam=sorted({n for F in D['fotos'].values() for n in F['p']}); idx={n:i for i,n in enumerate(nam)}; fo=list(D['fotos']); fest=D['fest']
    beo=[(k,idx[n],s,uv) for k,f in enumerate(fo) for n,e in D['fotos'][f]['p'].items() for s,uv in e.items()]
    k_=np.array([b[0] for b in beo]); i_=np.array([b[1] for b in beo]); s_=np.array([1. if b[2]=='L' else -1. if b[2]=='R' else 0. for b in beo]); uv=np.array([b[3] for b in beo],float); gr=[D['fotos'][f]['gr'] for f in fo]
    nk=len(fo); P0=np.array([D['start'].get(n,[0,.8,.7]) for n in nam],float); K0=np.array([D['fotos'][f]['cam'] for f in fo],float); K0[:,:3]=np.radians(K0[:,:3]); K0[:,3:5]=np.log(K0[:,3:5])
    def rest(x,w):
        K=x[:nk*7].reshape(nk,7); P=x[nk*7:].reshape(-1,3); r=np.zeros((len(beo),2))
        for k in range(nk):
            m=k_==k; Q=P[i_[m]]*np.stack([np.ones(m.sum()),s_[m],np.ones(m.sum())],1); r[m]=bild(K[k],Q,*gr[k])-uv[m]
        v=[(P[idx[n],a]-z)*1e3/g for n,l in fest.items() for a,z,g in l]; m=(P-P0).ravel()*w; return r,np.concatenate([r.ravel(),v,m,(K[:,2])*30,(K[:,3]-AB)*FE])
    AB=K0[:,3].copy(); FE=np.array([D['fotos'][f].get('fest',3.) for f in fo])     # wie fest der geschaetzte Abstand haelt
    x=np.concatenate([K0.ravel(),P0.ravel()]); lam=1.
    for w,hub,n in ((30.,60.,60),(4.,20.,80),(.5,6.,120)):
        def ko(x): r,a=rest(x,w); g=np.ones(len(a)); d=np.linalg.norm(r,axis=1); g[:2*len(d)]=np.repeat(np.sqrt(np.minimum(1,hub/np.maximum(d,1e-9))),2); return a*g,(np.where(d<hub,d*d,2*hub*d-hub*hub)).sum()+(a[2*len(d):]**2).sum(),g
        a,c,g=ko(x)
        for _ in range(n):
            J=np.zeros((len(a),len(x))); h=1e-5
            for j in range(len(x)): y=x.copy(); y[j]+=h; J[:,j]=(rest(y,w)[1]*g-a)/h
            A=J.T@J; b=J.T@a; ok=False
            for _ in range(12):
                y=x-np.linalg.solve(A+lam*np.diag(np.diag(A)+1e-6),b); a2,c2,g2=ko(y)
                if c2<c: ok=True; break
                lam*=4
            if not ok: break
            fertig=c-c2<1e-6*c; x,a,c,g=y,a2,c2,g2; lam=max(lam/5,1e-9)
            if fertig: break
    r,_=rest(x,.5); d=np.linalg.norm(r,axis=1); K=x[:nk*7].reshape(nk,7); P=x[nk*7:].reshape(-1,3)
    for k,f in enumerate(fo):
        m=k_==k; R,o,fl=kamera(K[k]); print(f"{f:7} Abstand {np.exp(K[k,3]):6.1f} m, Winkel {np.degrees(K[k,0]):7.1f} Grad, Hoehe {o[2]:5.2f} m, Brennweite {fl/gr[k][0]*36:6.0f} mm (KB), Fehler Mitte {np.median(d[m]):.1f} px, groesster {d[m].max():.1f} ({nam[i_[m][d[m].argmax()]]})")
    for n in nam: print(f"  {n:14} {P[idx[n]].round(3)}  Fehler {' '.join(f'{fo[k_[q]]}:{d[q]:.0f}' for q in np.where(i_==idx[n])[0])}")
    return dict(kameras={f:dict(p=K[k].tolist(),gr=gr[k]) for k,f in enumerate(fo)},punkte={n:P[idx[n]].tolist() for n in nam})
if __name__=='__main__': json.dump(loese(json.load(open(sys.argv[1]))),open(sys.argv[2],'w'),indent=1)
