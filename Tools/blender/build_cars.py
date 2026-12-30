"""Baut die Automodelle fuer GT Rennen Mobile (Blender 5.x, headless).
blender -b --factory-startup -P build_cars.py -- <Quellen-Ordner> <Ausgabe-Ordner> [id ...]
Quellen: khronos/CarConcept.glb (CC-BY 4.0) und zhab/<name>_-_low_poly_model.glb (Daniel Zhabotinsky, CC-BY 4.0, nicht im Repo, Links in README). Formel, Prototyp und Maunz entstehen komplett hier.
          kilian/porsche_963_lmdh_hypercar.glb (kilianhoffmann13, CC-BY 4.0, nicht im Repo).
Vorne = -Y, oben = Z, Meter, Boden z = 0, links = +X. Raeder heissen WHEEL_xx, Lenkrad STEER_HR."""
import bpy, bmesh, sys, math, os
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index('--')+1:]
SRC, OUT, ONLY = A[0], A[1], A[2:]
MATS = {}

def mat(n):
    if n in MATS: return MATS[n]
    t = {'Lack':((.62,.03,.03),.1,.28),'Schwarz':((.02,.02,.022),.1,.5),'Kante':((.05,.05,.055),.3,.35),'Weiss':((.8,.8,.8),0,.4),
         'Beige':((.55,.42,.26),0,.8),'Streifen':((.02,.03,.12),.1,.3),'Scheibe':((.03,.04,.055),.2,.06),'Reifen':((.018,.018,.018),0,.85),
         'Felge':((.42,.43,.45),.85,.3),'FelgeDunkel':((.07,.07,.075),.7,.35),'Bremse':((.3,.3,.31),.8,.45),'Zange':((.6,.05,.03),.2,.4),
         'Licht':((.9,.9,.85),.1,.15),'Ruecklicht':((.5,.0,.01),.1,.2),'Innen':((.035,.035,.04),0,.85),'Cockpit':((.035,.035,.04),0,.85),'Sitz':((.10,.10,.11),0,.9),
         'Creme':((.86,.70,.50),0,.5),'Tiger':((.16,.05,.015),0,.5),'Auge':((.22,.62,.10),0,.12),'Pupille':((.006,.006,.006),0,.08),'Nase':((.42,.12,.09),0,.35),'Ohr':((.62,.33,.22),0,.7),'Rosa':((.85,.16,.36),0,.45),'Beere':((.42,.01,.13),0,.3),'Wange':((.90,.09,.20),0,.5),'Helm':((.85,.65,.05),.1,.25),'Glas':((.05,.07,.09),0,.05)}[n]
    m = bpy.data.materials.new(n); m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value = (*t[0], .35 if n == 'Glas' else 1)
    p.inputs['Metallic'].default_value = t[1]; p.inputs['Roughness'].default_value = t[2]
    if n == 'Glas': p.inputs['Alpha'].default_value = .35; m.surface_render_method = 'BLENDED'
    if n in ('Licht','Ruecklicht'):
        p.inputs['Emission Color'].default_value = (*t[0],1); p.inputs['Emission Strength'].default_value = .6
    m.use_backface_culling = True
    m.diffuse_color = (*t[0],1); MATS[n] = m; return m

def remat(me, names):
    "Materialien tauschen, Zuordnung je Flaeche behalten (clear() setzt sie sonst auf 0)"
    idx=[p.material_index for p in me.polygons]; me.materials.clear()
    for n in names: me.materials.append(mat(n))
    me.polygons.foreach_set('material_index',idx)
def link(o): bpy.context.collection.objects.link(o); return o
def smooth(o, deg=35):
    for p in o.data.polygons: p.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(deg)); return o
def mesh(name, v, f, m, deg=35):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.materials.append(mat(m)); me.validate()
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    return smooth(link(bpy.data.objects.new(name, me)), deg)
def apply(o):
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data = me; return o
def catmull(sec, k):
    r = []
    for i in range(len(sec)-1):
        a,b,c,d = sec[max(i-1,0)],sec[i],sec[i+1],sec[min(i+2,len(sec)-1)]
        for j in range(k):
            t = j/k; r.append(tuple(.5*(2*q+(s-p)*t+(2*p-5*q+4*s-u)*t*t+(3*q-p-3*s+u)*t**3) for p,q,s,u in zip(a,b,c,d)))
    return r+[sec[-1]]
def loft(name, sec, m, p=2.6, n=28, k=4, xc=0, deg=40):
    """Ringe entlang Y: (y, halbe Breite, z unten, z oben[, Versatz x])"""
    sec = [s if len(s) == 5 else (*s, 0) for s in sec]; R = catmull(sec, k); v = []; f = []
    for y,hw,z0,z1,dx in R:
        for i in range(n):
            a = 2*math.pi*i/n; c,s = math.cos(a),math.sin(a)
            v.append((xc+dx+max(hw,.005)*math.copysign(abs(c)**(2/p),c), y, (z0+z1)/2+(z1-z0)/2*math.copysign(abs(s)**(2/p),s)))
    for r in range(len(R)-1):
        for i in range(n): j=(i+1)%n; f.append((r*n+i,r*n+j,r*n+n+j,r*n+n+i))
    f.append(tuple(range(n))); f.append(tuple(range((len(R)-1)*n,len(R)*n)))
    return mesh(name, v, f, m, deg)
def box(name, lo, hi, m, bev=.008):
    v = [(x,y,z) for x in (lo[0],hi[0]) for y in (lo[1],hi[1]) for z in (lo[2],hi[2])]
    o = mesh(name, v, [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)], m, 40)
    if bev:
        b = o.modifiers.new('b','BEVEL'); b.width = min(bev, *(abs(h-l)*.45 for l,h in zip(lo,hi))); b.segments = 2; apply(o); smooth(o,40)
    return o
def tube(name, pts, r, m, n=8):
    cu = bpy.data.curves.new(name,'CURVE'); cu.dimensions='3D'; cu.bevel_depth=r; cu.bevel_resolution=n//4; cu.use_fill_caps=True
    s = cu.splines.new('NURBS'); s.points.add(len(pts)-1); s.use_endpoint_u=True; s.order_u=min(4,len(pts)); s.resolution_u=5
    for q,p in zip(s.points,pts): q.co=(*p,1)
    o = link(bpy.data.objects.new(name,cu)); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o); me.materials.clear(); me.materials.append(mat(m)); return smooth(link(bpy.data.objects.new(name,me)))
def wing(name, x0, x1, y, z, chord, m, ang=0, th=.1, camber=.06):
    """Fluegelprofil quer zum Auto; ang > 0 stellt die Hinterkante hoch"""
    n = 9; pr = []
    for i in range(n): t=i/(n-1); pr.append((t, 4*camber*-t*(1-t)+th/2*2.6*(math.sqrt(t)*(1-t))))
    for i in range(n-2,0,-1): t=i/(n-1); pr.append((t, 4*camber*-t*(1-t)-th/2*2.6*(math.sqrt(t)*(1-t))))
    ca,sa = math.cos(ang),math.sin(ang); v=[]; N=len(pr)
    for x in (x0,x1):
        for t,h in pr: a,b=t*chord,h*chord; v.append((x, y+a*ca-b*sa, z+a*sa+b*ca))
    f=[(i,(i+1)%N,N+(i+1)%N,N+i) for i in range(N)]+[tuple(range(N)),tuple(range(N,2*N))]
    return mesh(name,v,f,m,50)
def lathe(prof, m, n=32):
    v=[];f=[]
    for x,r in prof:
        for i in range(n): a=2*math.pi*i/n; v.append((x,r*math.cos(a),r*math.sin(a)))
    k=len(prof)
    for r in range(k-1):
        for i in range(n): j=(i+1)%n; f.append((r*n+i,r*n+j,r*n+n+j,r*n+n+i))
    return v,f,m
def join(objs, name):
    objs=[o for o in objs if o]; me=bpy.data.meshes.new(name); bm=bmesh.new(); ms=[]
    for o in objs:
        t=o.data.copy(); t.transform(o.matrix_world); 
        if o.matrix_world.determinant()<0: t.flip_normals()
        idx=[]
        for x in t.materials:
            if x not in ms: ms.append(x)
            idx.append(ms.index(x))
        vals=[idx[p.material_index] if idx else 0 for p in t.polygons]; t.polygons.foreach_set('material_index',vals)
        bm.from_mesh(t); bpy.data.meshes.remove(t)
    bm.to_mesh(me); bm.free()
    for x in ms: me.materials.append(x)
    for o in objs: bpy.data.objects.remove(o)
    return link(bpy.data.objects.new(name,me))
def wheel(tag, x, y, r, w, rim=.68, spokes=5, dark=False, slick=False, wide=.05):
    s = 1 if x>0 else -1; h=w/2; R=r*rim; fm='FelgeDunkel' if dark else 'Felge'; P=[]
    c = .018 if slick else .03
    P.append(lathe([(-h*.86,R),(-h,R+.02),(-h,r-c-.01),(-h+c,r-.003),(0,r),(h-c,r-.003),(h,r-c-.01),(h,R+.02),(h*.86,R)],'Reifen',36))
    P.append(lathe([(h*.86,R),(h*.92,R-.004),(h*.86,R-.02),(0,R-.035),(-h*.86,R-.02),(-h*.86,R)],fm,36))
    P.append(lathe([(h*.25,.001),(h*.25,R*.72),(h*.12,R*.72),(h*.12,.001)],'Bremse',24))
    P.append(lathe([(h*.3,.04),(h*.74,.05),(h*.78,.03),(h*.78,.001)],fm,16))
    for k in range(spokes):
        a=2*math.pi*k/spokes; v=[]
        for q,ww,xo in ((.03,wide*1.3,.74),(R-.012,wide*.8,.84)):
            for sx in (-1,1):
                for dx in (-.03,0): v.append((h*xo+dx, q*math.cos(a)-sx*ww/2*math.sin(a), q*math.sin(a)+sx*ww/2*math.cos(a)))
        P.append((v,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],fm))
    os_=[]
    for v,f,m in P: 
        o=mesh('p',[(a*s,b,c2) for a,b,c2 in v],f,m,40); os_.append(o)
    o=join(os_,'WHEEL_'+tag); o.data.transform(Matrix.Translation((x,y,r))); return o
def wheels4(xf,xr,yf,yr,rf,rr,wf,wr,**k):
    return [wheel('FL',xf,yf,rf,wf,**k),wheel('FR',-xf,yf,rf,wf,**k),wheel('RL',xr,yr,rr,wr,**k),wheel('RR',-xr,yr,rr,wr,**k)]
def steering(x,y,z,r=.16,race=False):
    n=24; v=[];f=[]
    for i in range(n):
        a=2*math.pi*i/n; q=1 if not race else (1-.32*max(0,math.sin(a))**2-.15*max(0,-math.sin(a))**4)
        for j in range(8):
            b=2*math.pi*j/8; d=.014*math.cos(b); v.append((math.cos(a)*(r+d), .014*math.sin(b), math.sin(a)*(r*q+d)))
    for i in range(n):
        for j in range(8): f.append((i*8+j,((i+1)%n)*8+j,((i+1)%n)*8+(j+1)%8,i*8+(j+1)%8))
    o=[mesh('k',v,f,'Schwarz',60)]
    o.append(box('s',(-r,-.01,-.02),(r,.01,.02),'Kante',.004)); o.append(box('h',(-.05,-.03,-.05),(.05,.014,.045),'Kante',.01))
    w=join(o,'STEER_HR'); w.data.transform(Matrix.Translation((x,y,z))@Matrix.Rotation(math.radians(-20),4,'X')); return w
def cut(o, cutter):
    b=o.modifiers.new('c','BOOLEAN'); b.operation='DIFFERENCE'; b.object=cutter; b.solver='EXACT'; apply(o); return smooth(o)
def mirror(fn): return [fn(1),fn(-1)]
def seat(x,y,z): return [box('se',(x-.24,y-.45,z),(x+.24,y+.05,z+.12),'Sitz',.05),box('sl',(x-.24,y,z+.05),(x+.24,y+.14,z+.62),'Sitz',.05)]

def teile(objs, regeln):
    """Abreissbare Teile: regeln = {Grundname: Teil}; endet das Teil auf '*', wird nach Seite L/R getrennt. Rest -> Koerper."""
    g={}
    for o in objs:
        t=regeln.get(o.name.split('.')[0]); n='Koerper'
        if t:
            n='TEIL_'+t
            if t[-1]=='*': xs=[v.co.x for v in o.data.vertices]; n=n[:-1]+('L' if sum(xs)>0 else 'R')
        g.setdefault(n,[]).append(o)
    return [join(v,k) for k,v in g.items()]

