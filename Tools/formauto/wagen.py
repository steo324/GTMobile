"""Baukasten fuer Karosserien aus Formeln. Ein Wagen = Kurven (Seitenansicht, Draufsicht) + Listen von Taschen, Scheiben, Leuchten, Fluegeln.
Koordinaten: x nach vorn, y zur Seite (alles spiegelbildlich, gerechnet wird mit a = |y|), z nach oben, Meter, Boden z = 0.
Projektionen fuer Vielecke: 'v' von vorn (a,z), 'h' von hinten (a,z), 's' von der Seite (x,z), 'o' von oben (x,a)."""
from netz import *
import copy
gau=lambda t:np.exp(-t*t)
def poly(px,py,P,rand=.12):
    "vieleck(), aber Bloecke weitab vom Vieleck werden abgekuerzt"
    A=np.asarray(P,float); lo,hi=A.min(0),A.max(0); d=max(lo[0]-px.max(),px.min()-hi[0],lo[1]-py.max(),py.min()-hi[1]) if px.size else 0
    return np.full(px.shape,d,F) if d>rand else vieleck(px,py,P)
def linie(px,py,P,rand=.12):
    A=np.asarray(P,float); lo,hi=A.min(0),A.max(0); d=max(lo[0]-px.max(),px.min()-hi[0],lo[1]-py.max(),py.min()-hi[1]) if px.size else 0
    return np.full(px.shape,d,F) if d>rand else zug(px,py,P)
def oval(x,z,a,b,n=20): return [(x+a*np.cos(t),z+b*np.sin(t)) for t in np.linspace(0,2*np.pi,n,endpoint=False)]
def band(P,b,n=8,spitz=.6):
    "Streifen der halben Breite b entlang einer weichen Linie, an den Enden zugespitzt"
    P=np.array(bogen(P,n)); t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1,keepdims=True); m=len(P); w=b*np.sin(np.pi*(np.arange(m)+.5)/m)**spitz; q=np.stack([-t[:,1],t[:,0]],1)*w[:,None]; return [tuple(v) for v in np.concatenate([P+q,(P-q)[::-1]])]
def rund(P,n=4): return bogen(list(P)+[P[0]],n)[:-1]
def ecke(P,r=.02,n=4):
    "Vieleck mit gerundeten Ecken"
    o=[]; P=np.array(P,float)
    for i in range(len(P)):
        a,b,c=P[i-1],P[i],P[(i+1)%len(P)]; u=a-b; v=c-b; lu,lv=np.linalg.norm(u),np.linalg.norm(v); k=min(r,lu*.45,lv*.45); p,q=b+u/lu*k,b+v/lv*k
        for t in np.linspace(0,1,n): o.append(tuple((1-t)**2*p+2*t*(1-t)*b+t*t*q))
    return o
VOR=dict(xv=1.36,xh=-1.36,rv=.345,rh=.36,bv=.265,bh=.32,yv=.815,yh=.80,sv=.030,sh=.034,
 eckig=False,fenster=None,radlauf=0,blech=.075,decke=.048,tal=None,innen=.05,talb=(.52,.10),ky=.80,ki=.27,ka=.75,kp=2.,kab=.045,kt=.115,rund=.30,einzug=.55,taille=[(.115,.02,.62,.47,.17,-.10)],
 nase=dict(x=2.27,s=.60,e=3.4,o=1.9,zo=.24,u=1.2,zu=.20,k=.13),heck=dict(x=2.17,s=.20,e=4,n=.26,zn=.62,u=.9,zu=.38,k=.05),
 kpe=2.5,kzb=.42,kvh=(1.42,-2.05),kk=.055,ebenen=[],sicken=[],platten=[],beulen=[],taschen=[],leds=[],glaeser=[],scheiben=[],zonen=[],fugen=[],canards=[],rohre=[],
 zelle=None,schwelle=[(-2.6,.16),(2.6,.16)],splitter=None,schweller=None,fluegel=None,finnen=None,spiegel=None,auspuff=[],lack=[],stoss=None,lenk=None,art='gt',
 felge=dict(n=5,art='doppel',dreh=.2),felgenfarbe='FelgeDunkel',rille=True,rohr_seite=[],ledv=None,h=.007,budget=34000,radkasten=True,dach_innen=.030,haut=.030)
