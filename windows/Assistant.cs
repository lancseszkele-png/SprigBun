using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Diagnostics;
namespace Sprig {
static class Vault {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Credential{
  public int Flags,Type;public string Target,Comment;public long Written;public int Size;public IntPtr Blob;public int Persist,Count;public IntPtr Attributes;public string Alias,User;
 }
 [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredWriteW(ref Credential c,int flags);
 [DllImport("advapi32",CharSet=CharSet.Unicode)]static extern bool CredReadW(string key,int type,int flags,out IntPtr ptr);
 [DllImport("advapi32",CharSet=CharSet.Unicode)]static extern bool CredDeleteW(string key,int type,int flags);
 [DllImport("advapi32")]static extern void CredFree(IntPtr ptr);
 static string Name(string endpoint){using(var sha=SHA256.Create())return "SprigBun2/"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint)));}
 public static void Write(string url,string token){
  if(token==""){CredDeleteW(Name(url),1,0);return;}
  var c=new Credential{Type=1,Target=Name(url),User="SprigBun",Blob=Marshal.StringToCoTaskMemUni(token),Size=token.Length*2,Persist=2};
  try{if(!CredWriteW(ref c,0))throw new Exception("Windows Credential Manager");}finally{Marshal.ZeroFreeCoTaskMemUnicode(c.Blob);}
 }
 public static string Read(string url){
  IntPtr ptr;if(!CredReadW(Name(url),1,0,out ptr))return "";
  try{var c=(Credential)Marshal.PtrToStructure(ptr,typeof(Credential));return Marshal.PtrToStringUni(c.Blob,c.Size/2);}finally{CredFree(ptr);}
 }
}
class Chat {
 public static string[] Providers={"Offline","Ollama","OpenAI","DeepSeek","Custom","Qwen 0.5B · LocalAI"};
 public static string[] Urls={"","http://127.0.0.1:11434/v1/chat/completions","https://api.openai.com/v1/chat/completions","https://api.deepseek.com/chat/completions","","LocalAI"};
 public static bool Valid(string url){
  Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.UserInfo==""&&u.Query==""&&u.Fragment==""&&(u.Scheme=="https"||u.Scheme=="http"&&(u.Host=="127.0.0.1"||u.Host=="[::1]"||u.Host=="localhost"));
 }
 static readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false});
 static readonly HttpClient loopback=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false});
 public static async Task<string> Stream(string endpoint,string model,string key,List<object> messages,Action<string> delta,CancellationToken token){
  if(!Valid(endpoint))throw new FormatException();
  var js=new JavaScriptSerializer();
  var body=new{model=model,messages=messages,stream=true};
  using(var request=new HttpRequestMessage(HttpMethod.Post,endpoint)){
   if(!string.IsNullOrEmpty(key))request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
   request.Content=new StringContent(js.Serialize(body),Encoding.UTF8,"application/json");
   using(var response=await (new Uri(endpoint).IsLoopback?loopback:http).SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token)){
    response.EnsureSuccessStatusCode();
    using(var stream=await response.Content.ReadAsStreamAsync())
    using(token.Register(()=>stream.Dispose()))
    using(var reader=new StreamReader(stream)){
     var text=new StringBuilder();string line;
     while((line=await reader.ReadLineAsync())!=null){
      token.ThrowIfCancellationRequested();
      if(!line.StartsWith("data:"))continue;
      line=line.Substring(5).Trim();if(line=="[DONE]")break;
      var result=js.Deserialize<Dictionary<string,object>>(line);
      if(!result.ContainsKey("choices"))continue;
      var items=(System.Collections.IList)result["choices"];if(items.Count==0)continue;
      var choice=(Dictionary<string,object>)items[0];
      var part=(Dictionary<string,object>)choice["delta"];
      if(part.ContainsKey("content")&&part["content"] is string){
       text.Append((string)part["content"]);if(text.Length>32000)break;delta(text.ToString());
      }
     }
     if(text.Length==0)throw new IOException();return text.ToString();
    }
   }
  }
 }
 public static string Offline(string q,bool en){
  if(Regex.IsMatch(q,"累|辛苦|难过|tired|sad",RegexOptions.IgnoreCase))return en?"That sounded tiring. How about a five-minute break together?":"辛苦啦。要不要先歇五分钟？我陪你坐一会儿。";
  if(Regex.IsMatch(q,"完成|成功|finished|done",RegexOptions.IgnoreCase))return en?"You did it! Time for a victory hop.":"做到了！给你一个兔兔庆祝跳。";
  if(Regex.IsMatch(q,"早安|早上好|morning"))return en?"Good morning! What shall we tackle first?":"早呀，今天想先做好哪件小事？";
  if(Regex.IsMatch(q,"晚安|困了|sleep"))return en?"Rest well. I'll tuck my ears in too.":"晚安，我也收起耳朵准备睡觉啦。";
  if(Regex.IsMatch(q,"你好|抱抱|hi\\b|hello",RegexOptions.IgnoreCase))return en?"Hello! I'm here with you.":"在呢！今天想聊两句，还是一起读会儿书？";
  return en?"I'm offline. Try “3分钟后提醒我喝水”, or choose a model in Settings.":"我现在只会离线短对话和本机指令。可以试试「3分钟后提醒我喝水」，或在设置里连接模型。";
 }
}
static class Permission {
 // Only the UI may call these. No model tools, shell strings or inferred file grants.
 public static Dictionary<string,string> Apps=new Dictionary<string,string>{
  {"计算器","calc.exe"},{"记事本","notepad.exe"},{"浏览器","https://www.bing.com/"},{"系统设置","ms-settings:"}};
 public static bool AllowedUrl(string s){Uri u;return Uri.TryCreate(s,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo=="";}
 public static void Open(string key,Store db,Func<string,bool> confirm){
  string target;
  if(!Apps.TryGetValue(key,out target)){
   target=db.Get("app."+key);
   if(target==""||(!AllowedUrl(target)&&(!File.Exists(target)||!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))&&!Directory.Exists(target)))throw new InvalidOperationException();
  }else if(target.EndsWith(".exe"))target=Path.Combine(Environment.SystemDirectory,target);
  if(confirm(target))Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
 }
 public static string Find(string path,string term){
  if(!Directory.Exists(path)||term.Trim()=="")throw new InvalidOperationException();
  var todo=new Stack<string>();todo.Push(path);var hits=new List<string>();int checkedCount=0;
  while(todo.Count>0 && hits.Count<30 && checkedCount++<1200){
   var dir=todo.Pop();try{
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(string f in Directory.EnumerateFileSystemEntries(dir)){
     var attr=File.GetAttributes(f);if((attr&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
     if((attr&FileAttributes.Directory)!=0)todo.Push(f);
     else if(Path.GetFileName(f).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)hits.Add(f);
     if(hits.Count>=30)break;
    }
   }catch(UnauthorizedAccessException){}catch(IOException){}
  }
  return hits.Count==0?"没有匹配文件 / No matches":String.Join("\n",hits);
 }
 [StructLayout(LayoutKind.Sequential)] struct Memory {public uint length,load;public ulong total,free,page,pageFree,virt,virtFree,extra;}
 [DllImport("kernel32")]static extern bool GlobalMemoryStatusEx(ref Memory m);
 [DllImport("kernel32")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 public static async Task<string> Stats(){
  long i,k,u,x,y,z;GetSystemTimes(out i,out k,out u);await Task.Delay(460);GetSystemTimes(out x,out y,out z);
  var m=new Memory();m.length=(uint)Marshal.SizeOf(m);GlobalMemoryStatusEx(ref m);
  var b=System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifePercent;
  return string.Format("CPU   {0:P0}     RAM   {1:F1} / {2:F1} GB free\nBattery   {3}    ·    {4}",1.0-(x-i)/(double)Math.Max(1,y-k+z-u),m.free/1073741824.0,m.total/1073741824.0,b<=1?b.ToString("P0"):"—",String.Join("   ",DriveInfo.GetDrives().Where(a=>a.DriveType==DriveType.Fixed&&a.IsReady).Select(a=>a.Name+" "+a.AvailableFreeSpace/1073741824+" GB")));
 }
}
}