def formel():
    o=[]
    tub=loft('t',[(-2.6,.06,.20,.29),(-2.2,.10,.19,.38),(-1.6,.16,.17,.50),(-1.0,.25,.11,.60),(-.5,.32,.08,.64),(.2,.34,.08,.66),(.45,.32,.08,.66)],'Lack',3)
    c=loft('c',[(-.62,.16,.5,1.0),(-.45,.22,.26,1.0),(.15,.23,.26,1.0),(.32,.20,.4,1.0)],'Innen',4,k=1); cut(tub,c); bpy.data.objects.remove(c); o.append(tub)
    o.append(loft('e',[(.28,.15,.55,.97),(.6,.17,.10,.95),(1.1,.16,.10,.78),(1.7,.10,.12,.52),(2.25,.05,.17,.36)],'Lack',2.6))
    o.append(loft('a',[(.262,.09,.75,.94),(.30,.09,.75,.94)],'Schwarz',2.6,k=1))
    for s in (1,-1):
        o.append(loft('p',[(-.35,.19,.14,.50),(-.1,.23,.08,.55),(.5,.22,.07,.52),(1.1,.15,.07,.38),(1.65,.07,.08,.24)],'Lack',3.4,xc=s*.52))
        o.append(loft('i',[(-.365,.165,.18,.47),(-.33,.165,.18,.47)],'Schwarz',3.4,k=1,xc=s*.52))
        o.append(box('fe',(s*.94-.012,-2.72,.05),(s*.94+.012,-2.12,.30),'Lack',.006))
        o.append(box('re',(s*.50-.012,1.98,.30),(s*.50+.012,2.52,.98),'Lack',.006))
        o.append(box('fl',(s*.68-.01,-.5,.05),(s*.68+.01,1.7,.10),'Schwarz',.004))
        for y0,x1,zz in ((-1.6,.70,.34),(1.6,.62,.36)):
            for dy in (-.28,.22):
                for z0,z1 in ((.24,zz-.12),(.44,zz+.10)): o.append(tube('w',[(s*.10,y0+dy,z0),(s*x1,y0,z1)],.013,'Schwarz',4))
        o.append(tube('m',[(s*.30,-.62,.62),(s*.48,-.62,.72)],.008,'Schwarz',4)); o.append(loft('mi',[(-.64,.075,.70,.78),(-.60,.08,.69,.79)],'Lack',3,k=1,xc=s*.52))
    o.append(box('b',(-.70,-.6,.045),(.70,1.95,.075),'Schwarz',.005))
    o.append(box('pl',(-.2,-1.0,.05),(.2,-.55,.075),'Schwarz',.005))
    o.append(loft('di',[(1.7,.42,.06,.16),(2.2,.42,.10,.32)],'Schwarz',6,k=1))
    for i,(y,z,ch,a,m) in enumerate(((-2.70,.085,.30,.06,'Lack'),(-2.47,.125,.2,.28,'Kante'),(-2.32,.185,.16,.45,'Lack'))): o.append(wing('f%d'%i,-.94,.94,y,z,ch,m,a))
    o.append(wing('r0',-.5,.5,2.02,.84,.30,'Lack',.16)); o.append(wing('r1',-.5,.5,2.28,.92,.2,'Kante',.55)); o.append(wing('r2',-.5,.5,2.1,.40,.22,'Kante',.2))
    o.append(box('py',(-.012,1.9,.33),(.012,2.22,.84),'Schwarz',.004)); o.append(box('rl',(-.05,2.25,.22),(.05,2.30,.30),'Ruecklicht',.006))
    o.append(tube('h1',[(0,-.72,.60),(0,-.62,.78),(0,-.52,.90)],.022,'Schwarz')); o.append(tube('h2',[(.27,.32,.74),(.30,.05,.88),(.25,-.35,.90),(0,-.62,.90),(-.25,-.35,.90),(-.30,.05,.88),(-.27,.32,.74)],.024,'Schwarz'))
    o.append(loft('he',[(-.02,.04,.70,.80),(.03,.11,.64,.86),(.12,.13,.62,.89),(.22,.11,.64,.87),(.27,.04,.7,.8)],'Helm',2.1,n=20,k=2)); o.append(loft('vi',[(-.03,.05,.73,.79),(.02,.115,.72,.80),(.09,.134,.72,.80)],'Scheibe',2.4,n=20,k=2))
    return teile(o,{'fe':'StossV','f0':'StossV','f1':'StossV','f2':'StossV','re':'Fluegel','r0':'Fluegel','r1':'Fluegel','m':'Spiegel*','mi':'Spiegel*'})+[steering(0,-.42,.60,.13,True)]+wheels4(.80,.76,-1.6,1.6,.345,.345,.30,.38,rim=.62,spokes=9,dark=True,slick=True,wide=.03)

def prototyp():
    paint=[]
    paint.append(loft('b',[(-2.42,.70,.09,.17),(-2.2,.86,.07,.27),(-1.7,.92,.06,.39),(-1.0,.94,.06,.47),(0,.94,.06,.53),(.9,.94,.06,.57),(1.7,.94,.08,.60),(2.2,.92,.18,.60),(2.42,.88,.30,.56)],'Lack',6,n=40))
    for s in (1,-1):
        paint.append(loft('f',[(-2.36,.17,.12,.26),(-2.1,.22,.10,.52),(-1.75,.235,.1,.70),(-1.4,.24,.1,.755),(-1.0,.23,.1,.70),(-.5,.17,.1,.53),(-.2,.1,.1,.44)],'Lack',3.2,xc=s*.73))
        paint.append(loft('g',[(.35,.1,.1,.46),(.7,.19,.1,.60),(1.1,.235,.1,.75),(1.5,.245,.1,.80),(1.95,.24,.12,.76),(2.42,.2,.28,.62)],'Lack',3.2,xc=s*.72))
    for y in (-1.5,1.5):
        for s in (1,-1):
            v,f,m=lathe([(-.20,.001),(-.20,.395),(.25,.395),(.25,.001)],'Innen',32); c=mesh('c',[(a+s*.82,b+y,d+.35) for a,b,d in v],f,m)
            for p in paint: cut(p,c)
            bpy.data.objects.remove(c)
    can=loft('c',[(-1.15,.24,.36,.45),(-.75,.40,.38,.74),(-.3,.47,.40,.98),(.15,.48,.40,1.06),(.6,.42,.40,1.03),(1.2,.27,.42,.90),(1.9,.10,.45,.74),(2.3,.03,.5,.62)],'Lack',2.7,n=36,k=6)
    can.data.materials.append(mat('Glas')); can.data.materials.append(mat('Scheibe'))
    for p in can.data.polygons:
        c=p.center
        if c.z>.57 and c.y<-.12 and p.normal.y<-.25: p.material_index=1
        elif .62<c.z<.93 and -.12<=c.y<.55 and abs(p.normal.x)>.45: p.material_index=1
    o=paint+[can]
    o.append(box('fl',(-.93,-2.3,.045),(.93,2.3,.075),'Schwarz',.005)); o.append(box('sp',(-.80,-2.52,.06),(.80,-2.2,.08),'Schwarz',.006)); o.append(loft('di',[(1.95,.80,.07,.18),(2.48,.80,.12,.36)],'Schwarz',7,k=1))
    fin=mesh('fin',[(x,y,z) for x in (-.012,.012) for y,z in ((.7,.95),(2.35,.55),(2.35,.98),(1.7,1.02))],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Lack'); o.append(fin)
    o.append(wing('w0',-.90,.90,2.16,1.0,.30,'Kante',.12)); o.append(wing('w1',-.90,.90,2.42,1.05,.12,'Lack',.5))
    for s in (1,-1):
        o.append(box('e',(s*.90-.01,2.08,.80),(s*.90+.01,2.58,1.12),'Lack',.005)); o.append(box('st',(s*.35-.012,2.05,.55),(s*.35+.012,2.3,1.0),'Schwarz',.004))
        o.append(loft('l',[(-2.17,.10,.36,.43),(-2.05,.12,.44,.55)],'Licht',2.6,k=2,xc=s*.76)); o.append(box('r',(s*.72-.16,2.40,.47),(s*.72+.16,2.44,.51),'Ruecklicht',.005))
        o.append(loft('mi',[(-.72,.07,.84,.93),(-.64,.09,.82,.95)],'Lack',3,k=1,xc=s*.70)); o.append(tube('mt',[(s*.70,-.68,.84),(s*.70,-.75,.62)],.01,'Schwarz',4))
    o.append(box('da',(-.40,-.72,.42),(.40,-.42,.60),'Cockpit',.05)); o+=seat(.20,.18,.14)
    return teile(o,{'w0':'Fluegel','w1':'Fluegel','e':'Fluegel','mi':'Spiegel*','mt':'Spiegel*'})+[steering(.20,-.33,.66,.14,True)]+wheels4(.80,.80,-1.5,1.5,.35,.35,.32,.33,rim=.70,spokes=10,dark=True,slick=True,wide=.026)

def decimate(o,ratio):
    d=o.modifiers.new('d','DECIMATE'); d.ratio=ratio; d.use_collapse_triangulate=True; apply(o)
def tris(o): return sum(len(p.vertices)-2 for p in o.data.polygons)

def hyper():
    bpy.ops.import_scene.gltf(filepath=SRC+"/khronos/CarConcept.glb"); bpy.context.view_layer.update()
    mp={'Paint 1 Carmine':'Lack','Paint 2 Carmine':'Kante','Material_2':'Schwarz','Glass':'Glas','Mirror':'Felge','Headlight':'Licht','Brakelight':'Ruecklicht','Signallight':'Ruecklicht','Tireside':'Reifen','Tiretread':'Reifen','Rim1':'Felge','Rim2':'FelgeDunkel','Disc':'Bremse','Brake':'Zange','Interior 3 Carmine':'Beige','Interior 2':'Sitz','Hardware':'Felge'}
    drop=('License','InteriorSteeringEmblem','BodyWindshieldWipers','InteriorPedal','InteriorFloormats')   # Khronos-Logos und Kleinkram weglassen
    grp={}; fix={}
    for s,sx in (('L',1),('R',-1)):
        e=bpy.data.objects['WheelFront'+s]; T=e.matrix_world.translation.copy(); q=e.matrix_world.to_euler(); fix['WheelFront'+s]=Matrix.Translation(T)@Matrix.Rotation(-q.z,4,'Z')@Matrix.Translation(-T)
    keep=[]
    for o in list(bpy.data.objects):
        if o.type!='MESH' or o.name.startswith(drop): continue
        w=o.matrix_world.copy(); pn=o.parent.name if o.parent else ''
        if pn in fix: w=fix[pn]@w
        me=o.data.copy(); me.transform(w); ns=[m.name.split('.')[0] for m in me.materials]; remat(me,[mp.get(n,'Innen') for n in ns])
        c=link(bpy.data.objects.new('n',me)); t=tris(c)
        if t>900: decimate(c, .22 if 'Rim' in o.name else .3 if 'BrakePad' in o.name or 'Interior' in o.name else .45)
        g='Koerper'
        if pn.startswith('Wheel'):
            tag=('F' if 'Front' in pn else 'R')+pn[-1]; g=('SUSP_' if 'BrakePad' in o.name else 'WHEEL_')+tag
        elif o.name.startswith('InteriorSteeringWheel'): g='STEER_HR'
        elif o.name.startswith('BodyHood'): g='TEIL_Haube'
        elif o.name.startswith(('BodyDoorLMirror','BodyDoorRMirror')): g='TEIL_Spiegel'+o.name[8]
        grp.setdefault(g,[]).append(c); keep.append(c)
    for o in list(bpy.data.objects):
        if o not in keep: bpy.data.objects.remove(o)
    r=[join(v,k) for k,v in grp.items()]; lo=min((q.co.z for o in r for q in o.data.vertices))
    for o in r: o.data.transform(Matrix.Translation((0,0,-lo)))
    return r

def porsche_ki():
    """Schlanke Fassung des Porsche fuer die Gegner (gleiche Knoten- und Materialnamen)."""
    bpy.ops.import_scene.gltf(filepath=OUT+"/Porsche992.glb"); bpy.context.view_layer.update()
    for o in list(bpy.data.objects):
        if o.type!='MESH': continue
        path=o.name; q=o.parent
        while q: path=q.name+'/'+path; q=q.parent
        if 'RIM_BLUR' in path: bpy.data.objects.remove(o); continue
        t=tris(o)
        if t>150 : decimate(o, .06 if t>4000 else .12 if t>800 else .3)
    return [o for o in bpy.data.objects]

def p963():
    """Porsche 963 LMDh von kilianhoffmann13 (Sketchfab, CC-BY 4.0; Original nicht im Repo, Link in README).
    Lackierung, Logos und Schriftzuege des Originals entfallen: alle Aussenflaechen bekommen den Spiel-Lack."""
    bpy.ops.import_scene.gltf(filepath=SRC+"/kilian/porsche_963_lmdh_hypercar.glb"); bpy.context.view_layer.update()
    weg={71,72,75,76,77,78,79,86,92,108,206,48,62,44,58,51,52,53,54,55,65,66,67,68,16,20,21,22,24,25,28,29,30,23,47,61,50,64,15,170,171,172,173,174,176,177,178,190,194,198,202}
    ziel={'Lack':.13,'Schwarz':.10,'Kante':.10,'Innen':.09,'Cockpit':.05,'Reifen':.16,'FelgeDunkel':.7,'Bremse':.12,'Zange':.25,'Licht':.12,'Ruecklicht':.5,'Glas':.4,'Scheibe':1}
    grp={}
    for o in [q for q in bpy.data.objects if q.type=='MESH']:
        n=int(o.name.split('.')[0].split('_')[1]); e=o.parent.name; m0=o.data.materials[0].name
        if n in weg or e.startswith('Air Jacks'): continue
        p=[o.matrix_world@v.co for v in o.data.vertices]; c=sum(p,Vector())/len(p); s='L' if c.x>0 else 'R'; tag=('F' if c.y<0 else 'R')+s; g='Koerper'
        m='Lack' if m0.startswith('Material') else 'Schwarz' if n in(146,168) else 'Glas' if m0=='Glass' else 'Schwarz'
        if n in(104,152): m='Kante'
        if n in(17,19,18): m='Cockpit'
        elif e.startswith('Cockpit') and m!='Glas' or n in(46,60): m='Innen'
        if m0=='MIRROR': m='Scheibe'
        if m0=='LCOVER_RED': m='Ruecklicht'
        if m0=='LightsBlue': m='Licht'
        if e.startswith('Tyre'): g='WHEEL_'+tag; m='Reifen' if m0=='SCG_TYRE' else 'FelgeDunkel'
        elif e.startswith('Disk'): g='WHEEL_'+tag if m0=='rotor_render' else 'SUSP_'+tag; m='Bremse' if m0=='rotor_render' else 'Schwarz'
        elif e.startswith('Brake'): g='SUSP_'+tag; m='Zange'
        elif e.startswith('Steering'): g='STEER_HR'; m='Cockpit'
        elif n in(126,104,106): g='TEIL_StossV'
        elif n in(152,96,138,140,88): g='TEIL_Fluegel'
        me=o.data.copy(); me.transform(o.matrix_world)
        # gespiegelte Haelfte: Mesh.transform dreht die Flaechen schon selbst richtig
        if n in(142,126,128):       # Haube, Nase, Dachhutze: linke und rechte Haelfte sind gegenlaeufig
            b=bmesh.new(); b.from_mesh(me); bmesh.ops.remove_doubles(b,verts=b.verts,dist=.0004); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(me); b.free()
            if sum(q.area*q.normal.z for q in me.polygons)<0: me.flip_normals()
        while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])      # Originaltexturen entfallen
        while me.color_attributes: me.color_attributes.remove(me.color_attributes[0])
        me.uv_layers.new(name='UVMap').data.foreach_set('uv',[0.]*(2*len(me.loops))); remat(me,[m]); grp.setdefault((g,m),[]).append(link(bpy.data.objects.new('n',me)))
    neu={}
    for (g,m),v in grp.items():
        q=join(v,'q'); b=bmesh.new(); b.from_mesh(q.data); bmesh.ops.remove_doubles(b,verts=b.verts,dist=.0004); b.to_mesh(q.data); b.free()
        if q.data.attributes.get('custom_normal'): q.data.attributes.remove(q.data.attributes['custom_normal'])
        if m=='Glas':       # Scheiben sind doppelt: innere Lage weg, sonst flimmern im Cockpit Splitter
            b=bmesh.new(); b.from_mesh(q.data); b.normal_update(); cab=Vector((0,-.2,.6)); bmesh.ops.delete(b,geom=[f for f in b.faces if f.normal.dot(f.calc_center_median()-cab)<.25*(f.calc_center_median()-cab).length],context='FACES'); b.to_mesh(q.data); b.free()
        t=tris(q); r=ziel[m]
        if t>300 and r<1: decimate(q,r)
        smooth(q,42); print('  963',g,m,t,'->',tris(q)); neu.setdefault(g,[]).append(q)
    keep=[q for v in neu.values() for q in v]
    for o in list(bpy.data.objects):
        if o not in keep: bpy.data.objects.remove(o)
    r=[join(v,k) for k,v in neu.items()]; lo=min(v.co.z for o in r if o.name[:5]=='WHEEL' for v in o.data.vertices)
    for o in r: o.data.transform(Matrix.Translation((0,0,-lo)))
    for o in r: 
        if o.name[:5]=='WHEEL': z=[v.co.z for v in o.data.vertices]; print('RAD 963 %.3f'%((max(z)-min(z))/2))
    return r