class Wagen:
    def __init__(s,**k):
        s.__dict__.update(copy.deepcopy(VOR)); s.__dict__.update(k)
        for n in ('basis','kot','breit','unten','dachz','dachb','schwelle'): setattr(s,n,kurve(getattr(s,n)))
        if s.tal: s.tal=kurve(s.tal)
        s.kyf=kurve(s.ky) if isinstance(s.ky,list) else (lambda x,v=s.ky:v); s.kif=kurve(s.ki) if isinstance(s.ki,list) else (lambda x,v=s.ki:v)
        k0=s.kot       # ueber jedem Rad muss Blech bleiben: Kotfluegelhoehe folgt mindestens dem Radlauf
        def kot(x):
            r=k0(x)
            for xc,R in ((s.xv,s.rv+s.sv),(s.xh,s.rh+s.sh)): u=(x-xc)/(R+.10); r=smax(r,(R-s.sv)+(R+s.blech)*np.sqrt(np.maximum(1-u*u,0))-.9*np.maximum(np.abs(u)-1,0),.05)
            return r
        s.kot=kot
    # ---- Grundkoerper
    def deck(s,x,a):
        d=a-s.kyf(x); ki=s.kif(x); u=np.abs(d)/np.where(d<0,ki,s.ka); g=np.exp(-u**s.kp) if not s.eckig else np.clip(1.55-1.05*u,0,1); b=s.basis(x); r=b+(s.kot(x)-b)*g-s.kab*np.maximum(d,0)**1.5
        if s.tal is not None: r=r-s.tal(x)*np.exp(-np.abs((a-s.talb[0])/s.talb[1])**2.6)
        if s.radkasten:       # auch neben dem hoechsten Punkt des Kotfluegels bleibt ueber dem Reifen Blech stehen
            for xc,R,S,y,b in ((s.xv,s.rv,s.sv,s.yv,s.bv),(s.xh,s.rh,s.sh,s.yh,s.bh)):
                u=np.abs(x-xc); r=smax(r,R+np.sqrt(np.maximum((R+S)**2-u*u,0))+s.decke-3*np.maximum(u-R-S,0)-2.2*np.maximum(y-b/2-s.innen-.035-a,0),.035)
        return r
    def nasenx(s,a,z): n=s.nase; return n['x']-n['s']*(a/.98)**n['e']-n['o']*np.maximum(z-n['zo'],0)**2-n['u']*np.maximum(n['zu']-z,0)
    def heckx(s,a,z): n=s.heck; return n['x']-n['s']*(a/.98)**n['e']+n['n']*(z-n['zn'])-n['u']*np.maximum(n['zu']-z,0)**1.3
    def flanke(s,x,z):
        b=s.breit(x)-s.rund*np.maximum(z-.50,0)**2-s.einzug*np.maximum(.27-z,0)**1.6
        for A,xc,bx,zc,bz,st in s.taille: b=b-A*gau((x-xc)/bx)*(gau((z-zc-st*(x-xc))/bz) if not s.eckig else np.maximum(1-np.abs(z-zc-st*(x-xc))/(bz*1.7),0))
        return b
    def rumpf(s,x,y,z):
        a=np.sqrt(y*y+1e-6); top=(z-s.deck(x,a))*.93; f=smax(top,a-s.flanke(x,z),s.kt); f=smax(f,(x-s.nasenx(a,z))*.9,s.nase['k']); f=smax(f,(-x-s.heckx(a,z))*.95,s.heck['k'])
        for nx,ny,nz,d,k in s.ebenen: f=smax(f,nx*x+ny*a+nz*z-d,k)
        return smax(f,s.unten(x)-z,.03)
    def kanzel(s,x,y,z):
        a=np.abs(y); H=np.maximum(s.dachz(x)-s.kzb,.02); B=np.maximum(s.dachb(x),.03); q=((a/B)**s.kpe+(np.maximum(z-s.kzb,0)/H)**s.kpe)**(1/s.kpe)
        if s.eckig: u,v=a/B,np.maximum(z-s.kzb,0)/H; p_,r_=s.__dict__.get('dachform',(.569,.741)); q=smax(smax(u+.34*v,v,.02),p_*u+r_*v,.02)
        return smax((q-1)*np.minimum(H,B)*.8,np.maximum(x-s.kvh[0],s.kvh[1]-x),.10)
    def proj(s,p,x,a,z): return (a,z) if p in 'vh' else (x,z) if p=='s' else (x,a)
    def wache(s,p,x,a,z,g=None):
        "schraenkt eine Projektion auf ihre Seite des Autos ein (negativ = gilt)"
        if p=='v': return (1.15 if g is None else g)-x
        if p=='h': return x+(1.15 if g is None else g)
        if p=='s': return (.33 if g is None else g)-a
        return (.30 if g is None else g)-z
    def haupt(s,x,y,z):
        f=smin(s.rumpf(x,y,z),s.kanzel(x,y,z),s.kk); a=np.abs(y)
        for cx,cy,cz,rx,ry,rz,e,k in s.beulen:
            q=(np.abs((x-cx)/rx)**e+np.abs((a-cy)/ry)**e+np.abs((z-cz)/rz)**e+1e-9)**(1/e); f=smin(f,(q-1)*min(rx,ry,rz),k)
        for a0,P,d,k in s.platten: f=smin(f,smax(poly(x,z,P,.3),np.abs(a-a0)-d,.012),k)
        if s.radlauf: f=smin(f,s.lauf(x,a,z),.012)
        for p,L,amp,w in s.sicken: f=f-amp*gau(linie(*s.proj(p,x,a,z),L,.3)/w)*(s.wache(p,x,a,z)<0)
        return f
    def tasche(s,t,x,a,z,k):
        d=poly(*s.proj(t['p'],x,a,z),t['P']); w=s.wache(t['p'],x,a,z,t.get('g')); T=t['t']
        if isinstance(T,tuple): t0,u0,t1,u1=T; u=x if t['p'] in 'so' else z; T=t0+(t1-t0)*np.clip((u-u0)/(u1-u0),0,1)
        return smax(np.maximum(d,w),-(k+T),max(t.get('r',.012),.012))
    def raeder(s,x,a,z,o=0):
        rv=s.rund_(x-s.xv,z-s.rv)-s.rv-s.sv-o; rh=s.rund_(x-s.xh,z-s.rh)-s.rh-s.sh-o; i=s.innen; return np.minimum(np.maximum(rv,s.yv-s.bv/2-i-a),np.maximum(rh,s.yh-s.bh/2-i-a))
    def schwenk(s,x,a,z,k):
        "Platz fuer das gelenkte Vorderrad (+-28 Grad, 2,5 cm eingefedert) innen im Radkasten; oben bleibt Blech stehen (haut), der Boden ist dort offen"
        f=np.full(x.shape,9,F); m=(np.abs(x-s.xv)<s.rv+.25)&(z<2*s.rv+.15)&(a>.15)&(k<.02-min(s.haut,0))
        if m.any():
            X,A,Z,g=x[m]-s.xv,a[m]-s.yv,z[m]-s.rv,np.full(int(m.sum()),9,F)
            for w in np.radians((-28,-19,-10,10,19,28)):
                c,i=np.cos(w),np.sin(w); u,v=X*c+A*i,np.abs(A*c-X*i)-s.bv/2-.012
                for h in (0,.025): g=np.minimum(g,np.maximum(np.sqrt(u*u+(Z-h)**2)-s.rv-.012,v))
            f[m]=np.maximum(g,np.where(z[m]<.20,-9,k[m]+s.haut))
        return f
    def rund_(s,u,v):
        r=np.sqrt(u*u+v*v)
        if not s.eckig: return r
        u,v=np.abs(u),np.abs(v); return smax(smax(np.maximum(u,v),(u+v)*.7071,.012),r*.93,.01)
    def lauf(s,x,a,z):
        "Kotfluegelverbreiterung: flache Lippe rund um den Radlauf"
        f=np.full(x.shape,9,F)
        for xc,R,S in ((s.xv,s.rv,s.sv),(s.xh,s.rh,s.sh)): r=s.rund_(x-xc,z-R)-R-S; f=np.minimum(f,smax(smax(np.maximum(r-.050,-r-.02),a-s.breit(x)-s.radlauf,.014),np.maximum(.86-a,R*.62-z),.02))
        return f
    def hohl(s,x,a,z,k):
        if not s.zelle: return np.full(x.shape,9,F)
        x0,x1,b,zb,xc,zc=s.zelle       # hinten, vorn, halbe Breite, Boden, Vorderkante Fussraum, Hoehe Armaturenbrett
        bo=np.maximum(zb-z,np.minimum(x-xc,zc-z)); return smax(np.maximum(k+s.dach_innen,bo),np.maximum(np.maximum(x0-x,x-x1),a-b),.02)
    def aussen(s,x,y,z,k=None):
        a=np.abs(y); k=s.haupt(x,y,z) if k is None else k; f=k
        if s.radkasten: f=smax(smax(f,-s.raeder(x,a,z),.016),-s.schwenk(x,a,z,k),.006)
        for t in s.taschen: f=smax(f,-s.tasche(t,x,a,z,k),max(t.get('k',.012),.010 if t.get('fein') else .014))
        for p,P,g in s.scheiben: f=smax(f,-np.maximum(np.maximum(poly(*s.proj(p,x,a,z),P),s.wache(p,x,a,z,g)),-(k+.075)),.014)
        for p,P,g,T in s.glaeser: f=smax(f,-np.maximum(np.maximum(poly(*s.proj(p,x,a,z),P),s.wache(p,x,a,z,g)),-(k+T)),.014)
        return smax(f,-s.hohl(x,a,z,k),.004)
    # ---- Farbzonen: (Material, Skalar), negativ = gehoert dazu; die erste passende zaehlt
    def farben(s,x,y,z):
        a=np.abs(y); k=s.haupt(x,y,z); r=[('_weg',np.maximum(np.maximum(s.hohl(x,a,z,k)-.008,k+.016),s.fenster(x,a,z)))] if s.fenster else []; r+=[('Innen',np.maximum(np.maximum(s.hohl(x,a,z,k)-.008,k+.016),-9)),('Schwarz',k+.0125)]
        for p,P,g in s.scheiben: r.append(('Schwarz',np.maximum(np.maximum(poly(*s.proj(p,x,a,z),P)-.016,s.wache(p,x,a,z,g)),-(k+.03))))
        for m,p,P,g in s.zonen: r.append((m,np.maximum(poly(*s.proj(p,x,a,z),P),s.wache(p,x,a,z,g))))
        r.append(('Kante',z-s.schwelle(x))); return r
    # ---- duenne Flaechen und Einsaetze
    def glas(s,x,y,z): return s.haupt(x,y,z)+.006
    def rand(s,k,P):
        "Skalar, negativ innerhalb der Scheiben (k='glas') oder Lampenglaeser"
        x,y,z=P.T; a=np.abs(y); d=np.full(x.shape,9.)
        for q in (s.scheiben if k=='glas' else s.glaeser): d=np.minimum(d,np.maximum(poly(*s.proj(q[0],x,a,z),q[1],9)-.004,s.wache(q[0],x,a,z,q[2])))
        return d
    def led(s,m):
        L=[q for q in s.leds if q[0]==m]
        def f(x,y,z):
            a=np.abs(y); k=s.haupt(x,y,z); r=np.full(x.shape,9,F)
            for _,p,P,w,t in L: r=np.minimum(r,smax(np.maximum((linie(*s.proj(p,x,a,z),P,.06)-w if w>0 else poly(*s.proj(p,x,a,z),P,.06)),s.wache(p,x,a,z,s.ledv if p=='v' else None)),np.abs(k+t)-.007,.004))
            return r
        return f
    def gitter(s,x,y,z):
        a=np.abs(y); k=s.haupt(x,y,z); r=np.full(x.shape,9,F)
        for t in s.taschen:
            m=t.get('m')
            if not m: continue
            T=t['t'][0] if isinstance(t['t'],tuple) else t['t']; e=t.get('e',.045); d=np.maximum(poly(*s.proj(t['p'],x,a,z),t['P'])-.004,s.wache(t['p'],x,a,z,t.get('g'))); q=z if t['p'] in 'vhs' else x
            quer=a if t['p'] in 'vh' else x if t['p']=='s' else a; g=9
            if m in('quer','wabe','kreuz'): g=np.abs((q/e)%1-.5)*e-.0045
            if m in('hoch','kreuz'): g=np.minimum(g,np.abs((quer/e)%1-.5)*e-.0045)
            if m=='wabe': u=quer/e; g=np.abs(((q/e*1.73+u)%1)-.5)*e*.5-.0028; g=np.minimum(g,np.abs(((q/e*1.73-u)%1)-.5)*e*.5-.0028)
            r=np.minimum(r,smax(smax(d,g,.003),np.abs(k+min(T*.55,.05))-(.012 if m!='wabe' else .006),.003))
        return r
    # ---- Anbauteile
    def f_splitter(s,x,y,z):
        a=np.abs(y); q=s.splitter; v=q['vor']; zz=q.get('z',.085); vorn=s.nase['x']-s.nase['u']*max(s.nase['zu']-.12,0)+v-s.nase['s']*(np.minimum(a,1)/.98)**s.nase['e']; b=q.get('b',.985)
        f=smax(np.abs(z-zz)-.008,smax(smax(x-vorn,a-b,.05),q.get('bis',s.xv+.36)-x,.02),.006)
        if q.get('platte',0): e=smax(np.abs(a-b+.012)-.006,poly(x,z,[(s.xv+.42,zz),(s.xv+.44,zz+.10),(s.xv+.58,zz+.12),(s.xv+.74,zz)]),.004); f=smin(f,e,.01)
        return f
    def f_schweller(s,x,y,z):
        a=np.abs(y); q=s.schweller; x0,x1=s.xh+s.rh+.09,s.xv-s.rv-.09; b=q.get('b',.985); zz=q.get('z',.09); f=smax(np.abs(z-zz-.010*np.maximum(x-x0-.8,0))-.010,smax(np.maximum(a-b+q.get('ein',.05)*np.clip((x-x0)/(x1-x0),0,1),.70-a),np.maximum(x0-x,x-x1),.04),.008)
        e=smax(np.abs(a-b+.008)-.007,poly(x,z,[(x0+.02,zz),(x0+.02,zz+q.get('hoch',.10)),(x0+.10,zz+q.get('hoch',.10)),(x0+.50,zz)]),.004); return smin(f,e,.012)
    def profil(s,x,z,c,zz,t,w,d=.11,wl=.06):
        "Fluegelschnitt: Vorderkante bei c, Tiefe t (nach hinten), Winkel w; negativ innen"
        ca,sa=np.cos(w),np.sin(w); u=(-(x-c)*ca+(z-zz)*sa)/t; v=((x-c)*sa+(z-zz)*ca); uu=np.clip(u,0,1); m=-4*wl*uu*(1-uu)*t; h=d*t*1.48*(np.sqrt(uu)*.99-.45*uu-.54*uu**2+.0)+.0016; return smax(np.abs(v-m)-h,np.maximum(-u,u-1)*t,.004)
    def f_fluegel(s,x,y,z):
        a=np.abs(y); q=s.fluegel; b=q['b']; bo=q.get('bogen',0)*(a/b)**2; f=smax(s.profil(x,z-bo,q['x'],q['z'],q['t'],q.get('w',.10)),a-b,.006)
        if q.get('klappe',1): f=np.minimum(f,smax(s.profil(x,z-bo,q['x']-q['t']*.93,q['z']+q['t']*.11+.012,q['t']*q.get('kt',.30),q.get('kw',.55),.10,.05),a-b,.006))
        return f
    def f_endplatte(s,x,y,z):
        q=s.fluegel; a=np.abs(y); return smax(poly(x,z,[(q['x']+u*q['t'],q['z']+v) for u,v in q['platte']],.4),np.abs(a-q['b']-.006)-.007,.005)
    def f_stuetze(s,x,y,z):
        q=s.fluegel; a=np.abs(y); return smax(poly(x,z,s.stuetzform(),.4),np.abs(a-q.get('sa',.36))-.0085,.005)
    def stuetzform(s):
        q=s.fluegel; X,Zw,t=q['x'],q['z'],q['t']; xf=q.get('fuss',X+.10); a=q.get('sa',.36); zf=s.ob(xf,a)-.03; zg=s.ob(xf-.17,a)-.03
        if q.get('art','schwan')=='schwan': return ecke([(xf,zf),(xf-.17,zg),(X+.055,Zw+.045),(X-.02,Zw+.085),(X-t*.55,Zw+.075),(X-t*.55,Zw-.0),(X-t*.68,Zw+.0),(X-t*.70,Zw+.115),(X+.03,Zw+.135),(X+.115,Zw+.07)],.03)
        return ecke([(xf,zf),(xf-.20,zg),(X-t*.75,Zw),(X-t*.15,Zw)],.01)
    def f_finnen(s,x,y,z):
        a=np.abs(y); q=s.finnen; r=np.full(x.shape,9,F); hx=s.heck['x']
        for c in q['a']: r=np.minimum(r,np.abs(a-c)-.006)
        t=q.get('l',.62); P=[(-hx+t,.07),(-hx+t,.09),(-hx+.02,q['z']),(-hx-q.get('vor',.05),q['z']),(-hx-q.get('vor',.05),.10+.0)]; return smax(r,poly(x,z,P,.3),.004)
    def f_canards(s,x,y,z):
        a=np.abs(y); k=s.haupt(x,y,z); r=np.full(x.shape,9,F)
        for x0,x1,z0,z1,b in s.canards: t=np.clip((x-x0)/(x1-x0),0,1); zl=z0+(z1-z0)*t+.03*t*(1-t); r=np.minimum(r,smax(np.abs(z-zl)-.0045,np.maximum(np.maximum(k-b*(.35+.65*(1-t)),-(k+.03)),np.maximum(np.maximum(x-x1,x0-x),.80-a)),.004))
        return r
    def f_spiegel(s,x,y,z):
        a=np.abs(y); X,A,Zz=s.spiegel['ort']; b,h,l=s.spiegel.get('m',(.105,.052,.12)); u=np.abs((a-A)/b)**3+np.abs((z-Zz-.10*(a-A))/h)**3; e=smax((np.maximum(u,1e-9)**(1/3)-1+np.maximum((x-X)/l,0)**2*.75)*h,X-.015-x,.008)
        P=s.spiegel.get('arm') or [(A-b*1.0,None),(A-b*.45,Zz-h*.7)]; P=[(p,(s.ob(X+.03,p)-.02) if q is None else q) for p,q in P]; return smin(e,smax(zug(a,z,P)-.008,np.abs(x-X-.03)-.032,.012),.02)
    def f_spiegelglas(s,x,y,z):
        a=np.abs(y); X,A,Zz=s.spiegel['ort']; b,h,l=s.spiegel.get('m',(.105,.052,.12)); u=np.abs((a-A)/(b*.86))**3+np.abs((z-Zz-.10*(a-A))/(h*.82))**3; return np.maximum((np.maximum(u,1e-9)**(1/3)-1)*h,np.abs(x-X+.0165)-.003)
    def f_auspuff(s,x,y,z):
        a=np.abs(y); r=np.full(x.shape,9,F)
        for A,Zz,R,X in s.auspuff: q=np.sqrt((a-A)**2+(z-Zz)**2); r=np.minimum(r,np.minimum(smax(np.abs(q-R+.002)-.004,np.abs(x-X)-.10,.003),smax(q-R,np.abs(x-X-.06)-.004,.002)))
        for A,Zz,R,X in s.rohr_seite: q=np.sqrt((x-X)**2+(z-Zz)**2); r=np.minimum(r,np.minimum(smax(np.abs(q-R+.002)-.004,np.abs(a-A)-.07,.003),smax(q-R,np.abs(a-A+.04)-.004,.002)))
        return r
    # ---- Rad: Achse y, aussen +y, Mitte im Ursprung
    def f_reifen(s,R,B,Rr):
        def f(x,y,z):
            r=np.sqrt(x*x+z*z); t=np.abs(y)/(B/2); d=smax(r-(R-.010*t**4),np.abs(y)-B/2+.35*np.maximum(np.abs(r-(R+Rr)/2)-(R-Rr)*.36,0),.026); d=smax(d,(Rr-.004)-r,.010)
            if s.rille:
                for c in(-.55,-.18,.18,.55): d=smax(d,-np.maximum(np.abs(y-c*B/2)-.004,(R-.007)-r),.003)
            return d
        return f
    def f_felge(s,Rr,B):
        q=s.felge; n=q['n']; art=q['art']; tw=q.get('dreh',0); br0=q.get('br',.022)
        def f(x,y,z):
            r=np.sqrt(x*x+z*z); w=np.arctan2(z,x); ys=B/2; t=r/Rr
            b=smax(np.abs(r-Rr+.006)-.007,np.abs(y)-ys+.004,.006); horn=smax(np.abs(r-Rr+.004)-.011,np.abs(y-ys+.009)-.007,.006); tel=q.get('tel',.075)
            T=2*np.pi/n; k=(w+tw*t)%T-T/2; br=br0*(.62+.38*(1-t))
            if art=='doppel': k=np.minimum(np.abs(k-T*.15),np.abs(k+T*.15))
            elif art=='y': o=T*.24*np.clip((t-.42)/.58,0,1); k=np.minimum(np.abs(k-o),np.abs(k+o))
            else: k=np.abs(k)
            yy=ys-.014-tel*(1-t); dick=.012+.012*(1-t)
            if art=='schale': sp=smax(np.abs(y-yy+.006-.016*np.cos(n*(w+tw*t)))-.006,.0*r,.002); sp=smax(sp,-(smax(np.abs(k*1.)*r-.028*t,np.abs(t-.62)-.20,.02)),.008)
            else: sp=smax(k*r-br,np.abs(y-yy+dick)-dick,.010)
            sp=smax(sp,np.maximum(r-Rr+.004,.045-r),.008); na=smax(r-.066,np.abs(y-ys+.014+tel+.018)-.030,.014); ko=smax(r-.030,np.abs(y-ys+tel+.0)-.018,.008); return smin(smin(smin(smin(b,horn,.01),sp,.018),na,.03),ko,.01)
        return f
    def f_scheibe(s,Rr):
        def f(x,y,z):
            r=np.sqrt(x*x+z*z); d=smax(np.abs(y)-.016,smax(r-Rr*.78,Rr*.40-r,.004),.004)
            if not s.__dict__.get('bremsfein'): return d
            w=(np.arctan2(z,x)+2.2*r/Rr)%(np.pi/6)-np.pi/12; d=smax(d,-np.maximum(np.maximum(np.abs(w)*r-.0035,.011-np.abs(y)),np.maximum(r-Rr*.75,Rr*.48-r)),.002)      # Nuten
            return np.minimum(d,smax(np.abs(y-.012)-.014,np.maximum(r-Rr*.42,Rr*.12-r),.005))                  # Topf
        return f
    def f_sattel(s,Rr):
        def f(x,y,z): r=np.sqrt(x*x+z*z); w=np.abs(np.arctan2(z,x)); return smax(smax(np.abs(r-Rr*.68)-Rr*.15,np.abs(y)-.050,.02),(w-.52)*r,.02)
        return f
    # ---- Hilfen
    def ob(s,x,a,z1=1.7):
        "Hoehe der Aussenhaut an (x,a)"
        z=np.linspace(z1,.1,640).astype(F); v=s.haupt(np.full(z.shape,x,F),np.full(z.shape,a,F),z); i=np.argmax(v<0); return float(z[i]) if v[i]<0 else .1
    def auf(s,p,P,n=.02,tief=0):
        "Linienzug aus der Projektion auf die Haut legen: Punkte und Normalen"
        Q=np.array(P,float); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; t=np.linspace(0,L[-1],max(3,int(L[-1]/n))); u=np.interp(t,L,Q[:,0]); v=np.interp(t,L,Q[:,1]); W=np.linspace(0,1,500)
        if p=='v': X,A,Z=3-2.9*W[:,None],u,v
        elif p=='h': X,A,Z=-3+2.9*W[:,None],u,v
        elif p=='s': X,A,Z=u,1.3-1.25*W[:,None],v
        else: X,A,Z=u,v,1.7-1.6*W[:,None]
        X,A,Z=[np.broadcast_to(q,(500,len(t))).astype(np.float64) for q in (X,A,Z)]; f=s.haupt(X,A,Z); i=np.argmax(f<0,0); ok=(f<0).any(0)&(i>0); j=np.arange(len(t)); g=np.stack([X[i,j],A[i,j],Z[i,j]],1)[ok]
        if len(g)<2: return None
        G,N=ziehe(s.haupt,g.astype(np.float64),.012); return G-N*tief,N
