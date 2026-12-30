import sys,os,time; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT); import numpy as np; from netz import *; import form as K
from concurrent.futures import ProcessPoolExecutor
def teile(q):
    h=dict(vor=.010,mittel=.0065,fein=.0040)[q]; g=((-2.42,-1.08,.02),(2.42,1.08,1.2)); hf=max(.0022,h*.5)
    T={'lack':(K.lack,*g,h),'unterteil':(K.unterteil,(-2.42,-1.08,.02),(2.42,1.08,.42),h),'kabine':(K.kabine,(-2.3,-.8,.6),(1.6,.8,1.16),h),'glas':(K.lampenglas,(1.3,-.95,.3),(2.1,.95,.8),hf),'led':(K.led,(1.3,-.95,.3),(2.1,.95,.8),hf),'linsen':(K.linsen,(1.3,-.95,.3),(2.1,.95,.8),hf),
     'splitter':(K.splitter,(.95,-1.02,.05),(2.4,1.02,.26),max(.004,h*.6)),'schweller':(K.schweller,(-1.0,-1.05,.05),(1.0,1.05,.26),max(.004,h*.6)),'fluegel':(K.fluegel,(-2.4,-.92,.7),(-1.8,.92,1.08),max(.0035,h*.6)),'finnen':(K.finnen,(-2.3,-.62,.08),(-1.6,.62,.45),max(.004,h*.6)),
     'gitter':(K.gitter,(-2.03,-.92,.05),(1.99,.92,.75),max(.0028,h*.45)),'ruecklicht':(K.ruecklicht,(-2.13,-.86,.5),(-2.03,.86,.74),.003),'auspuff':(K.auspuff,(-2.22,-.16,.36),(-1.98,.16,.52),.003),'spiegel':(K.spiegel,(.45,-1.08,.7),(.72,1.08,.88),max(.004,h*.6)),
     'reifen_v':(K.reifen(.345,.265),(-.36,-.15,-.36),(.36,.15,.36),max(.0035,h*.6)),'reifen_h':(K.reifen(.36,.335),(-.38,-.18,-.38),(.38,.18,.38),max(.0035,h*.6)),'felge_v':(K.felge(.262,.265),(-.29,-.15,-.29),(.29,.15,.29),max(.003,h*.5)),'felge_h':(K.felge(.275,.335),(-.30,-.18,-.30),(.30,.18,.30),max(.003,h*.5)),
     'scheibe':(K.scheibe(.262),(-.23,-.03,-.23),(.23,.03,.23),.0032),'sattel':(K.sattel(.262),(-.05,-.07,-.17),(.26,.07,.17),.004)}
    return T
_c={}
def hol(q,n):
    if q not in _c: _c[q]=teile(q)
    return _c[q][n]
def s1(q,n,g): f,lo,hi,h=hol(q,n); return teil(f,g,lo,hi,h)
def s2(q,n,P):
    f,lo,hi,h=hol(q,n); P,N=ziehe(f,P,h); return P,N,K.haupt(*P.T.astype(np.float64)) if n in('lack','unterteil','kabine') else np.zeros(len(P))
if __name__=='__main__':
    q=sys.argv[1]; T=teile(q); nur=sys.argv[2].split(',') if len(sys.argv)>2 else list(T); os.makedirs(os.path.join(ORT,'netze'),exist_ok=True); t0=time.time()
    with ProcessPoolExecutor(12) as p:
        a={}
        for n in nur: g=bloecke(*T[n]); g=g[np.random.RandomState(1).permutation(len(g))]; a[n]=[p.submit(s1,q,n,k) for k in np.array_split(g,max(1,len(g)//25))]
        b={}
        for n in nur: P,Q=fuege([f.result() for f in a[n]]); b[n]=(Q,[p.submit(s2,q,n,k) for k in np.array_split(P,max(1,len(P)//12000))])
        for n in nur:
            Q,r=b[n]; P,N,D=(np.concatenate(k) for k in zip(*[f.result() for f in r])); u=[P[Q[:,i]] for i in range(4)]; g=np.cross(u[2]-u[0],u[3]-u[1]); fl=(g*N[Q].sum(1)).sum(1)<0; Q[fl]=Q[fl][:,::-1]
            np.savez(os.path.join(ORT,'netze',f'{q}_{n}.npz'),P=P.astype(np.float32),Q=Q.astype(np.int32),N=N.astype(np.float32),D=D.astype(np.float32)); print(f'{n:12s} {len(P):8d} Punkte, bis {time.time()-t0:5.1f}s',flush=True)
