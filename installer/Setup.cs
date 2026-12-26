using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;
using Microsoft.Win32;

[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyProduct("SprigBun 2.0 Setup")]

namespace SprigSetup {
internal static class Program {
    const string Product = "SprigBun 2.0";
    const string Uninstaller = "Uninstall.exe";
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SprigBun2";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Shortcut = "SprigBun 2.0.lnk";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "SprigBun2");
    static readonly string[] Files = {"SprigBun.exe","Grove.exe","Grove.pck","LICENSE","NOTICE.md","README.zh-CN.md","README.md","GODOT-LICENSE.txt",Uninstaller};
    static readonly string[] Links = {Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs)};
    static string Exe { get { return Path.Combine(Root,Files[0]); } }
    static string Script { get { return Path.Combine(Root,Uninstaller); } }
    static string NewDir(string parent) { return Path.Combine(parent,"SprigBun-"+Guid.NewGuid().ToString("N")); }
    static bool Same(string left,string right) { return string.Equals(left,right,StringComparison.OrdinalIgnoreCase); }

    static void CheckNormal(string path) {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("不支持目录联接或符号链接。");
    }

    static string Hash(string path) {
        CheckNormal(path);
        using (var sha=SHA256.Create())
        using (var f=File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
    }

    static void Cleanup(string dir) {
        if (!Directory.Exists(dir)) return;
        CheckNormal(dir);
        foreach (var name in Files) {
            string path=Path.Combine(dir,name);
            if (File.Exists(path)) { CheckNormal(path); File.Delete(path); }
        }
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    static void VerifyExisting(string dir,string[] prior,bool strict) {
        if (!Directory.Exists(dir)) return;
        CheckNormal(dir);
        for (int i=0;i<Files.Length;i++) {
            var path=Path.Combine(dir,Files[i]);
            if (Directory.Exists(path)) throw new IOException("发现同名目录。");
            if (!File.Exists(path)) continue;
            CheckNormal(path);
            if (strict && (prior==null || !Same(Hash(path),prior[i])))
                throw new IOException("发现非本程序安装或已变更的文件，已保留原件。请先移走该文件。\n"+path);
        }
    }

    static string[] Previous() {
        using (var u=Registry.CurrentUser.OpenSubKey(Key)) {
            if (u==null) return null;
            var hashes=u.GetValue("InstalledHashes") as string[];
            if (!Same(u.GetValue("InstallLocation") as string,Root) || hashes==null || hashes.Length!=Files.Length)
                throw new IOException("检测到其他安装记录，未更改该记录。");
            return hashes;
        }
    }

    // Never resolve archive entry paths. The embedded payload is a closed list.
    static string[] Extract(string dir) {
        Directory.CreateDirectory(dir);
        CheckNormal(dir);
        var asm=Assembly.GetExecutingAssembly();
        string[] hashes;
        using(var reader=new StreamReader(asm.GetManifestResourceStream("Hashes")))
            hashes=reader.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        if(hashes.Length!=Files.Length)throw new InvalidDataException();
        using(var zip=new ZipArchive(asm.GetManifestResourceStream("Bundle"))) {
            if(zip.Entries.Count!=Files.Length-1)throw new InvalidDataException();
            for(int i=0;i<Files.Length;i++) {
                string path=Path.Combine(dir,Files[i]);
                using(var input=Files[i]==Uninstaller ? asm.GetManifestResourceStream("Remove") : zip.GetEntry(Files[i]).Open())
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) input.CopyTo(output);
                if(new FileInfo(path).Length==0 || !Same(Hash(path),hashes[i]))throw new InvalidDataException();
            }
        }
        return hashes;
    }

    static bool Link(int index,bool remove,bool owned) {
        if(string.IsNullOrEmpty(Links[index]) || !Directory.Exists(Links[index]))return false;
        string path=Path.Combine(Links[index],Shortcut);
        if(Directory.Exists(path))return false;
        bool exists=File.Exists(path);
        if(exists && !owned)return false;
        if(exists)CheckNormal(path);
        dynamic sh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=sh.CreateShortcut(path);
        if(exists && (!Same((string)link.TargetPath,Exe) || (string)link.Description!=Product || !string.IsNullOrEmpty((string)link.Arguments)))return false;
        if(remove) {
            if(exists)File.Delete(path);
            return false;
        }
        if(!exists) {
            link.TargetPath=Exe;
            link.Description=Product;
            link.WorkingDirectory=Root;
            link.IconLocation=Exe+",0";
            link.Save();
        }
        return true;
    }

    static void Install() {
        var prior=Previous();
        VerifyExisting(Root,prior,true);
        if(prior==null && Directory.Exists(Root) && Directory.EnumerateFileSystemEntries(Root).Any())
            throw new IOException("目标文件夹已有其他内容，请先移走这些文件。");
        string parent=Path.GetDirectoryName(Root);
        string stage=NewDir(parent), backup=NewDir(parent);
        Directory.CreateDirectory(parent);
        CheckNormal(parent);
        try {
            var hashes=Extract(stage);
            Directory.CreateDirectory(Root);
            VerifyExisting(Root,prior,true);
            Directory.CreateDirectory(backup);
            var installed=new List<string>();
            var saved=new List<string>();
            try {
                foreach(string name in Files) {
                    string dest=Path.Combine(Root,name);
                    if(File.Exists(dest)) { File.Move(dest,Path.Combine(backup,name)); saved.Add(name); }
                    File.Move(Path.Combine(stage,name),dest);
                    installed.Add(name);
                }
                using(var u=Registry.CurrentUser.CreateSubKey(Key)) {
                    u.SetValue("DisplayName","SprigBun · 芽团 2.0 Preview");
                    u.SetValue("DisplayVersion","2.0.0");
                    u.SetValue("InstallLocation",Root);
                    u.SetValue("UninstallString","\""+Script+"\" /remove");
                    u.SetValue("DisplayIcon",Exe);
                    u.SetValue("InstalledHashes",hashes,RegistryValueKind.MultiString);
                    u.SetValue("NoRepair",1,RegistryValueKind.DWord);
                    u.SetValue("NoModify",1,RegistryValueKind.DWord);
                }
            } catch {
                foreach(var name in installed)File.Move(Path.Combine(Root,name),Path.Combine(stage,name));
                foreach(var name in saved)File.Move(Path.Combine(backup,name),Path.Combine(Root,name));
                throw;
            }
            Cleanup(backup);
        } finally { Cleanup(stage); }
        using(var u=Registry.CurrentUser.OpenSubKey(Key,true)) {
            for(int i=0;i<Links.Length;i++) {
                var key="Shortcut"+i;
                try {
                    bool owned=Link(i,false,(string)u.GetValue(key)=="1");
                    u.SetValue(key,owned?"1":"0");
                } catch { MessageBox.Show("已安装程序，未能创建该位置的快捷方式。\n"+Links[i],Product); }
            }
        }
    }

    static void Remove() {
        if(!Same(Application.ExecutablePath,Script))throw new IOException("请使用系统“已安装的应用”卸载。");
        var prior=Previous();
        if(prior==null)throw new IOException("没有可移除的安装记录。");
        CheckNormal(Path.GetDirectoryName(Root));
        VerifyExisting(Root,prior,false);
        for(int i=0;i<Files.Length-1;i++) {
            string path=Path.Combine(Root,Files[i]);
            if(File.Exists(path) && Same(Hash(path),prior[i])) File.Delete(path);
        }
        using(var u=Registry.CurrentUser.OpenSubKey(Key)) {
            for(int i=0;i<Links.Length;i++) {
                if((string)u.GetValue("Shortcut"+i)=="1") Link(i,true,true);
            }
        }
        using(var run=Registry.CurrentUser.OpenSubKey(Run,true)) {
            if(run!=null && Same(run.GetValue("SprigBun2") as string,"\""+Exe+"\""))run.DeleteValue("SprigBun2",false);
        }
        Registry.CurrentUser.DeleteSubKey(Key,false);
        MessageBox.Show("已移除应用，保留本机数据、凭据及用户修改的文件。关闭此窗口后可删除剩余的 Uninstall.exe。\n"+Root,Product);
    }

    // Runs without installing or touching shortcuts, user data or the registry.
    static int Check() {
        string temp=NewDir(Path.GetTempPath());
        try {
            string[] hashes=Extract(temp);
            VerifyExisting(temp,hashes,true);
            bool rejected=false;
            try { VerifyExisting(temp,null,true); } catch(IOException) { rejected=true; }
            if(!rejected)return 3;
            File.AppendAllText(Path.Combine(temp,"README.md"),"changed");
            try { VerifyExisting(temp,hashes,true); } catch(IOException) { return 0; }
            return 4;
        } finally { Cleanup(temp); }
    }

    [STAThread] static int Main(string[] args) {
        bool check=args.Length==1 && args[0]=="--check";
        try {
#if UNINSTALL
            if(args.Length!=1 || args[0]!="/remove")return 2;
#else
            if(check)return Check();
            if(args.Length!=0)return 2;
#endif
            Application.EnableVisualStyles();
            bool first;
            using(var gate=new Mutex(true,@"Local\SprigBun2_Setup",out first)) {
                if(!first)throw new IOException("已有安装或卸载正在进行。");
                using(var instance=new Mutex(false,@"Local\SprigBun_V2",out first)) {
                    if(!first)throw new IOException("请右击芽团 2.0 并选择“退出”后再试。");
#if UNINSTALL
                    if(MessageBox.Show("移除芽团 2.0 和此安装创建的快捷方式？本地数据和凭据会保留。",Product,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)Remove();
#else
                    if(MessageBox.Show("为当前用户安装芽团 2.0 预览版并创建桌面与开始菜单快捷方式？\n\n"+Root+"\n\n已有同版安装会更新，旧版数据不受影响。",Product,MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
                    Install();
#endif
                }
            }
#if !UNINSTALL
            if(MessageBox.Show("安装完成，立即启动？",Product,MessageBoxButtons.YesNo)==DialogResult.Yes)
                Process.Start(new ProcessStartInfo(Exe){WorkingDirectory=Root});
#endif
            return 0;
        } catch(Exception error) {
            if(!check)MessageBox.Show("操作未完成。\n"+error.Message,Product);
            return 1;
        }
    }
}
}
