"""blender -b --factory-startup -P streifen.py -- <Zielordner> <Name ...>     Streifentest: waagerechte Streifen im Spiegelbild muessen glatt und ueber die Fugen laufen"""
import bpy,sys,os; ORT=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,ORT); import laden; from mathutils import Vector
A=sys.argv[sys.argv.index('--')+1:]
for n in A[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; M={}
    def mat(m):
        if m not in M: M[m]=bpy.data.materials.new(m)
        return M[m]
    laden.objekte(f'{ORT}/netze/{n}.npz',mat); sc.render.engine='BLENDER_WORKBENCH'; s=sc.display.shading; s.light='MATCAP'; s.studio_light='check_reflection_horizontal.exr' if 'check_reflection_horizontal.exr' in [x.name for x in bpy.context.preferences.studio_lights] else 'check_reflection_horizontal'; s.color_type='SINGLE'; s.single_color=(1,1,1); sc.display.render_aa='8'; sc.render.resolution_x,sc.render.resolution_y=760,420
    c=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(c); sc.camera=c
    for k,(loc,li) in dict(v=((3.9,-5.9,1.9),52),h=((-4.2,6.0,2.1),52),s=((9.5,0,1.1),58)).items():
        c.location=loc; c.data.lens=li; c.rotation_euler=(Vector((0,0,.52))-c.location).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f'{A[0]}/streifen_{n}_{k}.png'; bpy.ops.render.render(write_still=True)
