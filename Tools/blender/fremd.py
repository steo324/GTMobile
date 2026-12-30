# ======================= Fertige Modelle anderer Autoren (0.36) =======================
# Wird von build_cars.py eingebunden. Quellen: <SRC>/<ordner>/*.glb (nicht im Repo, Links und Lizenzen in der README).
# Regeln je Auto ordnen Teile nach Namen zu. Aussenhaut -> Spiel-Lack; alles andere bekommt schlichte Farben, die aus der
# Originaltextur gelesen werden. Logos, Schriftzuege und Startnummern des Originals entfallen dadurch vollstaendig.
# Art: '[Gruppe:]Ziel'. Gruppen: W Rad, S Achsschenkel, H Lenkrad, I Innenraum, T.<Teil> abreissbar, sonst Koerper.
# Ziel: ein Materialname, 'farbe' (aus der Textur), 'lackf' (bunt/hell = Lack, dunkel = Farbe), 'weg'.
import numpy as np, re, glob
FM={'Grau':((.15,.15,.16),.1,.55),'Rot':((.42,.02,.02),0,.42),'Blau':((.02,.07,.36),0,.42),'Gelb':((.72,.44,.03),0,.45),'Gruen':((.03,.27,.06),0,.45),'Orange':((.75,.19,.02),0,.42),
    'CockpitGrau':((.15,.15,.16),.1,.6),'CockpitHell':((.50,.50,.50),.1,.5),'CockpitRot':((.42,.02,.02),0,.5),'CockpitBlau':((.02,.08,.36),0,.5),'CockpitGelb':((.70,.42,.03),0,.5),'CockpitGruen':((.03,.27,.06),0,.5)}
_matf=mat
def mat(n):
    if n in MATS or n not in FM: return _matf(n)
    f,me,ra=FM[n]; m=bpy.data.materials.new(n); m.use_nodes=True; p=m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value=(*f,1); p.inputs['Metallic'].default_value=me; p.inputs['Roughness'].default_value=ra
    m.use_backface_culling=True; m.diffuse_color=(*f,1); MATS[n]=m; return m
AUSSEN={'Schwarz':(.02,.02,.022),'Kante':(.055,.055,.06),'Grau':(.17,.17,.18),'Weiss':(.7,.7,.7),'Rot':(.42,.02,.02),'Blau':(.02,.07,.36),'Gelb':(.72,.44,.03),'Gruen':(.03,.27,.06),'Orange':(.75,.19,.02)}
DRIN={'Cockpit':(.035,.035,.04),'CockpitGrau':(.15,.15,.16),'CockpitHell':(.5,.5,.5),'CockpitRot':(.42,.02,.02),'CockpitBlau':(.02,.08,.36),'CockpitGelb':(.7,.42,.03),'CockpitGruen':(.03,.27,.06)}
_bild={}
def bildfarbe(m):
    "Grundfarbe eines Materials: (Faktor, Bild 256x256 linear oder None)"
    if m is None: return (np.array([.3,.3,.3]),None)
    if m.name in _bild: return _bild[m.name]
    p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.node_tree else None; f=np.array([1.,1.,1.]); im=None
    if p is None: p=next((n for n in m.node_tree.nodes if n.type=='EMISSION'),None) if m.node_tree else None
    if p is not None:
        s=p.inputs.get('Base Color') or p.inputs.get('Color')
        if s.is_linked:
            stap=[s.links[0].from_node]; seen=set()
            while stap:
                n=stap.pop()
                if n in seen: continue
                seen.add(n)
                if n.type=='TEX_IMAGE' and n.image and im is None: im=n.image
                if n.type=='MIX':
                    for q in n.inputs:
                        if q.name in('A','B') and not q.is_linked and q.type=='RGBA': f=np.array(q.default_value[:3])
                stap+=[l.from_node for q in n.inputs for l in q.links]
        else: f=np.array(s.default_value[:3])
    a=None
    if im is not None and im.size[0]>0:
        im=im.copy(); im.scale(256,256); a=np.empty(256*256*4,dtype=np.float32); im.pixels.foreach_get(a); a=a.reshape(256,256,4)[:,:,:3]; a=np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4); bpy.data.images.remove(im)
    _bild[m.name]=(f,a); return _bild[m.name]
def naechste(c,pal):
    n=list(pal); P=np.array([pal[k] for k in n])**(1/2.2); q=np.clip(c,0,1)**(1/2.2); return np.array(n,dtype=object)[np.argmin(((q[:,None,:]-P[None])**2).sum(2),1)]
def verschweisst(T,eps=.0004):
    "Dreiecke (n,3,3) -> Ecken, Indizes"
    p=T.reshape(-1,3); k=np.round(p/eps).astype(np.int64); _,a,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); f=inv.reshape(-1,3); return p[a],f
def inseln(f,n):
    "Nummer des zusammenhaengenden Stuecks je Dreieck"
    l=np.arange(n)
    while True:
        m=l[f].min(1); a=l.copy(); np.minimum.at(a,f.ravel(),np.repeat(m,3)); a=a[a]
        if (a==l).all(): return l[f[:,0]]
        l=a
def flaechen(T): c=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); l=np.linalg.norm(c,axis=1); return l/2,c/np.maximum(l,1e-12)[:,None]
def glaetten(T,lab,klein=.02,runden=5):
    "Farbzuordnung beruhigen: Schriftzuege und Nummern verschwinden, nur grosse Flaechen bleiben"
    v,f=verschweisst(T); A,_=flaechen(T); namen=sorted(set(lab)); L=np.array([namen.index(x) for x in lab]); isl=inseln(f,len(v))
    if len(namen)<2: return lab
    # kleine Stuecke einfarbig
    u,inv=np.unique(isl,return_inverse=True); W=np.zeros((len(u),len(namen))); np.add.at(W,(inv,L),A); ges=W.sum(1); best=W.argmax(1); m=ges[inv]<.25; L[m]=best[inv][m]
    e=np.sort(np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),1); t=np.tile(np.arange(len(f)),3); o=np.lexsort((e[:,1],e[:,0])); e=e[o]; t=t[o]; g=(e[1:]==e[:-1]).all(1); a,b=t[:-1][g],t[1:][g]
    for _ in range(runden):
        W=np.zeros((len(f),len(namen))); W[np.arange(len(f)),L]=A*1.2; np.add.at(W,(a,L[b]),A[b]); np.add.at(W,(b,L[a]),A[a]); L=W.argmax(1)
    for _ in range(4):          # kleine Farbflecken in der Umgebung aufgehen lassen
        l=np.arange(len(f)); s=L[a]==L[b]; x,y=a[s],b[s]
        while True:
            q=l.copy(); np.minimum.at(q,x,l[y]); np.minimum.at(q,y,l[x]); q=q[q]
            if (q==l).all(): break
            l=q
        u,inv=np.unique(l,return_inverse=True); ar=np.zeros(len(u)); np.add.at(ar,inv,A); W=np.zeros((len(u),len(namen))); s=~s; np.add.at(W,(inv[a[s]],L[b[s]]),1); np.add.at(W,(inv[b[s]],L[a[s]]),1); weg=(ar<klein)&(W.sum(1)>0)
        if not weg.any(): break
        neu=W.argmax(1); m=weg[inv]; L[m]=neu[inv][m]
    return np.array(namen,dtype=object)[L]
