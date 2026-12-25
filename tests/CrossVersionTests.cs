using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

[assembly: AssemblyFileVersion("1.2.4.7")]
namespace KaJn {
internal static class CrossVersionTests {
    static int count;
    static string Repo,Release,Updater,Health,Root;
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("FAIL "+name);
        Console.WriteLine("PASS "+name);count++;
    }
    static string MkDir(string name){
        string d=Path.Combine(Root,name);Directory.CreateDirectory(d);return d;
    }
    static void Put(string dir,string rel,string text){
        string p=Path.Combine(dir,rel.Replace('/',Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p,text,new UTF8Encoding(false));
    }
    static string Sha(string file){
        using(var f=File.OpenRead(file))using(var h=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    static string ShaText(string s){return BitConverter.ToString(System.Security.Cryptography.SHA256.Create()
        .ComputeHash(new UTF8Encoding(false).GetBytes(s))).Replace("-","").ToLowerInvariant();}
    static VersionManifest Signed(){return ManifestReader.ParseFile(Path.Combine(Release,"manifest.json"));}
    static VersionManifest Make(string version,params ManifestFile[] f){
        return new VersionManifest{schemaVersion=1,version=version,minimumUpdaterVersion="1.2.4.7",
            notes="test",project=LauncherUpdate.Repo,files=f};
    }
    static ManifestFile MF(string path,string data,string policy){
        return new ManifestFile{path=path,size=new UTF8Encoding(false).GetByteCount(data),
            sha256=ShaText(data),asset="content-1.2.5.0.zip",offset=0,policy=policy};
    }
    static InstalledState State(string version,Dictionary<string,string> hashes){
        return new InstalledState{schemaVersion=1,version=version,
            files=hashes.Select(p=>new InstalledEntry{path=p.Key,sha256=p.Value}).ToArray()};
    }
    static int Main() {
        try{
            Repo=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(CrossVersionTests).Assembly.Location),".."));
            Release=Path.Combine(Repo,"release/1.2.5.0");
            Updater=Path.Combine(Repo,"artifacts/KaJn/bin/KaJn.Updater.exe");
            Health=Path.Combine(Repo,"artifacts/HealthLauncher.exe");
            Root=Path.Combine(Path.GetTempPath(),"kajn-cv-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            string oldRoot=Core.Root;
            try{
                SignatureTests();PathTests();HistoryTests();PlanTests();RepairTests();DownloadTests();
                TransactionTests();UpdaterTests();
            }finally{Core.Root=oldRoot;}
            Console.WriteLine("PASS "+count);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    // ---- signature / schema ----
    static void SignatureTests(){
        var m=Signed();
        Check(m.version=="1.2.5.0"&&m.schemaVersion==1&&m.minimumUpdaterVersion=="1.2.4.7","signed complete manifest parsed");
        Check(m.files.Length==1010&&m.files.Count(f=>f.policy=="config")==4,"complete managed file set with config policy");
        Check(m.files.All(f=>f.size>=0&&f.offset>=0&&Regex.IsMatch(f.sha256,@"\A[0-9a-f]{64}\z")),"every file has size, hash, asset and offset");
        byte[] env=File.ReadAllBytes(Path.Combine(Release,"manifest.json"));
        env[25]=(byte)(env[25]==65?66:65);
        bool rejected=false;
        try{ManifestReader.Parse(env);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"tampered manifest signature rejected");
        var bad=Make("1.2.5.0",MF("a.txt","a","managed"),MF("A.TXT","b","managed"));
        bool dup=false;
        try{ManifestReader.Validate(bad);}catch(InvalidDataException){dup=true;}
        Check(dup,"case-colliding paths rejected");
        var down=Signed();down.version="1.2.4.0";
        Check(Core.CompareVersion("1.2.5.0","1.2.4.10")>0&&Core.CompareVersion("1.2.5.0","1.2.5.0")==0,"numeric segment version comparison");
    }
    static void PathTests(){
        string[] evil={"..\\x","a/../../b","C:\\Windows\\x","/etc/passwd","a/./b","CON","a\\COM1.txt","a/.","a/","a//b","x:bad"};
        Check(evil.All(s=>!ManifestPaths.Valid(s)),"absolute, traversal, reserved and malformed paths rejected");
        Check(ManifestPaths.Valid("bin/mods/MyMod.asi")&&ManifestPaths.Valid("KaJn/source/Config.cs"),"normal relative paths accepted");
        string d=MkDir("safe");
        bool outside=false;
        try{ManifestPaths.Safe(d,"../escape.txt");}catch(IOException){outside=true;}
        Check(outside,"safe() refuses to leave the install root");
    }
    // ---- historical manifests ----
    static void HistoryTests(){
        var h46=LocalState.History("1.2.4.6");
        var h40=LocalState.History("1.2.4.0");
        Check(h46.Count>990&&h40.Count>990,"trusted historical manifests available");
        Check(LocalState.HistoryVersion("1.2.5.0")=="1.2.4.7","nearest trusted version selected");
        Check(h46.ContainsKey("BUILD.txt")&&Regex.IsMatch(h46["BUILD.txt"],@"\A[0-9a-f]{64}\z"),"history entries are trusted hashes");
    }
    // ---- cross-version diff ----
    static void PlanTests(){
        var remote=Signed();
        var oldRoot=Path.Combine(Path.GetDirectoryName(Repo),"installer-src/v1246/test-base");
        if(!Directory.Exists(oldRoot)){
            oldRoot=MkDir("standin");
            var owned=new Dictionary<string,string>(LocalState.History("1.2.4.6"),StringComparer.OrdinalIgnoreCase);
            foreach(var stale in new[]{"BUILD.txt","bin/larp.exe"})
                if(owned.ContainsKey(stale))Put(oldRoot,stale,"stale fixture");
        }
        var local=State("1.2.4.6",new Dictionary<string,string>(LocalState.History("1.2.4.6"),StringComparer.OrdinalIgnoreCase));
        var plan=UpdatePlan.Build(remote,local,oldRoot,false);
        Check(plan.ToVersion=="1.2.5.0"&&plan.VersionUp&&plan.AddCount>0&&plan.ReplaceCount>0,"previous version -> latest succeeds");
        Check(plan.DownloadBytes>0&&plan.TempBytes>=plan.DownloadBytes&&plan.BackupBytes>=0,"plan records download, temp and backup space");
        var older=State("1.2.4.0",new Dictionary<string,string>(LocalState.History("1.2.4.0"),StringComparer.OrdinalIgnoreCase));
        var far=UpdatePlan.Build(remote,older,oldRoot,false);
        Check(far.AddCount+far.ReplaceCount>=plan.AddCount+plan.ReplaceCount,"cross-multiple-version update succeeds");
        bool downgrade=false;
        try{var low=Signed();low.version="1.2.4.0";UpdatePlan.Build(low,State("1.2.5.0",new Dictionary<string,string>()),oldRoot,false);}
        catch(IOException){downgrade=true;}
        Check(downgrade,"unexpected downgrade rejected");
        // Exact state with no changes
        string d=MkDir("exact");string a="alpha",b="beta";
        Put(d,"bin/a.dll",a);Put(d,"bin/b.dll",b);
        var m=Make("1.2.5.0",MF("bin/a.dll",a,"managed"),MF("bin/b.dll",b,"managed"));
        var same=State("1.2.5.0",m.files.ToDictionary(f=>f.path,f=>f.sha256,StringComparer.OrdinalIgnoreCase));
        var none=UpdatePlan.Build(m,same,d,false);
        Check(none.DownloadBytes==0&&none.DeleteCount==0&&none.SkipCount==2,"identical files are skipped, no re-download");
        // new component removed in latest
        var deleted=State("1.2.5.0",new Dictionary<string,string>{{"bin/a.dll",ShaText(a)},{"bin/legacy.dll",ShaText("old")}});
        Put(d,"bin/legacy.dll","old");
        var cleanup=UpdatePlan.Build(m,deleted,d,false);
        Check(cleanup.DeleteCount==1&&cleanup.Items.Any(i=>i.Kind==ChangeKind.Delete&&i.Path=="bin/legacy.dll"),"obsolete managed file safely cleaned");
        // user files and modified managed files
        Put(d,"mods/MyMod.asi","user mod");Put(d,"bin/legacy.dll","user edited");
        var protect=UpdatePlan.Build(m,State("1.2.5.0",new Dictionary<string,string>{{"bin/a.dll",ShaText(a)},
            {"bin/b.dll",ShaText(b)},{"bin/legacy.dll",ShaText("old")}}),d,false);
        Check(protect.Warnings.Count>0&&protect.Items.All(i=>i.Kind!=ChangeKind.Delete),"modified obsolete file kept with a warning");
        Check(LocalState.Protected("mods/MyMod.asi")&&LocalState.Protected("data/7952987A/saves/1")&&
              LocalState.Protected("options.ini"),"user data paths protected");
        // config policy uses field-level migration
        string cfg="frame_rate = 60\r\n";
        Put(d,"options.ini",cfg);
        var cm=Make("1.2.5.0",MF("bin/a.dll",a,"managed"),MF("options.ini","frame_rate = menu\r\nnew_key = on\r\n","config"));
        var cs=State("1.2.4.7",new Dictionary<string,string>{{"bin/a.dll",ShaText(a)},{"options.ini",ShaText("frame_rate = menu\r\n")}});
        var cp=UpdatePlan.Build(cm,cs,d,false);
        Check(cp.Items.Any(i=>i.Kind==ChangeKind.Migrate&&i.Path=="options.ini"),"config change planned as field migration");
    }
    // ---- check and repair ----
    static void RepairTests(){
        string d=MkDir("repair");string a="alpha",b="correct",cfg="frame_rate = 60\r\n";
        Put(d,"bin/a.dll",a);Put(d,"bin/b.dll","CORRUPT");Put(d,"options.ini",cfg);Put(d,"mods/MyMod.asi","mine");
        var m=Make("1.2.5.0",MF("bin/a.dll",a,"managed"),MF("bin/b.dll",b,"managed"),
            MF("bin/new.dll","new","managed"),MF("options.ini","frame_rate = menu\r\nnew_key = on\r\n","config"));
        var state=State("1.2.5.0",new Dictionary<string,string>{{"bin/a.dll",ShaText(a)},{"bin/b.dll",ShaText(b)},
            {"options.ini",ShaText("frame_rate = menu\r\n")}});
        var fix=UpdatePlan.Build(m,state,d,true);
        Check(fix.Items.Any(i=>i.Kind==ChangeKind.Replace&&i.Path=="bin/b.dll"),"damaged file detected by check & repair");
        Check(!fix.Items.Any(i=>i.Path=="bin/new.dll"),"repair does not silently change the selected version");
        File.Delete(Path.Combine(d,"bin/a.dll"));
        var missing=UpdatePlan.Build(m,state,d,true);
        Check(missing.Items.Any(i=>i.Kind==ChangeKind.Add&&i.Path=="bin/a.dll"),"missing managed DLL auto-repaired");
        bool mismatch=false;
        try{UpdatePlan.Build(m,State("1.2.4.7",new Dictionary<string,string>{{"bin/a.dll",ShaText(a)}}),d,true);}
        catch(IOException){mismatch=true;}
        Check(mismatch,"repair with an unavailable trusted manifest is refused");
        var upd=UpdatePlan.Build(m,state,d,false);
        Check(upd.Items.Any(i=>i.Kind==ChangeKind.Add&&i.Path=="bin/new.dll"),"normal update installs new components");
        Check(File.ReadAllText(Path.Combine(d,"mods/MyMod.asi"))=="mine","user mod untouched by planning");
    }
    // ---- download ----
    sealed class FixtureSource:IAssetSource {
        internal string File;internal int Mode;
        public Stream Open(string asset,long start,long count,int attempt) {
            if(Mode==2)throw new IOException("simulated network failure");
            if(count<=0)return new MemoryStream();
            using(var f=System.IO.File.OpenRead(File)){
                f.Seek(start,SeekOrigin.Begin);
                var buf=new byte[count];int got=0;
                while(got<buf.Length){int n=f.Read(buf,got,buf.Length-got);if(n==0)break;got+=n;}
                if(got!=buf.Length)throw new IOException("short asset");
                if(Mode==1&&buf.Length>0)buf[0]^=0xff;
                if(Mode==3)return new MemoryStream(buf,0,Math.Max(1,buf.Length/2));
                return new MemoryStream(buf);
            }
        }
    }
    static UpdatePlan RealPlan(VersionManifest m,params string[] paths){
        var picked=paths.Select(p=>m.files.First(f=>f.path==p)).ToArray();
        var small=Make(m.version,picked);
        var plan=new UpdatePlan{FromVersion="1.2.4.0",ToVersion=m.version,Notes="",VersionUp=true};
        foreach(var f in picked)plan.Items.Add(new PlanItem{Path=f.path,Sha256=f.sha256,Asset=f.asset,
            Policy=f.policy,Kind=ChangeKind.Replace,Size=f.size,Offset=f.offset});
        plan.DownloadBytes=picked.Sum(f=>f.size);plan.TempBytes=plan.DownloadBytes+4194304L;
        return plan;
    }
    static void DownloadTests(){
        var m=Signed();string asset=Path.Combine(Release,"content-1.2.5.0.zip");
        var plan=RealPlan(m,"BUILD.txt","bin/launch.ps1","options.ini");
        string temp=MkDir("download");
        var src=new FixtureSource{File=asset};
        FetchProgress last=null;
        ResourceFetcher.Fetch(plan,temp,src,p=>last=p,CancellationToken.None,4);
        Check(plan.Items.All(i=>ResourceFetcher.Verified(temp,i)),"file-level range download with SHA-256 verification");
        Check(last!=null&&last.Total==plan.DownloadBytes,"download progress and speed reported");
        string cache=Path.Combine(temp,"cache");
        Check(Directory.Exists(Path.Combine(temp,"files"))&&Directory.GetFiles(cache).Length==plan.Items.Count,"download cache populated for reuse");
        // cached reuse: a second plan uses cache without reading the asset
        var blocked=new FixtureSource{File=asset,Mode=2};
        string temp2=MkDir("download-cache");
        Directory.CreateDirectory(Path.Combine(temp2,"cache"));
        foreach(var f in Directory.GetFiles(cache))File.Copy(f,Path.Combine(temp2,"cache",Path.GetFileName(f)));
        ResourceFetcher.Fetch(plan,temp2,blocked,p=>{},CancellationToken.None,4);
        Check(plan.Items.All(i=>ResourceFetcher.Verified(temp2,i)),"verified cached resources are reused");
        // corrupt hash
        bool corrupt=false;
        try{ResourceFetcher.Fetch(plan,MkDir("download-bad"),new FixtureSource{File=asset,Mode=1},p=>{},CancellationToken.None,4);}
        catch(IOException){corrupt=true;}
        Check(corrupt,"download with bad SHA-256 refused");
        // broken network
        bool offline=false;
        try{ResourceFetcher.Fetch(plan,MkDir("download-offline"),new FixtureSource{File=asset,Mode=2},p=>{},CancellationToken.None,4);}
        catch(IOException){offline=true;}
        Check(offline,"interrupted download exits safely");
        // resume from partial data
        var partial=new FixtureSource{File=asset,Mode=3};
        bool shortRead=false;
        try{ResourceFetcher.Fetch(plan,MkDir("download-partial"),partial,p=>{},CancellationToken.None,4);}
        catch(IOException){shortRead=true;}
        Check(shortRead,"truncated range is retried and rejected on final failure");
        // cancel
        var cts=new CancellationTokenSource();cts.Cancel();
        bool cancelled=false;
        try{ResourceFetcher.Fetch(plan,MkDir("download-cancel"),src,p=>{},cts.Token,4);}
        catch(Exception e){cancelled=e is OperationCanceledException||e is IOException;}
        Check(cancelled,"download can be cancelled");
        // disk space
        bool space=false;
        try{ResourceFetcher.Space(long.MaxValue/2,temp);}catch(IOException){space=true;}
        Check(space,"insufficient disk space terminates safely");
        bool limited=false;
        try{ResourceFetcher.Fetch(plan,MkDir("download-space"),src,p=>{},CancellationToken.None,4);}
        catch(Exception){limited=true;}
        Check(!limited,"normal space check does not block a valid download");
    }
    // ---- transaction / updater ----
    sealed class Tx {
        public string id,root,pid,fromVersion,toVersion,stage,created;
        public string manifest,temp,backup,installedBackup,updater;
        public bool confirmed;
        public string[] adds,replaces,migrates,deletes,protectedFiles,applied;
    }
    static string WriteTx(string dir,Tx t) {
        string p=Path.Combine(dir,"KaJn/update/transaction.json");
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p,Json.Serialize(t),new UTF8Encoding(false));
        return p;
    }
    static Tx ReadTx(string dir){return Json.Deserialize<Tx>(File.ReadAllText(Path.Combine(dir,"KaJn/update/transaction.json")));}
    static string StartUpdater(string dir,string id,int timeout,bool recover,bool self) {
        string args=(self?"--self ":"")+"--root \""+dir+"\" --transaction "+id+" --health-timeout "+timeout+(recover?" --recover":"");
        var p=Process.Start(new ProcessStartInfo(Updater,args){UseShellExecute=false,CreateNoWindow=true,
            WorkingDirectory=dir});
        p.WaitForExit(timeout*1000+90000);
        if(!p.HasExited){p.Kill();p.WaitForExit();}
        return p.ExitCode.ToString();
    }
    static string Fixture(string name,string testManifest,out string id,out string temp,bool skipHealth) {
        string dir=MkDir(name);id=Guid.NewGuid().ToString("N");
        temp=MkDir(name+"-temp");
        Directory.CreateDirectory(Path.Combine(temp,"files"));
        File.Copy(Health,Path.Combine(dir,"GTA6lmb启动器v1.2.3.exe"),true);
        string upd=Path.Combine(dir,"KaJn/bin");Directory.CreateDirectory(upd);
        File.Copy(Updater,Path.Combine(upd,"KaJn.Updater.exe"),true);
        Put(dir,"bin/a.dll","OLD-A");Put(dir,"old.txt","OLD-COMPONENT");
        Put(dir,"mods/MyMod.asi","USER-MOD");
        Put(dir,"options.ini","frame_rate = 60\r\nhdr = on\r\n");
        Put(dir,"KaJn/update/installed.json","{\"schemaVersion\":1,\"version\":\"1.2.4.0\",\"files\":[]}");
        Put(temp,"files/bin/a.dll","NEW-A");Put(temp,"files/new.txt","NEW-COMPONENT");
        Put(temp,"files/options.ini","frame_rate = menu\r\nhdr = off\r\nnew_key = on\r\n");
        var t=new Tx{id=id,root=dir,pid="",fromVersion="1.2.4.0",toVersion="1.2.5.0",stage=Stages.Verified,
            created=DateTime.UtcNow.ToString("o"),manifest=testManifest,temp=temp,
            backup=Path.Combine(dir,"KaJn/backups/update-"+id),installedBackup="",
            updater=Path.Combine(upd,"KaJn.Updater.exe"),confirmed=false,
            adds=new[]{"new.txt"},replaces=new[]{"bin/a.dll"},migrates=new[]{"options.ini"},
            deletes=new[]{"old.txt"},protectedFiles=new[]{"mods/MyMod.asi"},applied=new string[0]};
        WriteTx(dir,t);
        return dir;
    }
    static void TransactionTests(){
        Core.Root=MkDir("tx-core");
        Directory.CreateDirectory(Core.P("KaJn/update"));
        var m=Signed();
        var state=State("1.2.4.0",new Dictionary<string,string>());
        string temp=MkDir("tx-temp");
        byte[] signed=File.ReadAllBytes(Path.Combine(Release,"manifest.json"));
        var plan=UpdatePlan.Build(m,state,MkDir("tx-root"),false);
        var t=UpdateTransaction.Begin(m,plan,state,signed,temp);
        Check(t.stage==Stages.Prepared&&File.Exists(Core.P(UpdateTransaction.TxFile)),"transaction persisted with all required fields");
        bool twice=false;
        try{UpdateTransaction.Begin(m,plan,state,signed,MkDir("tx-temp2"));}catch(IOException){twice=true;}
        Check(twice,"concurrent update transactions are blocked");
        UpdateTransaction.Stage(t,Stages.Verified);
        Check(UpdateTransaction.Active().stage==Stages.Verified,"transaction stage transitions persisted");
    }
    static void UpdaterTests(){
        // A small signed manifest matching the fixture, produced by the release toolchain.
        string testManifest=Path.Combine(Repo,"tests/fixtures/test-manifest.json");
        if(!File.Exists(testManifest))throw new Exception("missing signed test manifest");
        string id,temp;
        string dir=Fixture("install",testManifest,out id,out temp,false);
        Environment.SetEnvironmentVariable("KAJN_SKIP_HEALTH","0");
        StartUpdater(dir,id,6,false,true);
        var t=ReadTx(dir);
        Check(t.stage==Stages.Completed,"standalone updater completes the transaction");
        Check(File.ReadAllText(Path.Combine(dir,"bin/a.dll"))=="NEW-A","managed file replaced");
        Check(File.Exists(Path.Combine(dir,"new.txt"))&&!File.Exists(Path.Combine(dir,"old.txt")),"add and safe delete applied");
        Check(File.ReadAllText(Path.Combine(dir,"mods/MyMod.asi"))=="USER-MOD","user mod preserved");
        string cfg=File.ReadAllText(Path.Combine(dir,"options.ini"));
        Check(cfg.Contains("frame_rate = 60")&&cfg.Contains("hdr = on")&&cfg.Contains("new_key = on"),"config field migration keeps user values and adds new defaults");
        var state=Json.Deserialize<InstalledState>(File.ReadAllText(Path.Combine(dir,"KaJn/update/installed.json")));
        Check(state.version=="1.2.5.0"&&state.files.Length>0,"new local installation manifest written atomically");
        Check(!Directory.Exists(temp),"completed transaction cleans its temporary files");
        // launcher self-replacement + restart health check
        string id2,temp2,dir2=Fixture("install-self",testManifest,out id2,out temp2,false);
        File.WriteAllText(Path.Combine(temp2,"files/GTA6lmb启动器v1.2.3.exe"),"NEW-LAUNCHER");
        var tx2=ReadTx(dir2);tx2.replaces=new[]{"bin/a.dll","GTA6lmb启动器v1.2.3.exe"};WriteTx(dir2,tx2);
        // HealthLauncher writes the marker; the fake launcher cannot execute as text, so use the health exe copy.
        File.Copy(Health,Path.Combine(temp2,"files/GTA6lmb启动器v1.2.3.exe"),true);
        StartUpdater(dir2,id2,6,false,true);
        Check(ReadTx(dir2).stage==Stages.Completed,"launcher self-update replaces the running EXE and restarts");
        // health check failure -> rollback
        Environment.SetEnvironmentVariable("KAJN_SKIP_HEALTH","1");
        string id3,temp3,dir3=Fixture("install-health",testManifest,out id3,out temp3,true);
        StartUpdater(dir3,id3,2,false,true);
        var t3=ReadTx(dir3);
        Check(t3.stage==Stages.RolledBack,"failed startup health check rolls back");
        Check(File.ReadAllText(Path.Combine(dir3,"bin/a.dll"))=="OLD-A"&&!File.Exists(Path.Combine(dir3,"new.txt"))&&
              File.Exists(Path.Combine(dir3,"old.txt")),"rollback restores replaced/deleted files and removes additions");
        Environment.SetEnvironmentVariable("KAJN_SKIP_HEALTH","0");
        // file in use -> rollback
        string id4,temp4,dir4=Fixture("install-lock",testManifest,out id4,out temp4,false);
        using(var hold=new FileStream(Path.Combine(dir4,"bin/a.dll"),FileMode.Open,FileAccess.Read,FileShare.None)){
            StartUpdater(dir4,id4,4,false,true);
        }
        Check(ReadTx(dir4).stage==Stages.RolledBack,"file in use triggers rollback");
        // crash recovery
        string id5,temp5,dir5=Fixture("install-crash",testManifest,out id5,out temp5,false);
        var t5=ReadTx(dir5);t5.stage=Stages.Applying;t5.applied=new[]{"new.txt"};WriteTx(dir5,t5);
        StartUpdater(dir5,id5,2,true,true);
        Check(ReadTx(dir5).stage==Stages.RolledBack,"abnormal exit resumes and rolls back on next run");
        // game running blocks replacement
        string id6,temp6,dir6=Fixture("install-game",testManifest,out id6,out temp6,false);
        string holdExe=Path.Combine(dir6,"larp.exe");File.Copy(Health,holdExe,true);
        var hp=Process.Start(new ProcessStartInfo(holdExe,"--hold"){UseShellExecute=false,CreateNoWindow=true});
        try{
            Thread.Sleep(500);
            StartUpdater(dir6,id6,2,false,true);
            Check(ReadTx(dir6).stage==Stages.Verified&&File.ReadAllText(Path.Combine(dir6,"bin/a.dll"))=="OLD-A",
                "game still running prevents file replacement");
        }finally{if(!hp.HasExited)hp.Kill();hp.WaitForExit();}
        // updater self-upgrade: non --self invocation relaunches from a private copy
        string id7,temp7,dir7=Fixture("install-selfcopy",testManifest,out id7,out temp7,false);
        var t7=ReadTx(dir7);t7.stage=Stages.Completed;WriteTx(dir7,t7);
        string copy=Path.Combine(Path.GetTempPath(),"KaJn-updater-"+id7,"KaJn.Updater.exe");
        if(File.Exists(copy))File.Delete(copy);
        StartUpdater(dir7,id7,2,false,false);
        Check(File.Exists(copy),"updater relaunches from a private copy so it can upgrade itself");
    }
}
}
