"""blender -b --factory-startup -P abgleich.py -- <kameras.json> <Fotoordner> <Zielordner> <Name> [foto ...]
Legt das Modell netze/<Name>.npz mit den berechneten Kameras (kamera.py) ueber die Fotos: Umriss und Teilegrenzen als Linien."""
import bpy,sys,os,json,math,numpy as np; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT); import laden,kamera; from mathutils import Matrix
A=sys.argv[sys.argv.index('--')+1:]; K=json.load(open(A[0]))['kameras']; n=A[3]; bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; F={}
def mat(m):
    if m not in F: x=bpy.data.materials.new(m); i=len(F)+1; x.diffuse_color=((i*37%97)/97*.8+.1,(i*61%89)/89*.8+.1,(i*23%83)/83*.8+.1,1); F[m]=x
    return F[m]
laden.objekte(f'{ORT}/netze/{n}.npz',mat); sc.render.engine='BLENDER_WORKBENCH'; sc.display.shading.light='FLAT'; sc.display.shading.color_type='MATERIAL'; sc.display.render_aa='OFF'; sc.render.film_transparent=True; sc.view_settings.view_transform='Raw'
c=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(c); sc.camera=c
def lies(p): b=bpy.data.images.load(p); b.colorspace_settings.name='Non-Color'; w,h=b.size; q=np.empty(w*h*4,np.float32); b.pixels.foreach_get(q); bpy.data.images.remove(b); return q.reshape(h,w,4)
M=np.array([[0,1,0],[-1,0,0],[0,0,1.]])
for f in (A[4:] or K):
    k=K[f]; R,o,fl=kamera.kamera(k['p']); w,h=k['gr']; r,u,v=[M@q for q in R]; m=np.eye(4); m[:3,0],m[:3,1],m[:3,2],m[:3,3]=r,u,-v,M@o; c.matrix_world=Matrix(m.tolist()); c.data.sensor_width=36; c.data.lens=fl/w*36; c.data.clip_start=.1; c.data.clip_end=400
    sc.render.resolution_x,sc.render.resolution_y=w,h; t=f'{A[2]}/_{f}.png'; sc.render.filepath=t; bpy.ops.render.render(write_still=True); b=lies(t); p=lies(f'{A[1]}/{f}.jpg'); os.remove(t)
    e=np.zeros((h,w),bool); s=np.zeros((h,w),bool)
    for ax in (0,1):
        d=np.abs(np.diff(b[...,:3],axis=ax)).max(-1)>.02; a=np.abs(np.diff(b[...,3],axis=ax))>.5; z=[slice(None)]*2; z[ax]=slice(0,-1); z2=[slice(None)]*2; z2[ax]=slice(1,None); e[tuple(z)]|=d; s[tuple(z)]|=a; s[tuple(z2)]|=a
    p[...,:3]*=.85; p[e]=(1,1,1,1); s[1:]|=s[:-1]; s[:,1:]|=s[:,:-1]; p[s]=(1,0,1,1); y,x=np.nonzero(b[...,3]>.5); r=60; y0,y1,x0,x1=max(y.min()-r,0),min(y.max()+r,h),max(x.min()-r,0),min(x.max()+r,w); p=p[y0:y1,x0:x1].copy(); p[...,3]=1
    g=bpy.data.images.new('g',p.shape[1],p.shape[0]); g.colorspace_settings.name='Non-Color'; g.pixels.foreach_set(p.ravel()); g.filepath_raw=f'{A[2]}/{n}_{f}.png'; g.file_format='PNG'; g.save(); print('ABGLEICH',f)
