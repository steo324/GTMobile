# ======================= Innenraeume (nur fuer das Auto des Spielers) =======================
# Wird von build_cars.py eingebunden. Schalen des Originals behalten ihre Form und bekommen PBR-Materialien,
# Lenkrad, Sitze, Instrumente, Schalter und Gurte sind neu. Materialname: I_<Textur>_<Farbe>.
# Bewegliche Knoten: LENK (dreht um Y), ZEIGER_x (dreht um Y, Null = oben), DISPLAY/TACHO/DREH/TANK/TEMP (Flaechen mit UV).
IF={'schwarz':(.018,.018,.020),'anthrazit':(.045,.046,.050),'grau':(.13,.13,.14),'hell':(.42,.40,.37),'rot':(.42,.018,.018),'blau':(.015,.06,.32),'gelb':(.75,.48,.02),'gruen':(.02,.32,.05),'orange':(.80,.19,.015),
    'braun':(.15,.055,.022),'tan':(.36,.19,.085),'weiss':(.72,.72,.72),'alu':(.62,.63,.65),'dunkel':(.10,.10,.11),'chrom':(.85,.85,.86),'rosa':(.72,.13,.30),'creme':(.62,.50,.36),'holz':(.17,.06,.018),'eis':(.45,.75,1.)}
def imat(n):
    _,tex,f=n.split('_'); m=bpy.data.materials.new(n); m.use_nodes=True; p=m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value=(*IF[f],1); p.inputs['Metallic'].default_value=1 if tex in('Metall','Spiegel') else 0
    p.inputs['Roughness'].default_value={'Leder':.5,'Kunststoff':.62,'Alcantara':.93,'Carbon':.26,'Metall':.34,'Teppich':.96,'Gurt':.72,'Glanz':.12,'Spiegel':.03,'Licht':.5}[tex]; m.use_backface_culling=True; m.diffuse_color=(*IF[f],1); MATS[n]=m; return m
_mat=mat
def mat(n): return MATS[n] if n in MATS else imat(n) if n.startswith('I_') else _anzeige(n) if n.startswith('A_') else _mat(n)
def _anzeige(n): m=bpy.data.materials.new(n); m.use_backface_culling=True; m.diffuse_color=(.1,.5,.8,1); MATS[n]=m; return m

def setz(objs,M):
    for o in objs: o.data.transform(M)
    return objs
def zyl(r,h,m,n=24,fase=.12,p=(0,0,0)):
    "Zylinder um Y, Vorderseite +Y bei h"
    f=min(r,h)*fase; v,fc,_=lathe([(0,r),(h-f,r),(h,r-f),(h,.0005)],m,n); return mesh('zy',[(-c+p[0],a+p[1],b+p[2]) for a,b,c in v],fc,m,35)
def ring(R,r,m,a0=0,a1=360,n=56,k=10,fr=lambda a:1.,flach=1.,y=0,name='ri'):
    "Torus um Y, Radius R*fr(Winkel), 0 Grad = oben (+Z), im Uhrzeigersinn aus Fahrersicht (Fahrer bei +Y)"
    zu=a1-a0>=359.9; N=n if zu else n+1; v=[]; f=[]
    for i in range(N):
        a=math.radians(a0+(a1-a0)*i/n); q=R*fr(a)
        for j in range(k): b=2*math.pi*j/k; d=r*math.cos(b); v.append((-math.sin(a)*(q+d),y+r*flach*math.sin(b),math.cos(a)*(q+d)))
    for i in range(n if zu else n):
        for j in range(k): f.append((i*k+j,((i+1)%N)*k+j,((i+1)%N)*k+(j+1)%k,i*k+(j+1)%k))
    if not zu: f+=[tuple(range(k)),tuple(range((N-1)*k,N*k))]
    return mesh(name,v,f,m,60)
def flaeche(name,w,h,m,y=0,rund=False):
    "Anzeigeflaeche in XZ, Blick von +Y; UV 0..1 von links unten aus Fahrersicht"
    if rund: n=40; P=[(.5+.5*math.sin(2*math.pi*i/n),.5+.5*math.cos(2*math.pi*i/n)) for i in range(n)]
    else: P=[(0,0),(1,0),(1,1),(0,1)]
    v=[(-(a-.5)*w,y,(b-.5)*h) for a,b in P]; me=bpy.data.meshes.new(name); me.from_pydata(v,[],[tuple(range(len(v)))]); me.materials.append(mat(m))
    if me.polygons[0].normal.y<0: me.flip_normals()
    uv=me.uv_layers.new(name='UVMap')
    for l in me.loops: uv.data[l.index].uv=P[l.vertex_index]
    return link(bpy.data.objects.new(name,me))
def naht(pts,m,r=.0011,teil=.011):
    "Ziernaht: kurze Stiche entlang einer Linie"
    o=[]; P=[Vector(p) for p in pts]
    v=[];f=[]
    for a,b in zip(P,P[1:]):
        d=b-a; n=max(1,int(d.length/teil))
        for i in range(n):
            p=a+d*(i+.2)/n; q=a+d*(i+.8)/n; t=(q-p).normalized(); s=t.cross(Vector((0,1,0))); s=s.normalized() if s.length>.1 else Vector((1,0,0)); u=s.cross(t); k=len(v)
            for c in (p,q): v+=[c+s*r,c+u*r,c-s*r,c-u*r]
            f+=[(k+j,k+(j+1)%4,k+4+(j+1)%4,k+4+j) for j in range(4)]
    return mesh('na',v,f,m,60) if v else None

