using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
namespace Sprig {
partial class Hub {
 Brush C(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 Brush Ink{get{return C(night?"#F8EEE5":"#554139");}}
 Brush Soft{get{return C(night?"#CEBDB4":"#826F62");}}
 Brush Base{get{return C(night?"#282727":"#FFF9F0");}}
 Brush Paper{get{return C(night?"#393536":"#FFFFFF");}}
 Brush Sage{get{return C(night?"#43584B":"#DBEAD6");}}
 Brush Accent{get{return C(night?"#96C9A6":"#477557");}}
 TextBlock L(string s,double size=14,bool bold=false,Brush brush=null){
  return new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,FontSize=size,LineHeight=size*1.5,Foreground=brush??Ink,Margin=new Thickness(0,4,0,5),VerticalAlignment=VerticalAlignment.Center};
 }
 ControlTemplate buttonSkin;
 Button B(string text,Action action,bool major=false){
  var b=new Button{Content=text,Background=major?C("#477557"):Sage,Foreground=major?Brushes.White:Ink,FontSize=14,FontWeight=FontWeights.Medium,Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,4,7,4),MinHeight=34,Cursor=Cursors.Hand};
  if(buttonSkin==null)buttonSkin=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Border Name='pill' Background='{TemplateBinding Background}' CornerRadius='11' Padding='{TemplateBinding Padding}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='pill' Property='Opacity' Value='0.78'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='pill' Property='Opacity' Value='0.6'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='pill' Property='Opacity' Value='0.35'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  b.Template=buttonSkin;b.Click+=(s,e)=>action();return b;
 }
 TextBox Field(string value="",int rows=1){
  var t=new TextBox{Text=value,BorderThickness=new Thickness(0),Background=Paper,Foreground=Ink,CaretBrush=Ink,Padding=new Thickness(12,9,12,9),FontSize=15,MaxLength=3600,MinLines=rows,MaxLines=rows+2,TextWrapping=TextWrapping.Wrap,AcceptsReturn=rows>1,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,5,0,8)};
  t.Resources.Add(typeof(Border),XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Border'><Setter Property='CornerRadius' Value='10'/></Style>"));return t;
 }
 ComboBox Select(string[] options,int index=0){
  var combo=new ComboBox{ItemsSource=options,SelectedIndex=index,Padding=new Thickness(9,6,9,6),FontSize=14,Margin=new Thickness(0,5,0,8),Background=Paper,Foreground=Ink};
  combo.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
    <Grid><ToggleButton IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}' Focusable='False' Background='{TemplateBinding Background}'>
      <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='{TemplateBinding Background}' CornerRadius='10' /></ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <DockPanel IsHitTestVisible='False' Margin='12,8'><TextBlock Text='⌄' DockPanel.Dock='Right' Margin='8,0,1,0'/><ContentPresenter Content='{TemplateBinding SelectionBoxItem}'/></DockPanel>
    <Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'><Border Background='White' Padding='6' CornerRadius='9' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' TextElement.Foreground='#554139'><ScrollViewer MaxHeight='240'><ItemsPresenter/></ScrollViewer></Border></Popup>
    </Grid></ControlTemplate>");
  combo.ItemContainerStyle=new Style(typeof(ComboBoxItem));combo.ItemContainerStyle.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty,C("#554139")));
  return combo;
 }
 CheckBox Toggle(string label,string key,bool def=false,Action handler=null){
  var c=new CheckBox{Content=label,Foreground=Ink,FontSize=14,IsChecked=On(key,def),Margin=new Thickness(0,8,10,8)};
  c.Click+=(s,e)=>{db.Put(key,c.IsChecked==true?1:0);State();if(handler!=null)handler();};return c;
 }
 WrapPanel Row(params UIElement[] items){var p=new WrapPanel();foreach(var i in items)p.Children.Add(i);return p;}
 Border Card(params UIElement[] items){
  var p=new StackPanel();foreach(var i in items)p.Children.Add(i);
  return new Border{Child=p,Padding=new Thickness(15,10,15,11),Background=Paper,CornerRadius=new CornerRadius(16),Margin=new Thickness(0,5,0,7)};
 }
 void Add(params UIElement[] elements){foreach(var e in elements)body.Children.Add(e);}
 void H(string s){var label=L(s,16,true,Accent);label.Margin=new Thickness(0,17,0,4);Add(label);}
 Window Shell(double width,double h){
  var w=new Window{Width=width,Height=h,WindowStartupLocation=WindowStartupLocation.CenterScreen,FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI"),ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,AllowsTransparency=true,ShowInTaskbar=true,Background=Brushes.Transparent,Title="SprigBun · "+Name,Topmost=true};
  w.MaxHeight=SystemParameters.WorkArea.Height-12;
  return w;
 }
 Border Frame(UIElement ui){
  return new Border{CornerRadius=new CornerRadius(23),Background=Base,Child=ui,Margin=new Thickness(13),Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=2,BlurRadius=19,Opacity=.21}};
 }
 TextBlock msg;
 void Notice(string s){if(panel!=null&&panel.IsVisible&&msg!=null)msg.Text=s;else Tip(s);}
 bool Ask(string s){return MessageBox.Show(s,"SprigBun",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel,MessageBoxOptions.DefaultDesktopOnly)==MessageBoxResult.OK;}
 string[] subsCN={"一起聊聊今天发生的事","控制当前播放器，或打开本机歌曲","按本机时间提醒，错过的会在下次运行时补发","一页书，一小步","把刚冒出来的想法收好","一件一件，慢慢完成","今天吃点什么？","挑选今天的配色","成长记录与动作收藏","记录我们相伴的日子","只运行你确认的本地操作","按你的节奏陪伴"};
 void ShowPage(int n){
  if(n==13){ExitNow();return;}
  if(n==12){hidden=!hidden;Menu();State();if(panel!=null)panel.Hide();return;}
  if(n==6){Feed();return;}
  if(panel==null){
   panel=Shell(726,652);panel.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;panel.Hide();}};
   panel.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)panel.Hide();};
  }
  page=n;update=null;
  var root=new DockPanel{Margin=new Thickness(15,12,16,15)};
  var rail=new StackPanel{Width=148,Margin=new Thickness(0,0,12,0)};
  DockPanel.SetDock(rail,Dock.Left);
  var brand=Row(new Image{Source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(tray.Icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(36,36)),Width=36,Height=40},L(" SprigBun",18,true));
  brand.Margin=new Thickness(1,3,0,15);rail.Children.Add(brand);
  for(int i=0;i<12;i++){
   int j=i;var btn=B("",()=>ShowPage(j));btn.Background=i==n?Sage:Brushes.Transparent;
   var icon=L(glyph[i],16,false,i==n?Accent:Soft);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Width=30;
   btn.Content=Row(icon,new TextBlock{Text=NameOf(i),Width=86,Foreground=i==n?Accent:Ink,VerticalAlignment=VerticalAlignment.Center,FontWeight=i==n?FontWeights.Bold:FontWeights.Normal});
   btn.Padding=new Thickness(7,4,7,4);btn.Margin=new Thickness(0,2,0,2);rail.Children.Add(btn);
  }
  var nav=new ScrollViewer{Content=rail,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};DockPanel.SetDock(nav,Dock.Left);root.Children.Add(nav);
  var top=new DockPanel{Margin=new Thickness(0,0,0,6)};
  var close=B("✕",()=>panel.Hide());close.Background=Brushes.Transparent;close.FontSize=18;
  DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
  top.Children.Add(L(NameOf(n),24,true));DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  top.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)panel.DragMove();};
  brand.MouseLeftButtonDown+=(s,e)=>panel.DragMove();
  msg=L("",13,false,Accent);msg.MaxHeight=56;DockPanel.SetDock(msg,Dock.Bottom);root.Children.Add(msg);
  body=new StackPanel{Margin=new Thickness(0,0,10,0)};
  root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  panel.Content=Frame(root);
  if(!english)Add(L(subsCN[n],13,false,Soft));
  switch(n){case 0:Talk();break;case 1:Music();break;case 2:Reminders();break;case 3:StudyPage();break;case 4:case 5:case 9:Notes(n);break;case 7:StylePage();break;case 8:Collection();break;case 10:Assistant();break;case 11:Settings();break;}
  panel.Show();panel.Activate();
 }
 void Music(){
  var sources=Select(new[]{T("跟随系统","System session")});
  var cover=new Image{Width=82,Height=82,Margin=new Thickness(0,0,16,0),Stretch=Stretch.UniformToFill};
  var artist=L("",13,false,Soft);artist.MaxWidth=303;var title=L("",18,true);title.MaxWidth=303;
  var progress=new ProgressBar{Maximum=1,Height=5,Foreground=Accent,Background=Sage,BorderThickness=new Thickness(0)};
  var time=L("",12,false,Soft);
  var details=new StackPanel();details.Children.Add(title);details.Children.Add(artist);
  var controls=new WrapPanel();
  var vol=L("",14,true);
  var mins=Field("30");mins.Width=70;
  Add(sources,Card(Row(cover,details),progress,time,controls),Row(B("−",()=>ChangeVolume(-5)),vol,B("+",()=>ChangeVolume(5)),B(T("切换静音","Toggle mute"),()=>ChangeVolume(0,true))),
    Row(B(T("打开本地音乐","Open audio"),()=>{
     var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="Audio|*.mp3;*.wav;*.flac;*.m4a;*.wma;*.aac"};
     if(dlg.ShowDialog()==true)OpenLocal(dlg.FileNames);
    },true),B(T("收藏本地曲目","Save local track"),()=>{
     if(audio.Choice==Audio.Wmp&&audio.Queue.Count>0){
      if(!db.Entries("music").Any(x=>String.Equals(x[1],audio.Current,StringComparison.OrdinalIgnoreCase)))db.Log("music",audio.Current);
      Notice(T("已收藏到本机","Saved locally"));
     }else Notice(T("仅可收藏本地文件","Local files only"));
    }),B(T("播放收藏","Favorites"),Favorites)),
    Row(mins,L(T(" 分钟  "," min  ")),B(T("定时暂停","Pause later"),()=>SchedulePause(mins.Text)),B(T("清除定时","Clear timer"),()=>db.Put("pause",""))),
    Toggle(T("播放时自动戴耳机","Wear headphones during playback"),"dance",true));
  var timer=L("",13,false,Soft);Add(timer);
  var query=Field();var picks=Select(new string[0],-1);
  H(T("本地队列与收藏","Local queue & favorites"));
  Add(L(T("按文件名搜索已打开或收藏的音频","Search opened and saved tracks by filename"),13,false,Soft),query,picks);
  string[] entries=new string[0];
  string last="",lastCover=null,buttons="",lastLookup=null;
  bool syncing=false;
  Add(Row(B(T("播放选中曲目","Play selected"),()=>{
   int i=picks.SelectedIndex;if(i>=0&&i<entries.Length)OpenLocal(entries,i,true);
   else Notice(T("请先选择曲目。","Choose a track first."));
  }),B(T("移除收藏","Unsave"),()=>{
   int i=picks.SelectedIndex;if(i<0||i>=entries.Length)return;
   if(!db.Entries("music").Any(row=>row[1]==entries[i])){Notice(T("曲目尚未收藏。","This track is not saved."));return;}
   db.Run("delete from log where kind='music' and body="+Store.Q(entries[i]));lastLookup=null;
   Notice(T("已从收藏列表移除，不删除文件。","Removed from favorites. File kept."));
  })));
  Action refresh=()=>{
   var files=LocalFiles(query.Text.Trim());
   string lookup=string.Join("|",files);
   if(lookup==lastLookup||picks.IsDropDownOpen)return;
   lastLookup=lookup;entries=files;
   var saved=new HashSet<string>(db.Entries("music").Select(r=>r[1]),StringComparer.OrdinalIgnoreCase);
   picks.ItemsSource=files.Select((x,i)=>(i+1)+". "+(saved.Contains(x)?"★ ":"")+Path.GetFileName(x)).ToArray();
   picks.SelectedIndex=files.Length==0?-1:Math.Max(0,Array.IndexOf(files,audio.Current));
  };
  query.TextChanged+=(s,e)=>refresh();
  query.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)PlayLocal(query.Text.Trim());};
  sources.SelectionChanged+=(s,e)=>{
   if(syncing||sources.SelectedIndex<0)return;
   string choice=sources.SelectedIndex==0?"":sources.SelectedItem.ToString();
   if(choice==audio.Choice)return;
   audio.Choice=choice;Scan();
  };
  update=()=>{
   refresh();
   string list=string.Join("|",audio.Sources);
   if(!sources.IsDropDownOpen&&(list!=last||sources.SelectedIndex!=audio.Sources.IndexOf(audio.Choice)+1)){
    string choice=audio.Choice;last=list;
    syncing=true;
    try{sources.ItemsSource=new[]{T("跟随系统","System session")}.Concat(audio.Sources).ToArray();sources.SelectedIndex=audio.Sources.IndexOf(choice)+1;}
    finally{syncing=false;}
   }
   title.Text=audio.Title==""?T("暂无曲目信息","No track information"):audio.Title;
   artist.Text=audio.Error==""?audio.Artist:audio.Error;
   progress.Value=audio.Duration>0?Math.Min(1,audio.Position/audio.Duration):0;
   time.Text=(audio.Playing?T("播放中","Playing"):T("未播放","Not playing"))+"   "+(audio.Duration>0?TrackTime(audio.Position)+"  /  "+TrackTime(audio.Duration):"—");
   if(lastCover!=audio.CoverId){
    lastCover=audio.CoverId;cover.Source=null;
    if(audio.Cover!=null)try{var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=176;img.StreamSource=new MemoryStream(audio.Cover);img.EndInit();cover.Source=img;}catch{}
    cover.Visibility=cover.Source==null?Visibility.Collapsed:Visibility.Visible;
   }
   var flags=new[]{audio.CanPrev,audio.CanPlay&&!audio.Playing,audio.CanPause&&audio.Playing,audio.CanNext,audio.CanShuffle,audio.CanRepeat};
   var signature=string.Join("",flags.Select(x=>x?"1":"0"))+audio.Shuffle+audio.Repeat;
   if(signature!=buttons){
    buttons=signature;controls.Children.Clear();
    string[] labels=english?new[]{"Back","Play","Pause","Next","Shuffle","Loop"}:new[]{"上一首","播放","暂停","下一首","随机","单曲循环"};
    if(audio.Shuffle)labels[4]="✓ "+labels[4];if(audio.Repeat)labels[5]="✓ "+labels[5];
    for(int i=0;i<flags.Length;i++){int j=i;if(flags[i])controls.Children.Add(B(labels[i],()=>Control(new[]{"prev","play","pause","next","shuffle","repeat"}[j]),i==1||i==2));}
    if(!flags.Any(x=>x))controls.Children.Add(L(T("请先在兼容播放器中开始播放，或打开本地文件。","Start a compatible player or open a local file."),13));
   }
   try{vol.Text=" "+Volume.Change()+" %    ";}catch{vol.Text=" — ";}
   string pause=db.Get("pause");
   timer.Text=pause==""?"":T("暂停时间  ","Pause at  ")+pause+T(" · 切换播放器或退出后失效"," · Cancelled on player change or exit");
  };
  update();
 }
 static string TrackTime(double seconds){
  return TimeSpan.FromSeconds(Math.Max(0,seconds)).ToString(seconds>=3600?@"hh\:mm\:ss":@"mm\:ss");
 }
 string[] LocalFiles(string query){
  return audio.Queue.Concat(db.Entries("music").Select(x=>x[1])).Distinct(StringComparer.OrdinalIgnoreCase)
   .Where(x=>Path.GetFileName(x).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
 }
 void OpenLocal(string[] files,int index=0,bool keepQueue=false){
  if(index<0||index>=files.Length||!File.Exists(files[index])){Notice(T("曲目文件不可用。","Track unavailable."));return;}
  try{
   int i=audio.Queue.FindIndex(x=>String.Equals(x,files[index],StringComparison.OrdinalIgnoreCase));
   if(i>=0&&keepQueue)audio.StartTrack(i);
   else audio.Open(files.Skip(index).Concat(files.Take(index)));
   Scan();
  }catch{Notice(T("无法播放，请检查文件与 Windows Media Player 组件。","Check the file and Windows Media Player support."));}
 }
 void PlayLocal(string query){
  query=query.Trim(' ','“','”','《','》','「','」');
  if(query==""){Notice(T("请输入曲目名。","Enter a title."));return;}
  var matches=LocalFiles(query);
  if(matches.Length==0){Notice(T("本地队列与收藏中没有匹配曲目。","No matching local tracks."));return;}
  var exact=matches.Where(x=>String.Equals(Path.GetFileNameWithoutExtension(x),query,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(exact.Length==1)matches=exact;
  if(matches.Length!=1){ShowPage(1);Notice(T("有多个结果，请在本地队列中选择。","Multiple matches. Choose one below."));return;}
  OpenLocal(matches,0,true);
 }
 void Favorites(){
  var files=db.Entries("music").Select(r=>r[1]).Where(File.Exists).Distinct().ToArray();
  if(files.Length==0){Notice(T("还没有可播放的本地收藏。","No saved local songs."));return;}OpenLocal(files);
 }
 void SchedulePause(string amount){
  int m;if(!int.TryParse(amount,out m)||m<1||m>1440||!audio.MatchesPause(audio.PauseToken)){Notice(T("请先播放音乐，分钟值为 1–1440","Start playback and enter 1–1440 minutes."));return;}
  db.Atomic(()=>{db.Put("pauseTarget",audio.PauseToken);db.Put("pause",Alarm.Stamp(DateTime.Now.AddMinutes(m)));});Notice(db.Get("pause"));
 }
 void ChangeVolume(int change,bool mute=false,int level=-1){
  int v=level>=0?level:Math.Max(0,Math.Min(100,Volume.Change()+change));
  if(Ask(mute?T("切换系统静音？","Toggle system mute?"):T("调整系统音量到 ","Set master volume to ")+v+"%?"))Volume.Change(mute?-1:v,mute);
 }
}
}
