"""Zeichnung auf dem Foto, der erste Schritt vor jeder Form: Linien als Pixelpunkte, benannt und farbig ueber das Bild gemalt.
Dieselbe Datei liefert danach die Punkte fuer kamera.py und linien.py; geformt wird nur nach Linien, die auf dem Foto sichtbar passen.
Aufruf: zeichnung.py linien.py-Datei Fotoordner Zielordner [Foto ...]   Die Datei enthaelt BILDER={foto:{linie:[(x,y),...]}} in Pixeln des Originals."""
import sys,os,subprocess,runpy,numpy as np
FARBE=dict(umriss=(255,0,255),dach=(255,60,60),fenster=(0,220,255),tuer=(255,220,0),haube=(80,255,80),lampe=(255,140,0),leuchte=(255,40,40),rad=(120,160,255),luft=(190,110,255),fluegel=(0,255,190),falz=(255,255,255))
def lies(p):
    w,h=map(int,subprocess.check_output(['ffprobe','-v','error','-show_entries','stream=width,height','-of','csv=p=0',p]).split()[0].split(b',')[:2]); return np.frombuffer(subprocess.check_output(['ffmpeg','-v','error','-i',p,'-f','rawvideo','-pix_fmt','rgb24','-']),np.uint8).reshape(h,w,3).astype(np.float32)
def strich(b,P,c,r=1.6):
    H,W,_=b.shape
    for (x0,y0),(x1,y1) in zip(P,P[1:]):
        u0,u1=int(max(min(x0,x1)-4,0)),int(min(max(x0,x1)+5,W)); v0,v1=int(max(min(y0,y1)-4,0)),int(min(max(y0,y1)+5,H))
        if u1<=u0 or v1<=v0: continue
        Y,X=np.mgrid[v0:v1,u0:u1]; dx,dy=x1-x0,y1-y0; t=np.clip(((X-x0)*dx+(Y-y0)*dy)/max(dx*dx+dy*dy,1e-9),0,1); d=np.hypot(X-x0-t*dx,Y-y0-t*dy)
        for rr,cc in ((r+1.3,(0,0,0)),(r,c)): a=np.clip(rr+.5-d,0,1)[...,None]; b[v0:v1,u0:u1]=b[v0:v1,u0:u1]*(1-a)+np.array(cc)*a
if __name__=='__main__':
    B=runpy.run_path(sys.argv[1])['BILDER']; os.makedirs(sys.argv[3],exist_ok=True)
    for f in (sys.argv[4:] or B):
        b=lies(f'{sys.argv[2]}/{f}.jpg'); A=np.concatenate([np.array(q,float) for q in B[f].values()]); t=[]
        for n,P in B[f].items():
            c=next((v for k,v in FARBE.items() if n.startswith(k)),(255,255,255)); strich(b,P,c)
            for q in P: strich(b,[q,(q[0]+.1,q[1])],(255,255,255),2.2)
            t.append(f"drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':text={n}:x={int(P[0][0])+5}:y={int(P[0][1])-18}:fontsize=15:fontcolor=0x{'%02x%02x%02x'%c}:box=1:boxcolor=black@0.55")
        h,w,_=b.shape; x0,y0=np.maximum(A.min(0)-70,0).astype(int); x1,y1=np.minimum(A.max(0)+70,(w,h)).astype(int); t.append(f'crop={(x1-x0)//2*2}:{(y1-y0)//2*2}:{x0}:{y0}')
        subprocess.run(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{w}x{h}','-i','-','-vf',','.join(t),'-frames:v','1',f'{sys.argv[3]}/{f}.png'],input=b.clip(0,255).astype(np.uint8).tobytes(),check=True); print('GEZEICHNET',f,len(B[f]),'Linien')