def richten(T,B,proben=14):
    "Verkehrte Stuecke umdrehen: die Seite mit mehr freiem Raum ist aussen"
    v,f=verschweisst(T); isl=inseln(f,len(v)); A,N=flaechen(T); C=T.mean(1); u,inv=np.unique(isl,return_inverse=True); o=np.argsort(inv,kind='stable'); gr=np.split(o,np.cumsum(np.bincount(inv))[:-1]); n=0; rng=np.random.default_rng(3)
    R=[Vector((math.sin(i*2.4)*math.sqrt(1-((i+.5)/6)**2),math.cos(i*2.4)*math.sqrt(1-((i+.5)/6)**2),(i+.5)/6)) for i in range(6)]
    for g in gr:
        w=A[g]; s=w.sum()
        if s<=1e-9: continue
        k=rng.choice(g,min(proben,len(g)),p=w/s); vo=hi=0
        for i in k:
            nn=Vector(N[i]); q=Vector((0,0,1)).rotation_difference(nn); c=Vector(C[i])
            for d in R:
                e=q@d; h=B.ray_cast(c+nn*.002,e,3.); vo+=3 if h[0] is None else h[3]; h=B.ray_cast(c-nn*.002,-e,3.); hi+=3 if h[0] is None else h[3]
        if hi>vo*1.25+.05*len(k): T[g]=T[g][:,::-1]; n+=1
    return n,len(gr)
def lampen(G,F):
    "Stock Cars tragen nur Aufkleber statt Lampen: Lampenflaechen aus der Haut schneiden. F['lampen']=((x,z,hw,hh) vorn, (x,z,hw,hh) hinten)"
    for vorn,feld in zip((True,False),F['lampen']):
        if feld is None: continue
        x,z,hw,hh=feld; ziel=[]
        for k in [k for k in G if k[0]=='Koerper' and k[2] in('lack','farbe') and k[1] not in('Licht','Ruecklicht')]:
            T=G[k]; A,N=flaechen(T); lo,hi=T.min(1),T.max(1); s=((lo[:,1]<-.33*F['lang']) & (N[:,1]<-.2) if vorn else (hi[:,1]>.33*F['lang']) & (N[:,1]>.2))&(hi[:,2]>z-hh)&(lo[:,2]<z+hh)&(np.maximum(np.abs(lo[:,0]),np.abs(hi[:,0]))>x-hw)
            if not s.any(): continue
            v,f=verschweisst(T[s]); b=bmesh.new(); q=[b.verts.new(p) for p in v.tolist()]
            for a in f.tolist():
                if len(set(a))==3:
                    try: b.faces.new([q[i] for i in a])
                    except ValueError: pass
            for p,n in(((x-hw,0,0),(1,0,0)),((x+hw,0,0),(1,0,0)),((hw-x,0,0),(1,0,0)),((-x-hw,0,0),(1,0,0)),((0,0,z-hh),(0,0,1)),((0,0,z+hh),(0,0,1))): bmesh.ops.bisect_plane(b,geom=b.verts[:]+b.edges[:]+b.faces[:],plane_co=p,plane_no=n,dist=.0005)
            bmesh.ops.triangulate(b,faces=b.faces[:]); neu=np.array([[tuple(w.co) for w in p.verts] for p in b.faces]); b.free(); m=neu.mean(1); d=(np.abs(np.abs(m[:,0])-x)<hw)&(np.abs(m[:,2]-z)<hh)
            G[k]=np.concatenate([T[~s],neu[~d]]); ziel.append(neu[d])
        if ziel: ziel=np.concatenate(ziel); ziel[:,:,1]+=-.003 if vorn else .003; n=('Koerper','Licht' if vorn else 'Ruecklicht','farbe'); G[n]=np.concatenate([G[n],ziel]) if n in G else ziel
def netz(name,T,m,ziel,winkel=40,klein=0.,eps=.0004):
    "Dreiecke -> Objekt mit hoechstens ziel Dreiecken"
    v,f=verschweisst(T,eps); ok=(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2]); f=f[ok]
    if klein>0 and len(f):
        isl=inseln(f,len(v)); u,inv=np.unique(isl,return_inverse=True); lo=np.full((len(u),3),9e9); hi=-lo; p=v[f]; np.minimum.at(lo,inv,p.min(1)); np.maximum.at(hi,inv,p.max(1)); f=f[(np.linalg.norm(hi-lo,axis=1)>klein)[inv]]
    if len(f)<1: return None
    u,inv=np.unique(f,return_inverse=True); v=v[u]; f=inv.reshape(-1,3)
    me=bpy.data.meshes.new(name); me.from_pydata(v.tolist(),[],f.tolist()); me.validate(); me.materials.append(mat(m)); me.uv_layers.new(name='UVMap'); me.uv_layers[0].data.foreach_set('uv',[0.]*(2*len(me.loops))); o=link(bpy.data.objects.new(name,me))
    if len(f)>ziel: decimate(o,ziel/len(f))
    if len(o.data.polygons)<1: bpy.data.objects.remove(o); return None
    return smooth(o,winkel)

