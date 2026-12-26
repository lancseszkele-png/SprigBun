extends Node3D
# Render-only process. Messages contain enums, booleans and geometry, never chat.
const VELVET=preload("res://pet/Velvet.gdshader")
var bunny=preload("res://models/Bun.glb").instantiate()
var sk:Skeleton3D
var win:Window
var bus=""
var host=0
var mode="idle"
var base="idle"
var left=0.0
var age=0.0
var t=0.0
var focus=Vector2.ZERO
var spring=0.0
var momentum=0.0
var drag=false
var start:Vector2i
var anchor:Vector2i
var last:Vector2i
var cooldown=8.0
var next_blink=2.8
var poll=0.0
var cfg={}
var wardrobe={}
var pose={}
var mix={}
var index={}
var direction=1
var step_x=0.0
var capture=""
var catalog=false
var poses="idle blink look ears jump wave sit sleep yawn stretch pet shy puff eat drink read listen dance walk run held land think type cuddle peek wake pillow alert celebrate".split(" ")
var frame=0
var stamp=""
var next_report=0.0
var velocity=0.
var fall_distance=0.
var dropping=false
var fps_frames=0
var fps_start=0
var idle_seconds=0.0
var hit_poll=0.
var was_clear=false
var sleeping=false
var cam:Camera3D

func _ready():
 win=get_window()
 win.transparent_bg=true
 win.transparent=true
 win.borderless=true
 DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_NO_FOCUS,true)
 var args=OS.get_cmdline_user_args()
 if args.size()>=2:
  if args[0]=="film" or args[0]=="catalog":
   catalog=args[0]=="catalog"
   capture=args[1]
  else:
   bus=args[0]+"/"
   host=int(args[1])
 add_child(bunny)
 sk=bunny.get_node("Willow/Skeleton3D")
 for i in sk.get_bone_count():
  index[sk.get_bone_name(i)]=i
 for o in sk.get_children():
  if not o is MeshInstance3D:continue
  var src=o.get_active_material(0)
  var m=ShaderMaterial.new()
  m.shader=VELVET
  m.set_shader_parameter("tint",src.albedo_color)
  if src.albedo_texture:m.set_shader_parameter("cloth",src.albedo_texture)
  m.set_shader_parameter("pile",1.0 if src.roughness>.55 else 0.)
  m.set_shader_parameter("glaze",.8 if src.roughness<.4 else 0.)
  if str(o.name).begins_with("Glint"):m.set_shader_parameter("shine",.34)
  o.material_override=m
  for k in ["Cap","Jammies","Festive","Phones","Glasses","Book","Cup","Carrot","Pillow","Keys","Amber","Pupil","Glint","Mouth","Tongue"]:
   if str(o.name).begins_with(k):
    if not wardrobe.has(k):wardrobe[k]=[]
    wardrobe[k].append(o)
 cam=Camera3D.new()
 add_child(cam)
 cam.projection=Camera3D.PROJECTION_ORTHOGONAL
 cam.size=4.23
 cam.position=Vector3(0,2.64,9)
 cam.look_at(Vector3(0,1.868,0))
 cam.current=true
 var bounds=DisplayServer.screen_get_usable_rect()
 win.position=bounds.end-win.size-Vector2i(45,0)
 if capture!="":
  win.size=Vector2i(450,600)
  win.position=bounds.end-win.size
  Engine.max_fps=30
  RenderingServer.frame_post_draw.connect(record)
 elif bus!="":read_state()
 fps_start=Time.get_ticks_msec()
 send("ready")

func record():
 var img=win.get_texture().get_image()
 if not catalog or frame%25==11 or (frame%25==5 and frame/25==21):img.save_png(capture+"/%04d.png"%frame)
 frame+=1
 if frame>=(750 if catalog else 330):get_tree().quit()

func send(event):
 if bus=="":return
 var f=FileAccess.open(bus+"evt"+str(Time.get_ticks_usec()),FileAccess.WRITE)
 if f:f.store_string(event+"|"+str(win.position.x)+"|"+str(win.position.y)+"|"+str(win.size.y))
func limit_position():
 var r=DisplayServer.screen_get_usable_rect(win.current_screen)
 win.position=win.position.clamp(r.position,r.end-win.size)
