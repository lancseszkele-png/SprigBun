using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Sprig {
sealed class Store : IDisposable {
 const string L="winsqlite3.dll";
 [DllImport(L)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string file,out IntPtr db);
 [DllImport(L)] static extern int sqlite3_close(IntPtr db);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Callback(IntPtr p,int n,IntPtr values,IntPtr names);
 [DllImport(L)] static extern int sqlite3_exec(IntPtr db,byte[] sql,Callback cb,IntPtr arg,IntPtr error);
 IntPtr handle;
 public Store(string file){
  if(sqlite3_open16(file,out handle)!=0)throw new Exception("无法打开 SQLite");
  Run(@"pragma busy_timeout=2000;pragma secure_delete=on;
  create table if not exists kv(k text primary key,v text);
  create table if not exists alarms(id integer primary key,title text,at text,repeat text,delay text default '',plan integer default 0);
  create table if not exists log(id integer primary key,kind text,body text,created text default (datetime('now','localtime')));");
  var columns=Run("pragma table_info(alarms)").Select(r=>r[1]).ToList();
  foreach(string name in new[]{"atTicks","delayTicks"})if(!columns.Contains(name))
   Run("alter table alarms add column "+name+" integer not null default 0");
 }
 static string Read(IntPtr p){
  if(p==IntPtr.Zero)return "";int n=0;while(Marshal.ReadByte(p,n)!=0)n++;
  byte[] data=new byte[n];Marshal.Copy(p,data,0,n);return Encoding.UTF8.GetString(data);
 }
 public List<string[]> Run(string sql){
  var rows=new List<string[]>();
  Callback cb=delegate(IntPtr p,int n,IntPtr vals,IntPtr names){
   var row=new string[n];for(int i=0;i<n;i++)row[i]=Read(Marshal.ReadIntPtr(vals,i*IntPtr.Size));rows.Add(row);return 0;};
  if(sqlite3_exec(handle,Encoding.UTF8.GetBytes(sql+"\0"),cb,IntPtr.Zero,IntPtr.Zero)!=0)throw new Exception("SQLite 写入或读取失败");
  return rows;
 }
 public static string Q(string s){return "'"+(s??"").Replace("\0","").Replace("'","''")+"'";}
 public string Get(string k,string fallback=""){var r=Run("select v from kv where k="+Q(k));return r.Count==0?fallback:r[0][0];}
 public int Number(string k,int def=0){int i;return int.TryParse(Get(k),out i)?i:def;}
 public void Put(string k,object v){Run("insert or replace into kv values("+Q(k)+","+Q(v.ToString())+")");}
 public void Log(string kind,string s){Run("insert into log(kind,body) values("+Q(kind)+","+Q(s)+")");}
 public List<string[]> Entries(string kind,int count=100){return Run("select id,body,created from log where kind="+Q(kind)+" order by id desc limit "+count);}
 public void Atomic(Action task){
  Run("begin immediate");try{task();Run("commit");}catch{Run("rollback");throw;}
 }
 public void Dispose(){if(handle!=IntPtr.Zero)sqlite3_close(handle);handle=IntPtr.Zero;}
}
sealed class Alarm {
 public long Id;
 public string Title,Repeat="once";
 public DateTime At,Delay;
 public int Plan;
 // Clock times follow the user's local zone. Timers and snoozes keep an instant.
 DateTime atUtc,delayUtc;
 public DateTime Due{get{return Delay==DateTime.MinValue?At:Delay;}}
 static DateTime Instant(DateTime d){
  if(d.Kind!=DateTimeKind.Unspecified)return d.ToUniversalTime();
  return Wall(d).ToUniversalTime();
 }
 DateTime Deadline{get{return delayUtc!=DateTime.MinValue?delayUtc:Delay!=DateTime.MinValue?Instant(Delay):atUtc!=DateTime.MinValue?atUtc:Instant(At);}}
 public bool IsDue(DateTime now){return Deadline<=Instant(now);}
 public TimeSpan Left(DateTime now){return Deadline-Instant(now);}
 public static string Stamp(DateTime d){return d.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}
 public static DateTime Wall(DateTime d){
  d=DateTime.SpecifyKind(d,DateTimeKind.Unspecified);
  while(TimeZoneInfo.Local.IsInvalidTime(d))d=d.AddMinutes(1);
  return d;
 }
 static DateTime ReadUtc(string ticks){return new DateTime(long.Parse(ticks,CultureInfo.InvariantCulture),DateTimeKind.Utc);}
 public static List<Alarm> Load(Store db){
  return db.Run("select id,title,at,repeat,delay,plan,atTicks,delayTicks from alarms").Select(r=>{
   var a=new Alarm{Id=long.Parse(r[0]),Title=r[1],Repeat=r[3],Plan=int.Parse(r[5]),atUtc=ReadUtc(r[6]),delayUtc=ReadUtc(r[7])};
   a.At=a.atUtc.Ticks==0?DateTime.Parse(r[2],CultureInfo.InvariantCulture):a.atUtc.ToLocalTime();
   a.Delay=a.delayUtc.Ticks>0?a.delayUtc.ToLocalTime():r[4]==""?DateTime.MinValue:DateTime.Parse(r[4],CultureInfo.InvariantCulture);
   return a;
  }).OrderBy(a=>a.Deadline).ThenBy(a=>a.Id).ToList();
 }
 public void SetTimer(DateTime now,int seconds){
  if(seconds<=0)throw new FormatException("间隔需要大于零");
  atUtc=Instant(now).AddSeconds(seconds);At=atUtc.ToLocalTime();
 }
 public void Snooze(Store db,DateTime now,int minutes){
  if(minutes<=0)throw new ArgumentOutOfRangeException("minutes");
  delayUtc=Instant(now).AddMinutes(minutes);Delay=delayUtc.ToLocalTime();
  Save(db);
 }
 public void Save(Store db){
  if(atUtc.Ticks==0&&Repeat.StartsWith("sec:"))atUtc=Instant(At);
  if(atUtc.Ticks==0)At=DateTime.SpecifyKind(At,DateTimeKind.Unspecified);
  if(Delay==DateTime.MinValue)delayUtc=DateTime.MinValue;
  string vals=Store.Q(Title)+","+Store.Q(Stamp(At))+","+Store.Q(Repeat)+","+Store.Q(Delay==DateTime.MinValue?"":Stamp(Delay))+","+Plan+","+atUtc.Ticks+","+delayUtc.Ticks;
  if(Id==0)Id=long.Parse(db.Run("insert into alarms(title,at,repeat,delay,plan,atTicks,delayTicks) values("+vals+");select last_insert_rowid()")[0][0]);
  else db.Run("insert or replace into alarms(id,title,at,repeat,delay,plan,atTicks,delayTicks) values("+Id+","+vals+")");
 }
 public DateTime Next(DateTime now){
  DateTime d=At;
  if(Repeat.StartsWith("sec:")){
   long step=long.Parse(Repeat.Substring(4))*TimeSpan.TicksPerSecond;
   var start=atUtc.Ticks==0?Instant(At):atUtc;
   return start.AddTicks(Math.Max(1L,(Instant(now)-start).Ticks/step+1)*step).ToLocalTime();
  }
  do {
   if(Repeat=="weekly")d=d.AddDays(7);
   else if(Repeat.StartsWith("monthly")){
    int day=Repeat.Contains(":")?int.Parse(Repeat.Split(':')[1]):At.Day;
    d=d.AddMonths(1);d=d.AddDays(Math.Min(day,DateTime.DaysInMonth(d.Year,d.Month))-d.Day);
   }else d=d.AddDays(1);
  }while(d<=now || (Repeat=="weekday" && (d.DayOfWeek==DayOfWeek.Sunday || d.DayOfWeek==DayOfWeek.Saturday)));
  // Keep the intended wall hour even if a single spring transition skips it.
  return d;
 }
 public bool End(Store db,bool done,DateTime now){
  bool applied=false;
  db.Atomic(()=>{
   var live=Load(db).FirstOrDefault(a=>a.Id==Id);
   if(live==null||live.Title!=Title||live.Repeat!=Repeat||live.Deadline!=Deadline||done&&!live.IsDue(now))return;
   if(done){
    db.Log("done",Title);
    if(Plan>0)db.Put("minutes",db.Number("minutes")+Plan);
   }
   if(Plan>0&&db.Get("focus")==Id.ToString())db.Put("focus","");
   if(Repeat=="once"||!done)db.Run("delete from alarms where id="+Id);
   else {
    At=Next(now);atUtc=Repeat.StartsWith("sec:")?Instant(At):DateTime.MinValue;
    Delay=delayUtc=DateTime.MinValue;
    Save(db);
   }
   applied=true;
  });
  return applied;
 }
 static string Digits(Match m){
  if(m.Length>6)throw new FormatException("数字过长，请用阿拉伯数字。");
  int v=0,u=0;
  foreach(char c in m.Value){
   if(c=='十'){v+=Math.Max(1,u)*10;u=0;}
   else if(c=='百'){v+=Math.Max(1,u)*100;u=0;}
   else u=u*10+"零一二三四五六七八九".IndexOf(c=='两'?'二':c=='〇'?'零':c);
  }return (v+u).ToString();
 }
 public static string Normal(string s){
  return Regex.Replace(s.Replace("半小时","30分钟").Replace("个小时","小时").Replace("星期","周"),@"[零〇一二三四五六七八九十百两]+(?=月|日|号|点|时|秒|分钟|小时|分|天|周)",Digits);
 }
 public static Alarm Parse(string raw,DateTime now){
  string source=Regex.Replace(raw.Trim(),@"^(?:请)?(?:帮我)?(?:设置一个|设置)?(?:提醒我|叫我)?\s*","");
  // Protect the reminder text from date and number conversion.
  var split=Regex.Match(source,@"提醒我|提醒|叫我|喊我|通知我|叫醒我");
  string message=split.Success?source.Substring(split.Index+split.Length):null;
  string prefix=split.Success?source.Substring(0,split.Index):source;
  prefix=Regex.Replace(prefix.Replace("星期","周"),@"\s+","").Trim('，',',');
  var dayPrefix=Regex.Match(prefix,@"^(每周一[至到]周五|(每|下)?周[一二三四五六日天])");
  string s=dayPrefix.Value+Normal(prefix.Substring(dayPrefix.Length).Replace("：",":"));
  var a=new Alarm();var d=now.Date;
  var r=Regex.Match(s,@"^(每隔|每)?(\d+)(秒钟?|分钟|小时|天)(以后|后)?");
  if(r.Success && (r.Groups[1].Success||r.Groups[4].Success) && !s.StartsWith("每天")){
   string unit=r.Groups[3].Value;
   int val=checked(int.Parse(r.Groups[2].Value)*(unit.StartsWith("秒")?1:unit=="分钟"?60:unit=="天"?86400:3600));
   if(val<=0)throw new FormatException("间隔需要大于零");
   a.SetTimer(now,val);
   if(r.Groups[1].Success)a.Repeat="sec:"+val;
   s=s.Substring(r.Length);
  }else{
   bool exact=false;
   if(s.StartsWith("明天")){d=d.AddDays(1);s=s.Substring(2);exact=true;}
   else if(s.StartsWith("后天")){d=d.AddDays(2);s=s.Substring(2);exact=true;}
   else if(s.StartsWith("今天")){s=s.Substring(2);exact=true;}
   else if(s.StartsWith("每天")){a.Repeat="daily";s=s.Substring(2);}
   else if(Regex.IsMatch(s,"^(每周一到周五|每周一至周五|每个工作日|工作日)")){
    a.Repeat="weekday";s=Regex.Replace(s,"^(每周一到周五|每周一至周五|每个工作日|工作日)","");
   }else if(Regex.IsMatch(s,"^(每|下)?周[一二三四五六日天]")){
    var w=Regex.Match(s,"^(每|下)?周([一二三四五六日天])");
    int day="一二三四五六日".IndexOf(w.Groups[2].Value.Replace("天","日"));
    int diff=day-(((int)d.DayOfWeek+6)%7);
    if(w.Value.StartsWith("下"))diff+=7;
    else if(diff<0)diff+=7;
    d=d.AddDays(diff);s=s.Substring(w.Length);
    if(w.Value.StartsWith("每"))a.Repeat="weekly";else exact=true;
   }else if(Regex.IsMatch(s,@"^每月\d+[日号]")){
    var m=Regex.Match(s,@"^每月(\d+)[日号]");int day=int.Parse(m.Groups[1].Value);
    if(day<1||day>31)throw new FormatException("请确认每月的日期");
    d=d.AddDays(Math.Min(day,DateTime.DaysInMonth(d.Year,d.Month))-d.Day);
    a.Repeat="monthly:"+day;s=s.Substring(m.Length);
   }else if(Regex.IsMatch(s,@"^\d{4}-\d\d-\d\d")){
    d=DateTime.ParseExact(s.Substring(0,10),"yyyy-MM-dd",CultureInfo.InvariantCulture);s=s.Substring(10).Trim();exact=true;
   }
   var z=Regex.Match(s,@"^(早上|上午|凌晨|中午|下午|晚上)?(\d{1,2})(点|:|时)(半|\d{1,2}分?)?(?::(\d{2}))?");
   if(z.Success && (z.Groups[3].Value==":"&&!Regex.IsMatch(z.Groups[4].Value,@"^\d{2}$")||Regex.IsMatch(s.Substring(z.Length),@"^[:\d]")))
    throw new FormatException("请使用完整的 24 小时制时间，如 15:30 或 15:30:20。");
   if(!z.Success)throw new FormatException("具体几点呢？请补上时间，如 15:30。");
   string ap=z.Groups[1].Value;int h=int.Parse(z.Groups[2].Value),min=0;
   if(z.Groups[4].Success)min=z.Groups[4].Value=="半"?30:int.Parse(z.Groups[4].Value.TrimEnd('分'));
   int sec=z.Groups[5].Success?int.Parse(z.Groups[5].Value):0;
   if(sec>59||h>23||min>59|| (ap!=""&&h>12))throw new FormatException("请确认小时和分钟");
   if(ap=="" && h>=1 && h<=12 && z.Groups[3].Value!=":")throw new FormatException("是上午还是下午呢？也可以用 24 小时制，如 19:00。");
   if(ap=="上午"&&h==12||ap=="中午"&&(h<1||h>2&&h<11)||ap=="晚上"&&h==12)
    throw new FormatException("请明确日期并用 24 小时制指定时间，如明天 00:00。");
   if((ap=="下午"||ap=="晚上"||ap=="中午"&&h<11)&&h<12)h+=12;
   if(h==12 && (ap=="凌晨"||ap=="晚上"))h=0;
   a.At=d.AddHours(h).AddMinutes(min).AddSeconds(sec);
   if(a.At<=now&&exact)throw new FormatException("这个时间已经过去，请指定新的时间。");
   if(a.At<=now)a.At=a.Repeat=="once"?a.At.AddDays(1):a.Next(now);
   while(a.Repeat=="weekday"&&((int)a.At.DayOfWeek==0||(int)a.At.DayOfWeek==6))a.At=a.At.AddDays(1);
   s=s.Substring(z.Length);
  }
  if(message!=null && s!="")throw new FormatException("时间不明确，请使用 24 小时制，如明天 15:30 提醒我学习。");
  a.Title=(message??s).Trim('。',' ','，',',');
  if(a.Title.Length==0)throw new FormatException("想让我提醒你做什么呢？");
  if(a.atUtc.Ticks!=0)return a;
  if(TimeZoneInfo.Local.IsInvalidTime(a.At))throw new FormatException("夏令时跳过了这个时间，请选择另一个时间。");
  if(TimeZoneInfo.Local.IsAmbiguousTime(a.At))throw new FormatException("该时刻在夏令时切换中出现两次，请换个时间。");
  return a;
 }
}
}
