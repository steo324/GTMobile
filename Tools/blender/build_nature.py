# Baeume, Buesche und Steine fuer Assets/GT/Natur:
#   blender -b --factory-startup -P Tools/blender/build_nature.py -- <low_poly_forest_tree_pack.glb> <lowpoly_rocks_-_free_download.glb> <Ausgabeordner>
# Quellen (Sketchfab, CC BY 4.0): 99.Miles "Low Poly Forest Tree Pack", Loic Norgeot "Lowpoly Rocks - Free Download". Nicht im Repo.
import bpy, sys, os
import numpy as np
from mathutils import Matrix, Vector
wald, steine, out = sys.argv[sys.argv.index('--') + 1:]
os.makedirs(out, exist_ok=True)

def leer(): bpy.ops.wm.read_factory_settings(use_empty=True)
def tri(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def bild(im, name):
    im.filepath_raw = os.path.join(out, name + '.png'); im.file_format = 'PNG'; im.save()
def nach(o, name, m):
    """Netz mit eingerechneter Transformation m unter neuem Namen, ohne Material."""
    d = o.data.copy(); d.transform(m @ o.matrix_world); d.materials.clear()
    for a in list(d.color_attributes): d.color_attributes.remove(a)
    n = bpy.data.objects.new(name, d); d.name = name
    return n

fertig = []
# ---------- Wald ----------
leer(); bpy.ops.import_scene.gltf(filepath=wald)
ob = {o.name: o for o in bpy.data.objects if o.type == 'MESH'}
A = 'Background_Tree_Atlas%s_Background_Tree_Atlas_0'
gruppen = {
    'Laerche': [(A % '.006', '')], 'Kiefer': [(A % '.007', '')], 'Zeder': [(A % '', '')], 'Fichte': [(A % '.003', '')],
    'Hochkiefer': [(A % '.005', '')], 'Tanne': [(A % '.002', '')], 'Birke': [(A % '.004', '')], 'Buche': [(A % '.001', '')],
    'Jungtanne': [(A % '.009', '')], 'Setzling': [(A % '.011', '')], 'Busch': [(A % '.010', '')],
    'NahA': [('Tree_Trunk_01.001_Tree_Trunk_01_0', '_Stamm1'), ('Tree_Branches_01_Tree_Branches_01_0', '_Ast1')],
    'NahB': [('Tree_Trunk_01.002_Tree_Trunk_01_0', '_Stamm1'), ('Tree_Branches_01.002_Tree_Branches_01_0', '_Ast1')],
    'NahC': [('Tree_Trunk_02_Tree_Trunk_02_0', '_Stamm2'), ('Tree_Branches_02_Tree_Branches_02_0', '_Ast2')],
}
neu = []
for g, teile in gruppen.items():
    o0 = ob[teile[0][0]]
    v = [o0.matrix_world @ p.co for p in o0.data.vertices]
    z = min(p.z for p in v)
    fuss = [p for p in v if p.z < z + 0.6] or v
    if g in ('Busch', 'Setzling', 'Jungtanne'): fuss = v
    c = Vector(((min(p.x for p in fuss) + max(p.x for p in fuss)) / 2, (min(p.y for p in fuss) + max(p.y for p in fuss)) / 2, z))
    for n, suf in teile: neu.append(nach(ob[n], (g + suf) if suf else g + '_Atlas', Matrix.Translation(-c)))
for i, n in (('Image_0', 'Atlas_a'), ('Image_2', 'Atlas_n'), ('Image_6', 'Ast1_a'), ('Image_9', 'Ast2_a'), ('Image_11', 'Stamm1_a'), ('Image_13', 'Stamm1_n'), ('Image_14', 'Stamm2_a'), ('Image_16', 'Stamm2_n')):
    bild(bpy.data.images[i], n)
for o in [x for x in bpy.data.objects if x not in neu]: bpy.data.objects.remove(o)
for n in neu: bpy.context.scene.collection.objects.link(n)
bpy.ops.export_scene.gltf(filepath=os.path.join(out, 'Wald.glb'), export_format='GLB', export_materials='NONE', export_yup=True)
print('WALD', [(n.name, tri(n), [round(x, 1) for x in n.dimensions]) for n in neu])

# ---------- Steine: sechs graue Findlinge, Texturen in einen 3x2-Atlas ----------
leer(); bpy.ops.import_scene.gltf(filepath=steine)
kand = []
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    nt = o.data.materials[0].node_tree
    farbe = nrm = None
    for l in nt.links:
        im = getattr(l.from_node, 'image', None)
        if im and l.to_socket.name == 'Base Color': farbe = im
        elif im: nrm = im
    if not farbe or not nrm or farbe.size[0] != 256 or nrm.size[0] != 256: continue
    px = np.array(farbe.pixels[:]).reshape(256, 256, 4)
    m = px[..., :3].reshape(-1, 3).mean(0)
    kand.append(((m.max() - m.min()) * 3 + abs(m.mean() - 0.42), o, px, np.array(nrm.pixels[:]).reshape(256, 256, 4)))
kand.sort(key=lambda k: k[0]); kand = kand[:6]
at = np.ones((512, 768, 4), np.float32); an = np.ones((512, 768, 4), np.float32)
neu = []
for i, (s, o, px, nx) in enumerate(kand):
    cx, cy = i % 3, i // 3
    at[cy * 256:cy * 256 + 256, cx * 256:cx * 256 + 256] = px; an[cy * 256:cy * 256 + 256, cx * 256:cx * 256 + 256] = nx
    v = [o.matrix_world @ p.co for p in o.data.vertices]
    lo = Vector([min(p[k] for p in v) for k in range(3)]); hi = Vector([max(p[k] for p in v) for k in range(3)])
    f = 1.0 / max(hi - lo); c = (lo + hi) / 2
    n = nach(o, f'Stein{i + 1}_Stein', Matrix.Scale(f, 4) @ Matrix.Translation(-c))
    for l in n.data.uv_layers[0].data:
        u, w = min(max(l.uv[0], 0.004), 0.996), min(max(l.uv[1], 0.004), 0.996)
        l.uv = ((cx + u) / 3, (cy + w) / 2)
    neu.append(n)
for name, arr, cs in (('Stein_a', at, 'sRGB'), ('Stein_n', an, 'Non-Color')):
    im = bpy.data.images.new(name, 768, 512, alpha=False); im.colorspace_settings.name = cs
    im.pixels.foreach_set(arr.astype(np.float32).ravel()); bild(im, name)
for o in [x for x in bpy.data.objects if x not in neu]: bpy.data.objects.remove(o)
for n in neu: bpy.context.scene.collection.objects.link(n)
bpy.ops.export_scene.gltf(filepath=os.path.join(out, 'Steine.glb'), export_format='GLB', export_materials='NONE', export_yup=True)
print('STEINE', [(n.name, tri(n), [round(x, 2) for x in n.dimensions]) for n in neu])
