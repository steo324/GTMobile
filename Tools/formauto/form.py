from netz import *
VA,HA=1.36,-1.36; RV,RH=.345,.36
basis=kurve([(-2.4,.76),(-2.0,.79),(-1.5,.80),(-.9,.78),(-.3,.70),(.4,.66),(.9,.645),(1.36,.575),(1.8,.45),(2.1,.345),(2.4,.25)])
kot=kurve([(-2.4,.80),(-2.05,.855),(-1.65,.915),(-1.3,.925),(-.9,.875),(-.4,.70),(.1,.60),(.55,.615),(.95,.715),(1.3,.80),(1.6,.755),(1.9,.60),(2.15,.43),(2.4,.30)])
breit=kurve([(-2.4,.97),(-1.9,.99),(-1.36,1.0),(-.8,.965),(-.2,.925),(.4,.915),(.9,.945),(1.36,.975),(1.8,.97),(2.4,.95)])
unten=kurve([(-2.4,.30),(-2.0,.19),(-1.6,.115),(-1.2,.10),(1.6,.10),(2.0,.115),(2.4,.14)])
dachz=kurve([(-2.3,.74),(-1.9,.835),(-1.4,.925),(-.9,1.015),(-.4,1.085),(0,1.105),(.3,1.075),(.65,.965),(1.0,.80),(1.35,.60),(1.6,.42)])
dachb=kurve([(-2.3,.06),(-1.9,.13),(-1.4,.28),(-.9,.48),(-.4,.645),(0,.70),(.4,.715),(.8,.69),(1.15,.60),(1.45,.42),(1.6,.3)])
gau=lambda t:np.exp(-t*t)
def deck(x,a):
    u=(a-.80)/np.where(a<.80,.27,.75); return basis(x)+(kot(x)-basis(x))*gau(u)-.045*np.maximum(a-.80,0)**1.5
def rumpf(x,y,z):
    a=np.sqrt(y*y+1e-6)
    top=(z-deck(x,a))*.93
    tuer=gau((x-.02)/.62)*gau((z-.47-.10*(-x))/.17)            # Hohlkehle in der Tuer, steigt nach hinten an
    seite=a-(breit(x)-.115*tuer-.30*np.maximum(z-.50,0)**2-.55*np.maximum(.27-z,0)**1.6)
    nase=(x-(2.27-.60*(a/.98)**3.4-1.9*np.maximum(z-.24,0)**2-1.2*np.maximum(.20-z,0)))*.9
    heck=(-x-(2.17-.20*(a/.98)**4+.26*(z-.62)-.9*np.maximum(.38-z,0)**1.3))*.95
    f=smax(top,seite,.115); f=smax(f,nase,.13); f=smax(f,heck,.05); return smax(f,unten(x)-z,.03)
def kanzel(x,y,z):
    a=np.abs(y); H=dachz(x)-.42; q=((a/dachb(x))**2.5+(np.maximum(z-.42,0)/np.maximum(H,.02))**2.5)**.4
    return smax((q-1)*np.minimum(np.maximum(H,.02),dachb(x))*.8,np.maximum(x-1.42,-x-2.05),.10)
def rkasten(p,c,s,r):
    q=[np.abs(p[i]-c[i])-s[i]+r for i in range(3)]; return np.sqrt(sum(np.maximum(k,0)**2 for k in q))+np.minimum(np.maximum(np.maximum(q[0],q[1]),q[2]),0)-r