# Budget je Bereich: (Lack, uebrige Karosserie, Innenraum, Glas, Reifen, Felge, Rest am Rad, Lenkrad)
BUDGET=dict(lack=10000,farbe=7000,innen=7000,glas=700,Reifen=640,Felge=900,rad=260,H=900)
RR={}
def roh(id):
    "Quelle laden und zuordnen -> {(Gruppe,Material): Dreiecke}, dazu Innenraum mit Farbe und Herkunft"
    F=FREMD[id]; bpy.ops.import_scene.gltf(filepath=sorted(glob.glob(f"{SRC}/{F['q']}/*.glb"))[0]); bpy.context.view_layer.update(); R=[(re.compile(a),b) for a,b in F['regeln']]; M=np.array(Matrix.Rotation(math.radians(F.get('dreh',0)),4,'Z')); teil=[]
    for o in [q for q in bpy.data.objects if q.type=='MESH']:
        me=o.data; me.calc_loop_triangles(); n=len(me.loop_triangles)
        if n==0: continue
        e=[]; q=o
        while q: e.append(q.name); q=q.parent
        W=M@np.array(o.matrix_world); co=np.empty(len(me.vertices)*3,dtype=np.float64); me.vertices.foreach_get('co',co); co=co.reshape(-1,3)@W[:3,:3].T+W[:3,3]
        ix=np.empty(n*3,dtype=np.int32); me.loop_triangles.foreach_get('vertices',ix); lo=np.empty(n*3,dtype=np.int32); me.loop_triangles.foreach_get('loops',lo); mi=np.empty(n,dtype=np.int32); me.loop_triangles.foreach_get('material_index',mi); T=co[ix.reshape(-1,3)]
        if np.linalg.det(W[:3,:3])<0: T=T[:,::-1]
        uv=None
        if me.uv_layers: a=np.empty(len(me.loops)*2,dtype=np.float32); me.uv_layers[0].uv.foreach_get('vector',a); uv=a.reshape(-1,2)[lo].reshape(-1,3,2).mean(1)
        for k in np.unique(mi):
            m=me.materials[k] if k<len(me.materials) else None; key=f"{o.name}|{m.name if m else ''}|{'<'.join(e[1:])}"; ziel=next((b for a,b in R if a.search(key)),F.get('sonst','farbe'))
            if ziel=='weg': continue
            s=mi==k; f,bild=bildfarbe(m); c=np.repeat(f[None],s.sum(),0)
            if bild is not None and uv is not None: w=np.nan_to_num(uv[s])%1; c=c*bild[np.minimum((w[:,1]*256).astype(int),255),np.minimum((w[:,0]*256).astype(int),255)]
            teil.append([key,ziel,T[s],c])
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    if F.get('vor'): teil=F['vor'](teil)
    # Massstab: Laenge ueber alles, Radmitte = Nullpunkt, Boden z = 0
    al=np.concatenate([t[2].reshape(-1,3) for t in teil]); lo,hi=al.min(0),al.max(0); s=F['lang']/(hi[1]-lo[1]); r=np.concatenate([t[2] for t in teil if t[1] in('W:Reifen','W:rad')])
    c=r.mean(1); xm=(r[:,:,0].min()+r[:,:,0].max())/2; ym=(c[:,1].min()+c[:,1].max())/2; ecke=[r[((c[:,0]>xm)==l)&((c[:,1]<ym)==v)].reshape(-1,3) for v in(True,False) for l in(True,False)]; mitte=[(e.min(0)+e.max(0))/2 for e in ecke]
    nul=np.array([np.mean([m[0] for m in mitte]),np.mean([m[1] for m in mitte]),r[:,:,2].min()])
    for t in teil: t[2]=(t[2]-nul)*s
    RR[id]=[((mitte[i][1]-nul[1])*s,(ecke[i][:,2].max()-ecke[i][:,2].min())*s/2) for i in(0,2)]
    if 'kabine' in F or 'scheibe' in F:
        neu=[]; lo_,hi_=F.get('kabine',((9,9,9),(9,9,9))); sx=F.get('scheibe')
        for key,z,T,c in teil:
            if z=='Glas' or z[:2] in('W:','S:'): neu.append([key,z,T,c]); continue
            m=T.mean(1); a=((m>np.array(lo_))&(m<np.array(hi_))).all(1); b=np.zeros(len(T),bool)
            if sx and not re.search(F.get('nicht','$^'),key): d=m-np.array(sx[:3]); w=math.radians(sx[4]); b=(np.abs(d[:,1]*math.cos(w)+d[:,2]*math.sin(w))<sx[5])&(np.hypot(d[:,0],d[:,2]*math.cos(w)-d[:,1]*math.sin(w))<sx[3])
            for s_,y in((b,'H:'),(a&~b,z if z[:2] in('I:','H:') else 'I:'),(~a&~b,z)):
                if s_.any(): neu.append([key,y,T[s_],c[s_]])
        teil=neu
    if 'marke' in F:      # kein Lenkrad im Modell: schlichter Ring als Platzhalter
        x,y,z,R,n=F['marke']; o=ring(R,.012,'Cockpit',n=24,k=6); M_=Matrix.Translation((x,y,z))@Matrix.Rotation(math.radians(n),4,'X'); o.data.calc_loop_triangles(); T=np.array([[tuple(M_@o.matrix_world@o.data.vertices[i].co) for i in q.vertices] for q in o.data.loop_triangles]); bpy.data.objects.remove(o); teil.append(['marke','H:',T,np.full((len(T),3),.03)])
    print('FREMD',id,'Faktor %.4f'%s,'Reifen r',' '.join('%.3f'%((e.max(0)-e.min(0))[2]*s/2) for e in ecke),'Radstand %.2f Spur %.2f'%((mitte[2][1]-mitte[0][1])*s,(mitte[0][0]-mitte[1][0])*s)); return teil