def zhab(file, tex=False, rename={}, drop=()):
    """Autos von Daniel Zhabotinsky (CC-BY 4.0, Sketchfab). Alle teilen sich dieselben Texturen: nur Modelle mit tex=True
    bringen Bilder mit, der Rest bekommt die Materialien beim Aufbereiten in Unity (gleicher Name)."""
    bpy.ops.import_scene.gltf(filepath=f"{SRC}/zhab/{file}_-_low_poly_model.glb"); bpy.context.view_layer.update()
    ms=[o for o in bpy.data.objects if o.type=='MESH']; W={o:o.matrix_world.copy() for o in ms}
    def ctr(o): p=[W[o]@v.co for v in o.data.vertices]; return sum(p,Vector())/len(p)
    is_w=lambda n:any(k in n for k in ('WheelS','WhellS','WheelT'))
    wh=[ctr(o) for o in ms if is_w(o.name)]; mid=sum(wh,Vector())/len(wh); hl=[ctr(o) for o in ms if 'eadlights' in o.name][0]-mid
    R=Matrix.Rotation(round((math.radians(-90)-math.atan2(hl.y,hl.x))/(math.pi/2))*math.pi/2,4,'Z')      # Scheinwerfer nach vorn (-Y)
    lo=min((W[o]@v.co).z for o in ms if is_w(o.name) for v in o.data.vertices); M=R@Matrix.Translation((-mid.x,-mid.y,-lo)); grp={}
    for o in ms:
        n=o.name; m0=o.data.materials[0].name.split('.')[0]
        if m0.startswith(('Carbadges','Numberplates')) or any(k in n for k in drop): continue      # Embleme und Kennzeichen weglassen
        me=o.data.copy(); T=M@W[o]; me.transform(T)
        if T.determinant()<0: me.flip_normals()
        if 'odymat' in m0 or m0.lower().endswith('_body'): remat(me,['Lack'])
        if 'Transperent' in m0 and ('Windshield' in n or not any(k in n for k in ('eadl','aill','earl','rakel'))):      # Scheiben nur von aussen getoent, sonst ist es im Cockpit dunkel
            cab=Vector((0,.1,.75)); bm=bmesh.new(); bm.from_mesh(me); bm.normal_update()
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.normal.dot(cab-f.calc_center_median())>0],context='FACES'); bm.to_mesh(me); bm.free()
        c=link(bpy.data.objects.new('n',me)); q=(R@(ctr(o)-mid)); tag=('F' if q.y<0 else 'R')+('L' if q.x>0 else 'R')
        l=n.lower(); teil='StossV' if 'bumper' in l and 'front' in l and 'inner' not in l else 'StossH' if 'bumper' in l and 'rear' in l and 'inner' not in l else 'Haube' if 'hood' in l else 'Fluegel' if 'spoiler' in l else 'Klappe' if 'trunkdoor' in l or 'trunk_door' in l else ''
        g='WHEEL_'+tag if is_w(n) else 'TEIL_'+teil if teil else 'SUSP_'+tag if 'Caliper' in n else 'STEER_HR' if 'Steering_Wheel' in n or '_SW_' in n else 'Koerper'
        grp.setdefault(g,[]).append(c)
    keep=[c for v in grp.values() for c in v]
    for o in list(bpy.data.objects):
        if o not in keep: bpy.data.objects.remove(o)
    r=[join(v,k) for k,v in grp.items()]
    for m in {m for o in r for m in o.data.materials}:
        b=m.name.split('.')[0]; m.name=rename.get(b,b)
        if 'Transperent' in b: m.use_backface_culling=True
        for nd in m.node_tree.nodes:
            if nd.type=='TEX_IMAGE' and nd.image and nd.image.size[0]>1024: nd.image.scale(1024,1024)
        if b=='UCB_BOTTOM' and rename:      # Asti hat als einziges eine Normalmap, unnoetig
            for l in [l for l in m.node_tree.links if l.to_socket.name=='Normal']: m.node_tree.links.remove(l)
    y=[v.co.y for o in r for v in o.data.vertices if o.name[:5]=='WHEEL']; z=[v.co.z for o in r for v in o.data.vertices if o.name[:5]=='WHEEL']
    print('RAD %s Radius %.3f'%(file,max(z)/2))
    for o in r: o['tex']=tex
    return r

def mieze():
    """Eigenes Katzenauto auf Basis des Sigil '07: Ohren, Schnurrhaare, Pfoten, Schwanz."""
    from mathutils.bvhtree import BVHTree
    r=zhab('sigil_07'); T={o.name.split('.')[0]:o for o in r if o.name.startswith(('Koerper','TEIL'))}; body=T['Koerper']; vs=[]; fs=[]
    for o in T.values():
        lack=[i for i,m in enumerate(o.data.materials) if m.name.startswith('Lack')]; b=len(vs); vs+=[v.co.copy() for v in o.data.vertices]
        fs+=[[b+i for i in p.vertices] for p in o.data.polygons if p.material_index in lack]
    bvh=BVHTree.FromPolygons(vs,fs)
    def disc(c,rx,ry,d,m):
        "Ellipse entlang Richtung d auf den Lack projizieren; c und Radien quer zu d"
        n=24; u,w=((Vector((0,1,0)),Vector((0,0,1))) if abs(d.x)>.5 else (Vector((1,0,0)),Vector((0,1,0)))); v=[]; f=[]
        for k in range(4):
            for i in range(n):
                a=2*math.pi*i/n; q=c+u*rx*math.cos(a)*k/3+w*ry*math.sin(a)*k/3; h=bvh.ray_cast(q-d*3,d)[0]
                if h is None: return None
                v.append(h-d*.006)
        for k in range(3):
            for i in range(n): j=(i+1)%n; f.append((k*n+i,k*n+j,k*n+n+j,k*n+n+i))
        o=mesh('d',v,f,m)
        if sum((p.normal.dot(d) for p in o.data.polygons))>0: o.data.flip_normals()
        return o
    def paw(c,s,d,m='Weiss'):
        up=Vector((0,0,1)) if abs(d.x)>.5 else Vector((0,1,0)); sd=Vector((0,1,0)) if abs(d.x)>.5 else Vector((1,0,0)); o=[disc(c,s*.5,s*.4,d,m)]
        for a,b in ((-.62,.42),(-.22,.78),(.22,.78),(.62,.42)): o.append(disc(c+sd*a*s+up*b*s,s*.17,s*.23,d,m))
        return o
    P=[body]; V=[T['TEIL_StossV']]
    for s in (1,-1):
        P+=paw(Vector((0,-.05,.66)),.20,Vector((-s,0,0)))+paw(Vector((0,.95,.72)),.13,Vector((-s,0,0)),'Rosa')
        # Ohren: Kegel mit Innenflaeche, auf dem Dach
        x=s*.42; y=.05; z=bvh.ray_cast(Vector((x,y,3)),Vector((0,0,-1)))[0].z-.05
        def ear(wd,h,th,dy,m):
            v=[(x-wd,y+dy-th,z),(x+wd,y+dy-th,z),(x+wd,y+dy+th,z),(x-wd,y+dy+th,z),(x+s*.05,y+dy,z+h)]; o=mesh('o',v,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],m)
            b=o.modifiers.new('b','BEVEL'); b.width=.018; b.segments=3; apply(o); return smooth(o,50)
        P+=[ear(.15,.31,.06,0,'Lack'),ear(.095,.22,.05,-.022,'Rosa')]
        # Schnurrhaare an der Front
        for k in (-1,0,1): V.append(tube('h',[(s*.34,-2.02,.52+k*.035),(s*.62,-2.12,.54+k*.07),(s*.98,-2.02,.55+k*.13)],.008,'Schwarz',4))
    join(V,'TEIL_StossV'); join([T['TEIL_Haube']]+paw(Vector((0,-1.52,0)),.24,Vector((0,0,-1))),'TEIL_Haube')
    # Schwanz am Heck
    P.append(tube('s',[(0,1.98,.72),(0,2.22,.78),(.05,2.34,1.0),(.16,2.30,1.26),(.10,2.16,1.42),(.0,2.12,1.40)],.038,'Lack',12)); P.append(tube('e',[(.13,2.21,1.37),(.10,2.16,1.42),(.0,2.12,1.40)],.042,'Weiss',12))
    b=join(P,'Koerper'); return [b]+[o for o in bpy.data.objects if o.name.startswith(('WHEEL','SUSP','STEER','TEIL'))]