def haupt(x,y,z): return smin(rumpf(x,y,z),kanzel(x,y,z),.055)
# ---- Ausschnitte
LICHT=bogen([(2.03,.40),(1.985,.60),(1.86,.745),(1.66,.835),(1.52,.862)],6)[:-1]+bogen([(1.52,.862),(1.62,.785),(1.78,.68),(1.88,.55),(1.93,.41),(2.03,.40)],6)[:-1]
def ausschnitte(x,y,z,k):
    a=np.abs(y); f=k
    rv=np.sqrt((x-VA)**2+(z-RV)**2)-.372; rh=np.sqrt((x-HA)**2+(z-RH)**2)-.402
    rad=np.minimum(np.maximum(rv,.62-a),np.maximum(rh,.56-a)); f=smax(f,-rad,.012)
    # seitlicher Lufteinlass vor dem Hinterrad: in Fahrtrichtung offen, laeuft nach hinten in den Kotfluegel
    t=np.clip((-x-.42)/.55,0,1); cz=.60+.05*t; ein=smax(np.abs(z-cz)-(.125-.05*t),np.maximum(-x-.97,x+.28),.03); ein=smax(ein,(.80-.10*t)-a,.03); f=smax(f,-ein,.022)
    # Front: Mitte und seitliche Schaechte
    mitte=rkasten((x,a,z),(2.2,0,.185),(.30,.50,.048),.03); sei=smax(np.abs(z-(.255+.10*(a-.75)))-.075,np.abs(a-.755-.12*(z-.25))-.125,.05); sei=smax(sei,1.72-x,.02)
    f=smax(f,-mitte,.018); f=smax(f,-sei,.018)
    # Haubenauslass: zwei grosse Oeffnungen, hinten flach auslaufend
    hz=deck(x,a); h=vieleck(x,a,[(1.70,.10),(1.64,.40),(1.40,.46),(1.33,.41),(1.35,.10)])-.015; tief=(1.70-x)*.27; h=smax(h,(hz-np.clip(.075-tief*.72,.0,.09))-z,.012); f=smax(f,-h,.014)
    # Scheinwerfer
    li=vieleck(x,a,LICHT); f=smax(f,-np.maximum(li,-(k+.045)),.007)
    # Heck: dunkle Oeffnung ueber die ganze Breite, Diffusor
    he=smax(np.abs(z-.60+.05*a*a)-.105,a-.84,.06); f=smax(f,-smax(he,x+2.02,.01),.014)
    di=smax(z-(.19+(-x-1.72)*.42),a-.62,.03); di=smax(di,x+1.72,.02); f=smax(f,-di,.014)
    # Kuehlschlitze hinter der Kabine
    for i in range(4):
        sx=-1.12-.13*i; sl=smax(np.abs(x-sx+.35*(z-.9))-.032,np.abs(a-(.40-.045*i))-(.13-.012*i),.02); f=smax(f,-np.maximum(sl,-(k+.05)),.008)
    # Fugen
    def fuge(d,w=.0028,t=.012): return np.maximum(d-w,-(k+t))
    tuer=zug(x,z,TUER)+np.maximum(.45-a,0)*9; f=smax(f,-fuge(tuer),.004)
    haube=np.minimum(zug(x,a,HAUBE),9); haube=haube+np.where(z<.36,9,0)+np.where(x<.9,9,0); f=smax(f,-fuge(haube),.004)
    hk=zug(x,a,HKLAPPE)+np.where(z<.7,9,0); f=smax(f,-fuge(hk),.004)
    return f
TUER=bogen([(.92,.70),(.86,.50),(.78,.30),(.70,.215),(.40,.20),(-.10,.205),(-.24,.26),(-.30,.42),(-.40,.60),(-.55,.80),(-.62,.92)],6)
HAUBE=bogen([(1.02,.585),(1.35,.60),(1.65,.56),(1.88,.38),(1.99,0)],8)
HKLAPPE=bogen([(-.95,.60),(-1.3,.605),(-1.75,.60),(-2.0,.585)],6)
def grenze_k(x,y,z): return smax(kanzel(x,y,z)-.028, .665+.03*(x<-9)-z+.10*np.maximum(x-.6,0)*0,.02)
schwelle=kurve([(-2.4,.36),(-2.0,.34),(-1.8,.27),(-1.0,.20),(-.4,.175),(.6,.165),(1.0,.18),(1.7,.17),(2.4,.165)])
def voll(x,y,z): k=haupt(x,y,z); return ausschnitte(x,y,z,k),k
def lack(x,y,z): f,_=voll(x,y,z); f=smax(f,-grenze_k(x,y,z)+.0,.005); return smax(f,schwelle(x)+.003-z,.005)
def unterteil(x,y,z): f,_=voll(x,y,z); return smax(f,z-schwelle(x)+.003,.005)
def kabine(x,y,z):
    f,k=voll(x,y,z); f=smax(f,grenze_k(x,y,z)+.005,.005); a=np.abs(y)
    # Fugen der Scheiben
    ws=zug(x,a,WS)+np.where(z<.68,9,0); sf=zug(x,z,SF)+np.maximum(.30-a,0)*9; f=smax(f,-np.maximum(np.minimum(ws,sf)-.0025,-(k+.008)),.004); return f