def knopf(x,z,r,farbe,y=0,art='druck'):
    if art=='druck': return [zyl(r*1.35,.004,'I_Metall_dunkel',18,p=(x,y,z)),zyl(r,.010,'I_Kunststoff_'+farbe,18,.3,p=(x,y,z))]
    if art=='dreh':
        o=[zyl(r*1.5,.003,'I_Metall_alu',20,p=(x,y,z)),zyl(r,.016,'I_Kunststoff_'+farbe,12,.15,p=(x,y,z))]; o.append(box('st',(x-.0012,y+.0155,z),(x+.0012,y+.0172,z+r*.95),'I_Kunststoff_weiss',0)); return o
    if art=='kipp': return [zyl(r*.9,.004,'I_Metall_alu',12,p=(x,y,z)),tube('ki',[(x,y,z),(x,y+.022,z+.010)],.0032,'I_Metall_chrom',8)]
def lenkrad(art,R,ak):
    "Lenkrad in XZ, Fahrerseite +Y; gibt Teile und Display-Flaeche zurueck"
    o=[]; disp=None
    if art=='klassik':
        o.append(ring(R,.0125,'I_Leder_'+ak if ak!='holz' else 'I_Glanz_holz',k=12)); o.append(ring(R,.0131,'I_Metall_chrom',88,92,4)); o.append(ring(R,.0131,'I_Metall_chrom',268,272,4))
        for a in (90,180,270):
            c,s=math.cos(math.radians(a)),math.sin(math.radians(a)); q=[]
            for t0,t1,w in ((.18,.34,.036),(.34,.36,.034),(.44,.46,.031),(.55,.57,.029),(.66,.68,.027),(.78,.95,.026)): 
                b=box('sp',(-w/2,-.018*(1-t0)-.0015,R*t0),(w/2,-.018*(1-t0)+.0015,R*t1),'I_Metall_alu',.0008); q.append(b)
            for sx in (-1,1): q.append(leiste((sx*.0145,-.0125,R*.33),(sx*.011,-.004,R*.80),.003,.007,'I_Metall_alu','sp'))
            setz(q,Matrix.Rotation(math.radians(a),4,'Y')); o+=q
        o.append(zyl(R*.23,.020,'I_Metall_alu',32,.2,(0,-.028,0))); o.append(zyl(R*.17,.028,'I_Leder_schwarz',32,.5,(0,-.024,0))); o.append(ring(R*.175,.002,'I_Metall_chrom',y=.001,n=32,k=6))
        for i in range(6): a=i*math.pi/3; o.append(zyl(.004,.004,'I_Metall_chrom',6,p=(math.sin(a)*R*.205,-.009,math.cos(a)*R*.205)))
    elif art=='modern':
        fr=lambda a:1-.10*max(0,-math.cos(a)-.62)/.38
        o.append(ring(R,.0150,'I_Leder_schwarz',fr=fr,k=12,flach=1.12)); 
        for a0,a1 in ((52,128),(232,308)): o.append(ring(R,.0157,'I_Alcantara_anthrazit',a0,a1,20,fr=fr,k=12,flach=1.12)); 
        for a in (52,128,232,308): o.append(ring(R,.0161,'I_Leder_'+ak,a-.8,a+.8,2,fr=fr,k=12,flach=1.12))
        P=[(-math.sin(math.radians(a))*(R-.0125),.0098,math.cos(math.radians(a))*(R-.0125)*(fr(math.radians(a)))) for a in range(0,361,5)]; o.append(naht(P,'I_Gurt_'+(ak if ak!='schwarz' else 'grau')))
        o.append(loft('hu',[(-.030,.058,-.048,.042),(-.004,.064,-.054,.046),(.010,.058,-.048,.040),(.017,.040,-.034,.028)],'I_Leder_schwarz',3.2,n=36,k=3)); o.append(zyl(.013,.0025,'I_Metall_chrom',28,p=(0,.0165,-.002)))
        for s in (1,-1):
            o.append(loft('ar',[(-.012,.040,-.021,.021),(.000,.044,-.024,.024),(.007,.040,-.020,.020)],'I_Kunststoff_schwarz',3.5,n=28,k=2,xc=s*(R*.60))); o.append(leiste((s*R*.42,-.003,.024),(s*R*.92,-.001,.020),.004,.009,'I_Metall_alu'))
            for i in range(2):
                for j in range(2): o.append(box('kn',(s*R*.60-.017+i*.018,.004,-.014+j*.015),(s*R*.60-.001+i*.018,.0095,-.002+j*.015),'I_Kunststoff_anthrazit',.002))
            o.append(loft('pa',[(-.030,.013,-.045,.040),(-.026,.013,-.045,.040)],'I_Metall_alu',3.5,k=1,n=20,xc=s*R*.60))
        o.append(leiste((-.012,-.004,-.045),(-.017,-.002,-R*.88),.012,.007,'I_Metall_alu')); o.append(leiste((.012,-.004,-.045),(.017,-.002,-R*.88),.012,.007,'I_Metall_alu'))
    else:   # renn / formel: Carbonplatte mit Griffen
        F=art=='formel'; W,H=R*.98,R*.66
        o.append(loft('pl',[(-.010,W*.74,-H*.86,H*.78),(.0,W*.77,-H*.90,H*.82),(.006,W*.74,-H*.86,H*.78)],'I_Carbon_anthrazit',4.2,n=44,k=2))
        for s in (1,-1):
            o.append(tube('gr',[(s*W*.52,0,H*.92),(s*W*.86,.002,H*.88),(s*W*1.0,.004,H*.40),(s*W*.96,.004,-H*.15),(s*W*.99,.003,-H*.62),(s*W*.82,.001,-H*1.02),(s*W*.50,0,-H*.98)],.0155,'I_Alcantara_schwarz',12))
            o.append(naht([(s*W*.985-s*.012,.0135,H*.40),(s*W*.945-s*.012,.0135,-H*.12),(s*W*.975-s*.012,.0135,-H*.6)],'I_Gurt_'+(ak if ak!='schwarz' else 'gelb')))
            o.append(loft('pa',[(-.034,.026,-.036,.040),(-.030,.026,-.036,.040)],'I_Carbon_anthrazit',3,k=1,n=20,xc=s*W*.72))
        if not F: o.append(tube('un',[(-W*.52,0,-H*.98),(0,0,-H*1.02),(W*.52,0,-H*.98)],.0125,'I_Alcantara_schwarz',12))
        dw,dh=(R*.86,R*.46); dz=H*.22; o.append(box('dg',(-dw/2-.007,.0,dz-dh/2-.007),(dw/2+.007,.013,dz+dh/2+.014),'I_Kunststoff_schwarz',.004))
        disp=(dw,dh,.0136,dz)
        FB=('rot','gelb','gruen','blau','weiss','orange')
        for s in (1,-1):
            for i,z in enumerate((.62,.30,-.02)): o+=knopf(s*W*.60,H*z,.0062,FB[(i+(s>0)*3)%6],.006)
            o+=knopf(s*W*.42,-H*.40,.0085,'schwarz' if s>0 else 'rot',.006,'dreh'); o+=knopf(s*W*.17,-H*.52,.0075,'blau' if s>0 else 'gelb',.006,'dreh')
        o+=knopf(0,-H*.76,.0085,ak if ak in FB else 'orange',.006,'dreh'); o.append(zyl(.026,.020,'I_Metall_dunkel',28,p=(0,-.030,0)))
        for i in range(6): a=i*math.pi/3; o.append(zyl(.003,.003,'I_Metall_chrom',6,p=(math.sin(a)*.02,-.031,math.cos(a)*.02)))
    return [x for x in o if x],disp

