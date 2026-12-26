"""Run blender -b --factory-startup -P blender/forest.py from repository."""
import bpy as b, math, os, sys, random, numpy as np
from math import sin, cos, pi, sqrt, exp
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parents[1]
os.chdir(root)
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
b.context.preferences.filepaths.save_version=0
def rgb(h):
 return tuple((int(h[i:i+2],16)/255)**2.2 for i in (0,2,4))
def mat(name,h,r=.75,metal=0,velvet=False):
 m=b.data.materials.new(name);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF')
 p.inputs['Base Color'].default_value=(*rgb(h),1)
 p.inputs['Roughness'].default_value=r;p.inputs['Metallic'].default_value=metal
 if velvet:
  p.inputs['Sheen Weight'].default_value=.22
  p.inputs['Subsurface Weight'].default_value=.045
  p.inputs['Subsurface Scale'].default_value=.025
  n=m.node_tree.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=170
  bump=m.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.28;bump.inputs['Distance'].default_value=.022
  m.node_tree.links.new(n.outputs['Fac'],bump.inputs['Height']);m.node_tree.links.new(bump.outputs[0],p.inputs['Normal'])
 return m
cream='FFF1DA'
fur=mat('Cashmere',cream,velvet=True);snow=mat('Marshmallow','FFFAED',velvet=True)
pink=mat('Peach','F19B91'); cocoa=mat('Cacao','502C2A'); nose=mat('Rosewood','A2594B')
ink=mat('Coffee','321D21',.24); iris=mat('Toffee','7E4530',.32); gold=mat('Honey','FFB743',.29,.48)
white=mat('Light','FFFFFF',.2);p=white.node_tree.nodes.get('Principled BSDF');p.inputs['Emission Color'].default_value=(1,1,1,1);p.inputs['Emission Strength'].default_value=.6
green=mat('Sage','76AF83',velvet=True);mint=mat('Linen','BEDF92',velvet=True);lemon=mat('Shoot','A4D85B'); lime=mat('Fern','70BC68'); thread=mat('Vanilla','FFF1AC')
strap=mat('Suede','C58147');coral=mat('Coral','EC795A',velvet=True)
def textile(name,ear=False):
 m=mat(name,cream,velvet=True)
 w,h=(512,512) if ear else (1024,512)
 v,u=np.mgrid[0:h,0:w];u=u/w;v=v/h
 t=(u-.5)*2*pi
 if ear:
  d=(np.sin(t)/.63)**2+((v-.54)/.375)**2
  color=(1/(1+np.exp((d-1)*11)))*(np.cos(t)>0)*(.92-.28*v)
 else:
  color=np.exp(-((abs(t)-.756)/.305)**2-((v-.385)/.099)**2)*.88
 a=np.array(rgb(cream));c=np.array(rgb('FF807D' if ear else 'FF8C8A'))
 pix=np.ones((h,w,4),np.float32)
 pix[:,:,:3]=a+(c-a)*color[:,:,None]+np.random.default_rng(22).normal(0,.021,(h,w,1))
 im=b.data.images.new(name,w,h,alpha=False)
 im.pixels.foreach_set(np.clip(pix,0,1).ravel()**(1/2.2))
 im.filepath_raw=str(root/'assets'/(name+'.png'));im.file_format='PNG';im.save();im.pack()
 tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im
 m.node_tree.links.new(tex.outputs[0],m.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
 return m
face=textile('Blossom');lining=textile('Aurora',True)
bones={};parts=[]
def bone(name,p,q,parent='Spine'):bones[name]=(p,q,parent)
bone('Root',(0,0,0),(0,0,.26),None);bone('Spine',(0,0,.28),(0,0,1.1),'Root')
bone('Head',(0,0,1.09),(0,0,2.11))
bone('Tail',(0,.41,.51),(0,.84,.64));bone('Satchel',(.48,0,.83),(.66,0,.5))
def attach(o,m,j):
 if m:o.data.materials.append(m)
 for f in o.data.polygons:f.use_smooth=True
 parts.append((o,j));return o
def mesh(name,verts,faces,m,j,uv=None):
 d=b.data.meshes.new(name);d.from_pydata(verts,[],faces);d.update()
 o=b.data.objects.new(name,d);scene.collection.objects.link(o)
 if uv:
  layer=d.uv_layers.new()
  for i,l in enumerate(d.loops):layer.data[i].uv=uv[i]
 return attach(o,m,j)
def loft(name,fn,m,j,n=36,k=22):
 pts=[];fs=[];uv=[]
 for r in range(k+1):
  v=max(.0001,min(.9999,r/k))
  pts.extend(fn(2*pi*(i/n-.5),v) for i in range(n))
 for r in range(k):
  for i in range(n):
   a=r*n+i;c=r*n+(i+1)%n;fs.append((a,c,c+n,a+n));uv.extend([(i/n,r/k),((i+1)/n,r/k),((i+1)/n,(r+1)/k),(i/n,(r+1)/k)])
 fs.extend([tuple(reversed(range(n))),tuple(range(n*k,n*k+n))]);uv.extend([(.5,0)]*(2*n))
 return mesh(name,pts,fs,m,j,uv)
def oval(name,p,r,m,j='Head',rot=(0,0,0),n=20):
 from mathutils import Euler
 R=Euler(rot).to_matrix()
 def pos(t,v):
  l=pi*(v-.5)
  return Vector(p)+R@Vector((r[0]*sin(t)*cos(l),-r[1]*cos(t)*cos(l),r[2]*sin(l)))
 return loft(name,pos,m,j,n,max(8,n//2))
def line(name,pts,r,m,j='Head',loop=False):
 d=b.data.curves.new(name,'CURVE');d.dimensions='3D';d.bevel_depth=r;d.bevel_resolution=2;d.resolution_u=4;d.use_fill_caps=True
 sp=d.splines.new('BEZIER');sp.bezier_points.add(len(pts)-1);sp.use_cyclic_u=loop
 for pt,p in zip(sp.bezier_points,pts):
  pt.co=p[:3];pt.handle_left_type='AUTO';pt.handle_right_type='AUTO';pt.radius=p[3] if len(p)>3 else 1
 ob=b.data.objects.new(name,d);scene.collection.objects.link(ob)
 ob.select_set(True);b.context.view_layer.objects.active=ob;b.ops.object.convert(target='MESH');ob.select_set(False)
 return attach(ob,m,j)
def ring(name,p,rad,width,m,j='Spine',vertical=False):
 x,y,z=p;a,c=rad
 return line(name,[(x+a*sin(t),y if vertical else y-c*cos(t),z-c*cos(t) if vertical else z) for t in [i*pi/6 for i in range(12)]],width,m,j,True)
def spow(x,p):return math.copysign(abs(x)**p,x)
def skull(t,v):
 l=(v-.5)*pi;z=spow(sin(l),.91)
 r=cos(l)**.84*(1-.105*z+.052*exp(-((z+.32)/.29)**2))
 return (.898*sin(t)*r,-.686*cos(t)*r-.024*exp(-(t/.36)**2-((z+.24)/.28)**2),1.834+.752*z)
head=loft('Mochi',skull,face,'Head',80,52)
head.shape_key_add(name='Basis');key=head.shape_key_add(name='Puff')
for pt in key.data:
 x,y,z=pt.co;f=exp(-((z-1.53)/.22)**2-((abs(x)-.55)/.32)**2);pt.co.x*=1+.08*f;pt.co.y-=.069*f
def torso(t,v):
 l=(v-.5)*pi;z=sin(l);r=cos(l)**.8*(1-.21*z)
 return (.54*sin(t)*r,-.46*cos(t)*r-.045*(1-z),.702+.61*z)
loft('Pear',torso,fur,'Spine',48,30)
oval('Bib',(0,-.431,.62),(.345,.121,.362),snow,'Spine',n=32)
oval('Pufftail',(0,.497,.501),(.258,.269,.248),snow,'Tail',n=32)
for s,suf in [(-1,'L'),(1,'R')]:
 ear='Ear'+suf;tip='Tip'+suf;hand='Paw'+suf;leg='Foot'+suf;eye='Eye'+suf;leaf='Leaf'+suf
 bone(ear,(s*.38,0,2.31),(s*.56,0,2.98),'Head');bone(tip,(s*.56,0,2.98),(s*.75,.04,3.49),ear)
 bone(hand,(s*.447,-.105,.99),(s*.596,-.33,.53))
 bone(leg,(s*.28,0,.342),(s*.32,-.32,.115),'Root')
 bone(eye,(s*.358,-.663,1.78),(s*.358,-.663,1.88),'Head')
 bone(leaf,(0,-.12,2.53),(s*.33,-.12,2.83),'Head')
 def pinna(t,v):
  l=(v-.5)*pi;h=.5+.5*spow(sin(l),1.16);w=cos(l)**.93*(.81+.28*h)
  d=(sin(t)/.63)**2+((v-.54)/.375)**2
  return (s*(.348+.366*h+.051*sin(h*pi))+.253*sin(t)*w,.018+.062*sin(h*pi)-(.16 if s<0 else .052)*h**5-.169*cos(t)*w+(.066*max(0,1-d)**1.45 if cos(t)>0 else 0),2.233+(1.19 if s<0 else 1.31)*h-.049*s*sin(t)*w)
 loft('Velour'+suf,pinna,lining,ear,44,40)
 def arm(t,v):
  l=pi*(v-.5);h=.5+.5*sin(l);w=cos(l)**.77*(1.14-.26*h)
  return (s*(.554-.119*h+.099*sin(pi*h))+.161*sin(t)*w,-.343+.255*h-.051*sin(h*pi)-.177*cos(t)*w,.418+.623*h)
 loft('Mitten'+suf,arm,fur,hand)
 oval('Boot'+suf,(s*.298,-.152,.185),(.245,.343,.192),fur,leg,(-.08,0,.16*s),32)
 for i in [-1,0,1]:oval('Toe',(s*.30+.076*i,-.463+.016*abs(i),.158),(.029,.017,.04),pink,leg,n=12)
 x=s*.365;y=-.68;z=1.759
 ball=oval('Gaze'+suf,(x,y,z),(.132,.079,.157),ink,eye,(0,0,s*.32),32)
 ball.shape_key_add(name='Basis');k=ball.shape_key_add(name='Blink')
 for pt in k.data:pt.co.z=z+.035*(1-((pt.co.x-x)/.12)**2)+.055*(pt.co.z-z)
 oval('Amber',(x-.014*s,-.726,z-.057),(.099,.034,.081),iris,eye,(0,0,.26*s))
 oval('Pupil',(x-.014*s,-.739,z+.017),(.096,.03,.114),ink,eye,(0,0,.26*s))
 for dx,dz,r in [(-.04,.062,.034),(.037,-.045,.016),(.004,-.09,.012)]:
  oval('Glint',(x-.012*s+dx,-.769+dx*s*.29,z+dz),(r,.012,r),white,eye,n=14)
 line('Brow'+suf,[(s*.258,-.625,2.021,.22),(s*.331,-.597,2.054),(s*.412,-.562,2.046,.18)],.019,strap)
 for i in [-1,0,1]:
  xx=.623+.05*i;zz=1.54+.016*(i%2);yy=-.686*sqrt(.99+0.095-(xx/.898)**2)
  oval('Freckle',(s*xx,yy-.003,zz),(.012,.011,.016),snow,'Head',(0,.33,s*.6),12)
 def blade(t,v):
  u=sin(pi*v)**.76;axis=(.006+.396*v);h=.012+.229*v+.024*sin(pi*v)+(0 if s>0 else .056*v)
  return (s*(axis-.072*sin(t)*u),-.17+.087*v-.042*cos(t)*u+.065*abs(sin(t))*u,2.54+h+.119*sin(t)*u)
 # Mirror changes winding. Fix normals at the end.
 lf=loft('Sprout'+suf,blade,lemon if s>0 else lime,leaf,24,22)
 if s<0:lf.data.flip_normals()
 line('Vein',[(s*(.006+.396*v),-.178+.087*v-.042*sin(pi*v)**.76,2.552+.229*v+.024*sin(pi*v)+(0 if s>0 else .056*v),1-v) for v in [.03,.36,.65,.92]],.013,thread,leaf)
 line('Smile'+suf,[(0,-.752,1.644,.85),(s*.052,-.748,1.605),(s*.097,-.742,1.638,.25)],.014,cocoa)
line('Stem',[(0,-.137,2.46),(0,-.146,2.587),(.007,-.147,2.581,.7)],.031,lime)
oval('Nose',(0,-.757,1.678),(.059,.032,.037),nose)
oval('Dew',(-.015,-.787,1.69),(.014,.005,.008),pink,n=12)
oval('Mouth',(0,-.738,1.589),(.052,.013,.055),cocoa)
oval('Tongue',(0,-.75,1.56),(.035,.007,.018),pink)

# neckerchief and bell
ring('Kerchief',(0,-.05,1.061),(.434,.406),.101,green)
ring('Hem',(0,-.05,1.013),(.447,.423),.041,mint)
for s in (-1,1):oval('Knot',(s*.108,-.51,.992),(.139,.052,.083),mint,'Spine',(0,-s*.35,0))
ring('Loop',(0,-.564,.987),(.04,.052),.014,gold,'Spine',True)
oval('Bell',(0,-.592,.879),(.124,.11,.12),gold,'Spine',n=28)
ring('Lip',(0,-.592,.895),(.125,.109),.012,thread)
oval('Hole',(0,-.698,.854),(.023,.009,.022),cocoa,'Spine',n=12)
line('Slit',[(0,-.699,.85),(0,-.684,.808),(0,-.65,.78)],.007,cocoa,'Spine')
line('Sling',[(-.351,-.323,1.123),(-.218,-.507,.985),(.132,-.545,.785),(.493,-.398,.589),(.736,.083,.613),(.352,.349,.768),(-.138,.394,.933),(-.369,.159,1.097)],.043,strap,'Spine',True)
def purse(t,v):
 l=(v-.5)*pi;r=cos(l)**.56
 return (.648+(.155*spow(sin(t),.63)-.133*spow(cos(t),.63))*r,-.097+(-.096*spow(sin(t),.63)-.223*spow(cos(t),.63))*r,.513+.212*spow(sin(l),.64))
loft('Pocket',purse,green,'Satchel')
oval('Flap',(.706,-.195,.587),(.195,.216,.125),mint,'Satchel',(0,.1,-.6),32)
oval('Button',(.806,-.369,.537),(.046,.029,.046),gold,'Satchel',(0,0,.5))
for i in range(7):
 t=i*pi/6;oval('Stitch',(.65+.168*cos(t)+.112*sin(t),-.116-.23*sin(t)+.095*cos(t),.445),(.014,.018,.01),thread,'Satchel',n=10)
# Optional accessories, kept as separate skinned objects
gear=len(parts)
berry=mat('Berry wool','DB675E',velvet=True)
sky=mat('Moonlight','94BBD8',velvet=True)
oval('CapTop',(-.388,-.319,2.434),(.351,.268,.16),berry,'Head',(0,-.39,0),36)
oval('CapBand',(-.398,-.325,2.36),(.334,.242,.085),strap,'Head',(0,-.39,0),30)
oval('CapPom',(-.459,-.351,2.57),(.08,.08,.08),snow,'Head',n=24)
def jumper(t,v):
 x,y,z=torso(t,.218+.443*v)
 return (x*1.045,y*1.06-.015,z)
loft('Jammies',jumper,sky,'Spine',44,18)
for z,r in [(.35,.48),(.98,.43)]:ring('JammiesTrim',(0,-.075,z),(r,r*.921),.027,snow)
for i in range(3):oval('JammiesDot',(0,-.57,.44+.14*i),(.028,.017,.028),thread,'Spine',n=14)
for i in range(5):
 t=i*2*pi/5
 oval('FestiveStar',(.058*sin(t),-.718,.878+.057*cos(t)),(.036,.02,.064),thread,'Spine',(0,t,0),14)
for s in [-1,1]:
 oval('FestiveBow',(s*.132,-.562,.974),(.155,.094,.122),berry,'Spine',(0,-s*.28,0),28)
for s in [-1,1]:
 oval('PhonesPad',(s*.91,0,1.825),(.148,.29,.319),cocoa)
 oval('PhonesCup',(s*1.007,0,1.825),(.129,.265,.285),green)
 oval('PhonesDisc',(s*1.106,-.034,1.825),(.048,.19,.191),mint)
 ring('GlassesRim',(s*.373,-.819,1.765),(.237,.225),.017,strap,'Head',True)
 line('GlassesArm',[(s*.61,-.819,1.776),(s*.786,-.518,1.827),(s*.873,-.164,1.795)],.019,strap)
line('GlassesLink',[(-.135,-.82,1.79),(0,-.839,1.846),(.135,-.82,1.79)],.018,strap)
line('PhonesBand',[(.976*sin(i*pi/16),.015,1.88+.767*cos(i*pi/16)) for i in range(-8,9)],.067,green)
for s in [-1,1]:
 oval('BookCover',(s*.209,-.712,.72),(.269,.046,.295),green,'Spine',(.04,0,s*.38),28)
 oval('BookPaper',(s*.209,-.686,.753),(.253,.042,.277),thread,'Spine',(.04,0,s*.38),28)
line('BookSpine',[(0,-.791,.461),(0,-.807,.723),(0,-.781,.985)],.027,strap,'Spine')
for i in range(5):
 t=i*pi*.4;oval('BookFlower',(.232+.06*sin(t),-.773,.727+.06*cos(t)),(.038,.019,.038),thread,'Spine')
oval('Pillow',(.015,-.676,.677),(.491,.216,.34),pink,'Spine',(0,.12,0),32)
oval('PillowPatch',(.035,-.885,.688),(.124,.022,.115),snow,'Spine')
oval('Carrot',(0,-.784,.982),(.14,.13,.327),coral,'Spine',(0,.3,0))
for s in [-1,1]:
 oval('CarrotLeaf',(s*.089-.108,-.78,.673),(.074,.062,.165),lime,'Spine',(0,-s*.62,0))
oval('Cup',(0,-.77,.972),(.197,.171,.219),mint,'Spine')
ring('CupRim',(0,-.77,1.11),(.165,.153),.029,snow)
for i in range(4):
 line('KeysRow',[(-.394,-.656-.071*i,.622),(.394,-.656-.071*i,.622)],.045,green,'Spine')
 for col in range(8):oval('KeysButton',(-.342+.097*col,-.656-.071*i,.666),(.038,.031,.012),thread,'Spine',n=10)
# attach weights
rigdata=b.data.armatures.new('Willow');rig=b.data.objects.new('Willow',rigdata);scene.collection.objects.link(rig)
b.context.view_layer.objects.active=rig;rig.select_set(True);b.ops.object.mode_set(mode='EDIT')
for name,(p,q,parent) in bones.items():
 j=rigdata.edit_bones.new(name);j.head=p;j.tail=q
 if parent:j.parent=rigdata.edit_bones[parent]
b.ops.object.mode_set(mode='OBJECT')
for o,j in parts:
 o.parent=rig;g=o.vertex_groups.new(name=j);g.add(list(range(len(o.data.vertices))),1,'REPLACE')
 if j.startswith('Ear'):
  g2=o.vertex_groups.new(name='Tip'+j[-1])
  for v in o.data.vertices:
   a=min(1,max(0,(v.co.z-2.766)/.389));g.add([v.index],1-a,'REPLACE');g2.add([v.index],a,'REPLACE')
 o.modifiers.new('Willow','ARMATURE').object=rig
rig.show_in_front=True;rigdata.display_type='STICK'
# Editable starter motion. Runtime layers additional poses and gaze.
for name,axis,angle in [('Head',1,.145),('EarL',2,.177),('EarR',2,-.137),('Tail',0,.24),('PawR',0,.13)]:
 pb=rig.pose.bones[name];pb.rotation_mode='XYZ'
 for f,q in [(1,0),(19,1),(40,0),(61,-.62),(81,0)]:
  pb.rotation_euler[axis]=angle*q;pb.keyframe_insert('rotation_euler',frame=f)
scene.frame_start=1;scene.frame_end=81;scene.frame_set(1)
rig.animation_data.action.name='Curious'
b.ops.export_scene.gltf(filepath=str(root/'game/models/Bun.glb'),export_format='GLB',export_animations=True,export_force_sampling=False,export_morph_normal=False,export_yup=True,export_extras=False)
for o,j in parts[gear:]:o.hide_render=True;o.hide_set(True)
b.ops.export_scene.gltf(filepath=str(root/'assets/SprigBun.glb'),export_format='GLB',use_visible=True,export_animations=True,export_force_sampling=False,export_morph_normal=False)
for im in b.data.images:
 if im.name in ['Aurora','Blossom']:
  im.filepath='//../assets/'+im.name+'.png'
  for pf in im.packed_files:pf.filepath=im.filepath

def look(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add();cam=b.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=4.28
def camera(t):
 cam.location=(7*sin(t),-7*cos(t),3.18);look(cam,(0,0,1.72))
def soft(p,energy,size,c):
 b.ops.object.light_add(type='AREA',location=p);a=b.context.object;a.data.energy=energy;a.data.shape='DISK';a.data.size=size;a.data.color=c;look(a,(0,0,1.65))
soft((-3.5,-4.5,6),420,4.4,(1,.879,.74));soft((4.2,-3.1,3),195,3.5,(.84,.92,1));soft((1,2,5),510,3,(1,.91,.67))
scene.world=b.data.worlds.new('Sky');scene.world.color=(.72,.71,.69)
b.ops.mesh.primitive_plane_add(size=140,location=(0,0,-.008));floor=b.context.object;floor.data.materials.append(mat('Meadow','ADCEB7'))
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_percentage=100;scene.render.resolution_x=scene.render.resolution_y=960
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
scene.render.image_settings.file_format='PNG';camera(.34)
scene.render.filepath='//../docs/Portrait.png'
b.ops.wm.save_as_mainfile(filepath=str(root/'blender/SprigBun.blend'),relative_remap=False,compress=False)
# The startup file browser remembers a Documents folder even in factory mode.
# Blank only its fixed-width NUL-terminated path. Do not relocate any DNA blocks.
import re
source=root/'blender/SprigBun.blend'
raw=source.read_bytes()
assert raw.startswith(b'BLENDER')
raw=re.sub(rb'(?i)[a-z]:\\users\\[^\x00]{1,300}(?=\x00)',lambda m:b'//'.ljust(len(m[0]),b'\x00'),raw)
source.write_bytes(raw)
for name,theta in [('Portrait',.29),('Front',0),('Side',pi/2),('Back',pi)]:
 camera(theta)
 if name=='Portrait':
  scene.render.resolution_x=scene.render.resolution_y=1440
  scene.cycles.samples=36
 else:
  scene.render.resolution_x=scene.render.resolution_y=880
  scene.cycles.samples=18
 scene.render.filepath=str(root/'docs'/(name+'.png'));b.ops.render.render(write_still=True)
 if '--quick' in sys.argv:break
import runpy
runpy.run_path(str(root/'blender/sanitize.py'),run_name='__main__')
