import numpy as np
F=np.float32
def smin(a,b,k): h=np.maximum(k-np.abs(a-b),0)/k; return np.minimum(a,b)-h*h*k*.25
def smax(a,b,k): return -smin(-a,-b,k)
def kurve(p):
    """glatte Kurve durch Punkte (x aufsteigend): monotone kubische Interpolation, als Tabelle"""
    p=np.array(sorted(p),float); x,y=p[:,0],p[:,1]; h=np.diff(x); d=np.diff(y)/h; m=np.zeros(len(x)); m[0],m[-1]=d[0],d[-1]
    for i in range(1,len(x)-1):
        m[i]=(d[i-1]*h[i]+d[i]*h[i-1])/(h[i-1]+h[i])
    t=np.linspace(x[0],x[-1],6000); i=np.clip(np.searchsorted(x,t)-1,0,len(h)-1); s=(t-x[i])/h[i]
    v=(2*s**3-3*s**2+1)*y[i]+(s**3-2*s**2+s)*h[i]*m[i]+(-2*s**3+3*s**2)*y[i+1]+(s**3-s**2)*h[i]*m[i+1]
    k=np.ones(61)/61; v=np.convolve(np.pad(v,30,'edge'),k,'valid')
    return lambda q:np.interp(q,t,v).astype(F)
def vieleck(px,py,P):
    """Abstand zu einem Vieleck in 2D, innen negativ"""
    d=np.full(px.shape,1e9,F); s=np.ones(px.shape,F); n=len(P)
    for i in range(n):
        a,b=P[i],P[i-1]; ex,ey=b[0]-a[0],b[1]-a[1]; wx,wy=px-a[0],py-a[1]; t=np.clip((wx*ex+wy*ey)/(ex*ex+ey*ey),0,1); bx,by=wx-ex*t,wy-ey*t; d=np.minimum(d,bx*bx+by*by)
        c1=py>=a[1]; c2=py<b[1]; c3=ex*wy>ey*wx; f=(c1&c2&c3)|(~c1&~c2&~c3); s=np.where(f,-s,s)
    return s*np.sqrt(d)
def zug(px,py,P):
    d=np.full(px.shape,1e9,F)
    for a,b in zip(P[:-1],P[1:]):
        ex,ey=b[0]-a[0],b[1]-a[1]; wx,wy=px-a[0],py-a[1]; t=np.clip((wx*ex+wy*ey)/(ex*ex+ey*ey),0,1); d=np.minimum(d,(wx-ex*t)**2+(wy-ey*t)**2)
    return np.sqrt(d)
def bogen(P,n=8):
    """Punkte zu rundem Linienzug verfeinern"""
    P=np.array(P,float); Q=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]); r=[]
    for i in range(1,len(Q)-2):
        for t in np.linspace(0,1,n,endpoint=False): r.append(.5*((2*Q[i])+(-Q[i-1]+Q[i+1])*t+(2*Q[i-1]-5*Q[i]+4*Q[i+1]-Q[i+2])*t*t+(-Q[i-1]+3*Q[i]-3*Q[i+1]+Q[i+2])*t**3))
    r.append(P[-1]); return [tuple(v) for v in r]
