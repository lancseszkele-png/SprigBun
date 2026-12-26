using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Media;
using Windows.Storage.Streams;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
namespace Sprig {
sealed class Audio : IDisposable {
 GlobalSystemMediaTransportControlsSessionManager manager;
 Session active;
 dynamic player;
 string choice="",pauseToken="",lastArtwork="";
 int revision,selection;
 public string Choice{
  get{return choice;}
  set{
   if(choice==value)return;
   if(choice==Wmp&&player!=null){
    int state=player.playState;
    if(state==3)player.controls.pause();
    else if(state!=1&&state!=2)player.controls.stop();
   }
   choice=value;selection++;ResetSelection();
  }
 }
 public string Title="",Artist="",Error="",CoverId="";
 public byte[] Cover;
 public bool Playing,CanPlay,CanPause,CanNext,CanPrev,CanShuffle,CanRepeat,Shuffle,Repeat;
 public double Position,Duration;
 public List<string> Sources=new List<string>();
 public List<string> Queue=new List<string>();
 readonly Random random=new Random();
 bool localShuffle,localLoop;
 int pos;
 public string Current{get{return pos>=0&&pos<Queue.Count?Queue[pos]:"";}}
 public const string Wmp="Windows Media Player · Local";
 public string PauseToken{get{return pauseToken;}}
 void ResetSelection(){
  revision++;active=null;Playing=CanPlay=CanPause=CanNext=CanPrev=CanShuffle=CanRepeat=Shuffle=Repeat=false;
  Position=Duration=0;Cover=null;Title=Artist=lastArtwork=CoverId=Error="";
  pauseToken=Guid.NewGuid().ToString("N");
 }
 // Compare the session itself, not just its app ID (browsers can expose several).
 bool StillSelected(){
  if(active==null||manager==null)return false;
  if(Choice=="")return Object.ReferenceEquals(active,manager.GetCurrentSession());
  return active.SourceAppUserModelId==Choice&&manager.GetSessions().Any(x=>Object.ReferenceEquals(active,x));
 }
 public bool MatchesPause(string token){
  if(string.IsNullOrEmpty(token)||token!=pauseToken||!Playing||!CanPause)return false;
  try{return Choice==Wmp?player!=null&&player.playState==3:StillSelected();}
  catch{return false;}
 }
 public void Open(IEnumerable<string> paths,int index=0){
  var queue=paths.Where(x=>new[]{".mp3",".wav",".m4a",".wma",".flac",".aac"}.Contains(Path.GetExtension(x).ToLowerInvariant())&&File.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  if(queue.Count==0)throw new InvalidOperationException();
  if(player==null){
   player=Activator.CreateInstance(Type.GetTypeFromProgID("WMPlayer.OCX",true));
   player.settings.autoStart=false;player.settings.enableErrorDialogs=false;
  }
  Choice=Wmp;ResetSelection();Queue=queue;
  if(queue.Count<2)localShuffle=false;
  if(!Sources.Contains(Wmp))Sources.Add(Wmp);
  StartTrack(Math.Max(index,0)%queue.Count);
 }
 public void StartTrack(int index){
  if(player==null||index<0||index>=Queue.Count||!File.Exists(Queue[index]))throw new InvalidOperationException();
  Choice=Wmp;pos=index;revision++;Playing=CanPause=CanPlay=false;
  Position=Duration=0;Cover=null;lastArtwork=CoverId="";Title=Path.GetFileNameWithoutExtension(Current);Artist=Wmp;
  player.URL=Current;player.controls.play();
 }
 int NextIndex(){
  if(!localShuffle||Queue.Count<2)return (pos+1)%Queue.Count;
  return (pos+random.Next(1,Queue.Count))%Queue.Count;
 }
 static async Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> op){
  for(int i=0;op.Status==Windows.Foundation.AsyncStatus.Started;i++){
   if(i>180){op.Cancel();throw new TimeoutException();}
   await Task.Delay(18);
  }
  return op.GetResults();
 }
 static async Task<byte[]> Artwork(IRandomAccessStream stream){
  if(stream==null||stream.Size==0||stream.Size>5000000)return null;
  using(var reader=new DataReader(stream)){
   var n=await Wait(reader.LoadAsync((uint)stream.Size));var buf=new byte[n];reader.ReadBytes(buf);return buf;
  }
 }
 void SetArtwork(string key,byte[] bytes){
  lastArtwork=key;Cover=bytes;CoverId=Guid.NewGuid().ToString("N");
 }
 static double Seconds(double value){
  return double.IsNaN(value)||double.IsInfinity(value)||value<0||value>86400*100?0:value;
 }
 public async Task Scan(){
  int ticket=++revision,requested=selection;
  try{
   if(manager==null)try{manager=await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());}catch{}
   if(ticket!=revision)return;
   var all=new List<Session>();
   try{if(manager!=null)all=manager.GetSessions().ToList();}catch{manager=null;}
   Sources=all.Select(x=>x.SourceAppUserModelId).Distinct().ToList();
   if(player!=null)Sources.Add(Wmp);
   if(Choice!=""&& !Sources.Contains(Choice))Sources.Add(Choice);
   Error="";
   if(Choice==Wmp && player!=null){
    int state=player.playState;
    bool ended=state==8 || (state==1&&Playing&&Duration>0&&Position+2.5>=Duration);
    if(ended&&(localLoop||localShuffle||pos+1<Queue.Count)){
     StartTrack(localLoop?pos:NextIndex());return;
    }
    Playing=state==3;CanPause=Playing;CanPlay=state==1||state==2||state==8||state==10;
    CanNext=CanPrev=CanShuffle=Queue.Count>1;CanRepeat=true;Shuffle=localShuffle;Repeat=localLoop;
    Title=Path.GetFileNameWithoutExtension(Current);Artist=Wmp;
    var track=player.currentMedia;
    if(track!=null){
     Duration=Seconds((double)track.duration);
     try{
      string artist=track.getItemInfo("Author");string title=track.getItemInfo("Title");
      if(!string.IsNullOrWhiteSpace(artist))Artist=artist;
      if(!string.IsNullOrWhiteSpace(title))Title=title;
     }catch{}
    }
    Position=Seconds((double)player.controls.currentPosition);
    if(Current!=lastArtwork){
     string key=Current;byte[] bytes=null;
     try{
      var file=await Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(key));
      using(var image=await Wait(file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.MusicView,192,Windows.Storage.FileProperties.ThumbnailOptions.UseCurrentScale))){
       if(image!=null&&image.Type==Windows.Storage.FileProperties.ThumbnailType.Image)bytes=await Artwork(image);
      }
     }catch{}
     if(ticket==revision)SetArtwork(key,bytes);
    }
    return;
   }
   Session session=Choice==""&&manager!=null?manager.GetCurrentSession():
    all.FirstOrDefault(x=>x.SourceAppUserModelId==Choice&&Object.ReferenceEquals(x,active))??all.FirstOrDefault(x=>x.SourceAppUserModelId==Choice);
   if(!Object.ReferenceEquals(session,active)){ResetSelection();ticket=revision;active=session;}
   if(session==null){
    if(manager==null)Error="GSMTC 不可用 / unavailable";
    else if(Choice!="")Error="会话已关闭 / Session closed";
    return;
   }
   var info=session.GetPlaybackInfo();
   if(info==null){ResetSelection();return;}
   var c=info.Controls;
   Playing=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   CanPause=c.IsPauseEnabled;CanPlay=c.IsPlayEnabled;CanNext=c.IsNextEnabled;CanPrev=c.IsPreviousEnabled;
   CanShuffle=c.IsShuffleEnabled;CanRepeat=c.IsRepeatEnabled;
   Shuffle=info.IsShuffleActive??false;Repeat=info.AutoRepeatMode==MediaPlaybackAutoRepeatMode.Track;
   var tl=session.GetTimelineProperties();Position=Duration=0;
   if(tl!=null){
    Duration=Seconds((tl.EndTime-tl.StartTime).TotalSeconds);Position=(tl.Position-tl.StartTime).TotalSeconds;
    double ago=(DateTimeOffset.Now-tl.LastUpdatedTime).TotalSeconds;
    if(Playing&&ago>=0&&ago<86400)Position+=ago*(info.PlaybackRate??1);
    Position=Seconds(Math.Min(Duration,Position));
   }
   var media=await Wait(session.TryGetMediaPropertiesAsync());
   if(ticket!=revision)return;
   Title=media==null?"":media.Title;Artist=media==null?"":media.Artist;
   string id=session.SourceAppUserModelId+"\n"+Title+"\n"+Artist;
   if(lastArtwork!=id){
    byte[] bytes=null;
    if(media!=null&&media.Thumbnail!=null)try{
     using(var stream=await Wait(media.Thumbnail.OpenReadAsync()))bytes=await Artwork(stream);
    }catch{}
    if(ticket==revision)SetArtwork(id,bytes);
   }
  }catch{
   if(requested==selection&&ticket==revision){ResetSelection();throw;}
  }
 }
 public async Task<bool> Control(string cmd){
  if(Choice==Wmp && player!=null){
   switch(cmd){
    case "play":player.controls.play();break;
    case "pause":if(player.playState!=3)return false;player.controls.pause();break;
    case "next":case "prev":if(Queue.Count<2)return false;StartTrack(cmd=="next"?NextIndex():(pos+Queue.Count-1)%Queue.Count);break;
    case "shuffle":if(Queue.Count<2)return false;localShuffle=!localShuffle;break;
    case "repeat":localLoop=!localLoop;break;
    default:return false;
   }return true;
  }
  Session a=active;if(!StillSelected())return false;
  switch(cmd){
   case "play":return CanPlay && await Wait(a.TryPlayAsync());
   case "pause":return CanPause && await Wait(a.TryPauseAsync());
   case "next":return CanNext && await Wait(a.TrySkipNextAsync());
   case "prev":return CanPrev && await Wait(a.TrySkipPreviousAsync());
   case "shuffle":return CanShuffle && await Wait(a.TryChangeShuffleActiveAsync(!(a.GetPlaybackInfo().IsShuffleActive??false)));
   case "repeat":return CanRepeat && await Wait(a.TryChangeAutoRepeatModeAsync(a.GetPlaybackInfo().AutoRepeatMode==MediaPlaybackAutoRepeatMode.Track?MediaPlaybackAutoRepeatMode.None:MediaPlaybackAutoRepeatMode.Track));
  }return false;
 }
 public void Dispose(){
  revision++;selection++;
  if(player!=null){try{player.close();}catch{}finally{Marshal.FinalReleaseComObject(player);player=null;}}
 }
}
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Devices{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Enumerator{void Skip();void GetDefaultAudioEndpoint(int flow,int role,out Device d);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device{void Activate(ref Guid id,uint flags,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Level{
 void A();void B();void C();void D();void SetMasterVolumeLevelScalar(float value,ref Guid context);
 void F();void GetMasterVolumeLevelScalar(out float value);void H();void I();void J();void K();void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
}
static class Volume {
 public static int Change(int target=-1,bool mute=false){
  var e=(Enumerator)new Devices();Device d;e.GetDefaultAudioEndpoint(0,1,out d);object obj;Guid id=typeof(Level).GUID;
  d.Activate(ref id,23,IntPtr.Zero,out obj);var l=(Level)obj;
  try{
   Guid empty=Guid.Empty;if(target>=0)l.SetMasterVolumeLevelScalar(Math.Min(target,100)/100f,ref empty);
   if(mute){bool m;l.GetMute(out m);l.SetMute(!m,ref empty);}
   float f;l.GetMasterVolumeLevelScalar(out f);return (int)Math.Round(f*100);
  }finally{Marshal.ReleaseComObject(obj);Marshal.ReleaseComObject(d);Marshal.ReleaseComObject(e);}
 }
}
}