func read_state():
 if not DirAccess.dir_exists_absolute(bus):
  get_tree().quit()
  return
 if Time.get_unix_time_from_system()-FileAccess.get_modified_time(bus+"state")>45 and not OS.is_process_running(host):
  get_tree().quit()
  return
 if not FileAccess.file_exists(bus+"state"):return
 var raw=FileAccess.get_file_as_string(bus+"state")
 if raw==stamp:return
 var data=JSON.parse_string(raw)
 if not data is Dictionary:return
 stamp=raw
 var first=cfg.is_empty()
 var seq=cfg.get("seq",-1)
 cfg=data
 if cfg.get("quit",false):get_tree().quit();return
 win.always_on_top=cfg.top
 var h=clampi(int(cfg.height),140,720)
 if h!=win.size.y:
  var old=win.size
  win.size=Vector2i(h*3/4,h)
  win.position+=Vector2i((old.x-win.size.x)/2,old.y-h)
  limit_position()
 if first and cfg.saved:
  win.position=Vector2i(cfg.x,cfg.y)
  limit_position()
 if cfg.hidden!=sleeping:
  sleeping=cfg.hidden
  if sleeping:win.mode=Window.MODE_MINIMIZED
  else:win.mode=Window.MODE_WINDOWED
  RenderingServer.render_loop_enabled=not sleeping
 win.msaa_3d=[Viewport.MSAA_DISABLED,Viewport.MSAA_2X,Viewport.MSAA_4X][int(cfg.quality)]
 base="read" if cfg.study else ("listen" if cfg.music else "idle")
 for o in sk.get_children():
  if str(o.name).begins_with("Sprout") or o.name=="Kerchief":
   o.material_override.set_shader_parameter("tint",Color(cfg.leaf if o.name!="Kerchief" else cfg.scarf))
 if seq!=cfg.seq and cfg.pose!="":
  if cfg.pose=="alert" or cfg.pose=="home":limit_position()
  act(cfg.pose,4.0 if cfg.pose in ["jump","celebrate","sleep"] else 2.6)

func act(name,duration=2.0):
 if name=="blink":next_blink=t+.34
 mode=name
 left=duration
 age=0.
 cooldown=randf_range(10.,23.)

func _input(e):
 if not e is InputEventMouseButton or capture!="":return
 if e.button_index==MOUSE_BUTTON_RIGHT and e.pressed:
  send("menu")
 if e.button_index!=MOUSE_BUTTON_LEFT:return
 if e.pressed:
  start=DisplayServer.mouse_get_position()
  anchor=win.position
  drag=true
 elif drag:
  drag=false
  if start.distance_to(DisplayServer.mouse_get_position())>5:
   limit_position()
   dropping=true
   fall_distance=0.
   velocity=0.
   act("land",.68)
   momentum=-3.
   send("move")
  else:
   var uv=e.position/Vector2(win.size)
   if e.double_click:send("chat")
   elif uv.y<.32:act("ears");send("pet")
   elif uv.y<.64:
    if (base=="listen" or cfg.get("phones",false)) and abs(uv.x-.5)>.195:send("music")
    else:act("pet");send("pet")
   elif uv.x>.66:send("bag")
   else:act("jump",1.36);send("chat")
func rotate_joint(j:String,r:Vector3,d:float,shift=Vector3.ZERO):
 var i:int=index[j]
 var rest=sk.get_bone_rest(i)
 var axes=sk.get_bone_global_rest(i).basis.orthonormalized()
 var target=(rest.basis*axes.inverse()*Basis.from_euler(r)*axes).get_rotation_quaternion()
 sk.set_bone_pose_rotation(i,sk.get_bone_pose_rotation(i).slerp(target,d))
 var p=sk.get_bone_parent(i)
 if p>=0:shift=sk.get_bone_global_rest(p).basis.inverse()*shift
 sk.set_bone_pose_position(i,sk.get_bone_pose_position(i).lerp(rest.origin+shift,d))
func weight(k):return mix.get(k,0.)
func show_gear(k,on):
 for o in wardrobe.get(k,[]):o.visible=on
