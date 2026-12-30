"""netze/<Name>.npz als Blender-Objekte (vorn = -Y, links = +X)"""
import bpy,numpy as np,os
def ruhig(T,N,grad=22):
    "Eck-Normalen je Punkt zusammenfassen: aehnliche werden eine, sonst haette jede Ecke einen eigenen Punkt im Spiel"
    v=T.ravel(); n=N.reshape(-1,3).astype(np.float64); o=np.argsort(v,kind='stable'); v,n=v[o],n[o]; aus=n.copy(); frei=np.ones(len(v),bool); c=np.cos(np.radians(grad)); anz=v.max()+1
    while frei.any():
        i=np.nonzero(frei)[0]; e=np.full(anz,-1); e[v[i][::-1]]=i[::-1]; m=(n[i]*n[e[v[i]]]).sum(1)>c; m|=e[v[i]]==i; j=i[m]; s=np.zeros((anz,3)); np.add.at(s,v[j],n[j]); s/=np.linalg.norm(s,axis=1,keepdims=True)+1e-12; aus[j]=s[v[j]]; frei[j]=False
    r=np.empty_like(aus); r[o]=aus; return r.reshape(N.shape)
def objekte(pfad,mat):
    d=np.load(pfad); r={}
    for k in d.files:
        if not k.endswith('|P'): continue
        i,te,m,_=k.split('|'); P=d[k]; T=d[k[:-1]+'T']; N=ruhig(T,d[k[:-1]+'N']); r.setdefault(te,[]).append((m,np.stack([P[:,1],-P[:,0],P[:,2]],1),T,np.stack([N[...,1],-N[...,0],N[...,2]],-1)))
    aus=[]
    for te,L in r.items():
        me=bpy.data.meshes.new(te); P=np.concatenate([x[1] for x in L]); o=np.cumsum([0]+[len(x[1]) for x in L[:-1]]); T=np.concatenate([x[2]+k for x,k in zip(L,o)]); N=np.concatenate([x[3] for x in L]).reshape(-1,3); namen=sorted({x[0] for x in L})
        me.vertices.add(len(P)); me.vertices.foreach_set('co',P.ravel()); me.loops.add(len(T)*3); me.loops.foreach_set('vertex_index',T.ravel().astype(np.int32)); me.polygons.add(len(T)); me.polygons.foreach_set('loop_start',np.arange(0,len(T)*3,3,dtype=np.int32))
        for n in namen: me.materials.append(mat(n))
        me.polygons.foreach_set('material_index',np.concatenate([np.full(len(x[2]),namen.index(x[0])) for x in L]).astype(np.int32)); me.polygons.foreach_set('use_smooth',np.ones(len(T),bool)); me.update(calc_edges=True); me.normals_split_custom_set(N.tolist())
        ob=bpy.data.objects.new(te,me); bpy.context.collection.objects.link(ob); aus.append(ob)
    return aus,d['info'],d['lenk'],str(d['art'])
