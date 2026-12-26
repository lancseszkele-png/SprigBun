using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using Microsoft.Win32;
namespace Sprig {
partial class Hub {
 void Notes(int n){
  string type=n==4?"note":n==5?"task":"journal";
  var edit=Field("",2);
  Add(edit,B(T("添加","Add"),()=>{if(edit.Text.Trim().Length==0)return;db.Log(type,edit.Text.Trim());Act("type");ShowPage(n);},true));
  foreach(var row in db.Entries(type)){
   var r=row;string id=r[0];
   Add(Card(L(r[1],16),L(r[2],12,false,Soft),Row(B(n==5?T("完成","Done"):T("删除","Remove"),()=>{
    if(n!=5&&!Ask(T("删除这条记录？","Remove this entry?")))return;
    if(n==5){db.Log("done",r[1]);Act("celebrate");Gain(2);}
    db.Run("delete from log where id="+id);ShowPage(n);
   }),B(T("编辑","Edit"),()=>{
    edit.Text=r[1];edit.Focus();edit.BringIntoView();
    body.Children.Insert(1,B(T("保存修改","Save changes"),()=>{db.Run("update log set body="+Store.Q(edit.Text)+" where id="+id);ShowPage(n);},true));
   }))));
  }
 }
 void Feed(){
  Act("eat");Gain(2);db.Put("food",Math.Min(100,db.Number("food",50)+12));
  if(db.Get("fed")!=DateTime.Today.ToString("yyyyMMdd")){db.Put("fed",DateTime.Today.ToString("yyyyMMdd"));db.Log("journal",T("今天的第一根胡萝卜！","First carrot of the day!"));}
  Notice(T("咔嚓，胡萝卜好甜！","Crunch! Sweet carrot."));
 }
 void StylePage(){
  H(T("围巾","Scarf"));
  foreach(string key in new[]{"scarf","leaf"}){
   if(key=="leaf")H(T("嫩芽","Leaves"));
   var colors=new WrapPanel();int i=0;
   foreach(string hex in key=="leaf"?new[]{"#9BCE6D","#80C9A8","#FFC574","#FAA798"}:new[]{"#80B68D","#F6B8B8","#94B5D5","#ECB461"}){
    int need=i++<2?0:i==3?5:10;
    var swatch=B(db.Number("xp")>=need?"  "+(db.Get(key)==hex?"✓":"   ")+"  ":need+" XP",()=>{
     if(db.Number("xp")<need){Notice(T("完成学习或互动来解锁","Study or interact to unlock"));return;}
     db.Put(key,hex);State();ShowPage(7);
    });
    swatch.Background=C(hex);swatch.Foreground=C("#42322A");colors.Children.Add(swatch);
   }
   Add(colors);
  }
  Add(Toggle(T("圆框眼镜","Round glasses"),"glasses"),Toggle(T("常戴耳机","Keep headphones on"),"phones"));
  var wear=Select(english?new[]{"Everyday","Cloud pajamas","Festive bow"}:new[]{"日常装","云朵睡衣","节日蝴蝶结"},db.Number("outfit"));
  wear.SelectionChanged+=(s,e)=>{db.Put("outfit",wear.SelectedIndex);State();};
  Add(Toggle(T("浆果帽 · 佩戴耳机时自动收起","Berry cap · removed for headphones"),"cap"),wear);
  H(T("角色尺寸","Pet height"));
  var slider=new Slider{Minimum=160,Maximum=600,Value=Size,TickFrequency=20,IsSnapToTickEnabled=true,Margin=new Thickness(0,15,0,14)};
  slider.ValueChanged+=(s,e)=>{db.Put("height",(int)slider.Value);State();Notice((int)slider.Value+" px");};
  Add(slider,B(T("恢复默认大小","Reset height"),()=>slider.Value=300));
 }
 void Collection(){
  int xp=db.Number("xp");
  Add(Card(L(Name+"     Lv. "+(xp/10+1),21,true),L(T("相识于 ","Together since ")+db.Get("birthday")),L(T("好感度 ","Bond ")+xp+"     "+T("饱腹度 ","Fullness ")+db.Number("food",50)),new ProgressBar{Maximum=10,Value=xp%10,Height=6,Background=Sage,Foreground=Accent},L(db.Get("fed")==DateTime.Today.ToString("yyyyMMdd")?T("✓ 今日已喂食","✓ Fed today"):T("今天的小任务 · 喂一根胡萝卜","Daily quest · offer a carrot"))));
  H(T("动作收藏 · 点击预览","Motion collection"));
  var names="idle blink look ears jump wave sit sleep yawn stretch pet shy puff eat drink read listen dance walk run held land think type cuddle peek wake pillow alert celebrate".Split(' ');
  var labels="呼吸 眨眼 张望 摆耳 跳跃 挥手 坐下 小睡 哈欠 伸展 摸头 害羞 鼓脸 进食 喝水 读书 耳机 摇摆 散步 小跑 提起 落地 思考 打字 撒娇 探头 揉眼 抱枕 提醒 庆祝".Split(' ');
  var p=new WrapPanel();for(int i=0;i<names.Length;i++){int k=i;p.Children.Add(B(english?names[k]:labels[k],()=>Act(names[k])));}Add(p);
  H(T("小游戏 · 找出不同的叶片","Spot the different leaf"));
  var game=new WrapPanel();int hit=new Random().Next(7);
  for(int i=0;i<7;i++){int k=i;game.Children.Add(B(i==hit?"❧":"☙",()=>{if(k==hit){Gain(1);Act("celebrate");ShowPage(8);}else Act("think");}));}Add(game);
 }
 void Settings(){
  var name=Field(Name);var nickname=Field(db.Get("nick"));
  var lang=Select(new[]{"简体中文","English"},english?1:0);
  Add(Row(Toggle(T("始终置顶","Topmost"),"top",true),Toggle(T("全屏隐藏","Hide in fullscreen"),"fullscreen",true),Toggle(T("勿扰","Silent"),"dnd"),Toggle(T("深色","Dark"),"night",false,()=>{night=On("night");ShowPage(11);})),lang);
  lang.SelectionChanged+=(s,e)=>{english=lang.SelectedIndex==1;db.Put("english",english?1:0);Menu();ShowPage(11);};
  H(T("AI 模型","AI model"));
  int provider=db.Number("provider");
  var choice=Select(local.Available?Chat.Providers:Chat.Providers.Take(5).ToArray(),provider==5&&!local.Available?0:provider);
  var url=Field(provider==4?db.Get("url"):Chat.Urls[provider]);url.IsReadOnly=provider!=4;
  var model=Field(db.Get("model"));var key=new PasswordBox{Padding=new Thickness(9),Margin=new Thickness(0,4,0,6)};
  model.IsReadOnly=provider==5;key.IsEnabled=provider!=5;
  choice.SelectionChanged+=(s,e)=>{int i=choice.SelectedIndex;model.IsReadOnly=i==5;key.IsEnabled=i!=5;model.Text=i==5?"Qwen2.5-0.5B":i==provider?db.Get("model"):"";key.Clear();url.Text=i==4?db.Get("url"):Chat.Urls[i];url.IsReadOnly=i!=4;};
  Add(choice,L(T("完整 Chat Completions 地址 · 仅自定义可编辑","Full Chat Completions URL · editable for Custom"),13,false,Soft),url,
   L(T("模型名称 · 请按服务商或本机实际名称填写","Model ID from your provider or local server"),13,false,Soft),model,
   L(T("API 密钥 · 留空保留当前地址的凭据","API key · leave empty to retain credential for this URL"),13,false,Soft),key,
   Row(B(T("保存模型","Save model"),()=>{
    int i=choice.SelectedIndex;string endpoint=url.Text.Trim();
    if(chatStop!=null){Notice(T("请先停止当前回复。","Stop the current reply first."));return;}
    if(i!=0&&i!=5&&(!Chat.Valid(endpoint)||model.Text.Trim()=="")){Notice(T("检查模型名称与地址。非本机地址须使用 HTTPS，禁止查询参数。","Check model and HTTPS URL without query parameters."));return;}
    if(i!=0&&!Ask(T("发送普通对话、昵称、偏好及同一模型最近 12 条消息至\n","Send conversation, nickname, preferences and 12 recent model turns to\n")+endpoint+" ?"))return;
    if(i!=5)local.Dispose();
    if(i!=0&&i!=5&&key.Password!="")Vault.Write(endpoint,key.Password.Trim());key.Clear();
    db.Put("provider",i);db.Put("model",model.Text.Trim());if(i==4)db.Put("url",endpoint);
    ShowPage(11);Notice(T("已保存，连接将在聊天时进行。","Saved. Connection starts when chatting."));
   },true),B(T("删除该地址密钥","Delete key"),()=>{if(Ask(T("删除此地址保存的凭据？","Remove stored credential?")))Vault.Write(url.Text.Trim(),"");})));
  H(T("称呼、性格与长期记忆","Names, personality and memory"));
  var persona=Field(db.Get("persona"),2);var memo=Field(db.Get("memo"),2);
  Add(L(T("宠物名字","Pet name")),name,L(T("你的昵称","Nickname")),nickname,L(T("性格提示","Personality")),persona,L(T("希望记住的偏好","Remembered preferences")),memo,
   B(T("保存偏好","Save preferences"),()=>{
    db.Put("pet",name.Text.Trim()==""?"芽团":name.Text.Trim());db.Put("nick",nickname.Text);db.Put("persona",persona.Text);db.Put("memo",memo.Text);Notice(T("已保存","Saved"));
   }),Toggle(T("保留本机历史（未加密）","Keep unencrypted local history"),"history",true),
   B(T("清除历史、昵称和记忆","Clear history, nickname & memory"),()=>{
    if(Ask(T("确定永久清除？","Permanently clear?"))){
     if(chatStop!=null)chatStop.Cancel();
     db.Run("delete from log where kind in ('user','assistant');delete from kv where k in ('memo','last','nick','boundary','channel')");ShowPage(11);
    }
   }));
  H(T("语音和提醒","Speech & reminders"));
  Add(Toggle(T("启用按住说话 · 只在按住时访问麦克风","Enable push to talk"),"voice"),Toggle(T("朗读模型回复","Read AI replies"),"tts"),Toggle(T("提醒音","Chime"),"sound",true),Toggle(T("朗读提醒","Speak alerts"),"speakAlarm"),
    Toggle(T("主动问候","Proactive check-ins"),"care"),Toggle(T("固定勿扰时段（也会推迟提醒）","Quiet hours also postpone reminders"),"hours"));
  var from=Field(db.Number("from",23).ToString());var to=Field(db.Number("to",7).ToString());var freq=Field(db.Number("frequency",60).ToString());from.Width=to.Width=freq.Width=62;
  Add(Row(from,L("  –  "),to,L(T(" 时  问候间隔（分）"," h   Interval (min)")),freq,B(T("保存","Apply"),()=>{
   int a,b,m;if(int.TryParse(from.Text,out a)&&int.TryParse(to.Text,out b)&&int.TryParse(freq.Text,out m)&&a>=0&&a<=23&&b>=0&&b<=23&&m>=5&&m<=1440){
    db.Put("from",a);db.Put("to",b);db.Put("frequency",m);care=DateTime.Now.AddMinutes(m);State();Notice(T("已保存","Saved"));
   }else Notice(T("小时 0–23，间隔 5–1440 分钟","Hours 0–23, interval 5–1440 min"));
  })));
  H(T("动画与性能","Animation & performance"));
  var q=Select(english?new[]{"Low","Medium","High"}:new[]{"低画质","中画质","高画质"},db.Number("quality",1));
  q.SelectionChanged+=(s,e)=>{db.Put("quality",q.SelectedIndex);State();};
  Add(q,Toggle(T("省电模式","Energy saver"),"eco"),Toggle(T("允许在屏幕底部散步","Allow roaming at screen bottom"),"roam",true),
   B(T("开机启动设置","Startup preference"),()=>{
    using(var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
     bool enable=run.GetValue("SprigBun2")==null;
     if(Ask(enable?T("启用登录时启动？","Start at login?"):T("禁用登录时启动？","Disable startup?"))){
      if(enable)run.SetValue("SprigBun2","\""+AssemblyPath()+"\"");else run.DeleteValue("SprigBun2");
     }
    }
   }));
  H(T("本机数据 · 便签和待办","Local notes & tasks"));
  Add(Row(B(T("导出文本","Export text"),()=>{
   var dlg=new SaveFileDialog{Filter="Text|*.txt"};if(dlg.ShowDialog()==true)File.WriteAllLines(dlg.FileName,db.Run("select kind,body from log where kind in ('note','task')").Select(r=>r[0]+"\t"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(r[1]))));
  }),B(T("追加导入","Import copies"),()=>{
   var op=new OpenFileDialog{Filter="Text|*.txt"};if(op.ShowDialog()==true&&new FileInfo(op.FileName).Length<2000000&&Ask(T("追加导入？","Append entries?")))db.Atomic(()=>{
    foreach(string line in File.ReadAllLines(op.FileName)){var r=line.Split('\t');if(r.Length==2&&(r[0]=="note"||r[0]=="task"))db.Log(r[0],System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(r[1])));}
   });
  })),L("SprigBun 2.0 Preview   ·   MIT",13,false,Soft));
 }
 static string AssemblyPath(){return System.Reflection.Assembly.GetExecutingAssembly().Location;}
}
}