def instrument(name,r,x,z,zeiger=True):
    "Rundinstrument in XZ; Zifferblatt per Shader, Zeiger als eigener Knoten"
    o=[ring(r*1.06,r*.075,'I_Metall_chrom',n=40,k=8,y=.004),zyl(r*1.06,.002,'I_Kunststoff_schwarz',32,p=(0,-.004,0))]; setz(o,Matrix.Translation((x,0,z)))
    f=flaeche(name,2*r,2*r,'A_'+name.split('_')[0],0,True); f.location=(x,.0005,z); n=[f]
    if zeiger:
        l=r*.80; w=max(r*.030,.0009); v=[(-w,.0,-r*.20),(w,.0,-r*.20),(w*.45,.0,l),(-w*.45,.0,l)]; v+=[(a,.0022,c) for a,_,c in v]; q=mesh('ZEIGER_'+name,v,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'A_Zeiger',30)
        k=zyl(r*.11,.004,'I_Kunststoff_schwarz',20,.3); z2=join([q,k],'ZEIGER_'+name); z2.location=(x,.0045,z); n.append(z2)
    return o,n

def sitz(x,y,z,h,art,ak):
    "Sitz: x Mitte, y Lehne (hinten), z Sitzflaeche, h Lehnenhoehe"
    o=[]
    if art in('renn','proto','formel'):
        o.append(loft('sc',[(y-.47,.235,z-.02,z+.10),(y-.30,.250,z-.05,z+.13),(y-.05,.255,z-.05,z+.20),(y+.06,.250,z-.02,z+.34)],'I_Carbon_anthrazit',3.6,n=36,k=3,xc=x)); M=Matrix.Translation((x,y,z+.05))@Matrix.Rotation(math.radians(-14),4,'X')
        r=[loft('ru',[(-.06,.235,0,h),(.03,.245,-.02,h+.02),(.07,.215,.02,h)],'I_Carbon_anthrazit',5,n=44,k=2),loft('po',[(-.095,.150,.04,h-.10),(-.055,.165,.02,h-.07)],'I_Alcantara_schwarz',4,n=32,k=2)]
        for s in (1,-1):
            r.append(loft('sb',[(-.20,.030,.10,h*.62),(-.05,.045,.03,h*.72)],'I_Alcantara_anthrazit',2.8,n=24,k=3,xc=s*.215)); r.append(loft('ko',[(-.22,.022,h-.20,h-.02),(-.04,.034,h-.24,h+.02)],'I_Alcantara_anthrazit',2.8,n=24,k=3,xc=s*.185))
            gu='I_Gurt_'+(ak if ak!='schwarz' else 'rot'); r.append(leiste((s*.075,-.105,h-.14),(s*.055,-.175,.12),.052,.004,gu)); r.append(box('sn',(s*.065-.030,-.158,.30),(s*.065+.030,-.142,.35),'I_Metall_alu',.004))
        setz(r,M); o+=r; o.append(box('kp',(x-.17,y-.44,z+.02),(x+.17,y-.05,z+.075),'I_Alcantara_schwarz',.03))
    else:
        L='I_Leder_'+(ak if art=='klassik' else 'schwarz'); I='I_Alcantara_anthrazit' if art=='modern' else L
        o.append(loft('ki',[(y-.50,.225,z-.02,z+.085),(y-.44,.245,z-.05,z+.115),(y-.20,.250,z-.05,z+.10),(y+.02,.235,z-.04,z+.10)],L,3.6,n=36,k=4,xc=x)); r=[loft('le',[(-.07,.215,.0,h-.16),(-.02,.245,-.03,h-.13),(.05,.235,-.02,h-.15)],L,3.6,n=40,k=3)]
        for i in range(5): r.append(box('pf',(-.125,-.088,.07+i*(h-.32)/5),(.125,-.05,.07+(i+.92)*(h-.32)/5),I,.016)); o.append(box('pf',(x-.13,y-.46+i*.078,z+.085),(x+.13,y-.46+i*.078+.072,z+.128),I,.016))
        for s in (1,-1):
            r.append(loft('wa',[(-.125,.026,.06,h*.58),(-.02,.048,.0,h*.66)],L,2.6,n=24,k=3,xc=s*.195)); o.append(loft('wb',[(y-.46,.030,z+.03,z+.135),(y-.10,.045,z+.03,z+.165)],L,2.6,n=20,k=3,xc=x+s*.205)); r.append(tube('ks',[(s*.055,.0,h-.18),(s*.055,-.005,h-.04)],.006,'I_Metall_chrom',8))
            r.append(naht([(s*.140,-.092,.07),(s*.140,-.092,h-.26)],'I_Gurt_'+(ak if ak!='schwarz' else 'grau')))
        r.append(loft('kf',[(-.055,.115,h-.09,h+.06),(-.01,.135,h-.11,h+.08),(.035,.120,h-.09,h+.06)],L,3.0,n=32,k=3)); setz([q for q in r if q],Matrix.Translation((x,y,z+.05))@Matrix.Rotation(math.radians(-16),4,'X')); o+=[q for q in r if q]
    return o

