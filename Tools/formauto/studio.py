import bpy,sys,os,math,numpy as np; from mathutils import Vector,Matrix
ORT=os.path.dirname(os.path.abspath(__file__)); A=sys.argv[sys.argv.index('--')+1:]; Q=A[0]; ZIEL=A[1]; SICHT=A[2].split(','); PROBEN=int(A[3]); W,H=map(int,A[4].split('x')); BILDER=int(A[5]) if len(A)>5 else 0
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
def mat(n,farbe,metall=0,rau=.4,lack=0,licht=0,glas=0,**k):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; e=b.inputs; e['Base Color'].default_value=(*farbe,1); e['Metallic'].default_value=metall; e['Roughness'].default_value=rau; e['Coat Weight'].default_value=lack; e['Coat Roughness'].default_value=.015
    if licht: e['Emission Color'].default_value=(*farbe,1); e['Emission Strength'].default_value=licht
    if glas: e['Transmission Weight'].default_value=glas; e['IOR'].default_value=1.45
    return m
def flocken(m,staerke=.045,skala=900):
    t=m.node_tree; b=t.nodes['Principled BSDF']; v=t.nodes.new('ShaderNodeTexVoronoi'); v.inputs['Scale'].default_value=skala; c=t.nodes.new('ShaderNodeTexCoord'); t.links.new(c.outputs['Object'],v.inputs['Vector'])
    n=t.nodes.new('ShaderNodeNormalMap'); n.inputs['Strength'].default_value=staerke; t.links.new(v.outputs['Color'],n.inputs['Color']); t.links.new(n.outputs['Normal'],b.inputs['Normal'])
def carbon(m):
    t=m.node_tree; b=t.nodes['Principled BSDF']; c=t.nodes.new('ShaderNodeTexCoord'); mp=t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(1,1,1); mp.inputs['Rotation'].default_value=(0.5,0.4,.785); ch=t.nodes.new('ShaderNodeTexChecker'); ch.inputs['Scale'].default_value=260; ch.inputs['Color1'].default_value=(.012,.012,.013,1); ch.inputs['Color2'].default_value=(.035,.035,.038,1)
    t.links.new(c.outputs['Object'],mp.inputs['Vector']); t.links.new(mp.outputs['Vector'],ch.inputs['Vector']); t.links.new(ch.outputs['Color'],b.inputs['Base Color'])
M=dict(lack=mat('Lack',(.93,.46,.004),.30,.28,1),carbon=mat('Carbon',(.02,.02,.02),0,.35,1),scheibe=mat('Scheibe',(.004,.005,.006),0,.03,1),glas=mat('Glas',(1,1,1),0,0,0,0,1),weiss=mat('LED',(.85,.93,1),0,.3,0,14),linse=mat('Linse',(.75,.8,.85),1,.08,1),rot=mat('Rot',(1,.012,.006),0,.3,0,4),
 gummi=mat('Gummi',(.012,.012,.013),0,.62),felge=mat('Felge',(.16,.16,.17),1,.22,.6),stahl=mat('Stahl',(.42,.42,.43),1,.28),sattel=mat('Sattel',(.93,.40,.012),.1,.3,1),matt=mat('Matt',(.008,.008,.009),0,.5),titan=mat('Titan',(.45,.36,.30),1,.2))
flocken(M['lack']); carbon(M['carbon'])
def oeffnung(m):
    # tief liegende Flaechen (Lufteinlaesse, Radkaesten) sind matt schwarz; Grenze kommt aus der Tiefe je Punkt
    t=m.node_tree; b=t.nodes['Principled BSDF']; o=t.nodes['Material Output']; at=t.nodes.new('ShaderNodeAttribute'); at.attribute_name='tiefe'; r=t.nodes.new('ShaderNodeMapRange'); r.inputs['From Min'].default_value=-.013; r.inputs['From Max'].default_value=-.0115; s=t.nodes.new('ShaderNodeBsdfPrincipled'); s.inputs['Base Color'].default_value=(.006,.006,.007,1); s.inputs['Roughness'].default_value=.45; x=t.nodes.new('ShaderNodeMixShader')
    t.links.new(at.outputs['Fac'],r.inputs['Value']); t.links.new(r.outputs['Result'],x.inputs[0]); t.links.new(s.outputs[0],x.inputs[1]); t.links.new(b.outputs[0],x.inputs[2]); t.links.new(x.outputs[0],o.inputs['Surface'])
