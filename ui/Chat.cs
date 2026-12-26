using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Speech.Recognition;
using System.Diagnostics;
using Forms=System.Windows.Forms;
namespace Sprig {
partial class Hub {
 SpeechRecognitionEngine rec;
 TextBox prompt;
 TextBlock response;
 bool listening;
 Button VoiceButton(){
  var b=B(T("按住说话","Hold to talk"),()=>{});
  b.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(!On("voice")){Notice(T("请在设置中启用按住说话。","Enable voice input in Settings."));return;}
   if(listening)return;
   try{
    var r=new SpeechRecognitionEngine();rec=r;r.LoadGrammar(new DictationGrammar());
    r.SetInputToDefaultAudioDevice();listening=true;
    string spoken="";
    r.SpeechRecognized+=(a,f)=>spoken+=f.Result.Text;
    r.RecognizeCompleted+=(a,f)=>Dispatcher.BeginInvoke(new Action(()=>{
     if(rec==r){rec=null;listening=false;}
     r.Dispose();if(quitting)return;
     if(spoken==""){Notice(T("没有听清","Not recognized"));return;}
     if(page==0)prompt.Text=spoken;else Notice(spoken);
    }));
    r.RecognizeAsync(RecognizeMode.Multiple);b.CaptureMouse();b.Content=T("正在听…","Listening…");
   }catch{listening=false;if(rec!=null){rec.Dispose();rec=null;}Notice(T("本机缺少可用的语音识别包或麦克风权限。","Speech pack or microphone unavailable."));}
  };
  Action stop=()=>{if(rec!=null&&listening){listening=false;rec.RecognizeAsyncStop();}b.Content=T("按住说话","Hold to talk");};
  b.PreviewMouseLeftButtonUp+=(s,e)=>stop();b.LostMouseCapture+=(s,e)=>stop();
  return b;
 }
 void Talk(){
  var badge=L(Name+"    ·    "+Chat.Providers[db.Number("provider")],14,true,Accent);
  response=L(db.Get("last",T("我在呢。想聊聊天，还是让我帮你记件事？","I'm here. Want to talk or set a reminder?")),17);
  var wrap=new ScrollViewer{Content=response,MaxHeight=146,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  prompt=Field("",2);prompt.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Return&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Send();}};
  var hero=Card(badge,wrap);
  hero.Background=Sage;
  var heroImage=new System.Windows.Media.Imaging.BitmapImage();
  using(var source=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Logo")){
   heroImage.BeginInit();heroImage.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;heroImage.DecodePixelWidth=204;heroImage.StreamSource=source;heroImage.EndInit();
  }
  var layout=new DockPanel();var drawing=new Image{Source=heroImage,Width=96,Height=104};
  DockPanel.SetDock(drawing,Dock.Right);layout.Children.Add(drawing);var inner=hero.Child;hero.Child=null;layout.Children.Add(inner);hero.Child=layout;
  Add(hero,Row(B(T("提醒喝水","Hydrate"),()=>prompt.Text="30分钟后提醒我喝水"),B(T("我要学习了","Study"),()=>{study=true;State();ShowPage(3);}),B(T("播放音乐","Play"),()=>Control("play"))),L(T("给 "+Name+" 留句话   ·   Enter 发送，Shift + Enter 换行","Message "+Name+"   ·   Enter to send"),13,false,Soft),prompt,Row(B(T("发送  ↵","Send  ↵"),Send,true),VoiceButton(),B(T("朗读","Read"),()=>Say(response.Text)),B(T("停止","Stop"),()=>{if(chatStop!=null)chatStop.Cancel();if(speaker!=null)speaker.SpeakAsyncCancelAll();})));
  H(T("本机对话记录","Local history"));
  var history=db.Run("select kind,body from log where kind in ('user','assistant') order by id desc limit 24");
  if(history.Count==0)Add(L(T("还没有聊天记录。可以先试试「今天好累」或「记一下周五还书」。","Try saying hello or setting a reminder."),14,false,Soft));
  foreach(var r in history)Add(L((r[0]=="user"?T("我","Me"):Name)+"    "+r[1],14,false,r[0]=="user"?Soft:Ink));
  Dispatcher.BeginInvoke(new Action(()=>prompt.Focus()));
 }
 string Mood(string s){
  if(Regex.IsMatch(s,"完成|庆祝|恭喜|太好了|congrat|you did",RegexOptions.IgnoreCase))return "celebrate";
  if(Regex.IsMatch(s,"累|抱抱|辛苦|tired|break",RegexOptions.IgnoreCase))return "cuddle";
  if(Regex.IsMatch(s,"晚安|睡觉|sleep"))return "sleep";
  if(Regex.IsMatch(s,"学习|读书|study"))return "read";return "wave";
 }
 async void Send(){
  var q=prompt.Text.Trim();if(q==""||chatStop!=null)return;
  prompt.Clear();var answer=response;
  string cmd=Regex.Replace(q,@"^(芽团[，, ]*)?(帮我|请)?","").TrimEnd('。','！','!','？','?');
  if(Regex.IsMatch(cmd,@"(提醒|叫我|叫醒|喊我|分钟后|小时后|秒后)")&&!cmd.Contains("音乐")){ParseAlarm(cmd);prompt.Text=cmd;return;}
  var fm=Regex.Match(cmd,@"^专注(\d+)分钟$");if(fm.Success){StartFocus(int.Parse(fm.Groups[1].Value));return;}
  if(cmd.StartsWith("记一下")||cmd.StartsWith("便签")||cmd.StartsWith("待办")){
   var bodyText=Regex.Replace(cmd,@"^(记一下|便签|待办)[ ：:]*","");if(bodyText!=""){db.Log(cmd.StartsWith("待办")?"task":"note",bodyText);answer.Text=T("收好啦。","Saved.");}return;
  }
  if(cmd=="现在几点"||cmd=="几点了"||cmd=="今天几号"||cmd=="time"){answer.Text=DateTime.Now.ToString("F");return;}
  if(Regex.IsMatch(cmd,"内存|CPU|磁盘|电池",RegexOptions.IgnoreCase)){answer.Text=await Permission.Stats();return;}
  if(cmd.StartsWith("打开")){Launch(cmd.Substring(2).Trim());return;}
  if(cmd.StartsWith("找")||cmd.StartsWith("搜索")){
   string term=cmd.ToLower().Contains("pdf")?".pdf":Regex.Replace(cmd,@"^(找一下|找|搜索)","").Trim();
   await Search(term,answer);return;
  }
  if(Regex.IsMatch(cmd,@"^(声音|音量|把音量|静音)")){
   var level=Regex.Match(cmd,@"(\d{1,3})%");if(level.Success&&int.Parse(level.Groups[1].Value)<=100)ChangeVolume(0,false,int.Parse(level.Groups[1].Value));
   else if(cmd=="静音")ChangeVolume(0,true);else if(cmd.Contains("小")||cmd.Contains("大"))ChangeVolume(cmd.Contains("小")?-5:5);
   else Notice(T("请用 0–100% 指定音量","Enter 0–100%"));return;
  }
  if(cmd.Contains("音乐")&&cmd.Contains("后")){
   var timer=Regex.Match(Alarm.Normal(cmd),@"(\d+)(分钟|小时)后");if(timer.Success)SchedulePause((int.Parse(timer.Groups[1].Value)*(timer.Groups[2].Value=="小时"?60:1)).ToString());return;
  }
  if(cmd.Contains("收藏歌单")){Favorites();return;}
  if(cmd.StartsWith("播放")&&cmd.Length>2&&cmd!="播放音乐"){PlayLocal(cmd.Substring(2).Trim());return;}
  if(Regex.IsMatch(cmd,@"^(播放音乐|放音乐|暂停一下音乐|暂停音乐|暂停|上一首|下一首|play|pause|next|previous)$")){
   Control(cmd=="下一首"||cmd=="next"?"next":cmd=="上一首"||cmd=="previous"?"prev":cmd.Contains("暂停")||cmd=="pause"?"pause":"play");ShowPage(1);return;
  }
  if(cmd.StartsWith("我要学习")||cmd=="学习模式"){
   study=true;State();answer.Text=cmd.Contains("音乐")?T("建议轻柔的纯音乐。请在音乐页选择本地歌曲或兼容播放器。","Try a soft instrumental in Music."):T("那我陪你一起学习吧。","Let's study together.");return;
  }
  var calc=Regex.Match(cmd,@"^(?:计算)?\s*(-?\d+(?:\.\d+)?)\s*([+\-*/×÷])\s*(-?\d+(?:\.\d+)?)$");
  if(calc.Success){
   double a=double.Parse(calc.Groups[1].Value),b=double.Parse(calc.Groups[3].Value);string op=calc.Groups[2].Value;
   answer.Text=(op=="+"?a+b:op=="-"?a-b:op=="*"||op=="×"?a*b:a/b).ToString();return;
  }
  var unit=Regex.Match(cmd,@"^(\d+(?:\.\d+)?)\s*(km|kg|cm|公里|千克|厘米)$",RegexOptions.IgnoreCase);
  if(unit.Success){var u=unit.Groups[2].Value.ToLower();double x=double.Parse(unit.Groups[1].Value);answer.Text=u=="kg"||u=="千克"?x*1000+" g":u=="km"||u=="公里"?x*1000+" m":x/100+" m";return;}
  int p=db.Number("provider");
  if(p==0){answer.Text=Chat.Offline(q,english);Act(Mood(q+answer.Text));SaveChat(q,answer.Text,"offline");return;}
  string url=Chat.Urls[p];if(p==4)url=db.Get("url");
  if(p!=5&&!Chat.Valid(url))return;
  string model=db.Get("model");
  var messages=new List<object>();
  messages.Add(new{role="system",content="You are "+Name+", a gentle, playful forest rabbit. Reply briefly in the user's language. No tools or device access. Never claim an action was performed. "+db.Get("persona")+" User nickname: "+db.Get("nick")+" Preferences: "+db.Get("memo")});
  string channel=p+"/"+model+"/"+url;
  if(On("history",true)&&db.Get("channel")==channel)foreach(var r in db.Run("select kind,body from log where kind in ('assistant','user') and id>"+db.Number("boundary")+" order by id desc limit 12").AsEnumerable().Reverse())messages.Add(new{role=r[0],content=r[1]});
  messages.Add(new{role="user",content=q});
  chatStop=new CancellationTokenSource(TimeSpan.FromSeconds(90));
  Act("think");answer.Text="…";
  try{
   if(p==5)url=await local.Start(chatStop.Token);
   var result=await Chat.Stream(url,model,p==5?local.Auth:Vault.Read(url),messages,text=>answer.Text=text,chatStop.Token);
   if(quitting)return;
   SaveChat(q,result,channel);Act(Mood(q+result));if(On("tts"))Say(result);
  }catch{if(!quitting){answer.Text=T("对话已停止或模型不可用。请检查模型名、接口和密钥。其他功能仍可用。","Stopped or unreachable. Check model, endpoint and credentials.");Act("ears");}}
  finally{chatStop.Dispose();chatStop=null;}
 }
 void SaveChat(string q,string answer,string channel){
  if(!On("history",true))return;
  db.Atomic(()=>{
   if(db.Get("channel")!=channel){db.Put("channel",channel);db.Put("boundary",db.Run("select coalesce(max(id),0) from log")[0][0]);}
   db.Log("user",q);db.Log("assistant",answer);db.Put("last",answer);
  });
  if(panel.IsVisible&&page==0)ShowPage(0);
 }
 void Launch(string name){
  try{Permission.Open(name,db,v=>Ask(T("确认打开？","Open this item?")+"\n"+v));}
  catch{Notice(T("未授权或不可用，请先在电脑助手中绑定应用。","Authorize this app in Assistant first."));}
 }
 async Task Search(string term,TextBlock label){
  string path=db.Get("folder");if(path==""||term.Trim()==""){Notice(T("请先在电脑助手授权文件夹，并填写文件名。","Choose a folder and search term in Assistant."));return;}
  try{label.Text=await Task.Run(()=>Permission.Find(path,term));}catch{Notice(T("无法访问目录","Folder unavailable"));}
 }
 void Assistant(){
  var stats=L("",15,true,Accent);
  Add(stats,B(T("查询 CPU、内存、电量与磁盘","Check CPU, RAM, battery and storage"),async()=>stats.Text=await Permission.Stats()),L(DateTime.Now.ToString("F")));
  H(T("快捷打开 · 每次确认","Open with confirmation"));
  var links=new WrapPanel();
  foreach(string k in Permission.Apps.Keys.Concat(db.Run("select substr(k,5) from kv where k like 'app.%'").Select(r=>r[0]))){string key=k;links.Children.Add(B(key,()=>Launch(key)));}
  var alias=Field();var address=Field("https://");
  Add(links,L(T("自定义名称，如 Blender、微信、网易云音乐","Display name for app, folder or site")),alias,
   Row(B(T("绑定程序","Select .exe"),()=>{var op=new Microsoft.Win32.OpenFileDialog{Filter="Program|*.exe"};if(op.ShowDialog()==true)Bind(alias.Text,op.FileName);}),
   B(T("绑定目录","Bind folder"),()=>{using(var d=new Forms.FolderBrowserDialog())if(d.ShowDialog()==Forms.DialogResult.OK)Bind(alias.Text,d.SelectedPath);}),
   B(T("移除绑定","Forget"),()=>{db.Run("delete from kv where k="+Store.Q("app."+alias.Text));ShowPage(10);})),
   address,B(T("保存 HTTPS 网站","Bind HTTPS website"),()=>{if(Permission.AllowedUrl(address.Text))Bind(alias.Text,address.Text);}));
  H(T("文件名搜索 · 最多 30 项","Filename search · up to 30"));
  var term=Field();var label=L("");
  Add(L(db.Get("folder",T("未授权目录","No folder selected"))),Row(B(T("授权目录","Choose folder"),()=>{using(var d=new Forms.FolderBrowserDialog())if(d.ShowDialog()==Forms.DialogResult.OK){db.Put("folder",d.SelectedPath);ShowPage(10);}}),B(T("撤销","Revoke"),()=>{db.Put("folder","");ShowPage(10);})),term,B(T("搜索","Search"),async()=>await Search(term.Text,label)),label);
 }
 void Bind(string key,string value){
  if(key.Trim()==""||Permission.Apps.ContainsKey(key)){Notice(T("请换个名称","Choose a different name"));return;}
  db.Put("app."+key.Trim(),value);ShowPage(10);
 }
}
}
