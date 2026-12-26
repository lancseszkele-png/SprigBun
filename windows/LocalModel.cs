using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace Sprig {
 // Optional, hash-pinned CPU runtime. Starts only when a local conversation is requested.
 sealed class LocalModel : IDisposable {
  const string RuntimeHash="70a96c31253011ed1950834ecb530e59a69054539a57d09ac87f83ca1ceea9a4";
  const string ModelHash="c5396e06af294bd101b30dce59131a76d2b773e76950acc870eda801d3ab0515";
  readonly string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalAI");
  string Bundle{get{return Path.Combine(folder,"llama.zip");}}
  string Model{get{return Path.Combine(folder,"qwen.gguf");}}
  public bool Available{get{return File.Exists(Bundle)&&File.Exists(Model);}}
  Process server;
  string directory,endpoint;
  public string Auth{get;private set;}
  static void Verify(string file,string expected){
   using(var sha=SHA256.Create())using(var f=File.OpenRead(file)){
    if(!string.Equals(BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
   }
  }
  public async Task<string> Start(CancellationToken cancel){
   if(server!=null&&!server.HasExited)return endpoint;
   Dispose();
   if(!Available)throw new FileNotFoundException();
   string tmp=Path.Combine(Path.GetTempPath(),"SprigCPU-"+Guid.NewGuid().ToString("N"));
   try{
    await Task.Run(()=>{
     Verify(Bundle,RuntimeHash);Verify(Model,ModelHash);cancel.ThrowIfCancellationRequested();
     Directory.CreateDirectory(tmp);
     using(var pack=ZipFile.OpenRead(Bundle)){
      foreach(var item in pack.Entries)if(item.Name=="llama-server.exe"||item.Name.EndsWith(".dll"))
       item.ExtractToFile(Path.Combine(tmp,item.Name));
     }
    },cancel);
    directory=tmp;cancel.ThrowIfCancellationRequested();
    var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
    Auth=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
    string root="http://127.0.0.1:"+port;
    endpoint=root+"/v1/chat/completions";
    var si=new ProcessStartInfo(Path.Combine(tmp,"llama-server.exe"),"-m \""+Model+"\" --host 127.0.0.1 --port "+port+" -a Qwen2.5-0.5B -c 4096 -t 4 -n 256 --no-webui --log-disable"){WorkingDirectory=tmp,UseShellExecute=false,CreateNoWindow=true};
    si.EnvironmentVariables["LLAMA_API_KEY"]=Auth;
    server=Process.Start(si);
    using(var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})){
     for(int i=0;i<140;i++){
      await Task.Delay(140,cancel);
      if(server==null||server.HasExited)throw new IOException();
      try{using(var r=await http.GetAsync(root+"/health",cancel))if(r.IsSuccessStatusCode)return endpoint;}
      catch(HttpRequestException){}
     }
    }
    throw new TimeoutException();
   }catch{directory=tmp;Dispose();throw;}
  }
  public void Dispose(){
   if(server!=null){
    try{if(!server.HasExited){server.Kill();server.WaitForExit(4000);}}catch(InvalidOperationException){}
    server.Dispose();server=null;
   }
   if(directory!=null&&Directory.Exists(directory)){
    try{foreach(string f in Directory.GetFiles(directory))File.Delete(f);Directory.Delete(directory);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   directory=null;Auth=null;
  }
 }
}
