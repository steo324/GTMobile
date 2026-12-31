"""Linien aus Fotos in 3D: eben(): Pixel -> Punkt in einer Ebene (z.B. y=0 fuer die Mittellinie); paar(): dieselbe Linie in zwei Fotos -> Raumkurve"""
import json,numpy as np,kamera
class Fotos:
    def __init__(s,pfad): s.K=json.load(open(pfad))['kameras']
    def strahl(s,f,uv,seite=1):
        k=s.K[f]; R,o,fl=kamera.kamera(k['p']); w,h=k['gr']; q=np.atleast_2d(np.array(uv,float)); d=np.stack([(q[:,0]-w/2)/fl,-(q[:,1]-h/2)/fl,np.ones(len(q))],1)@R; m=np.array([1,seite,1.]); return o*m,d*m
    def eben(s,f,uv,achse,wert,seite=1):
        o,d=s.strahl(f,uv,seite); t=(wert-o[achse])/d[:,achse]; return o+d*t[:,None]
    def paar(s,f,A,g,B,n=24,sf=1,sg=-1,y=(.25,1.1)):
        "Punkte auf Linie A (Foto f) dort, wo ihr Sehstrahl im Foto g die Linie B kreuzt; sf/sg: +1 linke, -1 rechte Autoseite"
        A=np.array(A,float); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(A,axis=0),axis=1))]; t=np.linspace(0,L[-1],n); P=np.stack([np.interp(t,L,A[:,i]) for i in (0,1)],1); B=np.array(B,float); L2=np.r_[0,np.cumsum(np.linalg.norm(np.diff(B,axis=0),axis=1))]; t2=np.linspace(0,L2[-1],600); B=np.stack([np.interp(t2,L2,B[:,i]) for i in (0,1)],1); r=[]
        for i,p in enumerate(P):
            yy=np.linspace(*y,400); o,d=s.strahl(f,p,sf); q=o+d*((yy-o[1])/d[0,1])[:,None]; k=s.K[g]; uv=kamera.bild(k['p'],q*[1,sg,1],*k['gr']); e=np.linalg.norm(uv[:,None]-B[None],axis=2); e=e+40*np.abs(t2/L2[-1]-i/(n-1))[None]; j,m=np.unravel_index(e.argmin(),e.shape); r.append([*q[j],np.linalg.norm(uv[j]-B[m])])
        return np.array(r)
