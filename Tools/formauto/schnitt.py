"""Dreiecksnetze an Nullstellen von Skalaren teilen, Farben zuordnen, vereinfachen."""
import numpy as np,ctypes,os
ORT=os.path.dirname(os.path.abspath(__file__))
def teile(A,T,c):
    "A: Punkte mit allen Werten (n,k), T: Dreiecke, c: Spalte; danach liegt jede Flaeche ganz auf einer Seite von A[:,c]=0"
    g=A[:,c]; g[np.abs(g)<4e-4]=0; s=np.sign(g)[T]; mix=(s.min(1)<0)&(s.max(1)>0)
    if not mix.any(): return A,T
    B=T[mix]; S=s[mix]; K=[]
    E=np.concatenate([B[:,[i,(i+1)%3]] for i in range(3)]); SE=np.concatenate([S[:,i]*S[:,(i+1)%3] for i in range(3)])<0; e=np.sort(E,1); u,inv=np.unique(e[SE],axis=0,return_inverse=True); inv=inv.ravel(); t=g[u[:,0]]/(g[u[:,0]]-g[u[:,1]]); N=A[u[:,0]]*(1-t[:,None])+A[u[:,1]]*t[:,None]; N[:,c]=0
    id_=np.full(len(E),-1); id_[SE]=len(A)+inv; m=len(B); X=np.stack([id_[i*m:(i+1)*m] for i in range(3)],1)     # X[:,i] = Schnittpunkt auf Kante i,i+1
    for r in range(3):
        i,j,k=r,(r+1)%3,(r+2)%3
        w=(S[:,i]*S[:,j]<0)&(S[:,i]*S[:,k]<0)      # Ecke i allein
        K+=[np.stack([B[w,i],X[w,i],X[w,k]],1),np.stack([X[w,i],B[w,j],B[w,k]],1),np.stack([X[w,i],B[w,k],X[w,k]],1)]
        w=(S[:,i]==0); K+=[np.stack([B[w,i],B[w,j],X[w,j]],1),np.stack([B[w,i],X[w,j],B[w,k]],1)]
    return np.concatenate([A,N]),np.concatenate([T[~mix]]+K)
def aufraeumen(P,T,*F):
    u,i=np.unique(T,return_inverse=True); return (P[u],i.reshape(-1,3),*F)
def schweisse(P,T,M):
    k=np.round(P*2e5).astype(np.int64); _,i,v=np.unique(k,axis=0,return_index=True,return_inverse=True); T=v.ravel()[T]; ok=(T[:,0]!=T[:,1])&(T[:,1]!=T[:,2])&(T[:,0]!=T[:,2]); return P[i],T[ok],M[ok]
_d=None
def qem(P,T,M,ziel,maxf=1.,rand=40.):
    global _d
    if _d is None: _d=ctypes.CDLL(os.path.join(ORT,'netze','qem.dll')); _d.vereinfache.restype=ctypes.c_int
    P=np.ascontiguousarray(P,np.float64).copy(); T=np.ascontiguousarray(T,np.int32).copy(); M=np.ascontiguousarray(M,np.int32).copy(); p=lambda a,t:a.ctypes.data_as(ctypes.POINTER(t))
    n=_d.vereinfache(p(P,ctypes.c_double),len(P),p(T,ctypes.c_int),p(M,ctypes.c_int),len(T),int(ziel),ctypes.c_double(maxf),ctypes.c_double(rand)); return aufraeumen(P,T[:n],M[:n])