def bloecke(f,lo,hi,h,B=24):
    """Flaeche f=0 als Vierecke: nur Bloecke nahe der Flaeche, danach Punkte auf die Flaeche ziehen, Normalen aus dem Gradienten"""
    lo=np.array(lo,float); n=np.ceil((np.array(hi)-lo)/h).astype(int); nb=np.ceil(n/B).astype(int)
    g=np.stack(np.meshgrid(*[np.arange(k) for k in nb],indexing='ij'),-1).reshape(-1,3); c=lo+(g+.5)*B*h
    R=B*h*.87; a=[]
    for t in np.array_split(np.arange(len(c)),max(1,len(c)//200000)): a.append(np.abs(f(*(c[t].T.astype(F)))))
    return g[np.concatenate(a)<R*2.2]
def teil(f,g,lo,hi,h,B=24):
    lo=np.array(lo,float); n=np.ceil((np.array(hi)-lo)/h).astype(int); N=n+B+2; key=lambda i,j,k:(i*N[1]+j)*N[2]+k
    vk=[];vp=[];q=[]; o=np.arange(B+1)
    I,J,K=np.meshgrid(np.arange(-1,B+1),np.arange(-1,B+1),np.arange(-1,B+1),indexing='ij')
    for b in g:
        i0=b*B; X=(lo[0]+(i0[0]+I)*h).astype(F);Y=(lo[1]+(i0[1]+J)*h).astype(F);Z=(lo[2]+(i0[2]+K)*h).astype(F); v=f(X,Y,Z); s=v<0
        if s.all() or not s.any(): continue
        C=[(i,j,k) for i in(0,1) for j in(0,1) for k in(0,1)]; m=B+1; sl=lambda c:tuple(slice(x,x+m) for x in c)
        cnt=sum(s[sl(c)].astype(np.int8) for c in C); act=(cnt>0)&(cnt<8); ps=np.zeros((m,m,m,3),F); w=np.zeros((m,m,m),F)
        for c in C:
            for ax in range(3):
                if c[ax]: continue
                d=list(c);d[ax]=1; va,vb=v[sl(c)],v[sl(d)]; x=(va<0)!=(vb<0); t=np.where(x,va/np.where(x,va-vb,1),0)
                for e in range(3): ps[...,e]+=np.where(x,c[e]+(t if e==ax else 0),0)
                w+=x
        ii=np.argwhere(act); gi=ii-1+i0; vk.append(key(*(gi+1).T)); vp.append(lo+(gi+ps[act]/w[act][:,None])*h)
        for ax in range(3):   # Kanten: jede gehoert genau einem Block
            e=[slice(1,B+1)]*3; e2=list(e); e2[ax]=slice(2,B+2); a_,b_=s[tuple(e)],s[tuple(e2)]; x=np.argwhere(a_!=b_); 
            if not len(x): continue
            p=x+i0; u,w_=(ax+1)%3,(ax+2)%3; r=[]
            for du,dw in((-1,-1),(0,-1),(0,0),(-1,0)):
                t=p.copy(); t[:,u]+=du; t[:,w_]+=dw; r.append(key(*(t+1).T))
            r=np.stack(r,1); fl=~a_[tuple(x.T)]; r[fl]=r[fl][:,::-1]; q.append(r)
    return (np.concatenate(vk),np.concatenate(vp),np.concatenate(q)) if q else None
def fuege(t):
    vk,vp,q=(np.concatenate(k) for k in zip(*[x for x in t if x is not None])); uk,ui=np.unique(vk,return_index=True); P=vp[ui]; Q=np.searchsorted(uk,q); ok=(Q<len(uk)).all(1); Q=Q[ok]; ok=(uk[Q]==q[ok]).all(1); Q=Q[ok]; return P,Q
def ziehe(f,P,h):
    e=h*.12
    def grad(P): return np.stack([f(*((P+d).T.astype(np.float64)))-f(*((P-d).T.astype(np.float64))) for d in np.eye(3)*e],1)/(2*e)
    P0=P.copy()
    for _ in range(3):
        G=grad(P); v=f(*P.T.astype(np.float64)); st=(v/np.maximum((G*G).sum(1),.05))[:,None]*G; l=np.linalg.norm(st,axis=1,keepdims=True); P=P-st*np.minimum(1,h*.5/np.maximum(l,1e-9))
    d=P-P0; l=np.linalg.norm(d,axis=1,keepdims=True); P=P0+d*np.minimum(1,h*.9/np.maximum(l,1e-9)); G=grad(P); return P,G/np.maximum(np.linalg.norm(G,axis=1,keepdims=True),1e-9)
