"""blender -b --factory-startup -P material.py -- <Zielordner fuers Spiel> <Vorschau.png>     Materialbilder nach auftrag.md, kachelnd, mit Nahtpruefung"""
import sys,os,numpy as np,bpy
N=1024; R=np.random.RandomState(7); fx=np.fft.fftfreq(N)*N; FX,FY=np.meshgrid(fx,fx); K=np.hypot(FX,FY)
def rauschen(k0,k1,stark=1.,fx=FX,fy=FY):
    "Rauschen mit Wellenzahlen k0..k1 je Kachel (kachelt von selbst), 0 Mittel, 1 Streuung"
    k=np.hypot(fx,fy); a=np.where(k>0,np.maximum(k,1e-9)**-stark,0)*np.exp(-(k/k1)**4)*(1-np.exp(-(k/k0)**4)); f=np.fft.ifft2(np.fft.fft2(R.randn(N,N))*a).real; return (f-f.mean())/f.std()
def rang(f): r=np.empty(N*N); r[np.argsort(f,axis=None)]=np.linspace(0,1,N*N); return r.reshape(N,N)
g=lambda f,a,b:np.clip((f-a)/(b-a),0,1)**2*(3-2*np.clip((f-a)/(b-a),0,1))
def stempel(F,cx,cy,r,fn):
    "fn(dx,dy) auf ein Fenster um (cx,cy), ueber den Rand hinaus gekachelt"
    i=np.arange(int(-r),int(r)+1); X,Y=np.meshgrid(i,i); v=fn(X.astype(float),Y.astype(float)); ix=(int(cx)+X)%N; iy=(int(cy)+Y)%N; np.maximum.at(F,(iy,ix),v)
def abplatzer():
    f=.55*rauschen(3,14,1.2)+.5*rauschen(18,90,1.)+.35*rauschen(90,400,.6); f=rang(f)*.80; rand=rauschen(40,300,.7); z=np.zeros((N,N))
    for _ in range(620):
        r=min(1.2+R.exponential(2.2),9.); w=R.rand()*6.28; st=R.uniform(.55,1); p=R.uniform(.55,1); e=R.randint(5,9); ph=R.rand(e)*.5+.75; c,s=np.cos(w),np.sin(w)
        def fn(X,Y):
            u=(X*c+Y*s)/st; v=-X*s+Y*c; d=np.hypot(u,v)/r; a=(np.arctan2(v,u)/6.2832%1)*e; i=a.astype(int)%e; t=a%1; return p*np.clip(1.6-d/(ph[i]*(1-t)+ph[(i+1)%e]*t),0,1)
        stempel(z,R.randint(N),R.randint(N),r*2.6,fn)
    return np.clip(np.maximum(f,z*(.93+.07*np.clip(rand,-1,1))),0,1)
def kratzer():
    z=np.zeros((N,N))
    for _ in range(420):
        l=R.uniform(12,110); w=R.rand()*6.2832; k=R.normal(0,.004); x,y=R.rand(2)*N; s=R.uniform(.25,1)**1.5; n=int(l*2); t=np.linspace(0,l,n); a=w+k*t; px=x+np.cumsum(np.cos(a))*.5; py=y+np.cumsum(np.sin(a))*.5; st=s*np.sin(np.linspace(0,np.pi,n))**.5*(np.sin(t*R.uniform(.05,.2)+R.rand()*6)>-.55)
        for dx in(0,1):
            for dy in(0,1): gx=np.floor(px).astype(int)+dx; gy=np.floor(py).astype(int)+dy; np.maximum.at(z,(gy%N,gx%N),st*np.maximum(0,1-np.hypot(px-gx,py-gy)))
    return np.clip(z*.9+.10*g(rauschen(120,450,.3),.8,2.5),0,1)
def staub(): return np.clip(.72*rang(rauschen(2.5,26,1.5))+.20*rang(rauschen(40,200,.8))+.08*rang(rauschen(250,500,0)),0,1)
def streifen():
    f=rauschen(4,160,.8,FX,FY*9); b=rang(rauschen(2,10,1.2,FX,FY*2.2)); return np.clip(g(rang(f),.45,.98)*(.25+.75*b),0,1)
def stahl():
    b=rauschen(2,20,1.3); k=rauschen(60,500,.3,FX,FY*14); w=rauschen(80,500,.4); l=np.clip(.60+.07*b+.05*k+.05*w,0,1); m=np.clip(.55+.10*b-.05*w+.06*k,0,1); return l-.25*kratzer(),m
def gummi(): return np.clip(.5+.13*rauschen(90,480,.2)+.12*rauschen(6,50,1.),0,1)
def narbe(): f=rauschen(55,110,0); return np.clip(.5+.22*np.tanh(f*1.3)+.04*rauschen(200,500,0),0,1)
def naht(f):
    "Sprung ueber die Bildkante, verglichen mit den staerksten Spruengen zwischen normalen Nachbarreihen (bis 1 = nicht zu sehen)"
    return max(np.abs(f[:,0]-f[:,-1]).mean()/np.percentile(np.abs(np.diff(f,axis=1)).mean(0),99),np.abs(f[0]-f[-1]).mean()/np.percentile(np.abs(np.diff(f,axis=0)).mean(1),99))
def fleck(f):
    "hellster grober Fleck in Streuungen: ueber 4 springt er ins Auge und wiederholt sich sichtbar"
    b=np.fft.ifft2(np.fft.fft2(f)*np.exp(-(K/10)**2)).real; return np.abs(b-b.mean()).max()/b.std()
def schreib(p,A):
    h,w=A.shape[:2]; b=bpy.data.images.new('x',w,h,alpha=True); b.alpha_mode='CHANNEL_PACKED'; b.colorspace_settings.name='Non-Color'; b.pixels.foreach_set(A[::-1].astype(np.float32).ravel()); b.filepath_raw=p; b.file_format='PNG'; b.save()
Z,V=sys.argv[sys.argv.index('--')+1:][:2]; os.makedirs(Z,exist_ok=True); s=stahl(); B={'Abnutzung':dict(Abplatzer=abplatzer(),Kratzer=kratzer(),Staub=staub(),Laufspuren=streifen()),'Stoffe':dict(Stahl=s[0],Stahlglanz=s[1],Gummi=gummi(),Kunststoff=narbe())}; gut=True; zeilen=[]
bad=B['Abnutzung']['Staub'][:,:900]; print(f'Gegenprobe (absichtlich beschnitten): Naht {naht(bad):.1f}'); gut&=naht(bad)>1.5
for n,c in B.items():
    for k,f in c.items(): a,b=naht(f),fleck(f); ok=a<1.1 and b<4.6; gut&=ok; print(f'{n:10s} {k:11s} Naht {a:.2f}  groesster Fleck {b:.1f}  Mittel {f.mean():.2f}  {"OK" if ok else "FEHLER"}')
    schreib(f'{Z}/{n}.png',np.stack(list(c.values()),-1)); zeilen.append(np.concatenate([np.roll(f,(N//2,N//2),(0,1)) for f in c.values()],1))
v=np.concatenate(zeilen)[::2,::2]; schreib(V,np.stack([v,v,v,np.ones_like(v)],-1)); print('MATERIAL','OK' if gut else 'FEHLER')