def duese(p,w,h,rund=False):
    o=[]
    if rund: o=[ring(w/2,.0055,'I_Metall_alu',n=28,k=8),zyl(w/2,.002,'I_Kunststoff_schwarz',24,p=(0,-.012,0))]+[box('la',(-w*.42,-.008,-w*.32+i*w*.16-.001),(w*.42,.001,-w*.32+i*w*.16+.001),'I_Kunststoff_anthrazit',0) for i in range(5)]
    else:
        o=[box('dr',(-w/2-.005,-.012,h/2),(w/2+.005,.004,h/2+.005),'I_Metall_alu',.0015),box('dr',(-w/2-.005,-.012,-h/2-.005),(w/2+.005,.004,-h/2),'I_Metall_alu',.0015),box('dr',(-w/2-.005,-.012,-h/2),(-w/2,.004,h/2),'I_Metall_alu',.0015),box('dr',(w/2,-.012,-h/2),(w/2+.005,.004,h/2),'I_Metall_alu',.0015),box('dg',(-w/2,-.012,-h/2),(w/2,-.010,h/2),'I_Kunststoff_schwarz',0)]
        o+=[box('la',(-w/2,-.009,-h/2+(i+.5)*h/5-.001),(w/2,.001,-h/2+(i+.5)*h/5+.001),'I_Kunststoff_anthrazit',0) for i in range(5)]+[box('dk',(-.004,-.002,-.004),(.004,.005,.004),'I_Metall_alu',.001)]
    return setz(o,Matrix.Translation(p))
def schalttafel(p,w=.20,h=.12,ak='rot'):
    "Carbonplatte mit Kippschaltern, Knoepfen und Drehreglern"
    o=[loft('ta',[(-.012,w/2,-h/2,h/2),(-.002,w/2+.002,-h/2-.002,h/2+.002),(.0,w/2,-h/2,h/2)],'I_Carbon_anthrazit',9,n=36,k=1)]; F=('rot','gruen','blau','gelb','weiss','orange')
    for i in range(5):
        x=w*(.38-i*.19); o+=knopf(x,h*.28,.0055,'schwarz',0,'kipp'); o+=knopf(x,-h*.02,.0062,F[i%6],0); o.append(box('sl',(x-.009,.0,h*.28-.017),(x+.009,.0009,h*.28-.0125),'I_Kunststoff_weiss',0))
    for i in range(3): o+=knopf(w*(.30-i*.30),-h*.31,.0095,('schwarz','rot','schwarz')[i],0,'dreh')
    for sx in (-1,1):
        for sz in (-1,1): o.append(zyl(.003,.0015,'I_Metall_chrom',8,p=(sx*w*.46,0,sz*h*.42)))
    return setz(o,Matrix.Translation(p)@Matrix.Rotation(math.radians(12),4,'X'))

