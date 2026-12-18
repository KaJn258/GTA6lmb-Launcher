// Standalone updater. It is deliberately self-contained (no reference to the
// launcher assembly) so it can replace every file of the installation,
// including the launcher and the updater itself.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace KaJn.Updater {
internal sealed class Tx {
    public string id,root,pid,fromVersion,toVersion,stage,created;
    public string manifest,temp,backup,installedBackup,updater;
    public bool confirmed;
    public string[] adds,replaces,migrates,deletes,protectedFiles,applied;
}
internal sealed class Entry {public string path;public string sha256;}
internal sealed class State {public int schemaVersion;public string version;public Entry[] files;}
internal sealed class MFile {
    public string path;public long size;public string sha256;public string asset;public long offset;public string policy;
}
internal sealed class Manifest {
    public int schemaVersion;public string version;public string minimumUpdaterVersion;
    public string notes;public string project;public MFile[] files;
}
internal static class Program {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    const string TxRel=@"KaJn\update\transaction.json";
    const string StateRel=@"KaJn\update\installed.json";
    const string LogRel=@"KaJn\update\updater.log";
    const string Launcher="GTA6lmb启动器v1.2.3.exe";
    static string Root;
    static int HealthTimeout=40; // seconds; tests may shorten it
    static string At(string rel){return Path.GetFullPath(Path.Combine(Root,rel));}
    static void Log(string s){
        try{string p=At(LogRel);Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.AppendAllText(p,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+s+"\r\n",Encoding.UTF8);}
        catch{}
    }
    static Tx Load(){
        string p=At(TxRel);
        if(!File.Exists(p))throw new IOException("更新事务不存在。");
        var t=Json.Deserialize<Tx>(File.ReadAllText(p,Encoding.UTF8));
        if(t==null||String.IsNullOrEmpty(t.id)||String.IsNullOrEmpty(t.temp))throw new IOException("更新事务日志损坏。");
        return t;
    }
    static void Save(Tx t){
        string p=At(TxRel),tmp=p+"."+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(tmp,Json.Serialize(t),new UTF8Encoding(false));
            if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static void Stage(Tx t,string s){t.stage=s;Save(t);Log("stage "+t.id+" "+s);}
    // The new launcher confirms the same transaction from --health, so the
    // final stage write may overlap with it. Either side succeeding is enough.
    static void Complete(Tx t) {
        for(int i=0;i<5;i++){
            try{Stage(t,"Completed");return;}
            catch(IOException){Thread.Sleep(120);}
        }
        Log("completion stage confirmed by the launcher");
    }
    static string Hash(string f){
        using(var s=File.OpenRead(f))using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");
    }
    // Same rules as ManifestPaths on the launcher side.
    static string Safe(string rel) {
        if(String.IsNullOrEmpty(rel)||rel.Length>260||rel[0]=='/'||rel[0]=='\\'||rel.IndexOf(':')>=0||
           rel.Contains("..")||rel.EndsWith(" ")||rel.EndsWith("."))throw new IOException("清单路径无效："+rel);
        foreach(var piece in rel.Replace('\\','/').Split('/')){
            if(piece.Length==0||piece.TrimEnd(' ','.')!=piece||piece.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
               Regex.IsMatch(piece,@"^(CON|AUX|NUL|PRN|LPT\d|COM\d)(\.|$)",RegexOptions.IgnoreCase))
                throw new IOException("清单路径无效："+rel);
        }
        string full=Path.GetFullPath(Path.Combine(Root,rel.Replace('/',Path.DirectorySeparatorChar)));
        string prefix=Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("路径越出安装目录："+rel);
        for(string p=full;p.Length>prefix.Length;p=Path.GetDirectoryName(p)){
            try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("目标路径包含链接："+p);}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
        return full;
    }
    static bool ValidNames(IEnumerable<string> names){
        foreach(var n in names)Safe(n);
        return true;
    }
    [STAThread]
    static int Main(string[] args) {
        try{
            var opt=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var flags=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<args.Length;i++){
                if(args[i].StartsWith("--")){
                    if(i+1<args.Length&&!args[i+1].StartsWith("--")){opt[args[i]]=args[++i];}
                    else flags.Add(args[i]);
                }
            }
            if(!opt.ContainsKey("--root")||!opt.ContainsKey("--transaction"))return 2;
            Root=Path.GetFullPath(opt["--root"]).TrimEnd('\\');
            if(opt.ContainsKey("--health-timeout")){
                int n;
                if(Int32.TryParse(opt["--health-timeout"],out n)&&n>=1&&n<=120)HealthTimeout=n;
            }
            if(!flags.Contains("--self")){
                // A running EXE cannot be replaced. Relaunch from a private copy.
                string dir=Path.Combine(Path.GetTempPath(),"KaJn-updater-"+opt["--transaction"]);
                Directory.CreateDirectory(dir);
                string copy=Path.Combine(dir,"KaJn.Updater.exe");
                File.Copy(typeof(Program).Assembly.Location,copy,true);
                var rest=new List<string>{"--self","--root","\""+Root+"\"","--transaction",opt["--transaction"]};
                if(opt.ContainsKey("--pid")){rest.Add("--pid");rest.Add(opt["--pid"]);}
                if(opt.ContainsKey("--health-timeout")){rest.Add("--health-timeout");rest.Add(opt["--health-timeout"]);}
                if(flags.Contains("--recover"))rest.Add("--recover");
                Process.Start(new ProcessStartInfo(copy,String.Join(" ",rest)){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
                return 0;
            }
            var t=Load();
            if(t.id!=opt["--transaction"])throw new IOException("事务标识不匹配。");
            bool owned=false;
            using(var mutex=new Mutex(false,@"Local\KaJn-Updater-"+Root.ToUpperInvariant().GetHashCode())){
                try{if(!mutex.WaitOne(0)){Log("another updater is running");return 0;}}
                catch(AbandonedMutexException){}
                owned=true;
                try{
                    if(flags.Contains("--recover")){Recover(t);return 0;}
                    if(opt.ContainsKey("--pid"))WaitLauncher(opt["--pid"],t);
                    return Run(t);
                }finally{if(owned)mutex.ReleaseMutex();}
            }
        }catch(Exception e){Log("FATAL "+e);return 1;}
    }
    static void WaitLauncher(string pidText,Tx t) {
        int pid;
        if(!Int32.TryParse(pidText,out pid))return;
        for(int i=0;i<90;i++){
            try{
                using(var p=Process.GetProcessById(pid)){
                    if(!p.ProcessName.StartsWith("GTA6lmb",StringComparison.OrdinalIgnoreCase)&&
                       !p.ProcessName.StartsWith("larp-launcher",StringComparison.OrdinalIgnoreCase))return;
                    if(p.HasExited)return;
                    p.WaitForExit(1000);
                }
            }catch(ArgumentException){return;}
        }
        throw new IOException("启动器进程未在预期时间内退出。");
    }
    static bool AffectedProcessRunning() {
        string[] names={"larp","larp-cn","larp-znver5","larp-znver5-cn","GTA6","GTA6lmb启动器v1.2.3","larp-launcher","kajn-heap"};
        foreach(string name in names){
            foreach(var p in Process.GetProcessesByName(name))using(p){
                string file=null;
                try{file=p.MainModule.FileName;}catch{}
                if(file==null||file.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
                   name=="larp"||name=="larp-cn"||name=="larp-znver5"||name=="larp-znver5-cn"||name=="GTA6"){
                    Log("affected process running: "+name);return true;
                }
            }
        }
        return false;
    }
    static Manifest ReadManifest(Tx t) {
        string p=t.manifest;
        if(!File.Exists(p))p=Path.Combine(Path.GetDirectoryName(typeof(Program).Assembly.Location),"manifest.json");
        var env=Json.Deserialize<Dictionary<string,string>>(File.ReadAllText(p,Encoding.UTF8));
        byte[] body=Convert.FromBase64String(env["body"]);
        // The launcher verified the signature before starting us. Re-verify here
        // with the pinned public key so a tampered on-disk copy cannot be applied.
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
            rsa.PersistKeyInCsp=false;
            rsa.FromXmlString(PublicKey);
            if(!rsa.VerifyData(body,CryptoConfig.MapNameToOID("SHA256"),Convert.FromBase64String(env["signature"])))
                throw new IOException("更新清单签名无效，已停止安装。");
        }
        return Json.Deserialize<Manifest>(new UTF8Encoding(false,true).GetString(body));
    }
    const string PublicKey="<RSAKeyValue><Modulus>xtIRtLVQKAEfKp3ClXHtMGKbA2PHA7YbdmC18cKH2cFAvl9+mLsAmnLdyh0x57ewH3tuyjAvvhS0g8O6/FxpSmgv7o/UJL+F1zs2Ck9rhiL7feLh7zKwPv2LG4gTmZ9kN/feBIf5byeYO01feErXhmjph1iVUahuRsBAx3tlcHfAJnYP6t7I3yOjmaBA6cKO7BJG2p70pQDpL455eSOLwoBpOR/Pd2UE/wzP+2zoJHMNPTZ+fWWz1PZG5rUtmboh+i5iStRuHudvBWrH9MLux/dBtD9lavPTsHzdn0G7LClUkMslQYbWcEZxSjnGBssbzaVDFf08LV1ZWMCvgr0m3LcAJ8h85FrRcYQK9/62mnnTbX/mJf5jG4X347RUL5r8WM7/vV6W97Bm7h8YilOFwAyHIRT1vlSBrCo0kRKJAR6Isp0nEwP4AxuweoeAuRxXH76nGrPTpiqxgMxaiVD6dbLebcZKSIMKRFg7fWo8q70X1bDzJc8HaE7g2lQm0NlV</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    static IEnumerable<string> Changes(Tx t){return (t.adds??new string[0]).Concat(t.replaces??new string[0])
        .Concat(t.migrates??new string[0]).Concat(t.deletes??new string[0]);}
    static void EnsureBackup(Tx t) {
        Directory.CreateDirectory(t.backup);
        string old=At(StateRel);
        if(File.Exists(old))File.Copy(old,Path.Combine(t.backup,"installed.json"),true);
        else if(File.Exists(t.installedBackup))File.Copy(t.installedBackup,Path.Combine(t.backup,"installed.json"),true);
        foreach(string rel in Changes(t)){
            string from=Safe(rel),to=Path.Combine(t.backup,rel.Replace('/',Path.DirectorySeparatorChar));
            if(!File.Exists(from))continue;
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if(!File.Exists(to))File.Copy(from,to,true);
        }
    }
    static void BackupStage(Tx t) {
        Stage(t,"BackingUp");EnsureBackup(t);
        Stage(t,"Applying");
    }
    static void MigrateConfig(string staged,string existing) {
        // Field-level migration: keep existing user values, adopt new default keys.
        var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in File.ReadAllLines(existing)){
            var m=Regex.Match(line,@"^\s*([A-Za-z0-9_.-]+)\s*=\s*(.*)$");
            if(m.Success)values[m.Groups[1].Value]=m.Groups[2].Value;
        }
        var result=new List<string>();
        foreach(string line in File.ReadAllLines(staged)){
            var m=Regex.Match(line,@"^(\s*)([A-Za-z0-9_.-]+)(\s*=\s*)(.*)$");
            if(m.Success&&values.ContainsKey(m.Groups[2].Value)){
                string comment="";
                int semi=line.IndexOf(';');
                if(semi>=0)comment=" "+line.Substring(semi);
                result.Add(m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value+values[m.Groups[2].Value]+comment);
            }else result.Add(line);
        }
        File.WriteAllText(staged,String.Join("\r\n",result)+"\r\n",new UTF8Encoding(false));
    }
    static void Apply(Tx t,Manifest m) {
        var managed=new HashSet<string>((t.protectedFiles??new string[0]),StringComparer.OrdinalIgnoreCase);
        var applied=new List<string>(t.applied??new string[0]);
        string staged=Path.Combine(t.temp,"files");
        foreach(string rel in Changes(t)){
            if(managed.Contains(rel))continue;
            string dest=Safe(rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            string src=Path.Combine(staged,rel.Replace('/',Path.DirectorySeparatorChar));
            if((t.adds??new string[0]).Contains(rel,Ordinal())||(t.replaces??new string[0]).Contains(rel,Ordinal())||(t.migrates??new string[0]).Contains(rel,Ordinal())){
                if(!File.Exists(src))throw new IOException("缺少已校验的更新文件："+rel);
                if((t.migrates??new string[0]).Contains(rel,Ordinal())&&File.Exists(dest))MigrateConfig(src,dest);
                if(File.Exists(dest)){
                    string tmp=dest+".updating";
                    File.Copy(src,tmp,true);File.Replace(tmp,dest,null);
                }else File.Copy(src,dest,false);
            }else if((t.deletes??new string[0]).Contains(rel,Ordinal())){
                if(File.Exists(dest))File.Delete(dest);
            }
            if(!applied.Contains(rel,StringComparer.OrdinalIgnoreCase))applied.Add(rel);
            t.applied=applied.ToArray();Save(t);
        }
        Prune(t.deletes??new string[0]);
    }
    static IEqualityComparer<string> Ordinal(){return StringComparer.OrdinalIgnoreCase;}
    static void Prune(string[] removed) {
        foreach(string rel in removed){
            string dir=Path.GetDirectoryName(Safe(rel));
            string prefix=Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar);
            while(dir.Length>prefix.Length){
                try{if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);else break;}
                catch(IOException){break;}
                dir=Path.GetDirectoryName(dir);
            }
        }
    }
    static void Validate(Tx t,Manifest m) {
        Stage(t,"Validating");
        var config=new HashSet<string>(t.migrates??new string[0],StringComparer.OrdinalIgnoreCase);
        foreach(var f in m.files){
            if(f.policy=="protected"||config.Contains(f.path))continue;
            string dest=Safe(f.path);
            if(!File.Exists(dest)||new FileInfo(dest).Length!=f.size||
               !String.Equals(Hash(dest),f.sha256,StringComparison.OrdinalIgnoreCase))
                throw new IOException("更新后校验失败："+f.path);
        }
    }
    static State NewState(Tx t,Manifest m) {
        var list=new List<Entry>();
        var config=new HashSet<string>(t.migrates??new string[0],StringComparer.OrdinalIgnoreCase);
        foreach(var f in m.files){
            string dest=Safe(f.path);
            string h=config.Contains(f.path)||f.policy=="protected"?f.sha256:(File.Exists(dest)?Hash(dest):f.sha256);
            list.Add(new Entry{path=f.path,sha256=h.ToLowerInvariant()});
        }
        return new State{schemaVersion=1,version=t.toVersion,files=list.ToArray()};
    }
    static void WriteState(State s) {
        string p=At(StateRel),tmp=p+"."+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        try{File.WriteAllText(tmp,Json.Serialize(s),new UTF8Encoding(false));
            if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static bool StartLauncher(Tx t,bool health) {
        string exe=At(Launcher);
        if(!File.Exists(exe))return false;
        string arg=health?"--health "+t.id:"";
        try{Process.Start(new ProcessStartInfo(exe,arg){WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true});return true;}
        catch(Exception e){Log("start launcher failed "+e.Message);return false;}
    }
    static int Run(Tx t) {
        var m=ReadManifest(t);
        ValidNames(Changes(t));
        if(t.stage=="Completed"||t.stage=="RolledBack")return 0;
        if(AffectedProcessRunning()){
            Log("game or affected process is running; transaction kept for recovery");
            return 0;
        }
        try{
            if(t.stage=="Prepared"||t.stage=="Downloading"||t.stage=="Verified"||t.stage=="Applying"||t.stage=="BackingUp"){
                if(t.stage=="Prepared"||t.stage=="Downloading")throw new IOException("更新资源尚未全部校验通过。");
                BackupStage(t);
                Apply(t,m);
            }else if(t.stage!="Validating"&&t.stage!="AwaitingConfirmation"){
                throw new IOException("无法识别的事务阶段："+t.stage);
            }
            Validate(t,m);
            WriteState(NewState(t,m));
            Stage(t,"AwaitingConfirmation");
            StartLauncher(t,true);
            string flag=At(@"KaJn\update\health-"+t.id);
            for(int i=0;i<HealthTimeout;i++){
                if(File.Exists(flag)){
                    Complete(t);
                    try{if(Directory.Exists(t.temp))Directory.Delete(t.temp,true);}catch{}
                    try{File.Delete(flag);}catch{}
                    Log("completed "+t.id+" v"+t.toVersion);
                    return 0;
                }
                Thread.Sleep(1000);
            }
            throw new IOException("新版启动器未通过启动健康检查。");
        }catch(Exception e){
            Log("apply failed "+e.Message);
            Rollback(t);
            return 1;
        }
    }
    static void Rollback(Tx t) {
        Stage(t,"RollingBack");
        var errors=new List<string>();
        try{
            string bak=Path.Combine(t.backup,"installed.json");
            if(File.Exists(bak)){
                var s=Json.Deserialize<State>(File.ReadAllText(bak,Encoding.UTF8));
                WriteState(s);
            }else{string p=At(StateRel);if(File.Exists(p))File.Delete(p);}
            foreach(string rel in (t.adds??new string[0])){
                try{string dest=Safe(rel);if(File.Exists(dest))File.Delete(dest);}catch{errors.Add(rel);}
            }
            foreach(string rel in (t.replaces??new string[0]).Concat(t.migrates??new string[0]).Concat(t.deletes??new string[0])){
                try{
                    string dest=Safe(rel),src=Path.Combine(t.backup,rel.Replace('/',Path.DirectorySeparatorChar));
                    if(File.Exists(src)){
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        string tmp=dest+".rollback";File.Copy(src,tmp,true);
                        if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
                    }else if(File.Exists(dest))File.Delete(dest);
                }catch{errors.Add(rel);}
            }
        }catch(Exception e){Log("rollback state error "+e.Message);}
        Stage(t,"RolledBack");
        if(errors.Count>0)Log("rollback needs manual recovery: "+String.Join(", ",errors));
        StartLauncher(t,false);
    }
    // Recovery after a crash or power loss: never clean backups before confirmation.
    static void Recover(Tx t) {
        Log("recover "+t.id+" stage="+t.stage);
        if(t.stage=="Completed"||t.stage=="RolledBack"){StartLauncher(t,false);return;}
        if(t.stage=="AwaitingConfirmation"){
            string flag=At(@"KaJn\update\health-"+t.id);
            if(File.Exists(flag)){Complete(t);File.Delete(flag);return;}
            Rollback(t);return;
        }
        if(t.stage=="Prepared"||t.stage=="Downloading"){
            Stage(t,"RolledBack");
            StartLauncher(t,false);return;
        }
        Rollback(t);
    }
}
}
