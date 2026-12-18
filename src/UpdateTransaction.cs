using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace KaJn {
internal static class Stages {
    internal const string Prepared="Prepared",Downloading="Downloading",Verified="Verified",BackingUp="BackingUp",
        Applying="Applying",Validating="Validating",AwaitingConfirmation="AwaitingConfirmation",Completed="Completed",
        RollingBack="RollingBack",RolledBack="RolledBack",Failed="Failed";
}
// A durable transaction is the recovery contract between the launcher and the
// standalone updater. It survives a crash or a power loss.
internal sealed class Transaction {
    public string id,root,pid,fromVersion,toVersion,stage,created;
    public string manifest,temp,backup,installedBackup,updater;
    public bool confirmed;
    public string[] adds,replaces,migrates,deletes,protectedFiles;
    public string[] applied;
    internal static readonly string[] All={Stages.Prepared,Stages.Downloading,Stages.Verified,Stages.BackingUp,
        Stages.Applying,Stages.Validating,Stages.AwaitingConfirmation,Stages.Completed,Stages.RollingBack,
        Stages.RolledBack,Stages.Failed};
}
internal static class UpdateTransaction {
    internal const string TxFile=@"KaJn\update\transaction.json";
    internal const string UpdaterPath=@"KaJn\bin\KaJn.Updater.exe";
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    internal static string MutexName(string root){
        return @"Local\KaJn-Update-"+Path.GetFullPath(root).ToUpperInvariant().GetHashCode();
    }
    internal static Transaction Active() {
        string p=Core.P(TxFile);
        if(!File.Exists(p))return null;
        var t=Json.Deserialize<Transaction>(File.ReadAllText(p));
        if(t==null||String.IsNullOrEmpty(t.id)||!Transaction.All.Contains(t.stage))throw new IOException("更新事务日志损坏。");
        return t;
    }
    internal static void Save(Transaction t) {Core.Write(Core.P(TxFile),Json.Serialize(t));}
    internal static bool Finished(Transaction t) {
        return t.stage==Stages.Completed||t.stage==Stages.RolledBack;
    }
    internal static Transaction Begin(VersionManifest manifest,UpdatePlan plan,InstalledState old,byte[] signed,string temp) {
        var active=Active();
        if(active!=null&&!Finished(active))throw new IOException("已有未完成的更新事务，请先恢复或回滚。");
        string id=Guid.NewGuid().ToString("N");
        string backup=Core.P(@"KaJn\backups\update-"+id);
        string mf=Path.Combine(temp,"manifest.json");
        File.WriteAllBytes(mf,signed);
        string oldState=Path.Combine(temp,"installed-old.json");
        if(File.Exists(Core.P(LocalState.StateFile)))File.Copy(Core.P(LocalState.StateFile),oldState,true);
        var t=new Transaction{
            id=id,root=Path.GetFullPath(Core.Root).TrimEnd('\\'),pid=Process.GetCurrentProcess().Id.ToString(),
            fromVersion=old.version,toVersion=manifest.version,stage=Stages.Prepared,
            created=DateTime.UtcNow.ToString("o"),manifest=mf,temp=temp,backup=backup,
            installedBackup=File.Exists(oldState)?oldState:"",updater=Core.P(UpdaterPath),confirmed=false,
            adds=plan.Items.Where(i=>i.Kind==ChangeKind.Add).Select(i=>i.Path).ToArray(),
            replaces=plan.Items.Where(i=>i.Kind==ChangeKind.Replace).Select(i=>i.Path).ToArray(),
            migrates=plan.Items.Where(i=>i.Kind==ChangeKind.Migrate).Select(i=>i.Path).ToArray(),
            deletes=plan.Items.Where(i=>i.Kind==ChangeKind.Delete).Select(i=>i.Path).ToArray(),
            protectedFiles=plan.Protected.Concat(plan.Warnings).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            applied=new string[0]};
        Save(t);
        LocalState.Append("begin "+id+" "+t.fromVersion+" -> "+t.toVersion);
        return t;
    }
    internal static void Stage(Transaction t,string stage) {
        if(!Transaction.All.Contains(stage))throw new IOException("未知的事务阶段。");
        t.stage=stage;Save(t);LocalState.Append("stage "+t.id+" "+stage);
    }
    // The updater is launched from a private copy: a running executable cannot
    // replace itself, and the copy keeps the transaction independent of the package.
    internal static void Launch(Transaction t) {
        if(!File.Exists(t.updater))throw new IOException("未找到独立更新程序 "+t.updater);
        if(!Finished(t)&&t.stage!=Stages.Verified)throw new IOException("更新资源尚未全部通过校验。");
        string dir=Path.Combine(Path.GetTempPath(),"KaJn-updater-"+t.id);
        Directory.CreateDirectory(dir);
        string copy=Path.Combine(dir,"KaJn.Updater.exe");
        File.Copy(t.updater,copy,true);
        File.Copy(t.manifest,Path.Combine(dir,"manifest.json"),true);
        string args="--self --root \""+t.root+"\" --pid "+t.pid+" --transaction "+t.id;
        var psi=new ProcessStartInfo(copy,args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true};
        using(var p=Process.Start(psi)){if(p==null)throw new IOException("未能启动独立更新程序。");}
        // The transaction stays at Verified until the updater owns the applying
        // stage; writing a stage here would race with the updater's own log.
    }
    // Called by the new launcher after a successful start.
    internal static bool Confirm(string id) {
        var t=Active();
        if(t==null||t.id!=id||Finished(t))return false;
        if(t.stage!=Stages.AwaitingConfirmation)return false;
        t.confirmed=true;
        t.stage=Stages.Completed;Save(t);
        LocalState.Append("confirmed "+id+" v"+t.toVersion);
        try{if(Directory.Exists(t.temp))Directory.Delete(t.temp,true);}catch{}
        return true;
    }
    // Called on launcher startup: an unfinished transaction is resumed by the
    // standalone updater (recovery / rollback), never silently discarded.
    internal static void Recover() {
        var t=Active();
        if(t==null||Finished(t))return;
        if(!File.Exists(t.updater)){
            LocalState.Append("recover "+t.id+" updater missing");
            return;
        }
        string dir=Path.Combine(Path.GetTempPath(),"KaJn-updater-"+t.id);
        Directory.CreateDirectory(dir);
        string copy=Path.Combine(dir,"KaJn.Updater.exe");
        File.Copy(t.updater,copy,true);
        string args="--self --recover --root \""+t.root+"\" --transaction "+t.id;
        Process.Start(new ProcessStartInfo(copy,args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true});
    }
}
}