def maunz():
    """Eigene Figur: Kopf eines orangen Tigerkaters auf vier Pfoten. Komplett hier gebaut."""
    AX=Vector((.98,1.30,.83)); C=Vector((0,0,.97)); E=2.5
    def surf(az,el,off=0,k=1):
        "Punkt der Kopfhuelle: az 0 = vorn, + = links; el nach oben (Grad)"
        a,e=math.radians(az),math.radians(el); d=Vector((math.sin(a)*math.cos(e),-math.cos(a)*math.cos(e),math.sin(e)))
        r=sum(abs(d[i]/AX[i])**E for i in range(3))**(-1/E); p=d*r
        p.x*=1+.10*math.exp(-((p.z+.22)/.3)**2)                       # Pausbacken
        return C+p*k+d*off
    def shell(name,m,k=1,inward=False):
        na,ne=64,30; v=[surf(360*i/na,-90+180*j/ne,0,k) for j in range(1,ne) for i in range(na)]; f=[]
        for j in range(ne-2):
            for i in range(na): q=(i+1)%na; f.append((j*na+i,j*na+q,(j+1)*na+q,(j+1)*na+i))
        v+=[surf(0,-90,0,k),surf(0,90,0,k)]; b=len(v)-2
        for i in range(na): f+=[(b,(i+1)%na,i),(b+1,(ne-2)*na+i,(ne-2)*na+(i+1)%na)]
        o=mesh(name,v,f,m,60)
        if inward: o.data.flip_normals()
        return o
    def patch(pts,m,off):
        "Vieleck (az, el) auf der Kopfhuelle, zur Mitte hin unterteilt"
        ca=sum(p[0] for p in pts)/len(pts); ce=sum(p[1] for p in pts)/len(pts); n=len(pts); K=4; v=[surf(ca,ce,off)]; f=[]
        for k in range(1,K+1): v+=[surf(ca+(a-ca)*k/K,ce+(e-ce)*k/K,off) for a,e in pts]
        for i in range(n): f.append((0,1+i,1+(i+1)%n))
        for k in range(K-1):
            for i in range(n): j=(i+1)%n; f.append((1+k*n+i,1+(k+1)*n+i,1+(k+1)*n+j,1+k*n+j))
        o=mesh('p',v,f,m,60); q=o.data.polygons[0]
        if sum(p.normal.dot(p.center-C)*p.area for p in o.data.polygons)<0: o.data.flip_normals()
        return o
    def oval(a,e,ra,re,m,off,rot=0,pw=1,n=28):
        r=[]; ro=math.radians(rot)
        for i in range(n):
            t=2*math.pi*i/n; x=ra*math.cos(t); y=re*math.copysign(abs(math.sin(t))**pw,math.sin(t)); r.append((a+x*math.cos(ro)-y*math.sin(ro),e+x*math.sin(ro)+y*math.cos(ro)))
        return patch(r,m,off)
    def stripe(path,w,m='Tiger',off=.007):
        "spitz auslaufender Streifen entlang (az, el)"
        P=catmull(path,6); n=len(P); v=[]; f=[]
        for i,(a,e) in enumerate(P):
            q=P[min(i+1,n-1)],P[max(i-1,0)]; dx,dy=q[0][0]-q[1][0],q[0][1]-q[1][1]; l=math.hypot(dx,dy) or 1; h=w*math.sin(math.pi*(.04+.94*i/(n-1)))**.7
            for s in (-1,0,1): v.append(surf(a-dy/l*h*s,e+dx/l*h*s,off))
        for i in range(n-1):
            for s in (0,1): f.append((i*3+s,i*3+s+1,i*3+s+4,i*3+s+3))
        o=mesh('s',v,f,m,60)
        if sum(p.normal.dot(p.center-C) for p in o.data.polygons)<0: o.data.flip_normals()
        return o
    def ball(c,r,m,n=20):
        v=[];f=[]; k=n//2
        for j in range(1,k):
            for i in range(n): a=2*math.pi*i/n; b=math.pi*j/k; v.append((c[0]+r[0]*math.sin(b)*math.cos(a),c[1]+r[1]*math.sin(b)*math.sin(a),c[2]+r[2]*math.cos(b)))
        for j in range(k-2):
            for i in range(n): q=(i+1)%n; f.append((j*n+i,j*n+q,(j+1)*n+q,(j+1)*n+i))
        v+=[(c[0],c[1],c[2]+r[2]),(c[0],c[1],c[2]-r[2])]; b=len(v)-2
        for i in range(n): f+=[(b,(i+1)%n,i),(b+1,(k-2)*n+i,(k-2)*n+(i+1)%n)]
        return mesh('b',v,f,m,60)
    XW,YW,R=.76,.99,.33
    head=shell('kopf','Lack'); paws=[]
    for y in (-YW,YW):
        for s in (1,-1): paws.append(ball((s*.77,y-.02,.38),(.25,.53,.45),'Creme',32))
    for y in (-YW,YW):
        for s in (1,-1):
            v,f,m=lathe([(-.24,.001),(-.24,.40),(.30,.40),(.30,.001)],'Innen',32); c=mesh('c',[(a*s+s*XW,b+y,d+R) for a,b,d in v],f,m); cut(head,c)
            for p in paws:
                if p.data.vertices and (p.data.vertices[0].co-Vector((s*XW,y,.4))).length<.6: cut(p,c)
            bpy.data.objects.remove(c)
    P=[head]+paws
    # Innenschale mit grossem Fenster vorn und seitlich, damit man im Cockpit in einer Kabine sitzt
    inn=shell('innen','Innen',.955,True); bm=bmesh.new(); bm.from_mesh(inn.data); de=[]
    for co,no in (((0,-.45,0),(0,1,0)),((0,-.14,0),(0,1,0)),((0,.55,0),(0,1,0)),((0,0,.92),(0,0,1)),((0,0,1.50),(0,0,1)),((0,0,1.17),(0,0,1)),((0,0,1.44),(0,0,1))):
        bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=co,plane_no=no)
    for q in bm.faces:
        c=q.calc_center_median()
        if (c.y<-.45 and .92<c.z<1.50) or (-.14<c.y<.55 and 1.17<c.z<1.44 and abs(c.x)>.5): de.append(q)
    bmesh.ops.delete(bm,geom=de,context='FACES'); bm.to_mesh(inn.data); bm.free(); P.append(inn)
    P.append(box('ab',(-.76,-.95,.55),(.76,-.52,.90),'Innen',.09)); P.append(box('ho',(.12,-.60,.88),(.52,-.46,.97),'Schwarz',.03)); P.append(box('bo',(-.62,-1.1,.17),(.62,1.1,.21),'Innen',.01)); P+=seat(.32,.32,.36)+seat(-.32,.32,.36)
    # Gesicht
    for s in (1,-1):
        P.append(oval(s*28,12,14,12,'Tiger',.006,s*14,.85)); P.append(oval(s*28,12,12.5,10.5,'Auge',.012,s*14,.85))
        P.append(oval(s*26.5,12,2.9,9.2,'Pupille',.018)); P.append(oval(s*29.5,17.5,1.9,2.1,'Weiss',.023))
        P.append(ball((s*.18,-1.29,.76),(.28,.25,.21),'Creme',28))                                     # Schnauze
        P.append(mesh('z',[(s*.17+dx,-1.47+dy,.63) for dx,dy in ((-.035,0),(0,-.03),(.035,0),(0,.03))]+[(s*.17,-1.48,.48)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],'Weiss',20))   # Reisszahn
        for k in (-1,0,1): P.append(tube('h',[(s*.36,-1.44,.77+k*.045),(s*.68,-1.52,.79+k*.10),(s*1.08,-1.40,.78+k*.19)],.008,'Schwarz',4)); P.append(ball((s*.27+s*.03*(k%2),-1.52,.77+k*.045),(.011,.02,.011),'Tiger',8))
        # Backenfell: drei spitze Buesche je Seite
        for z,y0,l,w in ((1.20,-.42,.30,.15),(1.02,-.40,.40,.17),(.86,-.38,.42,.17),(1.10,-.22,.30,.15),(.92,-.16,.32,.15)):
            q=surf(s*math.degrees(math.atan2(.98,-y0)),math.degrees(math.atan2(z-.97,1.0))); b0=[(q.x-s*.05,q.y+dy,q.z+dz) for dy,dz in ((-w,0),(-w*.3,w*.8),(w,.03),(-w*.1,-w*.8))]
            o=mesh('bf',b0+[(q.x+s*l*.55,q.y+l*.45,q.z-l*.75)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],'Creme' if z<1.0 else 'Lack',60); b=o.modifiers.new('b','BEVEL'); b.width=.012; b.segments=2; apply(o); P.append(smooth(o,60))
            bm=bmesh.new(); bm.from_mesh(o.data); bm.normal_update(); ey=Vector((.32,.19,1.24))      # was zum Fahrer zeigt, saehe man nur im Cockpit
            bmesh.ops.delete(bm,geom=[g for g in bm.faces if g.normal.dot(ey-g.calc_center_median())>0],context='FACES'); bm.to_mesh(o.data); bm.free()
        # Streifen: Stirn, Wangen, Ruecken
        P.append(stripe([(s*7,30),(s*9,42),(s*13,60)],2.2)); P.append(stripe([(s*19,34),(s*26,46),(s*38,60)],2.4))
        for a,e in ((50,16),(53,4)): P.append(stripe([(s*a,e),(s*(a+12),e+3),(s*(a+27),e+1)],2.0))
        for a in (100,122,143): P.append(stripe([(s*a,62),(s*(a+2),38),(s*(a-2),12)],3.6))
        # Ohren: hoch, spitz, mit Pinseln
        def ear(k,dy,m,z0,h):
            b0=[(s*(.56+dx*k),dy+y,z0) for dx,y in ((-.27,-.06),(0,-.15),(.27,-.04),(.22,.12),(-.22,.12))]; mid=[(s*(.61+dx*k*.68),dy+y*.8,z0+h*.5) for dx,y in ((-.27,-.06),(0,-.11),(.27,-.04),(.22,.12),(-.22,.12))]; n=5
            f=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[(n+i,n+(i+1)%n,2*n) for i in range(n)]+[tuple(range(n))]
            o=mesh('o',b0+mid+[(s*.70,dy+.02,z0+h)],f,m,60); b=o.modifiers.new('b','BEVEL'); b.width=.02; b.segments=2; apply(o); return smooth(o,60)
        P+=[ear(1,-.10,'Lack',1.56,.55),ear(.62,-.165,'Ohr',1.64,.36)]
        for a in (-.05,.02,.08): P.append(tube('pi',[(s*.69,-.08,2.04),(s*(.70+a*.6),-.07,2.11),(s*(.71+a),-.05,2.18)],.011,'Tiger',4))
        P.append(oval(s*158,-6,5,3.6,'Ruecklicht',.012)); P.append(oval(s*37,-22,5,4,'Licht',.012))
        # Zehen
        for dx in (-.09,0,.09): P.append(ball((s*(.77+dx*1.2),-YW-.46,.19),(.065,.10,.085),'Creme',12))
    P.append(stripe([(0,27),(0,45),(0,66)],2.4))
    P.append(ball((0,-1.29,.58),(.20,.17,.12),'Creme',24))                                             # Kinn
    P.append(mesh('na',[(-.12,-1.50,.95),(.12,-1.50,.95),(0,-1.56,.83),(-.08,-1.28,.98),(.08,-1.28,.98),(0,-1.36,.81)],[(0,1,2),(3,5,4),(0,3,4,1),(1,4,5,2),(2,5,3,0)],'Nase'))
    b=P[-1].modifiers.new('b','BEVEL'); b.width=.022; b.segments=3; apply(P[-1]); smooth(P[-1],60)
    # Ringelschwanz und Auspuff
    pts=[(0,1.20,.70),(0,1.48,.66),(.02,1.68,.82),(.05,1.76,1.12),(.02,1.70,1.42),(-.08,1.58,1.64)]; T=catmull(pts,6)
    for i in range(0,len(T)-1,3): P.append(tube('sw',T[i:min(i+4,len(T))],.062,'Tiger' if (i//3)%2 else 'Lack',12))
    P.append(ball(T[-1],(.075,.075,.10),'Creme',14)); P[-1].name='sw'
    for s in (1,-1): P.append(tube('au',[(s*.28,1.05,.26),(s*.28,1.40,.26)],.04,'Kante',12))
    return teile(P,{'o':'Ohr*','pi':'Ohr*','sw':'Schwanz','au':'Auspuff'})+[steering(.32,-.36,.95,.16)]+wheels4(XW,XW,-YW,YW,R,R,.24,.24,rim=.62,spokes=5)

# ======================= Langstrecken-Prototypen (eigene Entwuerfe) =======================
def stufe(a,b,x): t=min(1,max(0,(x-a)/(b-a))); return t*t*(3-2*t)
def kurve(pts,y):
    "weiche Kurve durch (y, Wert)"
    if y<=pts[0][0]: return pts[0][1]
    for i in range(len(pts)-1):
        if y<=pts[i+1][0]:
            p,q,r,s=[pts[min(max(i+k,0),len(pts)-1)] for k in (-1,0,1,2)]; h=r[0]-q[0]; t=(y-q[0])/h
            m0=(r[1]-p[1])/(r[0]-p[0])*h; m1=(s[1]-q[1])/(s[0]-q[0])*h
            if (r[1]-q[1])*(q[1]-p[1])<=0: m0=0
            if (s[1]-r[1])*(r[1]-q[1])<=0: m1=0
            return (2*t**3-3*t*t+1)*q[1]+(t**3-2*t*t+t)*m0+(3*t*t-2*t**3)*r[1]+(t**3-t*t)*m1
    return pts[-1][1]

class Haut:
    """Aussenhaut als Hoehenfeld: breite(y), mitte(y), kotfluegel(y). ort(x,y) liefert den Punkt auf der Oberseite."""
    def __init__(s,W,mitte,kotf,tal=(.42,.66),bug=.30,taille=.10,z0=.075,ecke=.12):
        s.W,s.mitte,s.kotf,s.tal,s.bug,s.taille,s.z0,s.ecke=W,mitte,kotf,tal,bug,taille,z0,ecke; s.y0,s.y1=W[0][0],W[-1][0]
    def oben(s,u,y): c,f=kurve(s.mitte,y),kurve(s.kotf,y)+.095*math.exp(-((y+1.54)/.40)**2)+.045*math.exp(-((y-1.56)/.42)**2); return c+(f-c)*stufe(s.tal[0]-.07,s.tal[1]-.05,u)
    def bogen(s,u,y): return s.bug*u**2.4*(1-stufe(s.y0,s.y0+.85,y))-.10*u**3*stufe(s.y1-.6,s.y1,y)
    def ort(s,x,y,off=0):
        def q(x,y):
            w=kurve(s.W,y); u=min(abs(x)/w,1); z=s.oben(u,y); e=1-s.ecke
            if u>e: z-=.55*s.ecke*w*(1-math.sqrt(max(0,1-((u-e)/s.ecke)**2)))
            return Vector((x,y+s.bogen(u,y),z))
        p=q(x,y); n=(q(x+.01,y)-q(x-.01,y)).cross(q(x,y+.01)-q(x,y-.01)); n.normalize(); n=n if n.z>0 else -n; return p+n*off
    def netz(s,ny=74):
        R=[]; e=1-s.ecke
        for i in range(ny):
            y=s.y0+(s.y1-s.y0)*i/(ny-1); w=kurve(s.W,y); h=[]
            for k in range(15): u=e*k/14; h.append((u*w,y+s.bogen(u,y),s.oben(u,y)))
            zt=s.oben(1,y); r=min(.55*s.ecke*w,(zt-s.z0)*.7)
            for k in range(1,6): a=math.pi/2*k/5; u=e+s.ecke*math.sin(a); h.append((u*w,y+s.bogen(u,y),zt-r*(1-math.cos(a))))
            t=s.taille*math.exp(-(y/.62)**4)
            for k in range(1,6): f=k/5; h.append((w-t*stufe(0,.75,f)-.02*f*f,y+s.bogen(1,y),(zt-r)+(s.z0-zt+r)*f))
            R.append(h+[(-a,b,c) for a,b,c in reversed(h[1:])])
        n=len(R[0]); v=[p for r in R for p in r]
        f=[(r*n+i,r*n+(i+1)%n,(r+1)*n+(i+1)%n,(r+1)*n+i) for r in range(ny-1) for i in range(n)]+[tuple(range(n)),tuple(range((ny-1)*n,ny*n))]
        return mesh('haut',v,f,'Lack',38)
    def feld(s,e,m,off=.004,nu=8,nv=5,name='fd',seiten=True):
        "Flicken auf der Haut: e = vier Ecken (x,y), beidseitig gespiegelt"
        o=[]
        for sx in ((1,-1) if seiten else (1,)):
            v=[]
            for i in range(nu+1):
                for j in range(nv+1):
                    a,b=i/nu,j/nv; x=(e[0][0]*(1-a)+e[1][0]*a)*(1-b)+(e[3][0]*(1-a)+e[2][0]*a)*b; y=(e[0][1]*(1-a)+e[1][1]*a)*(1-b)+(e[3][1]*(1-a)+e[2][1]*a)*b
                    v.append(s.ort(sx*x,y,off))
            f=[(i*(nv+1)+j,(i+1)*(nv+1)+j,(i+1)*(nv+1)+j+1,i*(nv+1)+j+1) for i in range(nu) for j in range(nv)]
            q=mesh(name,v,f,m,60); bm=bmesh.new(); bm.from_mesh(q.data); bm.normal_update()
            if sum(g.normal.z for g in bm.faces)<0: bmesh.ops.reverse_faces(bm,faces=bm.faces)
            bm.to_mesh(q.data); bm.free(); smooth(q,60); o.append(q)
        return o
    def fuge(s,pts,r=.0035): return [tube('fu',[s.ort(sx*x,y,.001) for x,y in pts],r,'Schwarz',4) for sx in (1,-1)]

def leiste(p,q,h,t,m,name='ls'):
    "duenner Balken von p nach q, Hoehe h, Tiefe t"
    p,q=Vector(p),Vector(q); d=(q-p).normalized(); z=Vector((0,0,1)); n=d.cross(z).normalized() if abs(d.z)<.95 else Vector((0,1,0)); z=n.cross(d).normalized(); v=[]
    for a in (p,q):
        for sx in (-1,1):
            for sz in (-1,1): v.append(a+n*sx*t/2+z*sz*h/2)
    return mesh(name,v,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],m,30)

def platte(name,x,umriss,m,t=.014):
    "senkrechte Platte (Endplatte, Finne): Umriss in (y,z)"
    n=len(umriss); v=[(x-t/2,*p) for p in umriss]+[(x+t/2,*p) for p in umriss]
    return mesh(name,v,[tuple(range(n)),tuple(range(n,2*n))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],m,30)

def lmp(H,achse,rad,spur,kabine,licht,rueck,fluegel,finne=None,schlitze=6,hutze=False,nase=None,speichen=10,canards=2):
    o=[]; haut=H.netz()
    for y in (-achse,achse):
        for s in (1,-1):
            R=rad+.035; v,f,m=lathe([(-.173,.001),(-.173,R),(.30,R),(.30,.001)],'Innen',40); c=mesh('c',[(a+s*(spur+.02),b+y,d+rad) for a,b,d in v],f,m); cut(haut,c); bpy.data.objects.remove(c)
    # unterer Rand und Schweller in Carbon
    haut.data.materials.append(mat('Kante')); k=len(haut.data.materials)-1
    for p in haut.data.polygons:
        if p.center.z<.155 and p.material_index==0: p.material_index=k
    smooth(haut,38); o.append(haut)
    # Kabine: Tropfenform, Scheibe umlaufend
    kw,kh,ky=kabine; c=box('c',(-.43,ky-.74,.105),(.45,ky+.80,1.2),'Innen',0); cut(haut,c); bpy.data.objects.remove(c)
    can=loft('kab',[(ky-1.20,kw*.50,.40,.43),(ky-.86,kw*.82,.40,.66),(ky-.46,kw*.97,.40,kh-.12),(ky-.08,kw,.40,kh-.01),(ky+.32,kw*.97,.40,kh),(ky+.85,kw*.80,.42,kh-.07),(ky+1.5,kw*.50,.45,kh-.20),(ky+2.15,kw*.20,.45,kh-.36)],'Lack',3.0,n=48,k=9)
    for n in ('Glas','Scheibe'): can.data.materials.append(mat(n))
    for p in can.data.polygons:
        c=p.center; q=(c.y-ky); hoch=c.z-kurve(H.mitte,c.y); 
        if hoch>.05 and (q<-.12 or c.z<kh-.035-.02*abs(c.x)/kw) and (-1.02<q<-.12 or (-.12<=q<.30 and abs(p.normal.x)>.38 and c.z>.62)):
            saeule=-.19<q<-.12 and abs(p.normal.x)>.38; p.material_index=0 if saeule else 1
    o.append(can)
    # Dachhimmel und Saeulen von innen
    v=[]; f=[]
    for p in can.data.polygons:
        c=p.center
        if p.material_index==0 and c.z>.60 and -.20<c.y-ky<.75: k=len(v); v+=[can.data.vertices[i].co*1-p.normal*.012 for i in reversed(p.vertices)]; f.append(tuple(range(k,k+len(p.vertices))))
    me=bpy.data.meshes.new('hm'); me.from_pydata(v,[],f); me.materials.append(mat('Innen')); o.append(link(bpy.data.objects.new('hm',me)))
    # Dach: Hutze, Nummernlicht, Antennen
    if hutze: o.append(loft('hu',[(ky+.02,.10,kh-.06,kh+.055),(ky+.10,.13,kh-.06,kh+.095),(ky+.55,.11,kh-.12,kh+.05),(ky+1.1,.05,kh-.2,kh-.08)],'Lack',3,k=4)); o.append(loft('hi',[(ky+.012,.085,kh+.0,kh+.045),(ky+.03,.10,kh+.0,kh+.06)],'Schwarz',3,k=1))
    for q in o:
        if q.name.startswith(('hu','hi')): b=bmesh.new(); b.from_mesh(q.data); b.normal_update(); bmesh.ops.delete(b,geom=[f for f in b.faces if f.normal.z<.05 and f.normal.y>-.5],context='FACES'); b.to_mesh(q.data); b.free()
    for x in (-.12,.12): o.append(tube('an',[(x,ky+.42,kh-.03),(x,ky+.47,kh+.10)],.004,'Schwarz',4))
    # Unterboden, Splitter, Diffusor
    y0,y1=H.y0,H.y1; b=kurve(H.W,-achse)
    o.append(box('ub',(-b+.03,y0+.35,.045),(b-.03,y1-.1,.08),'Schwarz',.005))
    n=16; sp=[]
    for i in range(n+1): x=-b*.99+2*b*.99*i/n; sp.append((x,y0-.055+H.bug*abs(x/b)**2.4))
    v=[(x,y,z) for z in (.05,.068) for x,y in sp]+[(x,y0+.75,z) for z in (.05,.068) for x,_ in sp]; N=n+1; f=[]
    for i in range(n): f+=[(i,i+1,N+i+1,N+i),(2*N+i,2*N+i+1,i+1,i),(N+i,N+i+1,3*N+i+1,3*N+i),(2*N+i,3*N+i,3*N+i+1,2*N+i+1)]
    o.append(mesh('sp',v,f,'Schwarz',30))
    o.append(loft('di',[(y1-.75,.72,.05,.10),(y1-.02,.74,.09,.30)],'Schwarz',9,k=1))
    for x in (-.60,-.36,-.12,.12,.36,.60): o.append(platte('dl',x,[(y1-.5,.06),(y1+.05,.10),(y1+.07,.31),(y1-.2,.25)],'Kante',.012))
    # Heck: dunkle Blende mit Netz und Leuchten
    zt=H.oben(.5,y1); o.append(box('hb',(-.80,y1-.04,.30),(.80,y1+.012,min(zt,H.oben(.8,y1))-.05),'Schwarz',.01))
    for r in rueck:
        for s in (1,-1): p,q,h=r; o.append(leiste((s*p[0],y1+.018,p[1]),(s*q[0],y1+.018,q[1]),h,.022,'Ruecklicht','rl'))
    o.append(box('rm',(-.03,y1+.01,.34),(.03,y1+.035,.40),'Ruecklicht',.004))
    # Scheinwerfer: dunkles Feld, darin helle Streifen, alles auf der Haut
    feld,streifen=licht; o+=H.feld(feld,'Schwarz',.003,10,8,'lf')
    for e in streifen: o+=H.feld(e,'Licht',.008,10,3,'li')
    # Entlueftung auf den Kotfluegeln (Vorschrift gegen Abheben): Lamellen
    for y,a in ((-achse,1),(achse,1)):
        for i in range(schlitze):
            yy=y-.17+i*.34/max(1,schlitze-1); w=kurve(H.W,yy); o+=H.feld([(w*.76,yy-.014),(w*.90,yy-.014),(w*.90,yy+.014),(w*.76,yy+.014)],'Schwarz',.003,4,1,'sl')
    # Fugen: Fronthaube, Tuer, Heckhaube
    wv=kurve(H.W,-achse+.55); o+=H.fuge([(0,-achse+.50),(.25,-achse+.52),(wv*.7,-achse+.60),(wv*.97,-achse+.62)]); wr=kurve(H.W,.72); o+=H.fuge([(.30,.70),(wr*.7,.66),(wr*.97,.62)])
    o+=H.feld([(.05,y0+.30),(.24,y0+.32),(.22,y0+.52),(.05,y0+.50)],'Schwarz',.003,6,4,'nv') if nase!='glatt' else []
    if nase=='schacht': o.append(box('ns',(-.42,y0-.004,.11),(.42,y0+.05,.17),'Schwarz',.01))
    for s in (1,-1):
        # Spiegel auf dem Kotfluegel, Bugluefter, Seitenkasten-Einlass
        w=kurve(H.W,-.72); p=H.ort(s*w*.74,-.86); o.append(tube('mt',[p,p+Vector((s*.0,-.01,.07)),p+Vector((s*.01,.0,.13))],.012,'Schwarz',5)); o.append(loft('mi',[(p.y-.06,.05,p.z+.12,p.z+.18),(p.y-.02,.085,p.z+.10,p.z+.20),(p.y+.05,.09,p.z+.10,p.z+.205)],'Lack',3,k=2,xc=p.x)); o.append(box('mg',(p.x-.075,p.y+.050,p.z+.112),(p.x+.075,p.y+.056,p.z+.192),'Scheibe',.004))
        for i in range(canards):
            zz=.20+.13*i; yy=y0+.42+.05*i; w=kurve(H.W,yy); y2=yy+H.bogen(1,yy)-.05; o.append(mesh('ca',[(s*(w-.05),y2-.02,zz),(s*(w+.055),y2+.10,zz+.03),(s*(w+.045),y2+.30,zz+.10),(s*(w-.05),y2+.30,zz+.10),(s*(w-.05),y2-.02,zz-.008),(s*(w+.055),y2+.10,zz+.022),(s*(w+.045),y2+.30,zz+.092),(s*(w-.05),y2+.30,zz+.092)],[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Kante',30))
        o.append(loft('se',[(-.70,.055,.20,.40),(-.45,.02,.24,.36)],'Schwarz',4,k=2,xc=s*(kurve(H.W,-.6)-H.taille*.55-.01)))
        o.append(tube('ex',[(s*(kurve(H.W,.55)-.13),.60,.17),(s*(kurve(H.W,.55)-.03),.68,.16)],.035,'Kante',10))
    # Finne und Fluegel
    if finne:
        zt0=kh-.06; o.append(platte('fin',0,[(ky+.75,kh-.12),(y1-.10,H.oben(0,y1)-.02),(y1-.02,finne),(y1-.55,finne+.015),(ky+1.25,kh-.02)],'Lack',.022))
    art=fluegel[0]
    if art!='ohne':
        _,zw,tiefe,bw=fluegel; yw=y1-.26
        o.append(wing('w0',-bw,bw,yw,zw,tiefe,'Kante',.10)); o.append(wing('w1',-bw,bw,yw+tiefe*.93,zw+.055,tiefe*.42,'Lack',.42))
        for s in (1,-1):
            ze=H.oben(.9,y1-.15)
            if art=='integriert': o.append(platte('e',s*bw,[(yw-.18,ze-.04),(y1+.02,ze-.10),(yw+tiefe*1.36,zw-.02),(yw+tiefe*1.38,zw+.16),(yw-.03,zw+.10)],'Lack',.022))
            else:
                o.append(platte('e',s*bw,[(yw-.05,zw-.20),(yw+tiefe*1.25,zw-.24),(yw+tiefe*1.42,zw+.02),(yw+tiefe*1.42,zw+.16),(yw-.02,zw+.09)],'Lack',.016))
                hz=H.oben(.3,y1-.45); o.append(platte('st',s*.27,[(yw-.34,hz-.05),(yw-.16,hz-.05),(yw-.04,zw+.075),(yw+.14,zw+.10),(yw+.14,zw+.03),(yw+.09,zw+.02),(yw+.10,zw+.13),(yw-.10,zw+.13)],'Schwarz',.016))
    else:
        for s in (1,-1): o.append(platte('e',s*fluegel[1],[(y1-.95,H.oben(.9,y1-.95)-.05),(y1+.02,H.oben(.9,y1)-.08),(y1+.10,H.oben(.9,y1)+.20),(y1-.25,H.oben(.9,y1-.3)+.17)],'Lack',.022))
        o.append(wing('w1',-fluegel[1]+.01,fluegel[1]-.01,y1-.10,H.oben(0,y1)+.05,.22,'Kante',.35,th=.08))
    # Innenraum
    o.append(box('da',(-.40,ky-.72,.42),(.40,ky-.42,.60),'Cockpit',.05)); o+=seat(.20,ky+.18,.14); o.append(box('is',(.17,ky-.44,.645),(.23,ky-.425,.67),'Scheibe',.003))
    for s in (1,-1): o.append(tube('ka',[(s*kw*.72,ky+.02,kh-.09),(s*kw*.70,ky+.32,kh-.08),(s*kw*.74,ky+.42,kh-.25),(s*kw*.80,ky+.45,.50)],.018,'Schwarz',6))
    return teile(o,{'w0':'Fluegel','w1':'Fluegel','e':'Fluegel','mi':'Spiegel*','mt':'Spiegel*','mg':'Spiegel*'})+[steering(.20,ky-.33,.66,.13,True)]+wheels4(spur,spur,-achse,achse,rad,rad,.31,.33,rim=.70,spokes=speichen,dark=True,slick=True,wide=.026 if speichen>8 else .04)

def B(mx,vorn=.86,hinten=.88,y0=-2.5,y1=2.48): return [(y0,mx*vorn),(y0+.35,mx*.97),(-1.5,mx),(-.75,mx*.985),(0,mx*.97),(.8,mx*.985),(1.5,mx),(y1-.35,mx*.985),(y1,mx*hinten)]
def kometa():      # weich gezeichnet, drei Lichtlinien, Schwanenhals
    H=Haut(B(1.0),[(-2.5,.17),(-2.1,.31),(-1.5,.42),(-.8,.50),(.4,.56),(1.4,.60),(2.48,.54)],[(-2.5,.22),(-2.2,.47),(-1.75,.70),(-1.45,.735),(-1.0,.62),(-.4,.48),(.2,.47),(.8,.64),(1.3,.77),(1.6,.79),(2.1,.72),(2.48,.62)])
    return lmp(H,1.575,.35,.815,(.50,1.04,0),([(.50,-2.36),(.86,-2.28),(.90,-1.98),(.62,-2.02)],[[(.56,-2.33+d),(.84,-2.27+d),(.84,-2.245+d),(.56,-2.305+d)] for d in (.0,.08,.16)]),[((.36,.52),(.84,.56),.022),((.36,.46),(.84,.48),.016)],('schwan',.99,.32,.90),1.0,speichen=10)
def halcyon():     # kantig, senkrechte Leuchten, breite Schultern
    H=Haut(B(1.0,.93,.95),[(-2.5,.26),(-2.2,.33),(-1.5,.40),(-.8,.46),(.4,.52),(1.4,.56),(2.48,.58)],[(-2.5,.34),(-2.3,.60),(-1.9,.71),(-1.3,.72),(-1.0,.58),(-.5,.44),(.4,.45),(.85,.70),(1.2,.78),(2.1,.77),(2.48,.70)],tal=(.50,.62),bug=.16,taille=.15,ecke=.08)
    return lmp(H,1.58,.35,.815,(.49,1.05,.04),([(.70,-2.44),(.93,-2.44),(.93,-1.98),(.74,-1.98)],[[(.77+d,-2.40),(.80+d,-2.40),(.80+d,-2.04),(.78+d,-2.04)] for d in (0,.075)]),[((.74,.34),(.74,.64),.03),((.82,.34),(.82,.64),.03)],('integriert',1.0,.34,.93),1.03,hutze=True,nase='schacht',speichen=5)
def raijin():      # ohne Heckfluegel, lange Schleppe, Krallenlicht
    H=Haut(B(1.0,.80,.84,-2.5,2.52),[(-2.5,.15),(-2.1,.27),(-1.5,.38),(-.8,.48),(.4,.58),(1.4,.62),(2.52,.60)],[(-2.5,.19),(-2.2,.42),(-1.8,.66),(-1.45,.73),(-1.0,.64),(-.4,.53),(.2,.53),(.9,.68),(1.5,.78),(2.1,.76),(2.52,.68)],tal=(.36,.70),bug=.42,taille=.08)
    return lmp(H,1.56,.35,.81,(.51,1.05,-.06),([(.44,-2.36),(.80,-2.26),(.90,-1.92),(.62,-1.96)],[[(.55+d,-2.30+d*.3),(.585+d,-2.30+d*.3),(.68+d*.8,-2.00),(.65+d*.8,-2.00)] for d in (0,.09,.18)]),[((.44+d,.44),(.54+d,.60),.026) for d in (0,.13,.26)],('ohne',.90),None,schlitze=5,nase='glatt',speichen=7,canards=1)
def nordwind():    # runde Doppelscheinwerfer als Rauten, tiefe Nase, integrierte Endplatten
    H=Haut(B(1.0,.88,.90),[(-2.5,.21),(-2.0,.35),(-1.5,.43),(-.8,.49),(.4,.53),(1.4,.57),(2.48,.52)],[(-2.5,.26),(-2.25,.52),(-1.85,.735),(-1.4,.76),(-1.0,.66),(-.5,.46),(.3,.44),(.8,.62),(1.35,.80),(1.7,.80),(2.48,.64)],tal=(.46,.62),bug=.26,taille=.13)
    return lmp(H,1.57,.35,.815,(.48,1.03,-.02),([(.58,-2.36),(.90,-2.30),(.90,-2.02),(.62,-2.06)],[[(.61,-2.32),(.73,-2.30),(.73,-2.20),(.62,-2.22)],[(.77,-2.29),(.88,-2.27),(.88,-2.17),(.77,-2.19)],[(.62,-2.12),(.88,-2.08),(.88,-2.06),(.62,-2.10)]]),[((.30,.50),(.86,.50),.03),((.86,.50),(.86,.36),.03)],('integriert',.98,.30,.92),1.02,schlitze=8,nase='schacht',speichen=12)
def orca():        # LMP2: schmaler, kuerzer, hohe Finne
    H=Haut(B(.95,.86,.90,-2.38,2.36),[(-2.38,.18),(-2.0,.31),(-1.5,.40),(-.8,.47),(.4,.53),(1.4,.55),(2.36,.50)],[(-2.38,.22),(-2.1,.46),(-1.75,.67),(-1.4,.70),(-1.0,.58),(-.4,.44),(.3,.43),(.8,.60),(1.3,.73),(1.6,.74),(2.36,.58)],tal=(.44,.64),bug=.30,taille=.14)
    return lmp(H,1.50,.345,.775,(.48,1.02,0),([(.54,-2.22),(.80,-2.16),(.84,-1.90),(.62,-1.94)],[[(.60,-2.18),(.70,-2.155),(.72,-1.98),(.64,-2.0)],[(.74,-2.145),(.785,-2.135),(.80,-1.95),(.755,-1.96)]]),[((.52,.48),(.80,.52),.03)],('schwan',.98,.30,.88),1.03,hutze=True,schlitze=6,speichen=6)
def lynx():        # LMP2: hohe Nase, spitze Kotfluegel
    H=Haut(B(.95,.92,.92,-2.36,2.38),[(-2.36,.27),(-2.0,.37),(-1.5,.43),(-.8,.48),(.4,.52),(1.4,.54),(2.38,.56)],[(-2.36,.25),(-2.15,.50),(-1.85,.68),(-1.4,.71),(-1.0,.55),(-.5,.42),(.4,.42),(.85,.64),(1.25,.74),(1.7,.73),(2.38,.62)],tal=(.46,.62),bug=.20,taille=.16,ecke=.09)
    return lmp(H,1.50,.345,.775,(.47,1.03,.03),([(.62,-2.26),(.87,-2.24),(.88,-1.92),(.70,-1.94)],[[(.68,-2.22),(.85,-2.20),(.85,-2.165),(.69,-2.185)],[(.72,-2.10),(.85,-2.08),(.85,-1.97),(.75,-1.98)]]),[((.46,.56),(.84,.56),.02),((.62,.42),(.84,.42),.03)],('integriert',.97,.30,.88),.98,schlitze=7,nase='schacht',speichen=9)

# ======================= GT3 und GT4: Rennumbauten der vorhandenen Strassenautos =======================
from mathutils.bvhtree import BVHTree
MOD=os.environ.get("MOD") or os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Assets/GT/CarModels'))
def gt(basis,gt4=False,gross=1.05,breit=1.06,flach=.94,lang=1.0,backe=.05,rim=.70,speichen=10,fluegel=None,schlitze='lamellen',finne=False,dachhutze=False,auspuff='seite',canards=2,schwan=True,reifen=1.0,weg=(),heckfluegel_y=0,sy=0):
    """Strassenauto -> Rennwagen: breiter, flacher, Kotfluegelbacken, Slicks, Splitter, Diffusor, Fluegel, Kaefig."""
    bpy.ops.import_scene.gltf(filepath=f"{MOD}/{basis}.glb"); bpy.context.view_layer.update(); teileobj={}; rad={}
    for o in list(bpy.data.objects):
        if o.type!='MESH': continue
        n=o.name.split('.')[0]
        if n.startswith('WHEEL_'):
            p=[o.matrix_world@v.co for v in o.data.vertices]; lo=[min(q[i] for q in p) for i in range(3)]; hi=[max(q[i] for q in p) for i in range(3)]; rad[n[6:]]=((lo[0]+hi[0])/2,(lo[1]+hi[1])/2,(hi[2]-lo[2])/2,hi[0]-lo[0])
        if n.startswith(('WHEEL_','SUSP_','TEIL_Fluegel')) or n in weg: continue
        me=o.data.copy(); me.transform(o.matrix_world); 
        if o.matrix_world.determinant()<0: me.flip_normals()
        teileobj[n]=me
    ms=[m for me in teileobj.values() for m in me.materials]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for m in {m for m in ms if m}: m.name=m.name.split('.')[0]
    for m in {m for m in ms if m}:
        if m.name in ('Lack','Kante','Schwarz','Glas','Innen','Sitz','Licht','Ruecklicht','Scheibe','Felge','Beige'): MATS[m.name]=m
    yv,yh=rad['FL'][1]*gross*lang,rad['RL'][1]*gross*lang; hoch=max(v.co.z for v in teileobj['Koerper'].vertices); W=max(abs(v.co.x) for me in teileobj.values() for v in me.vertices if v.co.z<.6); guertel=.62*hoch
    def form(p):
        x,y,z=p; s=1 if x>=0 else -1; u=abs(x)/W; f=1-stufe(guertel*.95,hoch*.92,z); y*=gross*lang
        dx=u*W*gross*(breit-1)*f
        for ya in (yv,yh): dx+=backe*stufe(.62,.90,u)*math.exp(-((y-ya)/.44)**2)*(1-stufe(.55,.85,z/gross))
        z2=z if z<guertel else guertel+(z-guertel)*(flach if z>guertel else 1); return Vector((s*(u*W*gross+dx),y,z2*gross-.035))
    objs=[]
    for n,me in teileobj.items():
        if n!='STEER_HR':
            for v in me.vertices: v.co=form(v.co)
            if 'Beige' in [m.name for m in me.materials]: remat(me,[{'Beige':'Innen'}.get(m.name,m.name) for m in me.materials])
        else:
            c=sum((v.co for v in me.vertices),Vector())/len(me.vertices); d=form(c)-c
            for v in me.vertices: v.co+=d
            if 'Beige' in [m.name for m in me.materials]: remat(me,[{'Beige':'Schwarz'}.get(m.name,m.name) for m in me.materials])
            lenk=c+d
        objs.append(link(bpy.data.objects.new(n,me)))
    if 'STEER_HR' not in teileobj: lenk=Vector((.36,-.35,.78)); objs.append(steering(*lenk,.15,True))
    P=[]; F=[]; FM=[]
    for q in objs:
        if q.name.startswith('STEER'): continue
        k=len(P); P+=[v.co.copy() for v in q.data.vertices]
        for p in q.data.polygons: F.append([k+i for i in p.vertices]); FM.append(q.data.materials[p.material_index].name.split('.')[0])
    lackflaechen=BVHTree.FromPolygons(P,F)
    y0=min(p.y for p in P); y1=max(p.y for p in P); B=max(abs(p.x) for p in P if p.z<.6 and abs(p.y)<yh+.3); dach=max(p.z for p in P)
    def oben(x,y):
        h=lackflaechen.ray_cast(Vector((x,y,3)),Vector((0,0,-1))); return h[0].z if h[0] else None
    def unten(x,y):
        h=lackflaechen.ray_cast(Vector((x,y,-1)),Vector((0,0,1))); return h[0].z if h[0] else None
    def lack(x,y):
        h=lackflaechen.ray_cast(Vector((x,y,3)),Vector((0,0,-1))); return h[0] is not None and FM[h[2]]=='Lack'
    def seite(s,y,z):
        h=lackflaechen.ray_cast(Vector((s*2,y,z)),Vector((-s,0,0))); return abs(h[0].x) if h[0] else B
    def front(x,d,z=(.18,.26,.34,.42)):
        r=[h[0].y for q in z for h in [lackflaechen.ray_cast(Vector((x,-4*d,q)),Vector((0,d,0)))] if h[0] and abs(h[0].y)>abs(yv)*.9]; return (min(r) if d>0 else max(r)) if r else None
    def flicken(ecken,m,name='hv',off=.006,nu=6,nv=4):
        o=[]
        if not all(lack(s*x,y) for x,y in ecken for s in (1,-1)): return o
        for s in (1,-1):
            v=[]
            for i in range(nu+1):
                for j in range(nv+1):
                    a,b=i/nu,j/nv; x=(ecken[0][0]*(1-a)+ecken[1][0]*a)*(1-b)+(ecken[3][0]*(1-a)+ecken[2][0]*a)*b; y=(ecken[0][1]*(1-a)+ecken[1][1]*a)*(1-b)+(ecken[3][1]*(1-a)+ecken[2][1]*a)*b
                    z=oben(s*x,y); 
                    if z is None: return o
                    v.append((s*x,y,z+off))
            q=mesh(name,v,[(i*(nv+1)+j,(i+1)*(nv+1)+j,(i+1)*(nv+1)+j+1,i*(nv+1)+j+1) for i in range(nu) for j in range(nv)],m,60); b=bmesh.new(); b.from_mesh(q.data); b.normal_update()
            if sum(g.normal.z for g in b.faces)<0: bmesh.ops.reverse_faces(b,faces=b.faces)
            b.to_mesh(q.data); b.free(); smooth(q,60); o.append(q)
        return o
    o=[]
    # Splitter und Diffusor folgen dem Umriss
    for d,name,ueber,tief,z in ((1,'sp',.075 if not gt4 else .04,.55,.055),(-1,'di',.03,.50,.09)):
        n=22; bw=min(seite(1,yv*1.0 if d>0 else yh,.45),B)-.01; vorn=[]; letzt=None
        for i in range(n+1):
            x=-bw+2*bw*i/n; y=front(x,d); vorn.append((x,y))
        gut=[y for _,y in vorn if y is not None]; rand=(max(gut) if d>0 else min(gut)) if gut else (y0 if d>0 else y1)
        vorn=[(x,(y if y is not None else rand+d*.12)-d*ueber) for x,y in vorn]; vorn=[(vorn[i][0],sum(vorn[k][1] for k in range(max(i-1,0),min(i+2,n+1)))/len(range(max(i-1,0),min(i+2,n+1)))) for i in range(n+1)]
        hu=sorted(q for x in (-.5,-.3,.3,.5) for q in [unten(x,(front(x,d) or (y0 if d>0 else y1))+d*.10)] if q); hu=hu[len(hu)//2] if hu else .2
        if d<0: z=min(max(hu-.03,.09),.19)
        zb=[(x*.985,y+d*(ueber+.035)) for x,y in vorn]; m=len(zb); o.append(mesh('ki' if d>0 else 'kh',[(x,y,z) for x,y in zb]+[(x,y,hu+.05) for x,y in zb]+[(x*.97,y+d*.05,z) for x,y in zb]+[(x*.97,y+d*.05,hu+.05) for x,y in zb],[(i,i+1,m+i+1,m+i) for i in range(m-1)]+[(2*m+i,3*m+i,3*m+i+1,2*m+i+1) for i in range(m-1)]+[(m+i,m+i+1,3*m+i+1,3*m+i) for i in range(m-1)],'Schwarz',30))
        N=n+1; v=[(x,y,z+q) for q in (0,.018) for x,y in vorn]+[(x*.96,(y0+tief if d>0 else y1-tief),(z if d>0 else .06)+q) for q in (0,.018) for x,_ in vorn]; f=[]
        for i in range(n): f+=[(i,i+1,N+i+1,N+i),(2*N+i,2*N+i+1,i+1,i),(N+i,N+i+1,3*N+i+1,3*N+i),(2*N+i,3*N+i,3*N+i+1,2*N+i+1)]
        o.append(mesh(name,v,f,'Schwarz',30))
        if d<0:
            for x in (-.62,-.40,-.18,.18,.40,.62):
                y=front(x,-1) or y1; o.append(platte('dl',x,[(y-.42,.05),(y+.03,z-.03),(y+.03,z+.05),(y-.12,z+.06)],'Kante',.012))
        else:
            for x in (-.42,.42):
                y=front(x,1) or y0; o.append(tube('ab',[(x,y-.05,.07),(x,y+.02,.26)],.006,'Felge',5))
    # Schweller
    for s in (1,-1):
        xs=max(seite(s,0,.30),seite(s,0,.24))+.005; o.append(mesh('sw',[(s*(xs-.10),yv+.42,.05),(s*(xs+.045),yv+.44,.05),(s*(xs+.045),yh-.42,.05),(s*(xs-.10),yh-.42,.05),(s*(xs-.10),yv+.42,.17),(s*(xs+.02),yv+.44,.08),(s*(xs+.02),yh-.42,.08),(s*(xs-.10),yh-.42,.19)],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Kante',30))
        # Bugfluegelchen
        for i in range(canards if not gt4 else 1):
            zz=.27+.13*i; yy=yv-.50+.03*i; a,b=seite(s,yy,zz),seite(s,yy+.22,zz+.07)
            if abs(a-b)<.3: o.append(mesh('ca',[(s*(a-.03),yy,zz+q) for q in (0,)]+[(s*(a+.05),yy+.05,zz+.015),(s*(b+.06),yy+.22,zz+.08),(s*(b-.03),yy+.22,zz+.08)]+[(s*(a-.03),yy,zz-.008),(s*(a+.05),yy+.05,zz+.007),(s*(b+.06),yy+.22,zz+.072),(s*(b-.03),yy+.22,zz+.072)],[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Kante',30))
        if auspuff=='seite': xa=seite(s,yv+.75,.2); o.append(tube('ex',[(s*(xa-.12),yv+.70,.15),(s*(xa+.045),yv+.80,.14)],.036,'Felge',10))
        if not gt4: o.append(tube('ha',[(s*.55,(front(.55,1) or y0)-.045,.30),(s*.55,(front(.55,1) or y0)+.04,.30)],.016,'Zange',8))
    if auspuff=='mitte':
        for x in (-.07,.07): y=front(x,-1) or y1; o.append(tube('ex',[(x,y-.12,.34),(x,y+.05,.34)],.045,'Felge',12))
    if auspuff=='heck':
        for x in (-.48,.48): y=front(x,-1) or y1; o.append(tube('ex',[(x,y-.12,.27),(x,y+.05,.27)],.045,'Felge',12))
    # Entlueftungen auf Haube und Kotfluegeln
    yv0=yv; yv+=sy
    if schlitze=='lamellen':
        for i in range(5): yy=yv+.02+i*.055; o+=flicken([(.10,yy),(.40,yy+.03),(.40,yy+.055),(.10,yy+.025)],'Schwarz')
    elif schlitze=='gross': o+=flicken([(.07,yv-.02),(.38,yv+.05),(.33,yv+.34),(.07,yv+.28)],'Schwarz'); o+=flicken([(.09,yv+.10),(.36,yv+.15),(.355,yv+.17),(.09,yv+.12)],'Kante',off=.014)
    elif schlitze=='nase': o+=flicken([(.10,yv-.42),(.46,yv-.36),(.42,yv-.14),(.10,yv-.20)],'Schwarz')
    elif schlitze=='nadel': o+=flicken([(.30,yv+.02),(.36,yv+.02),(.44,yv+.42),(.40,yv+.42)],'Schwarz')
    yv=yv0
    if not gt4:
        for ya in (yv,yh):
            w=min(seite(1,ya,.60),B)
            for i in range(4): yy=ya-.11+i*.065; o+=flicken([(w*.80,yy),(w*.93,yy),(w*.93,yy+.03),(w*.80,yy+.03)],'Schwarz',nu=4,nv=1)
    for x in (-.52,.52):
        for yy in (yv-.18,): z=oben(x,yy); o.append(lathe_punkt(x,yy,z)) if z else None
    # Dach: Antennen, Hutze
    for x in (-.18,.18): z=oben(x,.45); o.append(tube('an',[(x,.45,z-.01),(x,.50,z+.13)],.004,'Schwarz',4)) if z else None
    if dachhutze: zd=oben(0,.10); o.append(loft('dh',[(.02,.13,zd-.03,zd+.03),(.10,.15,zd-.03,zd+.075),(.45,.12,zd-.05,zd+.035)],'Lack',3.4,k=3)); o.append(loft('di2',[(.012,.115,zd-.0,zd+.03),(.03,.125,zd-.0,zd+.04)],'Schwarz',3.4,k=1))
    # Heckfluegel
    zw=dach-(.03 if not gt4 else .14); tiefe=.32 if not gt4 else .25; bw=(.93 if not gt4 else .80)*min(B,1.02)/1.0; yw=y1-.22+heckfluegel_y
    if fluegel: zw,bw,tiefe=fluegel
    o.append(wing('w0',-bw,bw,yw,zw,tiefe,'Kante',.13)); 
    if not gt4: o.append(wing('w1',-bw,bw,yw+tiefe*.90,zw+.05,.075,'Lack',.7))
    for s in (1,-1):
        o.append(platte('e',s*bw,[(yw-.03,zw-.13),(yw+tiefe*1.12,zw-.15),(yw+tiefe*1.18,zw+.11),(yw+.02,zw+.08)],'Lack',.014)); xs=.34; yf=yw-.12; zf=oben(s*xs,yf) or .8; yg=yf+.16; zg=oben(s*xs,yg) or zf
        if schwan: o.append(platte('st',s*xs,[(yf-.05,zf-.04),(yg,zg-.04),(yw+.0,zw+.045),(yw+tiefe*.45,zw+.075),(yw+tiefe*.45,zw+.02),(yw+tiefe*.52,zw+.01),(yw+tiefe*.55,zw+.115),(yw-.05,zw+.10)],'Schwarz',.016))
        else: o.append(platte('st',s*xs,[(yf-.03,zf-.04),(yg+.02,zg-.04),(yw+tiefe*.62,zw+.0),(yw+tiefe*.16,zw-.0)],'Schwarz',.016))
    if finne: o.append(platte('fi',0,[(.75,(oben(0,.75) or 1)-.02),(y1-.35,(oben(0,y1-.35) or .8)-.02),(y1-.40,zw-.10),(1.0,dach-.0)],'Lack',.014))
    # Kaefig und Rennsitz-Netz
    zd=min(q for q in (oben(.5,lenk.y+.35),oben(.5,.40),oben(-.5,.40),dach) if q)-.045; a=.48
    L=max(.45,lenk.y+.85)      # Buegel hinter dem Fahrer
    for s in (1,-1): o.append(tube('kf',[(s*(a+.08),L,.55),(s*(a+.04),L,zd-.22),(s*a*.9,L,zd-.03),(0,L,zd-.03)],.019,'Schwarz',6)); o.append(tube('kd',[(s*a,L+.02,zd-.10),(s*-a*.8,L+.02,.55)],.017,'Schwarz',6))
    r=teile(o,{'w0':'Fluegel','w1':'Fluegel','e':'Fluegel','st':'Fluegel','sp':'StossV','ki':'StossV','kh':'StossH','ca':'StossV','ab':'StossV','dl':'StossH','di':'StossH'})
    nach={}
    for q in objs+r: nach.setdefault(q.name.split('.')[0].replace('TEIL_Koerper','Koerper'),[]).append(q)
    if 'TEIL_StossV' not in teileobj: nach['Koerper']+=nach.pop('TEIL_StossV',[])
    if 'TEIL_StossH' not in teileobj: nach['Koerper']+=nach.pop('TEIL_StossH',[])
    aus=[join(v,k) for k,v in nach.items()]
    R=[rad['FL'][2]*gross*reifen,rad['RL'][2]*gross*reifen]; br=(.29,.31) if not gt4 else (.255,.275); xf=seite(1,yv,R[0]*2+.02); xr=seite(1,yh,R[1]*2+.02)
    xf=min(max(xf,B-.06),B+.02)-br[0]/2-.012; xr=min(max(xr,B-.06),B+.02)-br[1]/2-.012
    print('GT',basis,'Radius %.3f %.3f Breite %.2f Dach %.2f y %.2f..%.2f Spur %.2f %.2f'%(*R,B*2,dach,y0,y1,xf,xr))
    aus+=wheels4(xf,xr,yv,yh,R[0],R[1],br[0],br[1],rim=rim,spokes=speichen,dark=True,slick=True,wide=.026 if speichen>8 else .045)
    for q in aus: q['tex']=False
    return aus
def lathe_punkt(x,y,z):
    v,f,m=lathe([(-.004,.018),(.006,.018),(.006,.001)],'Felge',10); return mesh('hn',[(x+b,y+c,z+a) for a,b,c in v],f,m,30)

GT3={'Titan':dict(basis='Phoenix',gross=1.03,flach=.90,lang=.97,breit=1.05,schlitze='gross',sy=-.30,speichen=10,auspuff='seite',reifen=1.05),
 'Zenit':dict(basis='Sport',gross=1.0,flach=.96,breit=1.0,backe=.02,schlitze='nase',speichen=5,auspuff='mitte',dachhutze=True,finne=False,canards=3),
 'Kaiju':dict(basis='Coupe',gross=1.02,flach=.88,breit=1.05,schlitze='lamellen',speichen=6,auspuff='seite',reifen=1.05),
 'Falke':dict(basis='Mittelmotor',gross=1.03,flach=1.0,breit=1.05,schlitze='nase',speichen=9,auspuff='heck',dachhutze=True,finne=True,reifen=1.05),
 'Nova':dict(basis='Hyper',gross=.98,flach=1.0,breit=.96,backe=0,schlitze='nadel',speichen=12,auspuff='mitte',reifen=.94)}
GT4={'BoxerGT4':dict(basis='Boxer',gross=1.03,flach=.97,breit=1.02,backe=.03,speichen=5,schlitze='nase',auspuff='mitte',schwan=False),
 'TunerGT4':dict(basis='Tuner',gross=1.03,flach=.90,breit=1.05,backe=.04,speichen=10,schlitze='lamellen',auspuff='heck',schwan=False,reifen=1.04),
 'MuscleGT4':dict(basis='Muscle',gross=1.0,flach=.90,breit=1.03,backe=.04,speichen=5,schlitze='gross',auspuff='seite',schwan=False,reifen=1.05),
 'RossoGT4':dict(basis='Rosso',gross=1.0,flach=.98,breit=1.02,backe=.02,speichen=6,schlitze='nase',auspuff='heck',schwan=True,reifen=1.03)}

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"gt3.py"),encoding="utf-8").read())
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"flauschi.py"),encoding="utf-8").read())
CARS={'Flauschi':flauschi,'Isar':isar,'Cinghiale':cinghiale,'Neckar':neckar,'Kea':kea,'P963':p963,'Kometa':kometa,'Halcyon':halcyon,'Raijin':raijin,'Nordwind':nordwind,'Orca':orca,'Lynx':lynx,'Maunz':maunz,'Mieze':mieze,'Formel':formel,'Prototyp':prototyp,'Hyper':hyper,'Porsche992_KI':porsche_ki,
 'Kompakt':lambda:zhab('sigil_07',True), 'Sport':lambda:zhab('saba_v12_95',True), 'KompaktCup':lambda:zhab('asti_stradale_89',True,{'UCB_BOTTOM':'UCB_BOTTOM_Asti'}),
 'Roadster':lambda:zhab('roadster_00'), 'Muscle':lambda:zhab('palomino_special_67'), 'MuscleS':lambda:zhab('duke_69'), 'Limousine':lambda:zhab('kiri_94_racemod'),
 'Coupe':lambda:zhab('jdm_sport_99'), 'Tuner':lambda:zhab('tozzo_98_tuned',drop=('TrimStock',)), 'Mittelmotor':lambda:zhab('nfr_90'),
 'Keil':lambda:zhab('apx_70'), 'Rosso':lambda:zhab('cheetah_84'), 'Klassik':lambda:zhab('maureen_67'), 'Boxer':lambda:zhab('stinger_96'), 'Phoenix':lambda:zhab('phoenix_93'),
 'Rallye':lambda:zhab('thunderbolt_96'), 'Drift':lambda:zhab('tiara_gt_83_tuned'), 'Knirps':lambda:zhab('lasley_67')}
for _n,_k in {**GT3}.items(): CARS[_n]=lambda k=_k:gt(**k)
for _n,_k in {**GT4}.items(): CARS[_n]=lambda k=_k:gt(gt4=True,**k)

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"fremd.py"),encoding="utf-8").read())
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"innen.py"),encoding="utf-8").read())
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"innen_detail.py"),encoding="utf-8").read())
for _n in INNEN: CARS[_n+"_Innen"]=lambda k=_n:innenraum(k)
for _n in FREMD:
    if _n not in INNEN: CARS[_n+"_Innen"]=lambda k=_n:fremd_innen(k)