GT3NEU=('Citrin','Isar','Cinghiale','Neckar','Kea')
# id: (Art, Anzeige, Akzentfarbe)
INNEN={'Citrin':('proto','display','gelb'),'Flauschi':('proto','display','rosa'),'Isar':('proto','display','blau'),'Cinghiale':('proto','display','gruen'),'Neckar':('proto','display','rot'),'Kea':('proto','display','orange'),'Kompakt':('modern','rund','grau'),'Mieze':('modern','rund','rosa'),'Sport':('modern','rund','orange'),'Coupe':('modern','rund','blau'),'Tuner':('modern','rund','rot'),'Phoenix':('modern','rund','grau'),'Boxer':('modern','rund','tan'),'Mittelmotor':('modern','rund','rot'),
 'Roadster':('modern','rund','braun'),'Knirps':('klassik','rund','creme'),'Muscle':('klassik','rund','holz'),'MuscleS':('klassik','rund','schwarz'),'Keil':('klassik','rund','braun'),'Klassik':('klassik','rund','schwarz'),'Drift':('klassik','rund','schwarz'),'Rosso':('klassik','rund','tan'),
 'KompaktCup':('renn','rund','rot'),'Limousine':('renn','display','blau'),'Rallye':('renn','display','gelb'),'Hyper':('modern','display','orange'),'Nova':('renn','display','orange'),'Maunz':('modern','rund','orange'),
 'Titan':('renn','display','gelb'),'Zenit':('renn','display','gruen'),'Kaiju':('renn','display','blau'),'Falke':('renn','display','rot'),'BoxerGT4':('renn','display','gelb'),'TunerGT4':('renn','display','blau'),'MuscleGT4':('renn','display','rot'),'RossoGT4':('renn','display','rot'),
 'Prototyp':('proto','display','blau'),'Orca':('proto','display','blau'),'Lynx':('proto','display','orange'),'Kometa':('proto','display','rot'),'Halcyon':('proto','display','blau'),'Raijin':('proto','display','gruen'),'Nordwind':('proto','display','gelb'),'P963':('proto','display','rot'),'Formel':('formel','display','rot'),'Neon':('formel','display','gelb'),'Zenturio':('proto','display','rot')}