func animate(dt):
 var d=1.-exp(-dt*13.)
 for k in mix.keys():mix[k]=lerpf(mix[k],0.,d) if k!=mode else mix[k]
 mix[mode]=lerpf(weight(mode),1.,d)
 var breathe=sin(t*2.55+sin(t*.51)*.24)
 var walk=weight("walk")+weight("run")
 var cycle=t*(12. if mode=="run" else 7.)
 var sleep=weight("sleep")
 var sit=weight("sit")+sleep+weight("read")*.55+weight("pillow")*.5
 var joy=weight("jump")+weight("celebrate")
 var phase=fmod(age,.89)
 var arc=clampf((phase-.16)/.5,0.,1.)
 var lift=joy*4.*arc*(1.-arc)
 var squash=weight("land")*sin(age*10.)*exp(-age*4.)+joy*max(0.,cos(phase*7.1))
 var held=weight("held")
 var dance=weight("listen")+weight("dance")
 var sway=sin(t*4.4)*dance
 var cuddle=weight("cuddle")
 var pet=weight("pet")+.47*cuddle
 var up=weight("stretch")
 var ask=weight("think")
 var hide=weight("shy")
 var alert=weight("alert")
 var read=weight("read")
 var bite=weight("eat")
 var drink=weight("drink")
 var typing=weight("type")
 var peek=weight("peek")
 var yawn=weight("yawn")
 var rub=weight("wake")
 var angry=weight("puff")
 var arms=read+bite+drink+weight("pillow")
 var ear=weight("ears")
 var gaze=weight("look")*sin(age*2.)
 var target=held*.71+sleep*.62+pet*.29+lift*.32-squash*.23+.09*sway
 momentum+=(target-spring)*110.*dt
 momentum*=exp(-11.*dt)
 spring+=momentum*dt
 var bob=.025*breathe+abs(sin(cycle))*.083*walk+lift*.433+.043*abs(sway)
 var roll=.16*sway+.085*weight("dance")+.065*walk*sin(cycle)+.22*peek+.12*held*sin(t*5.)
 bunny.rotation.y=lerpf(bunny.rotation.y,.165*focus.x+.48*walk*direction+peek*.36,d)
 bunny.position.x=.45*peek*direction
 rotate_joint("Spine",Vector3(.88*sleep,.07*sway,roll),d,Vector3(0,bob-.21*sit+.22*sleep-.085*squash+.105*held+.046*up,0))
 rotate_joint("Head",Vector3(.116*focus.y+.032*breathe+.17*read-.52*sleep+.108*pet*sin(t*7.)-.2*yawn-.115*drink+.12*angry+.087*bite*sin(t*12.),focus.x*.19+gaze*.4+.18*ask,.13*pet+.23*cuddle*sin(t*5.)+.125*sway+.08*hide-.21*ask+.14*yawn+.14*rub),d,Vector3(0,-.083*pet-.044*bite-.30*sleep-.076*held,0))
 rotate_joint("Tail",Vector3(.34*sin(t*4.)+.54*spring,.17*sin(t*2.),0),d)
 rotate_joint("Satchel",Vector3(.19*walk*sin(cycle),0,.16*spring),d)
 var blink=clampf(1.-abs(next_blink-t)*9.,0.,1.)
 if t>next_blink+.15:next_blink=t+randf_range(2.7,6.)
 blink=maxf(blink,clampf(sleep+pet*.96+yawn+hide+.97*rub,0.,1.))
 for k in ["Glint","Pupil","Amber"]:show_gear(k,blink<.19)
 sk.get_node("Mochi").set_blend_shape_value(0,angry)
 for s in [-1,1]:
  var tag="L" if s<0 else "R"
  var beat=sin(t*3.1+s*.64)
  var wave=(weight("wave")+alert+weight("celebrate")) if s==1 else 0.
  var reach=ask if s<0 else rub
  var tap=typing*(1.+sin(t*17.)*s)*.19
  var rot=Vector3(-.53*walk*s*sin(cycle)-arms*.96-.79*typing-tap-1.97*(hide+reach)-.81*pet-.94*cuddle-.66*wave-.67*sleep,-s*(.51*(bite+drink)+.12*read+.29*pet+.62*hide),s*(.059*beat+wave*(1.88+.43*sin(t*12.))+1.28*joy*(1.-wave)+1.96*up+.43*held+-.12*alert-.37*(bite+drink)-.095*read-.48*hide+.66*angry+.29*dance+.69*weight("dance")*(1.+s*.72*sin(t*4.4))))
  rotate_joint("Paw"+tag,rot,d,Vector3(-s*(.116*(bite+drink)+.113*pet+.21*hide+.09*reach),.26*hide+.18*rub+.15*sleep,arms*.19+hide*.36+.32*reach))
  rotate_joint("Foot"+tag,Vector3(.48*s*sin(cycle)*walk-.47*sit+1.24*sleep+.38*held,0,-s*.17*sit),d,Vector3(.086*s*sit,lift*.427+held*.066+max(0.,sin(cycle)*s)*.157*walk, .21*sit-.51*sleep+.167*walk*s*cos(cycle)))
  rotate_joint("Ear"+tag,Vector3(-.13*spring+.07*beat,.088*beat,-s*(spring+.049*beat+.247*ear*sin(t*9.+s)+.22*angry)),d)
  rotate_joint("Tip"+tag,Vector3(-.24*spring-.11*beat,-.1*s,-s*(spring*.65+.123*sin(t*3.1+s)+ear*.25)),d*.78)
  rotate_joint("Leaf"+tag,Vector3(.116*beat+spring*.32,0,-s*(.17*beat+.36*spring)),d*.62)
  rotate_joint("Eye"+tag,Vector3.ZERO,d,Vector3(.028*focus.x+.019*gaze,.023*focus.y-.013*read,0))
  sk.get_node("Gaze"+tag).set_blend_shape_value(0,blink)
  sk.get_node("Brow"+tag).rotation.z=s*(angry*.07-ask*.038)
 show_gear("Cap",cfg.get("cap",false) and dance<.3 and not cfg.get("phones",false))
 show_gear("Jammies",cfg.get("outfit",0)==1)
 show_gear("Festive",cfg.get("outfit",0)==2)
 show_gear("Phones",dance>.3 or cfg.get("phones",false))
 show_gear("Glasses",cfg.get("glasses",false))
 show_gear("Book",read>.36)
 show_gear("Carrot",bite>.36)
 show_gear("Cup",drink>.36)
 show_gear("Keys",typing>.36)
 show_gear("Pillow",weight("pillow")>.36)
 sk.get_node("Mouth").scale.y=1.+.009*yawn
 var open=sleep<.45 and angry<.45 and (bite<.42 or sin(t*12.)>.1) and (typing<.45 or sin(t*13.)>.1)
 show_gear("Mouth",open)
 show_gear("Tongue",open and yawn<.45)
