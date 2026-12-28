"""Erzeugt die PBR-Texturen der Innenraeume und den Zeichensatz der Anzeigen (alles selbst berechnet).
blender -b --factory-startup -P innen_texturen.py -- <Ausgabe>
Je Material eine kachelbare Karte 512x512 (linear): RG = Normale, B = Rauheit, A = Helligkeit (0.5 = unveraendert).
Zeichen.png: 8x8 Felder mit 0-9 A-Z . : - / % + und Leerzeichen, weiss auf schwarz (Schrift Inter, OFL)."""
import bpy, sys, os, math
import numpy as np
OUT=sys.argv[sys.argv.index('--')+1]; N=512; rng=np.random.default_rng(7)
def speichern(name,arr):
    h,w=arr.shape[:2]; im=bpy.data.images.new(name,w,h,alpha=True,float_buffer=False); im.colorspace_settings.name='Non-Color'; im.alpha_mode='CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(arr,0,1).astype(np.float32).ravel()); im.filepath_raw=f"{OUT}/{name}.png"; im.file_format='PNG'; im.save()
def rausch(freq,okt=1,dehn=(1,1)):
    "kachelbares Rauschen aus dem Frequenzraum: Band um freq"
    fy=np.fft.fftfreq(N)[:,None]*N*dehn[1]; fx=np.fft.fftfreq(N)[None,:]*N*dehn[0]; r=np.hypot(fx,fy); s=np.zeros((N,N))
    for o in range(okt):
        f=freq*2**o; band=np.exp(-((r-f)/(f*.35))**2); z=np.fft.ifft2(np.fft.fft2(rng.standard_normal((N,N)))*band).real; s+=z/z.std()*.5**o
    return s/s.std()
def zellen(n):
    "kachelbares Zellmuster (Abstand zur Kante) fuer Leder- und Kunststoffnarbung"
    p=rng.random((n*n,2)); g=np.stack(np.meshgrid(np.arange(n),np.arange(n)),-1).reshape(-1,2); p=(g+.5+(p-.5)*.85)/n
    y,x=np.mgrid[0:N,0:N]/N; a=np.full((N,N),9.); b=a.copy()
    for q in p:
        dx=np.abs(x-q[0]); dx=np.minimum(dx,1-dx); m=dx<2.6/n
        dy=np.abs(y-q[1]); dy=np.minimum(dy,1-dy); m&=dy<2.6/n; d=np.where(m,np.hypot(dx,dy)*n,9.)
        b=np.where(d<a,a,np.minimum(b,d)); a=np.minimum(a,d)
    return b-a
def karte(name,h,staerke,rauh,hell):
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*staerke; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*staerke; l=np.sqrt(gx*gx+gy*gy+1)
    speichern(name,np.stack([.5-gx/l*.5,.5-gy/l*.5,rauh,hell],-1))
y,x=np.mgrid[0:N,0:N]
z=np.clip(zellen(46)*2.4,0,1)**.6; karte('Leder',z+rausch(90)*.05,1.5,.50+.16*(1-z)+rausch(6)*.02,.5-.13*(1-z)+rausch(5)*.015)
z=np.clip(zellen(84)*2.0,0,1); karte('Kunststoff',z,.75,.62+.08*(1-z)+rausch(8)*.012,.5-.05*(1-z))
f=rausch(120,1,(1,1))+rausch(60,1,(1,.35))*.6; karte('Alcantara',f*.12,1.2,.93+f*.02,.5+rausch(5,2)*.045+f*.022)
n=16; u=(x*n//N); v=(y*n//N); t=N//n; kette=((u+v)%4<2); fx=(x%t)/t-.5; fy=(y%t)/t-.5; w=np.where(kette,1-4*fx*fx,1-4*fy*fy); fas=np.where(kette,np.sin(y*2*np.pi/4),np.sin(x*2*np.pi/4))
karte('Carbon',w*2.2+fas*.05,.10,.26+.05*(1-w)+fas*.015,np.where(kette,.62,.36)+w*.07+fas*.03)
b=rausch(100,1,(.04,1)); karte('Metall',b*.10,.8,.34+b*.035,.5+b*.02)
g=rausch(75,2); karte('Teppich',g*.45,1.4,.96+g*.01,.5+g*.075)
s=np.sin(y*2*np.pi/16)*np.sin(x*2*np.pi/16); karte('Gurt',np.sin((x+y)*2*np.pi/16)*.4+s*.3,.6,.72+s*.03,.5+np.sin((x+y)*2*np.pi/16)*.05)
# Zeichensatz
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; F=bpy.data.fonts.load(os.path.join(bpy.utils.resource_path('LOCAL'),'datafiles','fonts','Inter.woff2'))
Z="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.:-/%+°"
m=bpy.data.materials.new('w'); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); o=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0],o.inputs[0])
for i,c in enumerate(Z):
    cu=bpy.data.curves.new('t','FONT'); cu.body=c; cu.font=F; cu.size=1; cu.align_x='CENTER'; cu.offset=.012; ob=bpy.data.objects.new('t',cu); sc.collection.objects.link(ob); cu.materials.append(m); ob.location=(i%8+.5,7-i//8+.16,0)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=8; cam.location=(4,4,5)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(0,0,0,1)
sc.render.engine='BLENDER_EEVEE'; sc.view_settings.view_transform='Raw'; sc.render.resolution_x=sc.render.resolution_y=1024; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='BW'; sc.render.filepath=OUT+'/Zeichen.png'; bpy.ops.render.render(write_still=True)
