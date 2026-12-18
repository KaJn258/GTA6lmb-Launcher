using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KaJn {
internal sealed class InstalledEntry {
    public string path { get; set; }
    public string sha256 { get; set; }
}
// The local installation manifest is the only trusted description of what this
// installation owns. It is written atomically after a successful transaction.
internal sealed class InstalledState {
    public int schemaVersion { get; set; }
    public string version { get; set; }
    public InstalledEntry[] files { get; set; }
    internal Dictionary<string,string> ByPath() {
        var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in files)d[f.path]=f.sha256;
        return d;
    }
}
internal sealed class MigrationReport {
    internal string Version,Match;
    internal int Trusted,Modified,Unknown;
    internal List<string> Notes=new List<string>();
}
internal static class LocalState {
    internal const string StateFile=@"KaJn\update\installed.json";
    internal const string Log=@"KaJn\update\migration.log";
    static readonly string[] Exact={
        "game-dir.txt","env.ini","options.ini","bindings.ini","controls.ini","KaJn/paths.ini","KaJn/launcher-error.log"};
    static readonly string[] Prefix={
        "KaJn/backups/","KaJn/update/","KaJn/preview/","KaJn/zeXPro/","KaJn/original/",
        "data/","cache/","logs/","mods/","fg-switch/","saves/","archive/",
        "bin/mods/","bin/menyooStuff/","bin/dlssg_sm86/","bin/shader-replace/","bin/mfg/"};
    static string Norm(string p){return p.Replace('\\','/').TrimStart('/');}
    internal static bool Protected(string rel) {
        string p=Norm(rel);
        if(Exact.Contains(p,StringComparer.OrdinalIgnoreCase))return true;
        foreach(var x in Prefix)if(p.StartsWith(x,StringComparison.OrdinalIgnoreCase))return true;
        if(Regex.IsMatch(p,@"\.(log|lnk|part|tmp)$|\.upgrade-|\.staging-",RegexOptions.IgnoreCase))return true;
        return false;
    }
    internal static InstalledState Load() {
        string p=Core.P(StateFile);
        if(!File.Exists(p))return null;
        try{
            var s=new JavaScriptSerializer().Deserialize<InstalledState>(File.ReadAllText(p,Encoding.UTF8));
            if(s==null||s.schemaVersion!=1||String.IsNullOrEmpty(s.version)||s.files==null||s.files.Length>ManifestReader.MaxFiles)
                throw new IOException("本地安装清单格式无效。");
            foreach(var f in s.files)
                if(f==null||!ManifestPaths.Valid(f.path)||!Regex.IsMatch(f.sha256??"",@"\A[0-9A-Fa-f]{64}\z"))
                    throw new IOException("本地安装清单内容无效。");
            Core.CompareVersion(s.version,"0.0.0");
            return s;
        }catch(Exception e){throw new IOException("本地安装清单损坏，请使用「检查与修复」或完整安装包。"+e.Message);}
    }
    internal static void Save(InstalledState s) {
        var json=new JavaScriptSerializer();
        Core.Write(Core.P(StateFile),json.Serialize(s));
    }
    // Trusted historical manifests, embedded in the launcher so no network or
    // intermediate release is needed for the first migration.
    internal static Dictionary<string,string> History(string version) {
        string text=Core.ReadResource("history");
        string best=BestVersion(version);
        if(best.Length==0)return new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in text.Split('\n')){
            string[] a=line.TrimEnd('\r').Split('\t');
            if(a.Length==3&&a[0]==best)d[a[1]]=a[2];
        }
        return d;
    }
    internal static string HistoryVersion(string version) {
        var d=History(version);return d.Count==0?"":BestVersion(version);
    }
    static string BestVersion(string version) {
        string text=Core.ReadResource("history"),best="";bool any=false;
        foreach(string line in text.Split('\n')){
            string[] a=line.TrimEnd('\r').Split('\t');
            if(a.Length!=3||Core.CompareVersion(a[0],version)>0)continue;
            if(!any||Core.CompareVersion(a[0],best)>0){best=a[0];any=true;}
        }
        return best;
    }
    // First migration: only files whose path AND hash match a trusted historical
    // manifest become managed. Unknown files are never deleted or claimed.
    internal static InstalledState Migrate(string version,out MigrationReport report) {
        report=new MigrationReport{Version=version,Match=BestVersion(version)};
        var history=History(version);
        if(history.Count==0){
            report.Notes.Add("没有可用的可信历史清单，仅建立空的本地安装清单；未知文件一律保留。");
            var s=new InstalledState{schemaVersion=1,version=version,files=new InstalledEntry[0]};
            Save(s);Append("migrate "+version+" no-history");
            return s;
        }
        var entries=new List<InstalledEntry>();
        foreach(var pair in history){
            string path=Core.P(pair.Key);
            if(!File.Exists(path))continue;
            string hash;
            try{hash=Core.Hash(path);}catch{continue;}
            if(String.Equals(hash,pair.Value,StringComparison.OrdinalIgnoreCase)){report.Trusted++;entries.Add(new InstalledEntry{path=pair.Key,sha256=pair.Value});}
            else{report.Modified++;entries.Add(new InstalledEntry{path=pair.Key,sha256=hash});report.Notes.Add("已修改的受管理文件 "+pair.Key);}
        }
        string root=Path.GetFullPath(Core.Root);
        foreach(string file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)){
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
            string rel=Norm(file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar));
            if(history.ContainsKey(rel)||Protected(rel))continue;
            report.Unknown++;
        }
        if(report.Unknown>0)report.Notes.Add("发现 "+report.Unknown+" 个无法确认归属的文件，已保留并记录，不会自动删除。");
        var state=new InstalledState{schemaVersion=1,version=version,files=entries.ToArray()};
        Save(state);
        Append("migrate "+version+" from "+report.Match+" trusted="+report.Trusted+" modified="+report.Modified+" unknown="+report.Unknown);
        return state;
    }
    internal static void Append(string line) {
        try{
            string p=Core.P(Log);Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.AppendAllText(p,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+line+"\r\n",Encoding.UTF8);
        }catch{}
    }
}
}