for k in('lack','carbon','scheibe'): oeffnung(M[k])
def lade(n,m,ort=(0,0,0),spiegel=False):
    d=np.load(f'{ORT}/netze/{Q}_{n}.npz'); P,F,N=d['P'].copy(),d['Q'],d['N'].copy()
    if spiegel: P[:,1]*=-1; N[:,1]*=-1; F=F[:,::-1]
    me=bpy.data.meshes.new(n); me.vertices.add(len(P)); me.vertices.foreach_set('co',P.ravel()); me.loops.add(F.size); me.loops.foreach_set('vertex_index',F.ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start',np.arange(0,F.size,4)); me.update(calc_edges=True); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); me.normals_split_custom_set_from_vertices(N.tolist() if len(N)<0 else N)
    at=me.attributes.new('tiefe','FLOAT','POINT'); at.data.foreach_set('value',d['D'])
    me.materials.append(M[m]); o=bpy.data.objects.new(n,me); sc.collection.objects.link(o); o.location=ort; o.parent=auto; return o
auto=bpy.data.objects.new('Auto',None); sc.collection.objects.link(auto)
for n,m in dict(lack='lack',unterteil='carbon',kabine='scheibe',glas='glas',led='weiss',linsen='linse',splitter='carbon',schweller='carbon',fluegel='carbon',finnen='carbon',gitter='matt',ruecklicht='rot',auspuff='titan',spiegel='carbon').items():
    if os.path.exists(f'{ORT}/netze/{Q}_{n}.npz'): lade(n,m)
for s in(1,-1):
    for x,z,y,k,lenk in((1.36,.345,.815,'v',0),(-1.36,.36,.805,'h',0)):
        rad=[lade('reifen_'+k,'gummi',(x,s*y,z),s<0),lade('felge_'+k,'felge',(x,s*y,z),s<0),lade('scheibe','stahl',(x,s*(y-.005),z)),lade('sattel','sattel',(x,s*(y-.005),z),s<0)]
        if k=='h': rad[3].rotation_euler[1]=math.pi
# Studio
def flaeche(ort,ziel,gr,kraft,farbe=(1,1,1)):
    l=bpy.data.lights.new('L','AREA'); l.shape='RECTANGLE'; l.size,l.size_y=gr; l.energy=kraft; l.color=farbe; o=bpy.data.objects.new('L',l); sc.collection.objects.link(o); o.location=ort; o.rotation_euler=(Vector(ziel)-Vector(ort)).to_track_quat('-Z','Y').to_euler(); return o
flaeche((.2,0,4.2),(0,0,0),(6.5,.55),260); flaeche((1.0,4.6,2.4),(0,.4,.5),(6.5,.45),190); flaeche((-.5,-4.6,2.3),(0,-.4,.5),(5.0,.55),190); flaeche((5.6,1.8,1.7),(1.5,0,.45),(2.6,.5),90,(.9,.95,1)); flaeche((-5.4,-1.2,1.9),(-1.5,0,.6),(2.8,.5),100,(.9,.95,1))
me=bpy.data.meshes.new('Boden'); me.from_pydata([(-40,-40,0),(40,-40,0),(40,40,0),(-40,40,0)],[],[(0,1,2,3)]); bo=bpy.data.objects.new('Boden',me); sc.collection.objects.link(bo); b=mat('Boden',(.012,.012,.013),0,.17); me.materials.append(b)
t=b.node_tree; no=t.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value=2.2; no.inputs['Detail'].default_value=9; r=t.nodes.new('ShaderNodeMapRange'); r.inputs['To Min'].default_value=.10; r.inputs['To Max'].default_value=.30; co=t.nodes.new('ShaderNodeTexCoord'); t.links.new(co.outputs['Object'],no.inputs['Vector']); t.links.new(no.outputs['Fac'] if 'Fac' in no.outputs else no.outputs[0],r.inputs['Value']); t.links.new(r.outputs['Result'],t.nodes['Principled BSDF'].inputs['Roughness'])
w=bpy.data.worlds.new('W'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.02,.022,.026,1); w.node_tree.nodes['Background'].inputs[1].default_value=.12
cam=bpy.data.objects.new('K',bpy.data.cameras.new('K')); sc.collection.objects.link(cam); sc.camera=cam
def schau(o,z,l): cam.location=o; cam.rotation_euler=(Vector(z)-Vector(o)).to_track_quat('-Z','Y').to_euler(); cam.data.lens=l
S={'vorn':((6.2,3.9,1.35),(.1,0,.50),62),'seite':((0,9.5,.95),(0,0,.52),68),'hinten':((-6.0,3.9,1.5),(-.1,0,.52),62),'oben':((3.6,2.6,5.4),(0,0,.4),50),'licht':((3.7,1.9,.95),(1.75,.62,.5),75),'rad':((2.6,3.6,.7),(1.3,.8,.42),80),'front':((8,0,.8),(0,0,.5),70),'hoch':((9.4,5.4,1.75),(0,0,.42),62)}
p=bpy.context.preferences.addons.get('cycles') or bpy.ops.preferences.addon_enable(module='cycles'); p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.refresh_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.render.engine='CYCLES'; c=sc.cycles; c.device='GPU'; c.samples=PROBEN; c.use_denoising=True; c.denoiser='OPTIX'; c.max_bounces=8; c.sample_clamp_indirect=6; sc.render.resolution_x,sc.render.resolution_y=W,H; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=.35
if BILDER:
    sc.render.use_persistent_data=True; o,z,l=S[SICHT[0]]; schau(o,z,l)
    for i in range(BILDER): auto.rotation_euler[2]=2*math.pi*i/BILDER; sc.render.filepath=f'{ZIEL}/{i:04d}.png'; bpy.ops.render.render(write_still=True)
else:
    for s in SICHT: schau(*S[s]); sc.render.filepath=f'{ZIEL}/{s}.png'; bpy.ops.render.render(write_still=True)