WS=bogen([(.98,.0),(.95,.35),(.83,.60)],6)+bogen([(.60,.585),(.30,.50),(.05,.455),(.02,0)],6)
SF=bogen([(.72,.70),(.50,.83),(.22,.955),(-.05,.985),(-.35,.955),(-.62,.86),(-.80,.745)],6)
def schale(x,y,z,o,d): return np.abs(haupt(x,y,z)+o)-d
def lampenglas(x,y,z): return smax(schale(x,y,z,.0055,.0035),vieleck(x,np.abs(y),LICHT)+.003,.002)
LED1=bogen([(1.985,.44),(1.945,.60),(1.83,.725),(1.67,.812),(1.56,.842)],6)
LED2=[(1.93,.47),(1.885,.585)]; LED3=[(1.875,.60),(1.80,.68)]; LED4=[(1.785,.692),(1.69,.75)]
def led(x,y,z): return smax(zug(x,np.abs(y),LED1)-.0065,schale(x,y,z,.020,.006),.003)
def linsen(x,y,z):
    a=np.abs(y); d=np.minimum(np.minimum(zug(x,a,LED2),zug(x,a,LED3)),zug(x,a,LED4)); return smax(d-.013,schale(x,y,z,.034,.010),.004)
def splitter(x,y,z):
    a=np.abs(y); p=x-(2.335-.60*(a/1.0)**3.4); f=smax(np.abs(z-.092-.05*np.maximum(a-.90,0))-.0075,smax(p,smax(a-.985,1.745-x,.02),.05),.006)
    e=smax(np.abs(a-.972)-.006,smax(np.abs(z-.15+.10*(2.1-x)*0)-.065,np.abs(x-1.83)-.10+(z-.09)*.7,.02),.004); return smin(f,e,.01)
def schweller(x,y,z):
    a=np.abs(y); b=.955+.05*np.clip((-x+.3)/1.2,0,1); f=smax(np.abs(z-.098)-.008,smax(a-b,np.maximum(x-.92,-x-.90),.03),.006)
    e=smax(np.abs(a-b+.006)-.006,smax(np.abs(z-.15)-.06,np.abs(x+.80)-.12+(z-.09)*.8,.02),.004); return smin(f,e,.01)
def fluegel(x,y,z):
    a=np.abs(y); c=-2.10; t=(x-c)/.17; m=.955+.10*(x-c)*(-1)+.045*(1-t*t)*(-1)*-.35-.02*a*a; d=.017*np.sqrt(np.maximum(1-t*t,0))*(1+.5*t)+.002
    f=smax(np.abs(z-m)-d,smax(np.abs(x-c)-.17,a-.86,.03),.006)
    e=smax(np.abs(a-.862)-.005,smax(np.abs(x-c)-.175,np.abs(z-.945)-.045-.10*(x-c)*0,.05),.004); f=smin(f,e,.008)
    s=smax(np.abs(a-.42)-.007,smax(np.abs(x-(-1.98+.42*(z-.98)*-1*.6))-.050+.10*(z-.8)*.3,np.abs(z-.86)-.108,.03),.004); return smin(f,s,.008)
def finnen(x,y,z):
    a=np.abs(y); r=9.
    for c in(.12,.33,.54): r=np.minimum(r,np.abs(a-c)-.006)
    return smax(smax(r,.115-z,.004),smax(z-(.20+(-x-1.72)*.42),np.maximum(x+1.66,-x-2.19+.25*np.abs(z-.3)),.02),.004)
