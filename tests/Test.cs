using System;
using System.IO;
using System.Linq;
using System.Threading;
namespace Sprig {
class Test {
 static void Check(bool v,string label){Console.WriteLine((v?"PASS ":"FAIL ")+label);if(!v)throw new Exception(label);}
 [STAThread] public static void Main(){
  ReminderTests.Run();
  var d=new DateTime(2026,12,25,19,55,0);
  Check(Alarm.Parse("每天中午十二点提醒我吃饭",d).At==new DateTime(2026,12,26,12,0,0),"daily");
  Check(Alarm.Parse("每周一到周五下午三点提醒我学英语",d).At==new DateTime(2026,12,28,15,0,0),"weekday");
  Check(Alarm.Parse("明天早上七点叫我起床",d).At==new DateTime(2026,12,26,7,0,0),"tomorrow");
  Check(Alarm.Parse("每隔一小时提醒我喝水",d).Next(d.AddHours(7))==d.AddHours(8),"interval skip");
  Check(Alarm.Parse("晚上八点提醒我背英语单词",d).At.Hour==20,"PM");
  Check(Alarm.Parse("30分钟后提醒我关电脑",d).Title=="关电脑","reminder text only");
  bool ambiguous=false;try{Alarm.Parse("下周三提醒我交作业",d);}catch(FormatException){ambiguous=true;}Check(ambiguous,"ask for missing time");
  var tmp=Path.GetTempFileName();
  using(var db=new Store(tmp)){
   var a=Alarm.Parse("每周五晚上八点提醒我复习",d);a.Save(db);a.End(db,true,d.AddMinutes(5));
   Check(Alarm.Load(db)[0].At==new DateTime(2027,1,1,20,0,0),"weekly rollover");
   db.Log("note","'');drop table log;--");Check(db.Entries("note").Count==1,"SQL text");
   Alarm.Parse("2秒后提醒我测试",DateTime.Now).Save(db);
  }
  Thread.Sleep(2130);
  using(var db=new Store(tmp)){
   Check(Alarm.Load(db).Any(a=>a.Title=="测试"&&a.Due<=DateTime.Now),"due after restart");
  }
  File.Delete(tmp);
  if(Environment.GetEnvironmentVariable("BUN_ADDON_TEST")=="1"){
   using(var local=new LocalModel())using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(40))){
    var url=local.Start(cts.Token).GetAwaiter().GetResult();
    var msgs=new System.Collections.Generic.List<object>{new{role="user",content="简单打个招呼，最多十个字。"}};
    int chunks=0;string answer=Chat.Stream(url,"Qwen2.5-0.5B",local.Auth,msgs,s=>chunks++,cts.Token).GetAwaiter().GetResult();
    Check(chunks>1&&answer.Length>0,"on-demand CPU model, "+chunks+" streamed chunks");
   }
  }
  if(Environment.GetEnvironmentVariable("BUN_LLM_TEST")=="1"){
   var messages=new System.Collections.Generic.List<object>{new {role="system",content="你是森林小兔子芽团。用中文回复，最多15个字。"},new{role="user",content="我今天终于完成作业了。请鼓励我。"}};
   int chunks=0;
   using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(50))){
    string answer=Chat.Stream("http://127.0.0.1:18862/v1/chat/completions","sprig-test","",messages,x=>chunks++,cts.Token).GetAwaiter().GetResult();
    Check(answer.Length>0 && chunks>1,"Local streamed model reply: "+chunks+" chunks, "+answer.Length+" characters");
   }
  }
  Check(!Chat.Valid("http://example.org/v1/chat/completions") && !Chat.Valid("https://example.org/?key=test") && Chat.Valid(Chat.Urls[1]),"endpoint policy");
  if(Environment.GetEnvironmentVariable("BUN_MEDIA_TEST")=="1")Media();
 }
 static void Media(){
  var f=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
  using(var bin=new BinaryWriter(File.Create(f))){
   bin.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));bin.Write(160036);bin.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));bin.Write(16);bin.Write((short)1);bin.Write((short)1);bin.Write(8000);bin.Write(16000);bin.Write((short)2);bin.Write((short)16);bin.Write(System.Text.Encoding.ASCII.GetBytes("data"));bin.Write(160000);bin.Write(new byte[160000]);
  }
  try{using(var player=new Audio()){
   player.Open(new[]{f});
   Action wait=()=>{for(int i=0;i<45;i++){System.Windows.Forms.Application.DoEvents();Thread.Sleep(25);}var scan=player.Scan();while(!scan.IsCompleted){System.Windows.Forms.Application.DoEvents();Thread.Sleep(20);}scan.GetAwaiter().GetResult();};
   wait();wait();Check(player.Playing&&player.Position>0,"WMP COM play, position advances");
   var pause=player.PauseToken;Check(player.MatchesPause(pause),"pause token matches only active player");
   player.Control("pause").Wait();wait();double p=player.Position;wait();
   Check(!player.Playing&&Math.Abs(p-player.Position)<.05,"WMP pause stable");
   player.Control("play").Wait();wait();Check(player.Playing&&player.Position>p,"WMP resume");
   player.Choice="";Check(!player.MatchesPause(pause),"source switch invalidates timer");
   Console.WriteLine("GSMTC "+(player.Error==""?"available":player.Error));
   Check(Volume.Change()>=0,"Core Audio read only");
  }}finally{File.Delete(f);}
 }
}
}