func _process(delta):
 var dt=minf(.1,delta)
 if capture!="":
  dt=1./30.
  if catalog:
   if frame%25==0:act(poses[mini(frame/25,29)],1.)
  elif frame%55==0:
   act(["wave","read","eat","listen","pet","celebrate"][mini(frame/55,5)],2.)
  focus=Vector2(sin(t)*.56,.1)
 else:
  poll-=dt
  if poll<=0 and bus!="":
   read_state()
   poll=.115
  if sleeping:
   Engine.max_fps=5
   return
  var mouse=DisplayServer.mouse_get_position()
  var rel=mouse-win.position-win.size/2
  hit_poll-=dt
  if not drag and hit_poll<=0.:
   var inside=Rect2i(win.position,win.size).has_point(mouse)
   var clear=false
   if inside and frame==0 and t>.25:
    var raster=win.get_texture().get_image()
    if raster and not raster.is_empty():
     var pixel=mouse-win.position
     if Rect2i(Vector2i.ZERO,raster.get_size()).has_point(pixel):
      clear=raster.get_pixelv(pixel).a<.08
   if was_clear!=clear:
    DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_MOUSE_PASSTHROUGH,clear)
    was_clear=clear
   hit_poll=.06
  if last!=mouse:
   if mode=="sleep" and idle_seconds>260.:act("wake",1.7)
   idle_seconds=0.
  last=mouse
  idle_seconds+=dt
  focus=focus.lerp(Vector2(rel.x,-rel.y).limit_length(430.)/430.,1.-exp(-dt*4.3))
  if dropping and not drag:
   velocity+=dt*1800.
   fall_distance+=velocity*dt
   var floor_y=DisplayServer.screen_get_usable_rect(win.current_screen).end.y-win.size.y
   win.position=Vector2i(win.position.x,mini(floor_y,win.position.y+int(velocity*dt)))
   if fall_distance>=26 or win.position.y>=floor_y:
    dropping=false
    act("land",.64)
    send("move")
  if drag and mouse.distance_to(start)>5:
   win.position=anchor+mouse-start
   if mode!="held":act("held",600.)
  cooldown-=dt
  if left<=0. and base=="idle" and not drag and cooldown<=0 and not cfg.get("quiet",false):
   var action=["look","ears","sit","yawn","think","stretch","wave"].pick_random()
   var r=DisplayServer.screen_get_usable_rect(win.current_screen)
   if cfg.get("roam",false) and win.position.y+win.size.y>=r.end.y-42 and randf()<.37:
    direction=1 if mouse.x<win.position.x+win.size.x/2 else -1
    action="walk"
   if idle_seconds>260.:action="sleep"
   act(action,randf_range(3.,6.) if action!="sleep" else 30.)
  if mode in ["walk","run"] and not drag and cfg.get("roam",false):
   if abs(rel.y)<win.size.y*.58 and rel.x*direction>0 and abs(rel.x)<win.size.x*.85:
    direction=-direction
   step_x+=direction*dt*(91. if mode=="run" else 38.)
   win.position+=Vector2i(int(step_x),0)
   step_x-=int(step_x)
   var before=win.position
   limit_position()
   if win.position!=before:
    act("peek")
    send("move")
  Engine.max_fps=15 if cfg.get("eco",false) else (12 if (mode=="idle" and idle_seconds>2.) or mode=="sleep" else [24,36,60][int(cfg.get("quality",1))])
  fps_frames+=1
  if Time.get_ticks_msec()-fps_start>=5000:
   if cfg.get("measure",false):send("fps "+mode+" "+str(snappedf(fps_frames*1000./(Time.get_ticks_msec()-fps_start),.1)))
   fps_frames=0
   fps_start=Time.get_ticks_msec()
 t+=dt
 age+=dt
 left-=dt
 if left<=0. and mode!=base:
  if mode=="walk" or mode=="run":send("move")
  if mode=="sleep":act("wake",1.7)
  else:
   mode=base
   age=0.
 animate(dt)