def fremd(id):
    F=FREMD[id]; teil=roh(id); G={}; B=BVHTree.FromPolygons([tuple(p) for t in teil for p in t[2].reshape(-1,3)],[(i*3,i*3+1,i*3+2) for i in range(sum(len(t[2]) for t in teil))]); bud=dict(BUDGET,**F.get('budget',{})); dreh=0; ins=0
    for key,ziel,T,c in teil:
        g,z=ziel.split(':') if ':' in ziel else ('',ziel)
        if g in('I','H') and z=='': z='innen'
        if z!='Glas' and g!='W' and F.get('richten',True): n,k=richten(T,B); dreh+=n; ins+=k
        if z=='farbe': lab=naechste(c,AUSSEN); lab=glaetten(T,lab)
        elif z=='innen': lab=glaetten(T,naechste(c,DRIN),.01,2)
        elif z=='lackf':
            h=c.max(1); sa=(h-c.min(1))/np.maximum(h,1e-6); hell=(h>.16)|((sa>.45)&(h>.045)); lab=np.where(hell,'Lack',naechste(np.minimum(c,.05),AUSSEN)); lab=glaetten(T,lab.astype(object),F.get('fleck',.05))
        elif z=='lackn':     # Lack, nur dunkle Oeffnungen an Bug und Heck bleiben schwarz
            m=T.mean(1); lab=np.where((c.max(1)<.05)&(np.abs(m[:,1])>F['lang']*.40)&(m[:,2]<.75),'Schwarz','Lack'); lab=glaetten(T,lab.astype(object),.06,3)
        elif z=='rad':       # Reifen und Felge in einem Netz: nach Abstand von der Radmitte trennen
            m=T.mean(1); q=np.where(m[:,1]<0,0,1); R0=np.array([RR[id][i][1] for i in(0,1)]); mm=np.array([RR[id][i][0] for i in(0,1)])
            lab=np.where(np.hypot(m[:,1]-mm[q],m[:,2]-R0[q])>R0[q]*F.get('felge',.66),'Reifen',F.get('felgenfarbe','Felge')).astype(object)
        else: lab=np.array([z]*len(T),dtype=object)
        if g=='W':              # Antriebswellen, die mit im Radnetz stecken, gehoeren zur Aufhaengung (sonst findet Unity das Rad nicht)
            r_=max(abs(T[:,:,0]).max(),.1); w_=np.abs(T[:,:,0]).min(1)<r_-.52
            if w_.any(): S_=T[w_]; T=T[~w_]; lab=lab[~w_]; G.setdefault(('Koerper','Kante','farbe'),[]).append(S_)
            if not len(T): continue
        if g in('W','S'): m=T.mean(1); tag=np.where(m[:,1]<0,'F','R').astype(object)+np.where(m[:,0]>0,'L','R').astype(object); gg=('WHEEL_' if g=='W' else 'SUSP_')+tag
        else: gg=np.array(['STEER_HR' if g=='H' else 'TEIL_'+g[2:] if g.startswith('T.') else 'Koerper']*len(T),dtype=object)
        if g.startswith('T.') and g.endswith('*'): gg=np.where(T.mean(1)[:,0]>0,gg[0][:-1]+'L',gg[0][:-1]+'R').astype(object)
        ber='H' if g=='H' else 'innen' if g=='I' else 'glas' if z=='Glas' else 'rad' if g in('W','S') else ''
        for a in set(gg):
            for b in set(lab):
                s=(gg==a)&(lab==b)
                if s.any(): G.setdefault((a,b,ber or('lack' if b=='Lack' else 'farbe')),[]).append(T[s])
    print('  gewendet %d von %d Stuecken'%(dreh,ins)); G={k:np.concatenate(v) for k,v in G.items()}
    if not F.get('offen'):      # Antennen und Messfuehler ueber dem Dach
        dach=max(v[np.abs(v.mean(1)[:,1])<1.2][:,:,2].max() for k,v in G.items() if k[0]=='Koerper' and k[1]=='Lack')
        for k in [k for k in G if k[0]=='Koerper' and k[1]!='Lack']:
            v,f=verschweisst(G[k]); isl=inseln(f,len(v)); hoch=np.full(len(v),-9.); np.maximum.at(hoch,isl,G[k][:,:,2].max(1)); G[k]=G[k][hoch[isl]<dach+.02]
            if not len(G[k]): del G[k]
    if F.get('wappen'):          # kleine Embleme in der Wagenmitte an Bug und Heck
        for k in [k for k in G if k[0]=='Koerper' and k[1]!='Lack' and k[2]=='farbe']:
            v,f=verschweisst(G[k]); isl=inseln(f,len(v)); lo=np.full((len(v),3),9.); hi=-lo; np.minimum.at(lo,isl,G[k].min(1)); np.maximum.at(hi,isl,G[k].max(1)); w=((np.abs(lo+hi)[:,0]<.10)&((hi-lo).max(1)<.24)&(np.abs(lo+hi)[:,1]>2*1.0))|((lo[:,1]>1.75)&(np.abs(lo+hi)[:,0]<1.0)&(np.abs(lo+hi)[:,0]>.36)&((hi-lo).max(1)<.34)&(lo[:,2]>.5)); G[k]=G[k][~w[isl]]
            if not len(G[k]): del G[k]
    if 'lampen' in F: lampen(G,F)
    if 'futter' in F:           # Dachhimmel: Aussenhaut der Kabine noch einmal von innen, die Scheiben bleiben frei
        T=G[('Koerper','Lack','lack')]; m=T.mean(1); T=T[((m>np.array(F['futter'][0]))&(m<np.array(F['futter'][1]))).all(1)]; _,N=flaechen(T); T=T[N[:,2]>-.2]; _,N=flaechen(T); n=('Koerper','Kante','farbe'); H_=(T-N[:,None,:]*.014)[:,::-1]; G[n]=np.concatenate([G[n],H_]) if n in G else H_
    if F.get('rim'):
        for k in [k for k in G if k[1]=='Felge' and k[2]=='rad']: G[(k[0],F['rim'],k[2])]=G.pop(k)
    # seltene Farben in die naechstliegende aufnehmen: weniger Zeichenaufrufe
    for ber,pal,mind in(('farbe',AUSSEN,.012),('innen',DRIN,.012)):
        ges=sum(flaechen(v)[0].sum() for k,v in G.items() if k[2]==ber); fl={}
        for k,v in G.items():
            if k[2]==ber and k[1] in pal: fl[k[1]]=fl.get(k[1],0)+flaechen(v)[0].sum()
        gut={k:pal[k] for k,a in fl.items() if a>=ges*mind}
        if gut:
            for k in [k for k in G if k[2]==ber and k[1] in fl and k[1] not in gut]: n=(k[0],naechste(np.array([pal[k[1]]]),gut)[0],ber); G[n]=np.concatenate([G[n],G[k]]) if n in G else G[k]; del G[k]
    summe={}
    for (a,b,ber),v in G.items(): summe[ber]=summe.get(ber,0)+len(v)
    aus={}
    for (a,b,ber),v in sorted(G.items()):
        if ber=='rad' and b in('Reifen','Felge','FelgeDunkel') and a.startswith('W'): z=bud['Reifen' if b=='Reifen' else 'Felge']
        elif ber=='rad': z=bud['rad']
        elif b in('Licht','Ruecklicht'): z=600
        else: z=max(24,bud[ber]*len(v)/summe[ber]) if summe[ber]>bud[ber] else 1e9
        o=netz('q',v,b,z,42 if b!='Lack' else F.get('kante',38),.03 if ber in('farbe','innen') else 0)
        if o: aus.setdefault(a,[]).append(o)
    P={}
    for k in('Licht','Ruecklicht'):
        t=[v for (a,b,_),v in G.items() if b==k]
        if t:
            t=np.concatenate(t); m=t.mean(1); t=t[(m[:,0]>.004)&((m[:,1]<-1) if k=='Licht' else (m[:,1]>1))].reshape(-1,3)
            if len(t): lo,hi=t.min(0),t.max(0); P[k]=((lo+hi)/2,(hi-lo)/2)
    if P: print('  LAMPEN',id,' '.join('%s %.3ff, %.3ff, %.3ff, %.3ff, %.3ff'%(k,p[0][0],p[0][2],-p[0][1],p[1][0],p[1][2]) for k,p in P.items()))
    print('  ',id,{k:sum(tris(o) for o in v) for k,v in aus.items()},'Material',sorted({b for _,b,_ in G})); return [join(v,k) for k,v in aus.items()]

