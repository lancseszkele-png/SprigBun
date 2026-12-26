using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System.Web.Script.Serialization;
using System.Speech.Synthesis;
using Forms=System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyProduct("SprigBun")]
namespace Sprig {
partial class Hub : Application {
 Store db;
 Audio audio=new Audio();
 LocalModel local=new LocalModel();
 Forms.NotifyIcon tray;
 Process pet;
 string bus,home,exe,verify="";
 bool hidden,game,quitting,scanning,playing,english,night;
 string pose="";
 int seq,page=0,px,py,height,beat;
 DateTime nextAlert=DateTime.MinValue,started=DateTime.Now;
 HashSet<long> active=new HashSet<long>();
 Window panel;
 StackPanel body;
 SpeechSynthesizer speaker;
 CancellationTokenSource chatStop;
 Mutex mutex;
 static string[] zh={"聊天","音乐","提醒","学习","便签","待办","喂食","装扮","背包","宠物日记","电脑助手","设置","隐藏","退出"};
 static string[] en={"Chat","Music","Reminders","Study","Notes","Tasks","Feed","Style","Collection","Journal","Assistant","Settings","Hide","Quit"};
 static string[] glyph={"\uE8BD","\uE8D6","\uE823","\uE82D","\uE70B","\uE73A","\uEB51","\uE790","\uE7B8","\uE8F1","\uE770","\uE713","\uED1A","\uE8BB"};
 string T(string cn,string eng){return english?eng:cn;}
 bool On(string name,bool def=false){return db.Number(name,def?1:0)==1;}
 string NameOf(int i){return english?en[i]:zh[i];}
 int Size{get{return db.Number("height",300);}}
 string Name{get{return db.Get("pet","芽团");}}
 [STAThread] public static void Main(string[] args){
  var h=new Hub{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  h.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;h.Fault(e.Exception);};
  h.Startup+=(s,e)=>{try{h.Start(args);}catch(Exception ex){h.Fault(ex);h.ExitNow();}};
  h.SessionEnding+=(s,e)=>h.ExitNow();
  h.Run();
 }
 void Fault(Exception e){
  if(quitting)return;
  if(verify!=""){File.AppendAllText(Path.Combine(verify,"errors.txt"),e.ToString()+"\n");return;}
  MessageBox.Show(T("操作未完成，请检查可用组件、权限和输入。","Could not finish. Check permissions, availability and input.")+"\n"+e.GetType().Name,"SprigBun");
 }
 void Start(string[] args){
  exe=AppDomain.CurrentDomain.BaseDirectory;
  if(args.Length==2&&args[0]=="--verify"){verify=Path.GetFullPath(args[1]);if(Directory.Exists(verify)&&Directory.EnumerateFileSystemEntries(verify).Any()){Shutdown(2);return;}}
  bool first;mutex=new Mutex(true,@"Local\SprigBun_V2"+(verify!=""?"_QA":""),out first);
  home=verify!=""?verify:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SprigBun2");
  Directory.CreateDirectory(home);
  if(!first){File.WriteAllText(Path.Combine(home,"show"),"");Shutdown();return;}
  db=new Store(Path.Combine(home,"grove.sqlite"));
  english=On("english");night=On("night");
  px=db.Number("x");py=db.Number("y");height=Size;
  if(db.Get("birthday")=="")db.Put("birthday",DateTime.Today.ToString("yyyy-MM-dd"));
  bus=Path.Combine(home,"session-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(bus);
  tray=new Forms.NotifyIcon{Text="SprigBun 2.0 · 芽团",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Visible=true};
  tray.DoubleClick+=(s,e)=>{Restore();ShowPage(0);};
  Menu();
  State();
  var si=new ProcessStartInfo(Path.Combine(exe,"Grove.exe"),"--log-file \""+Path.Combine(bus,"render.log")+"\" -- \""+bus+"\" "+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=exe,CreateNoWindow=true};
  pet=Process.Start(si);
  var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
  tick.Tick+=(s,e)=>Pulse();tick.Start();
  if(verify!="")CheckUI();
 }
 void Menu(){
  var old=tray.ContextMenuStrip;
  var m=new Forms.ContextMenuStrip{Font=new System.Drawing.Font("Microsoft YaHei UI",10),ShowImageMargin=false,BackColor=System.Drawing.Color.FloralWhite,ForeColor=System.Drawing.Color.FromArgb(85,65,57)};
  for(int i=0;i<14;i++){
   int n=i;if(i==4||i==10||i==12)m.Items.Add(new Forms.ToolStripSeparator());
   m.Items.Add(n==12&&hidden?T("恢复","Restore"):NameOf(n),null,(s,e)=>ShowPage(n));
  }
  tray.ContextMenuStrip=m;if(old!=null)old.Dispose();
 }
 void Restore(){hidden=false;Menu();Act("home");}
 bool Quiet(){
  int h=DateTime.Now.Hour,a=db.Number("from",23),b=db.Number("to",7);
  return On("dnd")||game||(On("hours")&&(a>b?h>=a||h<b:h>=a&&h<b));
 }
 bool Study{get{return study||db.Get("focus")!="";}}
 bool study;
 void State(){
  var payload=new{measure=verify!="",seq,pose,study=Study,top=On("top",true),height=Size,saved=db.Get("x")!="",x=px,y=py,hidden=hidden||game,music=playing&&On("dance",true),eco=On("eco"),quality=db.Number("quality",1),quiet=Quiet()||Study,roam=On("roam",true),cap=On("cap"),outfit=db.Number("outfit"),phones=On("phones"),glasses=On("glasses"),leaf=db.Get("leaf","#9BCE6D"),scarf=db.Get("scarf","#80B68D"),quit=quitting};
  string p=Path.Combine(bus,"state");
  File.WriteAllText(p+".new",new JavaScriptSerializer().Serialize(payload));
  try{if(File.Exists(p))File.Replace(p+".new",p,null);else File.Move(p+".new",p);}catch(IOException){File.Copy(p+".new",p,true);}
 }
 void Act(string what){pose=what;seq++;State();}
 void ExitNow(){
  if(quitting)return;quitting=true;
  if(chatStop!=null)chatStop.Cancel();
  if(tray!=null){tray.Visible=false;tray.Dispose();}
  try{
   if(pet!=null&&!pet.HasExited){State();bool clean=pet.WaitForExit(2400);if(!clean){pet.Kill();pet.WaitForExit(1500);}if(verify!="")Report("renderer exited cleanly="+clean);}
   if(bus!=null&&Directory.Exists(bus)){foreach(string f in Directory.GetFiles(bus))File.Delete(f);Directory.Delete(bus);}
  }catch{}
  if(speaker!=null)speaker.Dispose();
  if(rec!=null)rec.Dispose();
  local.Dispose();audio.Dispose();if(db!=null)db.Dispose();
  if(mutex!=null)mutex.Dispose();Shutdown();
 }
 [DllImport("user32")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32")]static extern IntPtr GetShellWindow();
 [DllImport("user32")]static extern bool GetWindowRect(IntPtr hwnd,out RECT r);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int n);
 [StructLayout(LayoutKind.Sequential)]struct RECT{public int l,t,r,b;}
 bool Full(){
  IntPtr h=GetForegroundWindow();RECT r;
  if(h==IntPtr.Zero||h==GetShellWindow()||!GetWindowRect(h,out r))return false;
  var n=new System.Text.StringBuilder(80);GetClassName(h,n,80);
  if(n.ToString()=="Progman"||n.ToString()=="WorkerW")return false;
  var b=Forms.Screen.FromHandle(h).Bounds;
  return r.l<=b.Left&&r.r>=b.Right&&r.t<=b.Top&&r.b>=b.Bottom;
 }
 void Pulse(){
  if(quitting)return;
  if(pet.HasExited){if(verify!=""){Report("Exit code "+pet.ExitCode);File.Copy(Path.Combine(bus,"render.log"),Path.Combine(verify,"renderer.log"),true);}Fault(new Exception("Renderer exited"));ExitNow();return;}
  string path=Path.Combine(home,"show");
  if(File.Exists(path)){File.Delete(path);Restore();ShowPage(0);}
  foreach(string f in Directory.GetFiles(bus,"evt*")){
   string[] a;try{a=File.ReadAllText(f).Split('|');if(a.Length!=4)continue;File.Delete(f);}catch(IOException){continue;}
   px=int.Parse(a[1]);py=int.Parse(a[2]);height=int.Parse(a[3]);
   if(verify!=""&&a[0].StartsWith("fps"))Report(a[0]);switch(a[0]){
    case "move":db.Put("x",px);db.Put("y",py);break;
    case "menu":tray.ContextMenuStrip.Show(Forms.Cursor.Position);break;
    case "chat":ShowPage(0);break;
    case "music":ShowPage(1);break;
    case "bag":ShowPage(8);break;
    case "pet":Gain(1);break;
    case "ready":if(verify!="")Report("renderer ready");break;
   }
  }
  if(++beat%6!=0)return;
  bool full=On("fullscreen",true)&&Full()&&verify=="";
  if(full!=game){game=full;State();}
  if(beat%12==0&&!scanning&&verify=="")Scan();
  var now=DateTime.Now;
  if(beat%66==0){TimeZoneInfo.ClearCachedData();State();}
  if(db.Get("pause")!="" && now>=DateTime.Parse(db.Get("pause"))){
   string target=db.Get("pauseTarget");db.Put("pause","");
   if(audio.MatchesPause(target))Control("pause");else Tip(T("播放器已切换，定时暂停已取消。","Player changed. Timer cancelled."));
  }
  var all=Alarm.Load(db);
  if(!Quiet() && now>=nextAlert){
   var a=all.FirstOrDefault(x=>x.IsDue(now)&&!active.Contains(x.Id));
   if(a!=null&&active.Count==0)Alert(a);
  }
  if(now>=care&&On("care")&&!Quiet()&&!Study&&!hidden){
   care=now.AddMinutes(db.Number("frequency",60));
   Tip(now.Hour<10?T("早安，伸个懒腰吧。","Good morning! Stretch with me."):now.Hour<14?T("记得吃饭，喝点水。","A little water and lunch?"):now.Hour<21?T("站起来活动一下吧。","Time to move a little."):T("夜深了，记得休息。","Time to wind down."));Act("stretch");
  }
  if(panel!=null&&panel.IsVisible&&update!=null)update();
 }
 DateTime care=DateTime.Now.AddMinutes(30);
 Action update;
 void Tip(string msg){if(!Quiet())tray.ShowBalloonTip(3800,Name,msg,Forms.ToolTipIcon.Info);}
 void Say(string text){
  try{if(speaker==null)speaker=new SpeechSynthesizer();speaker.SpeakAsyncCancelAll();speaker.SpeakAsync(text);}
  catch{Tip(T("请检查 Windows 语音包。","Check Windows voice packs."));}
 }
 async void Scan(){
  scanning=true;try{await audio.Scan();if(quitting)return;
   if(playing!=audio.Playing){playing=audio.Playing;State();}
  }catch{if(playing){playing=false;State();}audio.Error="无法读取媒体会话 / Media unavailable";}finally{scanning=false;}
 }
 async void Control(string cmd){
  try{if(!await audio.Control(cmd))Notice(T("此播放器当前不支持该操作，或没有媒体会话。","Command unavailable in this session."));else if(!scanning)Scan();}
  catch{Notice(T("播放器未响应。","Playback failed."));}
 }
 void Gain(int n){
  int before=db.Number("xp");db.Put("xp",before+n);
  if(before/10!=(before+n)/10)db.Log("journal",T("升级啦！现在是 ","Reached level ")+(1+(before+n)/10));
 }
 void Report(string s){File.AppendAllText(Path.Combine(verify,"report.txt"),s+"\n");}
 async void CheckUI(){
  await Task.Delay(2300);await Measure("startup idle",5000);
  ShowPage(0);await Task.Delay(510);Snapshot(panel,"Chat");
  ShowPage(11);await Task.Delay(420);Snapshot(panel,"Settings");
  ShowPage(2);await Task.Delay(420);Snapshot(panel,"Reminders");
  var a=Alarm.Parse("2秒后提醒我抬头看看远处",DateTime.Now);a.Save(db);
  await Task.Delay(4100);
  Report(active.Contains(a.Id)?"alarm opened":"alarm not opened");
  if(alarmWindow!=null){Snapshot(alarmWindow,"Alert");Finish(a,true);alarmWindow.Close();}
  for(int i=1;i<11;i++){ShowPage(i);await Task.Delay(160);Snapshot(panel,"Page"+i);}
  panel.Hide();Act("celebrate");await Task.Delay(4200);
  GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
  await Measure("idle",9000);
  hidden=true;State();await Task.Delay(1250);await Measure("hidden",4200);
  Restore();await Task.Delay(2400);pet.Refresh();Report("restored="+(pet.MainWindowHandle!=IntPtr.Zero&&!pet.HasExited));
  if(local.Available){
   db.Put("provider",5);db.Put("model","Qwen2.5-0.5B");
   ShowPage(0);prompt.Text="请用一句话告诉我，春天有什么颜色？";Send();
   for(int i=0;i<160&&chatStop!=null;i++)await Task.Delay(100);
   Report("app chat saved reply="+(db.Entries("assistant").Count==1));
   if(db.Entries("assistant").Count==1)Snapshot(panel,"LocalChat");
  }
  ExitNow();
 }
 async Task Measure(string name,int ms){
  var host=Process.GetCurrentProcess();host.Refresh();pet.Refresh();
  var old=host.TotalProcessorTime+pet.TotalProcessorTime;
  var sw=Stopwatch.StartNew();await Task.Delay(ms);
  host.Refresh();pet.Refresh();
  Report(string.Format("{0} CPU {1:F2}% combined WS {2:F1} MiB private {3:F1} MiB, logical processors {4}",name,(host.TotalProcessorTime+pet.TotalProcessorTime-old).TotalMilliseconds*100/sw.ElapsedMilliseconds/Environment.ProcessorCount,(host.WorkingSet64+pet.WorkingSet64)/1048576.0,(host.PrivateMemorySize64+pet.PrivateMemorySize64)/1048576.0,Environment.ProcessorCount));
 }
 void Snapshot(Window w,string name){
  w.UpdateLayout();var bmp=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(w);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=File.Create(Path.Combine(verify,name+".png")))png.Save(f);
 }
}
}