def shot(path):
    sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.62,.7,1); w.node_tree.nodes['Background'].inputs[1].default_value=.9
    l=link(bpy.data.objects.new('s',bpy.data.lights.new('s','SUN'))); l.data.energy=3.5; l.rotation_euler=(.6,.3,-.6)
    bpy.ops.mesh.primitive_plane_add(size=60)
    cam=link(bpy.data.objects.new('c',bpy.data.cameras.new('c'))); sc.camera=cam; cam.data.lens=62; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=800; sc.render.resolution_y=460
    for t,loc in (('v',tuple(map(float,os.environ.get('SICHT','4.6,-6.4,2.3').split(',')))),('h',(-4.8,6.4,2.6))):
        cam.location=loc; cam.rotation_euler=(Vector((0,0,.45))-cam.location).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f"{path}_{t}.png"; bpy.ops.render.render(write_still=True)

for n,fn in CARS.items():
    if ONLY and n not in ONLY or not ONLY and n.endswith("_Innen"): continue
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()
    ob=fn(); ms=[o for o in bpy.data.objects if o.type=='MESH']; bpy.context.view_layer.update()
    pts=[o.matrix_world@v.co for o in ms for v in o.data.vertices]; d=[max(p[i] for p in pts)-min(p[i] for p in pts) for i in range(3)]
    print('CAR',n,'LxBxH %.2f %.2f %.2f'%(d[1],d[0],d[2]),'Dreiecke',sum(tris(o) for o in ms),'Teile',len(ms))
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/{n}.glb",export_format='GLB',export_yup=True,export_animations=False,export_apply=False,export_vertex_color="ACTIVE" if n.endswith("_Innen") else "MATERIAL",export_active_vertex_color_when_no_material=False,export_image_format='NONE' if n.endswith('_KI') or any(o.get('tex')==False for o in ms) else 'AUTO')
    if os.environ.get('SHOT'): shot(os.environ['SHOT']+'/'+n)