# ---------------- Innenraum in voller Guete fuer das Auto des Spielers ----------------
STOFF=(('Alcantara|Fabric|Seat|Pad|Foam|Chair|seat|Pilow','Alcantara'),('Carbon|CARBON|carbon','Carbon'),('Belt|Nylon|Net|net','Gurt'),('Steel|Alumin|Chrome|Titan|Metal|Buckle|Copper|metal|chrome|Anodiz','Metall'),('Cage|cage|Paint|Extinguisher|tubes','Glanz'),('Leather|Boot','Leder'))
def fremd_innen(id):
    F=FREMD[id]; teil=roh(id); al=[t for t in teil]; anz=F.get('anz',('tafel',)); farben={k:v for k,v in IF.items() if k not in('rosa','holz','eis','tan','creme','braun')}; G={}; H=[]
    st=np.concatenate([t[2] for t in teil if t[1].startswith('H')]).reshape(-1,3) if any(t[1].startswith('H') for t in teil) else None
    if st is not None: lo,hi=st.min(0),st.max(0); C=Vector((lo+hi)/2); R=(hi[0]-lo[0])/2; ob,un=st[st[:,2].argmax()],st[st[:,2].argmin()]; _,_,q_=np.linalg.svd(st[::max(1,len(st)//4000)]-st.mean(0),full_matrices=False); q_=q_[2]*np.sign(q_[2][1]+1e-9); neig=min(max(math.atan2(q_[2],q_[1]),math.radians(3)),math.radians(38))
    else: C=Vector(F['lenk']); R=.15; neig=math.radians(18)
    if 'neig' in F: neig=math.radians(F['neig'])
    BV=BVHTree.FromPolygons([tuple(p) for t in teil for p in t[2].reshape(-1,3)],[(i*3,i*3+1,i*3+2) for i in range(sum(len(t[2]) for t in teil))]); ML=Matrix.Translation(C)@Matrix.Rotation(neig,4,'X'); o=[]; knoten=[]
    aus=re.compile(F.get('innen_weg','$^'));
    for key,ziel,T,c in teil:
        if ziel[0] not in 'IH' or ziel[1:2]!=':' or aus.search(key): continue
        if ziel[0]=='I': m=T.mean(1); s=(m[:,1]>C.y-1.15)&(m[:,1]<C.y+1.9)&(np.abs(m[:,0])<.95)&~((m[:,1]>C.y+.30)&(m[:,1]<C.y+1.1)&(np.abs(m[:,0]-C.x)<.33)&(m[:,2]>C.z-.38)&(m[:,2]<C.z+.42)); T,c=T[s],c[s]
        if not len(T): continue
        T=T.copy(); richten(T,BV); tex=next((b for a,b in STOFF if re.search(a,key.split('<')[0])),F.get('stoff','Kunststoff')); n=naechste(c,farben); lab=glaetten(T,n,.004,2)
        if tex=='Metall': lab=np.where(np.isin(lab,['hell','weiss','grau']),'alu',np.where(np.isin(lab,['schwarz','anthrazit']),'dunkel',lab)).astype(object)
        for f in set(lab): G.setdefault((ziel[0],f'I_{tex}_{f}'),[]).append(T[lab==f])
    G={k:np.concatenate(v) for k,v in G.items()}; Z=F.get('box')
    if Z:       # Platz fuer die neue Anzeige
        for k in [k for k in G if k[0]=='I']: m=G[k].mean(1); G[k]=G[k][~((m>np.array(Z[0]))&(m<np.array(Z[1]))).all(1)]
    for g,ziel,mx in(('I',F.get('fein',52000),13),('H',9000,6)):
        ks=sorted([k for k in G if k[0]==g and len(G[k])],key=lambda k:-flaechen(G[k])[0].sum())
        for k in ks[mx:]:
            q=min(ks[:mx],key=lambda j:sum((a-b)**2 for a,b in zip(IF[j[1].split('_')[2]],IF[k[1].split('_')[2]]))+(0 if j[1].split('_')[1]==k[1].split('_')[1] else .02)); G[q]=np.concatenate([G[q],G.pop(k)])
        ks=ks[:mx]; s=sum(len(G[k]) for k in ks)
        for k in ks:
            q=netz('i',G[k],k[1],max(30,ziel*len(G[k])/s) if s>ziel else 1e9,38,.012 if g=='I' else .003)
            if q: (o if g=='I' else H).append(q)
    art=anz[0]
    if st is None: lr,disp=lenkrad('renn',R,F.get('akzent','rot')); L=join(lr,'LENK')
    else: L=join(H,'LENK'); L.data.transform(ML.inverted())
    L.matrix_world=ML; knoten.append(L)
    if art=='lenk':       # Display auf dem Lenkrad: (Breite, Hoehe, dx, dz, vor der Mitte)
        w,h,dx,dz=anz[1:]; v_=np.array([q.co for q in L.data.vertices]); s_=(np.abs(v_[:,0]-dx)<w*.5)&(np.abs(v_[:,2]-dz)<h*.5); dy=(v_[s_][:,1].max() if s_.any() else v_[:,1].max())+.0015; d=flaeche('DISPLAY_LENK',w,h,'A_DISPLAY'); d.data.transform(Matrix.Translation((dx,dy,dz))); d.parent=L; knoten.append(d)
    elif art=='tafel':    # Display am Armaturenbrett: ((x,y,z), Breite, Hoehe, Neigung)
        p,w,h,n=anz[1:] if len(anz)>1 else ((C.x,C.y-.14,C.z+R*.42),.17,.085,14); g=[loft('tr',[(-.05,w/2+.006,-h/2-.006,h/2+.008),(-.004,w/2+.011,-h/2-.011,h/2+.013),(.004,w/2+.009,-h/2-.009,h/2+.011)],'I_Carbon_anthrazit',7,n=40,k=2),box('dr',(-w/2-.002,.0,-h/2-.002),(w/2+.002,.0055,h/2+.002),'I_Kunststoff_schwarz',.002)]
        M=Matrix.Translation(p)@Matrix.Rotation(math.radians(n),4,'X'); setz(g,M); o+=g; f=flaeche('DISPLAY_TAFEL',w-.006,h-.006,'A_DISPLAY'); f.matrix_world=M@Matrix.Translation((0,.0062,0)); knoten.append(f)
    elif art=='rund':     # echte Zeigerinstrumente: Liste (Name, Radius, (x,y,z)), Neigung
        BI=BVHTree.FromPolygons([tuple(p) for k,v in G.items() if k[0]=='I' for p in v.reshape(-1,3)],[(i*3,i*3+1,i*3+2) for i in range(sum(len(v) for k,v in G.items() if k[0]=='I'))]); auge=C+Vector((0,.5,.21))
        for nm,r,p in anz[1]:
            if len(p)==2:     # Lage durch das Lenkrad hindurch auf die Tafel gepeilt
                d_=(C+Vector((p[0],0,p[1]))-auge).normalized(); h_=BI.ray_cast(auge,d_,1.2); p=h_[0]-d_*.02 if h_[0] is not None and h_[3]>.5 else auge+d_*.75; print('  RUND',nm,tuple(round(q,3) for q in p))
            a,b_=instrument(nm,r,0,0); M=Matrix.Translation(p)@Matrix.Rotation(math.radians(anz[2]),4,'X'); setz(a,M); o+=a
            for q in b_: q.matrix_world=M@Matrix.Translation(q.location); knoten.append(q)
    k=join([q for q in o if q],'INNEN'); bpy.context.view_layer.update(); ks=[t for t in teil if ziel_aussen(t[1])]; kp=[Vector(p) for t in ks for p in t[2].reshape(-1,3)]; kf=[(i*3,i*3+1,i*3+2) for i in range(len(kp)//3)]
    backen(k,[(kp,kf)],20); backen(L,[(kp,kf)],20); print('INNEN',id,'Neigung %.0f R %.3f Mitte %.3f %.3f %.3f'%(math.degrees(neig),R,*C),'Dreiecke',tris(k),tris(L),'Ecken',len(k.data.vertices)); return [k]+knoten
def ziel_aussen(z): return not z.startswith(('I:','H:','W:','S:')) and z!='Glas'

# ---------------- Regeln ----------------
RAD=[(r'^[^|]*\|[^|]*\|(Tire|Wheel.*(Tyre|Tire))','W:Reifen'),(r'\|(Wheel[^<]*(Disc|DISC))','W:Bremse'),(r'\|Wheel[^<]*Caliper','S:Zange'),(r'\|Wheel[^<]*ValveStem','weg'),(r'\|Wheel[^<]*(Hub|Nut|Lugnut)','W:Bremse'),(r'\|Wheel','W:Felge')]
TODD=RAD+[(r'SteeringWheel|Steering-?Wheel','H:'),(r'\|(Interior|Inside|Cockpit)','I:'),(r'HoodPin|Hoodpin|AirJack|SpoilerScrew|SplitterCable|WiperBlade|Banner|Badge|Screw|Antenna','weg'),
    (r'\|Glass[^<]*(HeadLight|Headlight|Projector|LED|LightCovers|Chrome_)[^<]*(Cover|Glass)','weg'),(r'\|Glass[^<]*(Projector|LED|HeadLightChrome|HeadLightCase|HeadLight_)','Licht'),(r'\|Glass[^<]*(TailLight|RedReflecter|LightRear)','Ruecklicht'),(r'Body-LightRear','Ruecklicht'),(r'Body-LightFront','Licht'),
    (r'\|Glass[^<]*(Black|Frame|Surround|Brace|Rubber|Plastic|Cowl|Grill|Wiper|Chrome)','Schwarz'),(r'\|Glass[^<]*(Wind|Rear|Side|Spoiler)','Glas'),(r'\|Glass[^<]*Roof','Schwarz'),(r'\|Glass','weg'),
    (r'\|Body.(Wing|Spoiler|Endplate|WingMount|WingSupport|WingGoose)','T.Fluegel:Lack'),(r'\|Body-Mirror','T.Spiegel*:Lack'),(r'\|Body-(Body|HeadLightCovers|RearBumper|FuelCover|DivePlanes)','Lack'),(r'\|Body','farbe'),(r'\|Chassis','farbe')]
def neon_reifen(teil):
    "Reifen stecken hier in den Karosserienetzen: alles rund um die Radachsen herausloesen"
    aus=[]
    for key,z,T,c in teil:
        if z.startswith('W:'): aus.append([key,z,T,c]); continue
        m=T.mean(1); r=np.minimum(np.hypot(m[:,1]-3.65,m[:,2]-.68),np.hypot(m[:,1]+3.69,m[:,2]-.68)); s=(r<.73)&(np.abs(m[:,0])>1.30)
        if s.any(): aus.append([key,'W:Reifen',T[s],c[s]])
        if (~s).any(): aus.append([key,z,T[~s],c[~s]])
    return aus
FREMD={
 # Stock Cars
 'Bison':dict(q='charger',scheibe=(.369,.02,.697,.20,10.5,.05),rim='FelgeDunkel',lang=4.92,regeln=TODD), 'Kondor':dict(q='bird',lampen=((.70,.46,.15,.05),(.58,.50,.22,.06)),rim='FelgeDunkel',lang=5.31,regeln=TODD), 'Kojote':dict(q='runner',lampen=((.62,.42,.11,.06),(.60,.46,.18,.08)),lang=5.00,regeln=TODD), 'Stachel':dict(q='vette',lampen=((.48,.53,.16,.05),None),lang=4.55,dreh=180,regeln=TODD), 'Sperber':dict(q='falcon',lampen=((.68,.42,.12,.07),(.52,.55,.26,.06)),lang=4.80,dreh=180,regeln=TODD),
 'Tornado':dict(q='camry',lampen=((.70,.62,.16,.045),(.62,.68,.15,.07)),lang=5.00,dreh=180,regeln=[(r'steering wheel','H:'),(r'wheel[^|]*rubber','W:Reifen'),(r'wheel_[^|]*rim','W:Felge'),(r'^(Cylinder01)','weg'),(r'steering wheel','H:'),(r'hood pin|w-name|Material_39|Inside_glass|side_glass','weg'),(r'GLASS','Glas'),(r'Camry_Body','lackn'),(r'Inside_frame|inside_frame|light metal|Underbody_black trim_0','I:'),(r'Underbody','farbe')]),
 'Taifun':dict(q='camaro',lampen=((.66,.60,.17,.04),(.62,.66,.16,.06)),rim='FelgeDunkel',lang=5.00,dreh=180,regeln=[(r'[Ss]teering ?[Ww]heel','H:'),(r'wheel[^|]*rubber','W:Reifen'),(r'^Wheel_cap','W:Bremse'),(r'^Wheel_','W:Felge'),(r'GroundShadow|HoodPins|GlassName|^ant|SharkGlass','weg'),(r'SteeringWheel','H:'),(r'Glass','Glas'),(r'CAMARO_Body','lackn'),(r'RearGlassTrim|Object00|RoofCamera','Lack'),(r'Side Pipes','farbe'),(r'Interior|Gauge|Seat|Pipes|WindowNet','I:')]),
 'Kurzoval':dict(q='latemodel',lampen=((.66,.52,.16,.06),(.62,.60,.18,.07)),scheibe=(.39,.057,.68,.185,11,.05),nicht='Driver',innen_weg='Driver',lang=4.95,regeln=[(r'Plane06|Shadow','weg'),(r'Wheel_.*Tire','W:Reifen'),(r'Wheel_.*LatemodelBody','W:Felge'),(r'Wheel_|Spindle','W:Bremse'),(r'Driver','I:'),(r'Glass|Spoiler_LatemodelGlass','Glas'),(r'Spoiler_Metal','T.Fluegel:Schwarz'),(r'Latemodel-(Body|Hood|Nose|Rear)_','Lack'),(r'Chassis|Frame','I:')]),
 # Oval-Formel
 'Vollgas':dict(q='ovalf',anz=('lenk',.118,.060,0,.004),offen=True,lang=5.10,dreh=90,regeln=[(r'\|Tyre','W:Reifen'),(r'\|material\|','W:Felge'),(r'\|Disk','W:Bremse'),(r'\|Part\|(Rim)','W:Bremse'),(r'\|Brake','S:Schwarz'),(r'Steer_38|RPM','H:'),(r'FrontWing|FrontEndplate','T.StossV:Lack'),(r'\|RearWing\|','T.Fluegel:Lack'),(r'Suppot|Mirrors','Lack'),(r'Window','Scheibe'),(r'\|Light\|','Ruecklicht'),(r'\|Body\|','Lack')],sonst='Schwarz'),
 # Formel
 'Argon':dict(q='w13',anz=('lenk',.086,.046,0,.016),offen=True,lang=5.40,dreh=180,regeln=[(r'Tyre_Tyre|Tyre\.\d+_Tyre','W:Reifen'),(r'WheelHubInner','S:Schwarz'),(r'WheelHub','W:FelgeDunkel'),(r'SteeringWheel|SteeringCog|WindScreen','H:'),(r'RearWing_low|RearWingDRS|WingSupport','T.Fluegel:Lack'),(r'FrontWing_low|FrontCameraBox','T.StossV:Lack'),(r'RainLight.*GlassLight|RearWingLights.*GlassLight','Ruecklicht'),(r'Aeriel|_Glass_','weg'),(r'Mirror_','Scheibe'),(r'Body_Main|Body_Wings|Headrest','Lack'),(r'Interior|Seat|Buckle|Cube|Cylinder|SteeringCol','I:')]),
 'Neon':dict(q='midpoly',lampen=(None,(.02,.30,.02,.05)),marke=(0,-.64,.60,.125,14),offen=True,lang=5.55,dreh=90,regeln=[(r'Object_(5|7)\|','W:Felge')],sonst='lackf',vor=neon_reifen,rim='FelgeDunkel'),
 'Onyx':dict(q='f22',anz=('lenk',.072,.040,0,.027),offen=True,lang=5.45,regeln=[(r'Material\|(Cylinder)','W:Reifen'),(r'Material\.00[1234]\|Cylinder','W:FelgeDunkel'),(r'steering|Material\.02[4567]\|','H:'),(r'Cube\.006|Cylinder_3|Cube_3|Cube\.009|Cube\.010','Lack'),(r'Cube\.015|Cube\.017','T.Fluegel:Lack'),(r'Material\.(051|054)','Ruecklicht'),(r'Cube\.047|Cube\.008|Cube\.005','I:')],sonst='Schwarz'),
 # Elektro-Formel
 'Volt':dict(q='fe',anz=('lenk',.090,.058,0,.028),offen=True,lang=5.20,regeln=[(r'\|Tyres','W:rad'),(r'\|BrakeDisk_Mat\|','W:Bremse'),(r'\|BrakeDisk_Mat2','S:Zange'),(r'Panasonic|Formulae|panasonic|julius|Abb|Jaguar','weg'),(r'steering','H:'),(r'Mirror','Scheibe'),(r'Sidepod|Carbon_Fibre.*Cube\.024|Halo\|Cube\.024|Material\.006','Lack'),(r'Cube\.003','T.Fluegel:Lack'),(r'Material\|Circle_32','Ruecklicht'),(r'Material\.005','Weiss')],sonst='Schwarz'),
 # Klassische Formel
 'Senator':dict(q='mp45',offen=True,lang=4.55,regeln=[(r'(back|front)_wheels','W:rad'),(r'steering wheel','H:'),(r'gear_switch|interior_mat','I:'),(r'glass_details_mat\|interior','Glas'),(r'glass_details','Ruecklicht'),(r'body_mat','lackf')]),
 'Goldrausch':dict(q='l49',anz=('rund',[('DREH',.052,(.035,-.572,.606)),('TANK',.036,(.134,-.560,.583)),('TEMP',.036,(-.063,-.565,.583)),('TACHO',.037,(-.184,-.535,.525))],10),offen=True,lang=4.15,dreh=180,regeln=[(r'w_rubber','W:Reifen'),(r'w_disk_main|disk_base|center_disk|cross_disk|centr_disc|podium','W:Felge'),(r'brake_disk','W:Bremse'),(r'steering_(circle|center)','H:'),(r'\|cabin','I:'),(r'\|glass','Glas'),(r'\|main_body','lackf'),(r'\|bolts','weg')]),
 'Scarlatto':dict(q='f204',anz=('lenk',.106,.044,0,.034),offen=True,lang=4.60,regeln=[(r'TyreMat','W:Reifen'),(r'\|(RIM[.\d]*|material|Carbon)\|(FLRim|Rim)[^<]*<Axis|Rimparts|\|FLRim|\|Rim','W:Felge'),(r'BrakeDis','W:Bremse'),(r'Wheelnut','W:Bremse'),(r'Brake','S:Schwarz'),(r'Steering Wheel|Screen_','H:'),(r'SteeringCol|Seat|Interior_','I:'),(r'Light','Ruecklicht'),(r'Front Wing|Endplate(left|right)|Wing Part','T.StossV:Lack'),(r'Rear Wing|RearEndplate','T.Fluegel:Lack'),(r'Glass_','Scheibe'),(r'LiveryBody|Mirrors|AeroPART','Lack')],sonst='Schwarz'),
 # Rallye
 'Alpino':dict(q='delta',neig=22,scheibe=(.317,-.45,.72,.185,22,.04),kabine=((-.60,-.66,.2),(.60,1.1,1.14)),anz=('rund',[('DREH',.042,(.055,.10)),('TACHO',.042,(-.055,.10))],12),lang=3.90,regeln=[(r'^Tire','W:Reifen'),(r'^rim F.*Black','S:Schwarz'),(r'^rim','W:Felge'),(r'Number|Plane|Shield|Heating|Bump','weg'),(r'^Body_Paint','Lack'),(r'^Glass_','Glas'),(r'^Light glass(_|\.002)','Licht'),(r'^Light glass','Ruecklicht'),(r'^Light Front','Felge'),(r'^Light Rear','Rot'),(r'^Exhaust','Felge')]),
 'Nordlicht':dict(q='quattro',scheibe=(.33,-.358,.873,.165,23,.03),kabine=((-.60,-.62,.2),(.60,1.1,1.12)),anz=('rund',[('DREH',.042,(.055,.055)),('TACHO',.042,(-.055,.055))],12),lang=4.40,regeln=[(r'\|Rubber','W:Reifen'),(r'\|Rims','W:Felge'),(r'AudiLogo','weg'),(r'\|Glass','Glas'),(r'\|Chair|Inside_Metal','I:'),(r'\|(lambert4|lambert1)','Licht'),(r'\|lambert5','Ruecklicht'),(r'\|Metal\|','Lack')]),
 'Fiora':dict(q='fulvia',wappen=True,anz=('rund',[('DREH',.045,(.06,.06)),('TACHO',.045,(-.06,.06))],8),lang=3.97,dreh=90,regeln=[(r'ground|Plane|decals|logo|glass_flou|lights_EXT\.003','weg'),(r'^wheels.*00_roues','W:rad'),(r'^glass','Glas'),(r'lights_EXT_0|lights_INT\.004','Ruecklicht'),(r'lights_EXT','Licht'),(r'lights_INT','weg'),(r'^EXTER','lackf'),(r'^INTER\.00(3|5)_','H:'),(r'^INTER','I:'),(r'^chrome|^other','Felge')],sonst='Schwarz'),
 'Taiga':dict(q='vaz',lang=4.10,regeln=[(r'spare|locks','weg'),(r'[FR][LR]_tire','W:Reifen'),(r'[FR][LR]_disk','W:Felge'),(r'\|wheels','W:Bremse'),(r'stickers|antenna|clips|rearview_glass','weg'),(r'steeringwheel','H:'),(r'glass_(FRONT|REAR)|\|glass\|','Glas'),(r'\|frontlights','Licht'),(r'\|rearlights','Ruecklicht'),(r'spoiler','T.Fluegel:Lack'),(r'carcass_2','Lack'),(r'salon|carcass_inner|tubes','I:'),(r'\|engine','weg')],sonst='farbe'),
 # Le Mans und GT3
 'Zenturio':dict(q='r18',lampen=(None,(.84,.52,.09,.025)),marke=(.18,-1.0,.62,.125,16),fleck=.45,rim='FelgeDunkel',lang=4.65,regeln=[(r'Disque','W:Bremse'),(r'^Wheel','W:rad'),(r'^Phares','Licht'),(r'^Spoiler','T.Fluegel:Lack')],sonst='lackf'),
 'Mamba':dict(q='rc01',scheibe=(.352,-.205,.645,.17,5,.06),rim='FelgeDunkel',lang=4.69,regeln=TODD), 'Keiler':dict(q='sagaris',scheibe=(.33,.203,.675,.17,8,.055),rim='FelgeDunkel',lang=4.35,regeln=TODD), 'Voltaro':dict(q='rgt3',rim='FelgeDunkel',lang=4.45,regeln=TODD),
}
for _n in FREMD: CARS[_n]=lambda k=_n:fremd(k)
