"""Baut die Automodelle fuer GT Rennen Mobile (Blender 5.x, headless).
blender -b --factory-startup -P build_cars.py -- <Quellen-Ordner> <Ausgabe-Ordner> [id ...]
Quellen: khronos/CarConcept.glb (CC-BY 4.0) und zhab/<name>_-_low_poly_model.glb (Daniel Zhabotinsky, CC-BY 4.0, nicht im Repo, Links in README). Formel und Prototyp entstehen komplett hier.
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
         'Rosa':((.85,.16,.36),0,.45),'Helm':((.85,.65,.05),.1,.25),'Glas':((.05,.07,.09),0,.05)}[n]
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
    body=join(o,'Koerper')
    return [body,steering(0,-.42,.60,.13,True)]+wheels4(.80,.76,-1.6,1.6,.345,.345,.30,.38,rim=.62,spokes=9,dark=True,slick=True,wide=.03)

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
    return [join(o,'Koerper'),steering(.20,-.33,.66,.14,True)]+wheels4(.80,.80,-1.5,1.5,.35,.35,.32,.33,rim=.70,spokes=10,dark=True,slick=True,wide=.026)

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
    is_w=lambda n:any(k in n for k in ('WheelS','WhellS'))
    wh=[ctr(o) for o in ms if is_w(o.name)]; mid=sum(wh,Vector())/len(wh); hl=[ctr(o) for o in ms if 'eadlights' in o.name][0]-mid
    R=Matrix.Rotation(round((math.radians(-90)-math.atan2(hl.y,hl.x))/(math.pi/2))*math.pi/2,4,'Z')      # Scheinwerfer nach vorn (-Y)
    lo=min((W[o]@v.co).z for o in ms if is_w(o.name) for v in o.data.vertices); M=R@Matrix.Translation((-mid.x,-mid.y,-lo)); grp={}
    for o in ms:
        n=o.name; m0=o.data.materials[0].name.split('.')[0]
        if m0.startswith(('Carbadges','Numberplates')) or any(k in n for k in drop): continue      # Embleme und Kennzeichen weglassen
        me=o.data.copy(); T=M@W[o]; me.transform(T)
        if T.determinant()<0: me.flip_normals()
        if 'odymat' in m0 or m0.endswith('_Body'): remat(me,['Lack'])
        if 'Transperent' in m0 and ('Windshield' in n or not any(k in n for k in ('eadl','aill','earl','rakel'))):      # Scheiben nur von aussen getoent, sonst ist es im Cockpit dunkel
            cab=Vector((0,.1,.75)); bm=bmesh.new(); bm.from_mesh(me); bm.normal_update()
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.normal.dot(cab-f.calc_center_median())>0],context='FACES'); bm.to_mesh(me); bm.free()
        c=link(bpy.data.objects.new('n',me)); q=(R@(ctr(o)-mid)); tag=('F' if q.y<0 else 'R')+('L' if q.x>0 else 'R')
        g='WHEEL_'+tag if is_w(n) else 'SUSP_'+tag if 'Caliper' in n else 'STEER_HR' if 'Steering_Wheel' in n or '_SW_' in n else 'Koerper'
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
    print('RAD %s Radius %.3f'%(file,max(z)/2)); r[0]['tex']=tex; return r

def mieze():
    """Eigenes Katzenauto auf Basis des Sigil '07: Ohren, Schnurrhaare, Pfoten, Schwanz."""
    from mathutils.bvhtree import BVHTree
    r=zhab('sigil_07'); body=[o for o in r if o.name.startswith('Koerper')][0]; me=body.data
    lack=[i for i,m in enumerate(me.materials) if m.name.startswith('Lack')]
    bvh=BVHTree.FromPolygons([v.co for v in me.vertices],[p.vertices[:] for p in me.polygons if p.material_index in lack])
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
    P=[body]
    for s in (1,-1):
        P+=paw(Vector((0,-.05,.66)),.20,Vector((-s,0,0)))+paw(Vector((0,.95,.72)),.13,Vector((-s,0,0)),'Rosa')
        # Ohren: Kegel mit Innenflaeche, auf dem Dach
        x=s*.42; y=.05; z=bvh.ray_cast(Vector((x,y,3)),Vector((0,0,-1)))[0].z-.05
        def ear(wd,h,th,dy,m):
            v=[(x-wd,y+dy-th,z),(x+wd,y+dy-th,z),(x+wd,y+dy+th,z),(x-wd,y+dy+th,z),(x+s*.05,y+dy,z+h)]; o=mesh('o',v,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],m)
            b=o.modifiers.new('b','BEVEL'); b.width=.018; b.segments=3; apply(o); return smooth(o,50)
        P+=[ear(.15,.31,.06,0,'Lack'),ear(.095,.22,.05,-.022,'Rosa')]
        # Schnurrhaare an der Front
        for k in (-1,0,1): P.append(tube('h',[(s*.34,-2.02,.52+k*.035),(s*.62,-2.12,.54+k*.07),(s*.98,-2.02,.55+k*.13)],.008,'Schwarz',4))
    P+=paw(Vector((0,-1.52,0)),.24,Vector((0,0,-1)))
    # Schwanz am Heck
    P.append(tube('s',[(0,1.98,.72),(0,2.22,.78),(.05,2.34,1.0),(.16,2.30,1.26),(.10,2.16,1.42),(.0,2.12,1.40)],.038,'Lack',12)); P.append(tube('e',[(.13,2.21,1.37),(.10,2.16,1.42),(.0,2.12,1.40)],.042,'Weiss',12))
    b=join(P,'Koerper'); return [b]+[o for o in bpy.data.objects if o.name.startswith(('WHEEL','SUSP','STEER'))]

CARS={'Mieze':mieze,'Formel':formel,'Prototyp':prototyp,'Hyper':hyper,'Porsche992_KI':porsche_ki,
 'Kompakt':lambda:zhab('sigil_07',True), 'Sport':lambda:zhab('saba_v12_95',True), 'KompaktCup':lambda:zhab('asti_stradale_89',True,{'UCB_BOTTOM':'UCB_BOTTOM_Asti'}),
 'Roadster':lambda:zhab('roadster_00'), 'Muscle':lambda:zhab('palomino_special_67'), 'MuscleS':lambda:zhab('duke_69'), 'Limousine':lambda:zhab('kiri_94_racemod'),
 'Coupe':lambda:zhab('jdm_sport_99'), 'Tuner':lambda:zhab('tozzo_98_tuned',drop=('TrimStock',)), 'Mittelmotor':lambda:zhab('nfr_90')}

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
