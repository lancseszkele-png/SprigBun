extends SceneTree
func _init():
 var target=FileAccess.open(OS.get_cmdline_user_args()[0],FileAccess.WRITE)
 target.store_string(Engine.get_license_text()+"\n")
 for piece in Engine.get_copyright_info():
  target.store_string(JSON.stringify(piece,"  ")+"\n")
 var terms=Engine.get_license_info()
 for name in terms:target.store_string(name+"\n"+terms[name]+"\n\n")
 target.close()
 quit()
