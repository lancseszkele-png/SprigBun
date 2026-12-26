using System;
using System.Linq;
namespace Sprig {
static class ReminderTests {
 static void Check(bool ok,string name){
  if(!ok)throw new Exception("Reminder test failed: "+name);
  Console.WriteLine("PASS "+name);
 }
 public static void Run(){
  var d=new DateTime(2026,12,25,19,55,0);
  Check(Alarm.Parse("下周三 08:05:06 提醒我交作业",d).At==new DateTime(2026,12,30,8,5,6),"next Wednesday with seconds");
  Check(Alarm.Parse("每周五晚上七点提醒我上课",d).At==new DateTime(2027,1,1,19,0,0),"weekly after today's time");
  Check(Alarm.Parse("明天中午十一点半提醒我做饭",d).At.Hour==11,"11:30 near noon");
  Check(Alarm.Parse("明天 09:00 提醒我读《一小时》第一章",d).Title=="读《一小时》第一章","title preserved");
  foreach(string text in new[]{"下周三提醒我交作业","明天八点提醒我喝水","12:90提醒我学习","13:1提醒我吃饭","明天晚上十二点提醒我喝水","0分钟后提醒我走路","明天 15:20:61 提醒我上课"}){
   bool asked=false;try{Alarm.Parse(text,d);}catch(FormatException){asked=true;}Check(asked,"reject ambiguous or invalid "+text);
  }
  using(var db=new Store(":memory:")){
   var jan=Alarm.Parse("每月三十一号上午九点提醒我交作业",new DateTime(2028,1,1));
   jan.Save(db);jan.End(db,true,jan.At);
   var feb=Alarm.Load(db).Single();
   Check(feb.At==new DateTime(2028,2,29,9,0,0)&&feb.Next(feb.At).Day==31,"monthly recovery after leap day");
  }
  using(var db=new Store(":memory:")){
   var now=d.AddMilliseconds(673);
   var timer=Alarm.Parse("每隔1分钟提醒我喝水",now);timer.Save(db);
   var r=Alarm.Load(db).Single();
   Check(!r.IsDue(now.AddMilliseconds(59999))&&r.IsDue(now.AddSeconds(60)),"subsecond precision through SQLite");
   r.Snooze(db,now.AddSeconds(60),5);
   var due=Alarm.Load(db).Single();
   Check(!due.IsDue(now.AddSeconds(359))&&due.IsDue(now.AddSeconds(360)),"persisted snooze");
   Check(due.End(db,true,now.AddSeconds(360))&&Alarm.Load(db).Single().At==now.AddSeconds(420),"coalesce missed intervals");
   Check(!r.End(db,true,now.AddSeconds(361))&&db.Entries("done").Count==1,"reject stale duplicate completion");
  }
  using(var db=new Store(":memory:")){
   var plan=new Alarm{Plan=25,Title="Focus"};plan.SetTimer(d,1500);plan.Save(db);
   Check(plan.End(db,true,d.AddMinutes(25))&&!plan.End(db,true,d.AddMinutes(26))&&db.Number("minutes")==25,"focus credit once");
  }
 }
}
}
