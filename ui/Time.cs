using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
namespace Sprig {
partial class Hub {
 Window alarmWindow;
 Stopwatch watch=new Stopwatch();
 string RepeatName(string s){
  if(s.StartsWith("sec:"))return T("每 ","Every ")+s.Substring(4)+T(" 秒"," sec");
  if(s.StartsWith("monthly"))return T("每月","Monthly")+(s.Contains(":")?" "+s.Split(':')[1]+T(" 日（短月取月末）"," (last day for shorter months)"):"");
  return new Dictionary<string,string>{{"once",T("一次","Once")},{"daily",T("每天","Daily")},{"weekly",T("每周","Weekly")},{"weekday",T("工作日","Weekdays")}}[s];
 }
 bool Confirm(Alarm a){
  if(!Ask(a.Title+"\n\n"+Alarm.Stamp(a.At)+"   ·   "+RepeatName(a.Repeat)+"\n\n"+T("确认保存？关机、休眠和退出期间不会弹窗。","Save? Requires an awake PC and a running app.")))return false;
  if(a.Id!=0&&active.Contains(a.Id)){Notice(T("提醒已到期，请先处理弹窗。","Please address the active reminder first."));return false;}
  db.Atomic(()=>{a.Save(db);if(a.Plan>0)db.Put("focus",a.Id);});
  if(a.Plan>0)State();
  Notice(T("已保存  ","Saved  ")+Alarm.Stamp(a.At));return true;
 }
 void ParseAlarm(string text){
  try{var a=Alarm.Parse(text,DateTime.Now);if(Confirm(a)&&page==2){ShowPage(2);Notice(T("已保存  ","Saved  ")+Alarm.Stamp(a.At));}}
  catch(FormatException ex){Notice(ex.Message);}catch(ArgumentException){Notice(T("日期或时间不正确。","Invalid date or time."));}catch(OverflowException){Notice(T("时间超出范围。","Time out of range."));}
 }
 void Finish(Alarm a,bool done){
  if(!a.End(db,done,DateTime.Now))return;
  if(a.Plan>0)study=false;
  if(done){Gain(a.Plan>0?5:2);Act("celebrate");}else State();
 }
 void Alert(Alarm a){
  active.Add(a.Id);hidden=false;Act("alert");
  var w=Shell(386,248);alarmWindow=w;
  w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;
  var screen=Forms.Screen.FromPoint(new System.Drawing.Point(px+height/3,py+height/2)).WorkingArea;
  var p=new StackPanel{Margin=new Thickness(20,13,15,9)};
  p.Children.Add(L("SprigBun    ·    "+a.Due.ToString("MM/dd   HH:mm:ss"),13,true,Accent));
  var title=L(a.Title,20,true);p.Children.Add(new ScrollViewer{Content=title,Height=95,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  p.Children.Add(Row(B(T("完成","Done"),()=>{Finish(a,true);w.Close();},true),
   B(T("稍后 5 分钟","+5 min"),()=>{a.Snooze(db,DateTime.Now,5);w.Close();}),
   B(T("取消","Cancel"),()=>{if(a.Repeat=="once"||Ask(T("停止这项重复提醒？","Cancel this series?"))){Finish(a,false);w.Close();}})));
  w.Content=Frame(p);
  w.Closed+=(s,e)=>{active.Remove(a.Id);alarmWindow=null;nextAlert=DateTime.Now.AddSeconds(2);if(!quitting&&panel!=null&&panel.IsVisible&&(page==2||page==3))ShowPage(page);};
  w.SourceInitialized+=(s,e)=>{
   var source=PresentationSource.FromVisual(w);
   var dpi=source.CompositionTarget.TransformToDevice.M11;
   w.Left=Math.Max(screen.Left/dpi,Math.Min(px/dpi-w.Width+28,screen.Right/dpi-w.Width));
   w.Top=Math.Max(screen.Top/dpi,Math.Min(py/dpi,screen.Bottom/dpi-w.Height));
  };
  w.Show();if(On("sound",true)&&verify=="")System.Media.SystemSounds.Asterisk.Play();
  if(On("speakAlarm"))Say(a.Title);
 }
 void Reminders(){
  var input=Field();
  Add(input,Row(B(T("解析并确认","Review reminder"),()=>ParseAlarm(input.Text),true),
    B(T("喝水","Hydrate"),()=>input.Text="每隔一小时提醒我喝水"),
    B(T("护眼","Eyes"),()=>input.Text="每隔20分钟提醒我看远处"),
    B(T("睡觉","Bedtime"),()=>input.Text="每天晚上十点半提醒我睡觉"),
    B(T("活动","Move"),()=>input.Text="每隔45分钟提醒我起来活动")),
   L(T("如「每周一到周五下午三点提醒我学英语」。关机、休眠、退出或勿扰时不会弹窗。","Chinese time parser. Alerts wait while asleep, closed or silenced."),13,false,Soft));
  var all=Alarm.Load(db);
  var due=L("",14,true,Accent);
  update=()=>{due.Text=all.Count==0?T("暂时没有提醒","No reminders"):T("距离下次提醒   ","Next in   ")+(!all[0].IsDue(DateTime.Now)?all[0].Left(DateTime.Now).ToString(@"d\.hh\:mm\:ss"):T("已到时间","Due"));};
  update();Add(due);
  var date=new DatePicker{SelectedDate=DateTime.Today,Margin=new Thickness(0,5,10,5),Width=154,FontSize=14};
  var clock=Field("09:00");clock.Width=100;
  var repeat=Select(english?new[]{"Once","Daily","Weekly","Weekdays","Monthly","Interval"}:new[]{"一次","每日","每周","工作日","每月","自定义间隔"});repeat.Width=119;
  var seconds=Field("3600");seconds.Width=112;
  var interval=Row(L(T("每隔  ","Every  ")),seconds,L(T("  秒"," seconds")));interval.Visibility=Visibility.Collapsed;
  repeat.SelectionChanged+=(sender,args)=>interval.Visibility=repeat.SelectedIndex==5?Visibility.Visible:Visibility.Collapsed;
  var heading=L(T("指定日期和时间","Choose a date and time"),16,true,Accent);
  Alarm editing=null;
  Add(heading,Row(date,clock,repeat),interval,B(T("用上方内容保存","Save text above"),()=>{
   TimeSpan at;
   if(!date.SelectedDate.HasValue||!TimeSpan.TryParseExact(clock.Text.Trim(),new[]{@"h\:mm",@"hh\:mm",@"h\:mm\:ss",@"hh\:mm\:ss"},CultureInfo.InvariantCulture,out at)||at.TotalDays>=1||at.TotalMinutes<0||input.Text.Trim()==""){Notice(T("填写提醒内容和时间","Enter reminder and time"));return;}
   var d=date.SelectedDate.Value.Date+at;
   if(d<=DateTime.Now){Notice(T("请选择未来的时间","Choose a future time"));return;}
   if(repeat.SelectedIndex==3&&((int)d.DayOfWeek==0||(int)d.DayOfWeek==6)){Notice(T("请选择工作日","Choose a weekday"));return;}
   if(TimeZoneInfo.Local.IsAmbiguousTime(d)||TimeZoneInfo.Local.IsInvalidTime(d)){Notice(T("请选择有效且唯一的当地时间","Choose an unambiguous local time"));return;}
   int step=0;
   if(repeat.SelectedIndex==5&&(!int.TryParse(seconds.Text,out step)||step<1)){Notice(T("间隔需为正整数秒。","Enter a positive interval in seconds."));return;}
   string monthly=editing!=null&&editing.Repeat.StartsWith("monthly:")&&editing.At.Date==d.Date?editing.Repeat:"monthly:"+d.Day;
   var a=new Alarm{Id=editing==null?0:editing.Id,At=d,Title=input.Text.Trim(),Repeat=new[]{"once","daily","weekly","weekday",monthly,"sec:"+step}[repeat.SelectedIndex]};
   if(Confirm(a)){ShowPage(2);Notice(Alarm.Stamp(a.At));}
  }));
  Add(B(T("清空并新建","Clear and start over"),()=>ShowPage(2)));
  H(T("所有提醒","All reminders"));
  var filter=new CheckBox{Content=T("仅看所选日期到期的下一次提醒","Filter next occurrences by selected date"),Foreground=Ink,Margin=new Thickness(0,3,0,5)};
  var cards=new StackPanel();
  Add(filter,cards);
  foreach(var a in all){
   var buttons=Row();
   if(!active.Contains(a.Id)){
    if(a.Plan==0)buttons.Children.Add(B(T("修改","Edit"),()=>{
     editing=a;input.Text=a.Title;date.SelectedDate=a.At.Date;clock.Text=a.At.ToString("HH:mm:ss");repeat.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{"once","daily","weekly","weekday","monthly","sec"},a.Repeat.Split(':')[0]));
     if(a.Repeat.StartsWith("sec:"))seconds.Text=a.Repeat.Substring(4);
     heading.Text=T("编辑中 · 保存会替换原提醒","Editing · save to replace the reminder");input.Focus();input.BringIntoView();
    }));
    buttons.Children.Add(B(T("删除","Remove"),()=>{if(!active.Contains(a.Id)&&Ask(T("删除提醒？","Delete reminder?"))&&!active.Contains(a.Id)){Finish(a,false);ShowPage(2);}}));
   }
   cards.Children.Add(Card(L(a.Title,16,true),L(Alarm.Stamp(a.Due)+"   ·   "+RepeatName(a.Repeat),13,false,Soft),buttons));
  }
  Action refresh=()=>{
   for(int i=0;i<all.Count;i++)cards.Children[i].Visibility=filter.IsChecked!=true||all[i].Due.Date==date.SelectedDate?Visibility.Visible:Visibility.Collapsed;
  };
  filter.Click+=(s,e)=>refresh();date.SelectedDateChanged+=(s,e)=>refresh();
  H(T("完成记录","Completed"));foreach(var r in db.Entries("done",10))Add(L(r[2]+"  "+r[1]));
 }
 string[,] words={{"sprout","嫩芽","A small sprout reaches for the sun."},{"meadow","草地","We walked across the meadow."},{"curious","好奇的","Stay curious about the world."},{"gentle","温柔的","A gentle breeze moves the leaves."},{"whisper","低语","I heard a whisper in the trees."},{"shelter","庇护所","We found shelter from the rain."},{"patient","耐心的","Be patient with yourself."},{"glow","微光","Lanterns glow after sunset."},{"steady","平稳的","Keep a steady pace."},{"promise","承诺","Keep the promises you make."},{"wander","漫步","Let's wander through the forest."},{"thrive","茁壮成长","Plants thrive in this garden."}};
 int word;
 void StartFocus(int min){
  if(min<1||min>180||db.Get("focus")!=""){Notice(T("已有专注计时，或时长不在 1–180 分钟内。","A timer exists or minutes out of range."));return;}
  var a=new Alarm{Title=T("专注结束，休息一下吧","Focus complete. Take a break."),Plan=min};a.SetTimer(DateTime.Now,min*60);
  if(Confirm(a)){ShowPage(3);Notice(Alarm.Stamp(a.At));}
 }
 void StudyPage(){
  var timer=L("",21,true,Accent);var current=Alarm.Load(db).FirstOrDefault(a=>a.Plan>0);
  var count=L("",14,true);
  update=()=>{timer.Text=current==null?T("今天想专注多久？","Ready to focus?"):(!current.IsDue(DateTime.Now)?current.Left(DateTime.Now).ToString(@"hh\:mm\:ss"):T("时间到","Time up"));count.Text=watch.Elapsed.ToString(@"hh\:mm\:ss");};update();
  Add(Card(timer,L(T("累计完成 ","Completed ")+db.Number("minutes")+T(" 分钟"," minutes")),
   Row(B(T("专注 25 分","25 min"),()=>StartFocus(25),true),B("5 min",()=>StartFocus(5)),B(Study?T("结束学习","End study"):T("安静自习","Quiet study"),()=>{
    if(current!=null){if(active.Contains(current.Id)||!Ask(T("取消专注计时？","Cancel focus?"))||active.Contains(current.Id))return;Finish(current,false);study=false;}else study=!study;State();ShowPage(3);
   }))),Row(count,B(T("正计时 / 暂停","Start / pause"),()=>{if(watch.IsRunning)watch.Stop();else watch.Start();}),B(T("清零","Reset"),()=>watch.Reset())));
  H(T("每日一句","Daily sentence"));string daily=words[DateTime.Today.DayOfYear%words.GetLength(0),2];
  Add(Card(L(daily,16,true),Row(B(T("朗读","Listen"),()=>Say(daily)),VoiceButton(),L(T("松开查看识别结果","Release to transcribe"),12))));
  H(T("英语闪卡","Vocabulary"));
  var meaning=L("…",15,false,Accent);var w=words[word,0];
  Add(Card(L(w,23,true),meaning,Row(B(T("翻面","Reveal"),()=>meaning.Text=words[word,1]+"\n"+words[word,2]),B(T("收藏","Save"),()=>{db.Put("star"+word,1);ShowPage(3);}),B(T("不熟悉","Review"),()=>{db.Put("wrong"+word,1);ShowPage(3);}),B(T("掌握了","Got it"),()=>{db.Put("wrong"+word,0);word=(word+1)%words.GetLength(0);ShowPage(3);},true))));
  for(int i=0;i<words.GetLength(0);i++)if(On("star"+i)||On("wrong"+i)){int j=i;Add(B((On("wrong"+i)?"↻  ":"★  ")+words[i,0],()=>{word=j;ShowPage(3);}));}
  H(T("考试日期与课程计划","Exam & study plan"));
  DateTime exam;DateTime.TryParse(db.Get("exam"),out exam);
  var when=new DatePicker{SelectedDate=exam.Year>2000?exam:DateTime.Today};var plan=Field(db.Get("plan"),3);
  Add(when,plan,B(T("保存","Save"),()=>{if(when.SelectedDate.HasValue)db.Put("exam",when.SelectedDate.Value.ToString("yyyy-MM-dd"));db.Put("plan",plan.Text);ShowPage(3);}));
  if(exam>=DateTime.Today)Notice(T("距考试 ","Exam in ")+(exam-DateTime.Today).Days+T(" 天"," days"));
 }
}
}