def gitter(x,y,z):
    """dunkle Einsaetze: Wabenlamellen in Heck und Front"""
    a=np.abs(y); u=np.abs(((y*18+z*31.2)%1)-.5)/18; v=np.abs(((y*18-z*31.2)%1)-.5)/18; w=np.abs(((z*36)%1)-.5)/36
    g=np.minimum(np.minimum(.5/18-u,.5/18-v)*.866,.5/36-w)-.0022
    h=smax(np.abs(x+2.0)-.006,smax(np.abs(z-.60+.05*a*a)-.115,a-.86,.05),.004); vo=smax(np.abs(x-1.93+.25*a*a)-.006,smax(np.abs(z-.20)-.11,a-.90,.03),.004); return np.minimum(smax(h,g,.002),smax(vo,g,.002))
RL=bogen([(.80,.545),(.815,.60),(.78,.655),(.55,.683),(.25,.692),(0,.694)],6)
def ruecklicht(x,y,z): return smax(zug(np.abs(y),z,RL)-.0065,np.abs(x+2.085)-.03,.004)
def auspuff(x,y,z):
    r=np.sqrt((np.abs(y)-.085)**2+(z-.44)**2); return smax(np.abs(r-.055)-.0035,np.abs(x+2.10)-.10,.003)
def spiegel(x,y,z):
    a=np.abs(y); u=np.abs((a-.965)/.105)**3+np.abs((z-.805-.10*(a-.965))/.046)**3; e=smax((np.maximum(u,1e-9)**(1/3)-1+np.maximum((x-.56)/.11,0)**2*.75)*.046,.545-x,.008); s=smax(zug(a,z,[(.66,.765),(.90,.785)])-.007,np.abs(x-.60)-.030,.01); return smin(e,s,.02)
# ---- Rad (Achse y, aussen +y), Mitte im Ursprung
def reifen(R,B):
    def f(x,y,z):
        r=np.sqrt(x*x+z*z); t=np.abs(y)/(B/2); d=smax(r-(R-.012*t**4),np.abs(y)-B/2+.010*np.maximum((R-r)/.05,0)*0+.35*np.maximum(np.abs(r-(R-.05))-.03,0),.030); d=smax(d,(R-.088)-r,.012)
        for c in(-.55,-.18,.18,.55): d=smax(d,-np.maximum(np.abs(y-c*B/2)-.0038,(R-.007)-r),.003)
        return d
    return f
def felge(Rr,B):
    def f(x,y,z):
        r=np.sqrt(x*x+z*z); w=np.arctan2(z,x); ys=B/2
        b=smax(np.abs(r-Rr+.007)-.007,np.abs(y)-ys+.004,.006); horn=smax(np.abs(r-Rr)-.012,np.abs(y-ys+.010)-.007,.006)
        n=10; k=(w+.20*(r/Rr))%(2*np.pi/5); k=np.minimum(np.abs(k-np.pi/5-.19),np.abs(k-np.pi/5+.19)); br=.011+.012*(1-r/Rr)
        tiefe=ys-.018-.045*(1-(r/Rr))**1.0*1.6; sp=smax(k*r-br,np.abs(y-tiefe+.016)-.016-.012*(1-r/Rr),.012); sp=smax(sp,np.maximum(r-Rr+.004,.05-r),.01)
        na=smax(r-.062,np.abs(y-ys+.095)-.030,.014); ko=smax(np.abs(r-.0)-.027,np.abs(y-ys+.062)-.012,.008); f=smin(smin(b,horn,.01),sp,.018); return smin(smin(f,na,.03),ko,.01)
    return f
def scheibe(Rr):
    def f(x,y,z):
        r=np.sqrt(x*x+z*z); w=np.arctan2(z,x); d=smax(np.abs(y)-.016,smax(r-Rr*.80,Rr*.42-r,.004),.004); k=(w+r*9)%(2*np.pi/18)-np.pi/18; q=np.abs((r%.026)-.013); return smax(d,-(np.sqrt((k*r)**2+q*q)-.0035),.002)
    return f
def sattel(Rr):
    def f(x,y,z):
        r=np.sqrt(x*x+z*z); w=np.abs(np.arctan2(z,x)); return smax(smax(np.abs(r-Rr*.70)-Rr*.16,np.abs(y)-.052,.02),(w-.52)*r,.02)
    return f
