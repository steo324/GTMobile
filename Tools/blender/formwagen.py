# Autos aus Formeln (Tools/formauto) fuers Spiel: Netze laden, Armaturenbrett, Sitz, Kaefig und Lenkrad einsetzen.
# Vorher einmal: python Tools/formauto/serie.py alle   ->   Tools/formauto/netze/<Name>.npz
FORMAUTO=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'formauto'); sys.path.insert(0,FORMAUTO)
FORM=('Citrin','Isar','Cinghiale','Neckar','Kea','Kometa','Halcyon','Raijin','Nordwind','Orca','Lynx','Prototyp','Formel','Maunz','Flauschi')
def formwagen(n):
    import autos, laden
    r,info,lenk,art=laden.objekte(f'{FORMAUTO}/netze/{n}.npz',mat); w=autos.AUTOS[n](); sx,xl,sz=map(float,lenk); sy=-xl; o=[]
    def innen(x,z,luft=.06):
        "halbe Breite der Kabine innen"
        import numpy as np
        a=np.linspace(1.1,0,220); v=w.haupt(np.full(220,x),a,np.full(220,z)); i=int(np.argmax(v<-luft)); return float(a[i]) if v[i]<-luft else 0
    if art!='formel':
        x0,x1,b,zb,xc,zc=w.zelle; bb=min(b-.03,.62); dz=sz-.66; o.append(box('da',(-bb,sy-.36,.44+dz),(bb,sy-.08,.60+dz),'Cockpit',.05)); o+=seat(sx,sy+.52,zb+.03)
        if art!='katze':
            x=max(-(sy+.86),x0+.07); zd=min(w.ob(x,0),w.ob(x,min(.40,b*.8)))-.075; z1=zd-.22; zz=[.40,z1,zd-.03,zd]; P=[(min(b-.05,innen(x,z)),z) for z in zz[:3]]; vx=x+.26; vz=w.ob(vx,.3)-.075
            for s in (1,-1):
                o.append(tube('ka',[(s*a,-x,z) for a,z in P]+[(0,-x,zd)],.018,'Schwarz',6)); o.append(tube('kd',[(s*P[1][0]*.95,-x+.02,z1),(-s*P[0][0]*.9,-x+.02,.42)],.016,'Schwarz',6)); q=min(P[2][0],innen(vx,vz-.02)); o.append(tube('kl',[(s*P[2][0]*.97,-x,zd-.04),(s*q*.96,-(x+vx)/2,(zd+vz)/2-.0),(s*q*.94,-vx,vz-.01)],.016,'Schwarz',6))
        k=[q for q in r if q.name.split('.')[0]=='Koerper'][0]; zusatz=join(o,'Zusatz')
        # Eck-Normalen des Koerpers bleiben beim Verbinden ueber join() von Blender erhalten
        bpy.ops.object.select_all(action='DESELECT'); zusatz.select_set(True); k.select_set(True); bpy.context.view_layer.objects.active=k; bpy.ops.object.join()
    st=steering(sx,sy,sz,.14 if art in('gt','katze') else .13,True); r.append(st)
    for q in r: q['tex']=False
    print('RADIUS %.3f'%info[11]); return r
for _n in FORM: CARS[_n]=lambda k=_n:formwagen(k)