def innenraum(id):
    from mathutils.bvhtree import BVHTree
    art,anz,ak=INNEN[id]; bpy.ops.import_scene.gltf(filepath=f"{MOD}/{id}.glb"); bpy.context.view_layer.update(); al=[o for o in bpy.data.objects if o.type=='MESH']
    st=[o.matrix_world@v.co for o in al if o.name.startswith('STEER') for v in o.data.vertices]
    if st: lo=[min(q[i] for q in st) for i in range(3)]; hi=[max(q[i] for q in st) for i in range(3)]; C=Vector((lo[0]+hi[0],0,0))/2; R=(hi[0]-lo[0])/2-.012; oben=max(st,key=lambda q:q.z); unten=min(st,key=lambda q:q.z); C.y=(oben.y+unten.y)/2; C.z=(oben.z+unten.z)/2; neig=math.atan2(unten.y-oben.y,oben.z-unten.z)
    else: C=Vector((.34,-.08,.75)) if id=='Keil' else Vector((.34,-.30,.70)); R=.165; neig=math.radians(20)
    neig=min(max(abs(neig),math.radians(8)),math.radians(30))
    if art=='renn': R=min(R,.150)
    if art in('proto','formel'): R=min(R,.135)
    o=[]; knoten=[]; P=[]; F=[]; K=[q for q in al if q.name.split('.')[0]=='Koerper'][0]; zhab=any('Interiors' in m.name for m in K.data.materials); sitze=[]
    if zhab:
        b=bmesh.new(); b.from_mesh(K.data); b.transform(K.matrix_world); im=[k for k,m in enumerate(K.data.materials) if 'Interiors' in m.name]
        bmesh.ops.delete(b,geom=[f for f in b.faces if f.material_index not in im],context='FACES')
        # Inseln ueber gemeinsame Orte verbinden, ohne das Netz zu veraendern (behaelt Normalen)
        ort={}; 
        for f in b.faces:
            for v in f.verts: ort.setdefault((round(v.co.x*1500),round(v.co.y*1500),round(v.co.z*1500)),[]).append(f)
        seen=set(); weg=[]; L=[]
        for f in b.faces:
            if f in seen: continue
            stap=[f]; seen.add(f); c=[]
            while stap:
                g=stap.pop(); c.append(g)
                for v in g.verts:
                    for h in ort[(round(v.co.x*1500),round(v.co.y*1500),round(v.co.z*1500))]:
                        if h not in seen: seen.add(h); stap.append(h)
            q=[v.co for g in c for v in g.verts]; L.append((c,[min(p[k] for p in q) for k in range(3)],[max(p[k] for p in q) for k in range(3)]))
        zb=min(l[1][2] for l in L); XM=max(l[2][0] for l in L); ZM=max(l[2][2] for l in L); ms=['I_Kunststoff_schwarz','I_Leder_schwarz','I_Teppich_schwarz','I_Alcantara_grau','I_Leder_'+ak if ak in('tan','braun','creme','grau') else 'I_Alcantara_anthrazit','I_Spiegel_alu','I_Metall_dunkel','I_Carbon_anthrazit','I_Alcantara_schwarz']
        renn=art=='renn'; cls={}
        for c,a,e in L:
            g=[e[k]-a[k] for k in range(3)]; m=[(e[k]+a[k])/2 for k in range(3)]
            if .3<g[0]<.62 and .4<g[1]<1.05 and g[2]>.38 and abs(m[0])>.2 and a[1]>C.y-.12: sitze.append((m[0],a,e)); weg+=c; continue
            if any(abs(m[0]-s[0])<.12 and m[2]>s[2][2]-.12 and m[1]>s[1][1] for s in sitze) and g[0]<.32: weg+=c; continue
            if abs(m[0]-C.x)<.13 and C.y-.36<m[1]<C.y+.02 and m[2]>C.z-.16 and g[0]<.5 and g[2]<.2: weg+=c; continue    # alte Instrumente und Lenksaeule
            klein=max(g)<.34
            for f in c:
                n=f.normal; p=f.calc_center_median()
                if klein: t=5 if p.z>ZM-.30 and n.y>.75 and g[0]>.12 else 0 if p.z>ZM-.30 else 6 if g[2]>.10 else 0
                elif n.z<-.45 and p.z>ZM-.32: t=3 if not renn else 0
                elif p.z>ZM-.38: t=0
                elif n.z>.55 and p.z<zb+.20: t=2 if not renn else 6
                elif abs(n.x)>.55 and abs(p.x)>XM*.72: t=(7 if p.z>zb+.22 else 0) if renn else (4 if zb+.16<p.z<C.z-.02 else 1)
                elif p.y<C.y+.12 and n.z>.40: t=8 if renn else 1
                elif p.y<C.y+.12: t=7 if renn and p.z>C.z-.24 and n.y>.3 else 0
                else: t=1 if p.z>zb+.25 else 2
                cls[f]=t
        for f,t in cls.items(): f.material_index=t
        bmesh.ops.delete(b,geom=weg,context='FACES')
        if id=='Keil':        # das Original hat statt Kabine nur einen flachen Deckel: aufschneiden, Wanne und Sitze einsetzen
            for co,no in (((0,-.26,0),(0,1,0)),((0,.92,0),(0,1,0)),((.62,0,0),(1,0,0)),((-.62,0,0),(1,0,0))): bmesh.ops.bisect_plane(b,geom=b.verts[:]+b.edges[:]+b.faces[:],plane_co=co,plane_no=no)
            bmesh.ops.delete(b,geom=[f for f in b.faces if -.26<f.calc_center_median().y<.92 and abs(f.calc_center_median().x)<.62 and f.calc_center_median().z<.95],context='FACES')
            for lo,hi,m in (((-.64,-.30,.20),(.64,.95,.23),'I_Teppich_schwarz'),((-.66,-.28,.20),(-.62,.93,.74),'I_Leder_schwarz'),((.62,-.28,.20),(.66,.93,.74),'I_Leder_schwarz'),((-.64,-.30,.42),(.64,-.25,.725),'I_Leder_schwarz'),((-.64,-.31,.655),(.64,-.243,.675),'I_Glanz_holz'),((-.64,.92,.20),(.64,.95,.80),'I_Teppich_schwarz'),((-.09,-.28,.20),(.09,.90,.40),'I_Leder_schwarz')): o.append(box('wa',lo,hi,m,.012))
            for x in (.34,-.34): o+=sitz(x,.62,.30,.58,'klassik','braun')
            o.append(tube('sh',[(0,.02,.40),(0,.0,.54)],.006,'I_Metall_chrom',10)); o.append(zyl(.022,.034,'I_Glanz_holz',20,.5,(0,-.02,.555)))
        bmesh.ops.remove_doubles(b,verts=b.verts,dist=.0005); me=bpy.data.meshes.new('schale'); b.to_mesh(me); b.free()
        if me.attributes.get('custom_normal'): me.attributes.remove(me.attributes['custom_normal'])     # alte Normalen passen nach dem Umbau nicht mehr
        for n in ms: me.materials.append(mat(n))
        me.polygons.foreach_set('use_smooth',[p.material_index!=5 for p in me.polygons]); sch=link(bpy.data.objects.new('schale',me)); sch.data.set_sharp_from_angle(angle=math.radians(38)); o.append(sch); P=[v.co.copy() for v in me.vertices]; F=[tuple(p.vertices) for p in me.polygons]
    else:
        for q in al:
            if q.name.startswith(('STEER','WHEEL','TEIL')): continue
            k=len(P); P+=[q.matrix_world@v.co for v in q.data.vertices]
            for p in q.data.polygons:
                if not q.data.materials[p.material_index].name.startswith(('Cockpit','Sitz','Glas')): F.append(tuple(k+i for i in p.vertices))
    gp=[];gf=[]; kp=[];kf=[]      # Scheiben (Kante der Seitenwaende) und Karosserie ohne Scheiben (Lichtrechnung)
    for q in al:
        if q.name.startswith(('STEER','WHEEL','TEIL')): continue
        for A,B,gl in ((gp,gf,True),(kp,kf,False)):
            k=len(A); A+=[q.matrix_world@v.co for v in q.data.vertices]
            for p in q.data.polygons:
                n=q.data.materials[p.material_index].name; g=n.startswith('Glas') or 'Transperent' in n or 'Glass' in n or n.startswith('Scheibe') and id!='Formel'
                if g==gl and not n.startswith(('Cockpit','Sitz','Helm','Innen')) and 'Interiors' not in n and not (id=='Formel' and n.startswith('Scheibe')): B.append(tuple(k+i for i in p.vertices))
    if id=='Formel': F=kf; P=kp
    for q in al: bpy.data.objects.remove(q)
    T=BVHTree.FromPolygons(P,F)
    def nach_vorn(x,z,y=None):
        h=T.ray_cast(Vector((x,C.y+.25 if y is None else y,z)),Vector((0,-1,0))); return h[0].y if h[0] else None
    # Lenkrad
    lr,disp=lenkrad({'proto':'renn'}.get(art,art),R,ak); L=join(lr,'LENK'); ML=Matrix.Translation(C)@Matrix.Rotation(neig,4,'X'); L.matrix_world=ML; knoten.append(L)
    ML2=ML.copy()
    if art!='formel': o.append(tube('sa',[ML2@Vector((0,-.02,0)),ML2@Vector((0,-.30,0))],.030,'I_Kunststoff_schwarz',14))
    if disp: d=flaeche('DISPLAY_LENK',disp[0],disp[1],'A_DISPLAY'); d.data.transform(Matrix.Translation((0,disp[2],disp[3]))); d.parent=L; knoten.append(d)
    if art in('modern','klassik'):
        for s in (1,-1): o.append(tube('he',[ML2@Vector((s*.03,-.06,.0)),ML2@Vector((s*.09,-.055,.012)),ML2@Vector((s*.145,-.04,.020))],.0065,'I_Kunststoff_schwarz',8))
    # Instrumententraeger hinter dem Lenkrad
    if art in('modern','klassik') or (art=='renn'):
        h=nach_vorn(C.x,C.z+.04,C.y-.03); y=min(max((h if h is not None else C.y-.20)+.035,C.y-.23),C.y-.115); zc=C.z+R*.36; g=[]; w,hh=(.300,.112) if art!='renn' else (.215,.118)
        if id in('Hyper','Maunz','Nova'): y=C.y-.13
        if art=='klassik': g.append(loft('tr',[(-.10,w/2+.012,-hh/2-.02,hh/2+.022),(.0,w/2+.012,-hh/2-.012,hh/2+.016)],'I_Leder_schwarz',7,n=44,k=2)); g.append(loft('fr',[(.0,w/2+.004,-hh/2-.006,hh/2+.008),(.004,w/2+.002,-hh/2-.004,hh/2+.006)],'I_Glanz_holz' if ak=='holz' else 'I_Metall_dunkel',7,n=44,k=1))
        elif art=='modern':
            g.append(loft('tr',[(-.10,w/2+.018,-hh/2-.02,hh/2+.012),(-.012,w/2+.018,-hh/2-.012,hh/2+.012)],'I_Kunststoff_schwarz',5,n=44,k=2)); g.append(loft('fr',[(-.012,w/2+.008,-hh/2-.004,hh/2+.004),(.0,w/2+.006,-hh/2-.004,hh/2+.004)],'I_Kunststoff_anthrazit',5,n=44,k=1))
            n=22; v=[]; 
            for yy,k in ((-.10,1.),(.045,1.),(.045,.93),(-.10,.93)):
                for i in range(n+1): a=math.radians(-12+204*i/n); v.append(((w/2+.030)*k*math.cos(a),yy-(.02*abs(math.cos(a)) if yy>0 else 0),(hh/2+.024)*k*math.sin(a)-.006))
            N=n+1; f=[(r*N+i,r*N+i+1,((r+1)%4)*N+i+1,((r+1)%4)*N+i) for r in range(4) for i in range(n)]+[(0,N,2*N,3*N),(n,N+n,2*N+n,3*N+n)]; g.append(mesh('ha',v,f,'I_Leder_schwarz',40))
            g.append(naht([((w/2+.031)*math.cos(math.radians(a)),.034-.02*abs(math.cos(math.radians(a))),(hh/2+.0252)*math.sin(math.radians(a))-.006) for a in range(0,181,6)],'I_Gurt_'+(ak if ak!='schwarz' else 'grau')))
        else: g.append(loft('tr',[(-.09,w/2+.004,-hh/2,hh/2+.004),(-.004,w/2+.012,-hh/2-.010,hh/2+.012),(.006,w/2+.010,-hh/2-.008,hh/2+.010)],'I_Carbon_anthrazit',6,n=44,k=2)); g.append(tube('kb',[(.05,-.08,-hh/2),(.07,-.10,-hh/2-.08),(.02,-.12,-hh/2-.16)],.006,'I_Kunststoff_schwarz',8))
        kn=[]
        if anz=='rund' and art!='renn':
            r1=.050 if art=='modern' else .046
            for nm,r,x,z in (('DREH',r1,.082,0),('TACHO',r1,-.082,0),('TANK',.019,.0,.026),('TEMP',.019,.0,-.024)): a,b_=instrument(nm,r,x,z); g+=a; kn+=b_
        elif art=='renn' and anz=='rund':
            for nm,r,x,z in (('DREH',.050,.030,0),('TACHO',.030,-.062,.018)): a,b_=instrument(nm,r,x,z); g+=a; kn+=b_
        else:
            q=.010 if art=='renn' else .004; g.append(box('dr',(-w/2+.004,.0,-hh/2+.002),(w/2-.004,q,hh/2-.002),'I_Kunststoff_schwarz',.004)); f=flaeche('DISPLAY_TAFEL',w-.022,hh-.020,'A_DISPLAY'); f.location=(0,q+.0006,0); kn.append(f)
        if art!='modern' and anz=='rund':       # Uhren sitzen auf der Blende, nicht dahinter
            for q in kn: q.location.y+=.005 if art=='klassik' else .0075
        M=Matrix.Translation((C.x,y,zc))@Matrix.Rotation(math.radians(14),4,'X'); g=[q for q in g if q]; setz(g,M); o+=g
        for q in kn: q.matrix_world=M@Matrix.Translation(q.location); knoten.append(q)
    # Sitze
    if zhab:
        for x,a,e in sitze:
            if art=='renn' and x<0: continue
            o+=sitz(x,max(e[1]-.24,C.y+.80),a[2]+.10,min(.80,e[2]-a[2]-.12),art,ak)
        for s in (1,-1):       # Luftduesen
            z=C.z-.01 if art!='klassik' else C.z-.02
            for x in ((.075*s,) if art=='modern' else ()):
                h=nach_vorn(x,z)
                if h is not None and h<C.y+.05: o+=duese((x,h+.010,z),.075 if art=='klassik' else .125,.045,art=='klassik') if art=='klassik' or s>0 or True else []
        if art=='renn':
            h=nach_vorn(0,C.z-.05); o+=schalttafel((-.02,(h if h is not None and h<C.y+.1 else C.y-.18)+.035,C.z-.045),ak=ak)
            fx=-.42; fy=C.y+.02; o.append(zyl(.058,.36,'I_Glanz_rot',28,.35,(fx,fy-.18,zb+.13))); o.append(zyl(.016,.40,'I_Metall_alu',14,p=(fx,fy-.18,zb+.13)))
            for q in (.08,.26): o.append(ring(.060,.004,'I_Metall_alu',n=28,k=6)); setz(o[-1:],Matrix.Translation((fx,fy-.18+q,zb+.13)))
        elif art=='modern':
            h=nach_vorn(0,C.z-.085); 
            if h is not None and h<C.y+.12:
                g=[box('ra',(-.078,-.006,-.040),(.078,.004,.040),'I_Glanz_schwarz',.004)]; f=flaeche('DISPLAY_MITTE',.142,.068,'A_DISPLAY'); M=Matrix.Translation((0,h+.016,C.z-.092))@Matrix.Rotation(math.radians(10),4,'X'); setz(g,M); o+=g; f.matrix_world=M@Matrix.Translation((0,.0046,0)); knoten.append(f)
                for i in range(3): g=knopf(.045-.045*i,0,.011,'schwarz',0,'dreh'); h2=nach_vorn(0,C.z-.165); setz(g,Matrix.Translation((0,(h2 if h2 is not None and h2<C.y+.12 else h)+.006,C.z-.165))); o+=g
    elif art=='proto':
        gt=id in GT3NEU; B=.60 if gt else .40; yd=C.y-.10; k0=len(o); n0=len(knoten)      # GT3: breitere, hoehere Kabine
        o.append(loft('ar',[(yd-.30,B*.96,.40,.585),(yd-.10,B,.40,.612),(yd-.02,B,.42,.600),(yd,B*.985,.44,.580)],'I_Alcantara_schwarz',7,n=48,k=3)); o.append(loft('af',[(yd-.004,B*.96,.445,.572),(yd+.004,B*.955,.45,.567)],'I_Carbon_anthrazit',7,n=48,k=1))
        o+=schalttafel((-.115-(.025 if gt else 0),yd+.012,.508),.19,.105,ak); f=flaeche('DISPLAY_MITTE',.120,.070,'A_DISPLAY'); f.matrix_world=Matrix.Translation((.030-.0,yd+.013,.52)); knoten.append(f); o.append(box('dr',(.030-.066,yd,.479),(.030+.066,yd+.0125,.561),'I_Kunststoff_schwarz',.004))
        o+=sitz(C.x,C.y+.62,.12,.62,'renn',ak); o.append(box('mt',(-.035,C.y-.05,.10),(.0,C.y+.60,.34),'I_Carbon_anthrazit',.012)); o.append(box('bo',(-.42,C.y-.35,.085),(.44,C.y+.75,.10),'I_Carbon_anthrazit',0))
        for x in ((.60,-.60) if gt else (.44,-.42)): o.append(box('sw',(x-.012,C.y-.30,.10),(x+.012,C.y+.72,.44),'I_Alcantara_schwarz',.01))
        o.append(tube('ts',[(-.26,C.y+.30,.20),(-.26,C.y+.55,.20)],.055,'I_Glanz_rot',20)); 
        for s in (0,1): o.append(tube('kl',[(.34-s*.02,yd,.57),(.40,yd+.05,.50),(.42,C.y+.2,.42-s*.02)],.005,'I_Kunststoff_'+('rot' if s else 'schwarz'),8))
        if gt:
            dz=C.z-.66; o.append(box('bo',(-.60,C.y-.35,.12),(.60,C.y+.95,.135),'I_Carbon_anthrazit',0)); o.append(box('bw',(-.60,C.y+.95,.12),(.60,C.y+.97,.80),'I_Carbon_anthrazit',0))
            for q in o[k0:-2]:
                if q and q.name.split('.')[0] in('ar','af','dr','ta','sl','kn') or q and min(v.co.z for v in q.data.vertices)>.36: q.data.transform(Matrix.Translation((0,0,dz)))
            for q in knoten[n0:]: q.matrix_world=Matrix.Translation((0,0,dz))@q.matrix_world
    o+=detail(id,art,ak,C,R,T,zhab,P,BVHTree.FromPolygons(gp,gf) if gf else None,sitze)
    if zhab: verfeinern(sch)
    o=[q for q in o if q]; k=join(o,'INNEN'); bpy.context.view_layer.update(); nl=backen(k,[(kp,kf)]); backen(L,[k,(kp,kf)]); print('LICHT',nl,'Ecken',len(k.data.vertices))
    print('INNEN',id,'Neigung %.0f R %.3f Mitte %.2f %.2f %.2f'%(math.degrees(neig),R,*C),'Sitze',len(sitze)); return [k]+knoten
