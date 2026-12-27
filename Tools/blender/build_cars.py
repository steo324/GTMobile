"""Baut die Automodelle fuer GT Rennen Mobile (Blender 5.x, headless).
blender -b --factory-startup -P build_cars.py -- <Quellen-Ordner> <Ausgabe-Ordner> [id ...]
Quellen: khronos/CarConcept.glb (CC-BY 4.0) und zhab/<name>_-_low_poly_model.glb (Daniel Zhabotinsky, CC-BY 4.0, nicht im Repo, Links in README). Formel, Prototyp und Maunz entstehen komplett hier.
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
         'Licht':((.9,.9,.85),.1,.15),'Ruecklicht':((.5,.0,.01),.1,.2),'Innen':((.035,.035,.04),0,.85),'Sitz':((.10,.10,.11),0,.9),
         'Creme':((.86,.70,.50),0,.5),'Tiger':((.16,.05,.015),0,.5),'Auge':((.22,.62,.10),0,.12),'Pupille':((.006,.006,.006),0,.08),'Nase':((.42,.12,.09),0,.35),'Ohr':((.62,.33,.22),0,.7),'Rosa':((.85,.16,.36),0,.45),'Helm':((.85,.65,.05),.1,.25),'Glas':((.05,.07,.09),0,.05)}[n]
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
    o.append(box('da',(-.40,-.72,.42),(.40,-.42,.60),'Innen',.05)); o+=seat(.20,.18,.14)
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

CARS={'Maunz':maunz,'Mieze':mieze,'Formel':formel,'Prototyp':prototyp,'Hyper':hyper,'Porsche992_KI':porsche_ki,
 'Kompakt':lambda:zhab('sigil_07',True), 'Sport':lambda:zhab('saba_v12_95',True), 'KompaktCup':lambda:zhab('asti_stradale_89',True,{'UCB_BOTTOM':'UCB_BOTTOM_Asti'}),
 'Roadster':lambda:zhab('roadster_00'), 'Muscle':lambda:zhab('palomino_special_67'), 'MuscleS':lambda:zhab('duke_69'), 'Limousine':lambda:zhab('kiri_94_racemod'),
 'Coupe':lambda:zhab('jdm_sport_99'), 'Tuner':lambda:zhab('tozzo_98_tuned',drop=('TrimStock',)), 'Mittelmotor':lambda:zhab('nfr_90'),
 'Keil':lambda:zhab('apx_70'), 'Rosso':lambda:zhab('cheetah_84'), 'Klassik':lambda:zhab('maureen_67'), 'Boxer':lambda:zhab('stinger_96'), 'Phoenix':lambda:zhab('phoenix_93'),
 'Rallye':lambda:zhab('thunderbolt_96'), 'Drift':lambda:zhab('tiara_gt_83_tuned'), 'Knirps':lambda:zhab('lasley_67')}

def shot(path):
    sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.62,.7,1); w.node_tree.nodes['Background'].inputs[1].default_value=.9
    l=link(bpy.data.objects.new('s',bpy.data.lights.new('s','SUN'))); l.data.energy=3.5; l.rotation_euler=(.6,.3,-.6)
    bpy.ops.mesh.primitive_plane_add(size=60)
    cam=link(bpy.data.objects.new('c',bpy.data.cameras.new('c'))); sc.camera=cam; cam.data.lens=62; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=800; sc.render.resolution_y=460
    for t,loc in (('v',(4.6,-6.4,2.3)),('h',(-4.8,6.4,2.6))):
        cam.location=loc; cam.rotation_euler=(Vector((0,0,.45))-cam.location).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f"{path}_{t}.png"; bpy.ops.render.render(write_still=True)

for n,fn in CARS.items():
    if ONLY and n not in ONLY: continue
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()
    ob=fn(); ms=[o for o in bpy.data.objects if o.type=='MESH']; bpy.context.view_layer.update()
    pts=[o.matrix_world@v.co for o in ms for v in o.data.vertices]; d=[max(p[i] for p in pts)-min(p[i] for p in pts) for i in range(3)]
    print('CAR',n,'LxBxH %.2f %.2f %.2f'%(d[1],d[0],d[2]),'Dreiecke',sum(tris(o) for o in ms),'Teile',len(ms))
    bpy.ops.export_scene.gltf(filepath=f"{OUT}/{n}.glb",export_format='GLB',export_yup=True,export_animations=False,export_apply=False,export_image_format='NONE' if n.endswith('_KI') or any(o.get('tex')==False for o in ms) else 'AUTO')
    if os.environ.get('SHOT'): shot(os.environ['SHOT']+'/'+n)
