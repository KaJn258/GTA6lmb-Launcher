using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace KaJn {
internal enum ChangeKind { Add, Replace, Migrate, Skip, Delete }
internal sealed class PlanItem {
    public string Path,Sha256,Asset,Policy,OldSha;
    public long Size,Offset,LocalSize;
    public ChangeKind Kind;
    internal string KindText(){
        switch(Kind){
            case ChangeKind.Add:return "add";
            case ChangeKind.Replace:return "replace";
            case ChangeKind.Migrate:return "migrate";
            case ChangeKind.Delete:return "delete";
            default:return "skip";
        }
    }
}
// The remote manifest is the target state. The local installation manifest is
// the only trusted source for deletions; the directory scan is never used as one.
internal sealed class UpdatePlan {
    public string FromVersion,ToVersion,Notes;
    public List<PlanItem> Items=new List<PlanItem>();
    public List<string> Protected=new List<string>();
    public List<string> Warnings=new List<string>();
    public long DownloadBytes,TempBytes,BackupBytes,SkippedBytes;
    public bool VersionUp,RepairOnly;
    public int AddCount{get{return Items.Count(i=>i.Kind==ChangeKind.Add);}}
    public int ReplaceCount{get{return Items.Count(i=>i.Kind==ChangeKind.Replace||i.Kind==ChangeKind.Migrate);}}
    public int DeleteCount{get{return Items.Count(i=>i.Kind==ChangeKind.Delete);}}
    public int SkipCount{get{return Items.Count(i=>i.Kind==ChangeKind.Skip);}}
    public IEnumerable<PlanItem> Downloads{get{return Items.Where(i=>i.Kind==ChangeKind.Add||i.Kind==ChangeKind.Replace||i.Kind==ChangeKind.Migrate);}}
    internal static string Hash(string file){
        try{return Core.Hash(file);}catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}
    }
    internal static UpdatePlan Build(VersionManifest remote,InstalledState local,string root,bool repairOnly) {
        if(remote==null||local==null)throw new IOException("缺少可信文件清单。");
        int cmp=Core.CompareVersion(remote.version,local.version);
        if(cmp<0)throw new IOException("远程清单版本低于本地版本，已拒绝非预期降级。");
        if(repairOnly&&cmp!=0)throw new IOException("当前安装版本的可信清单与目标版本不一致，只能通过升级至最新版完成修复。");
        var target=remote.ByPath();
        var owned=local.ByPath();
        var p=new UpdatePlan{FromVersion=local.version,ToVersion=remote.version,Notes=remote.notes,
            VersionUp=cmp>0,RepairOnly=repairOnly};
        foreach(var f in remote.files){
            string full=ManifestPaths.Safe(root,f.path);
            bool exists=File.Exists(full);
            string actual=exists?Hash(full):"";
            long localSize=exists?new FileInfo(full).Length:0;
            bool config=f.policy=="config";
            // Config files legitimately differ from the package default: their state
            // is the value recorded in the trusted local manifest, not the bytes.
            bool damaged=!exists||(owned.ContainsKey(f.path)&&!config&&
                !String.Equals(actual,owned[f.path],StringComparison.OrdinalIgnoreCase));
            // The signed manifest is authoritative for shipped files: user-data
            // protection applies to local-only paths, never to a listed package
            // file (config files use field-level migration instead).
            if(f.policy=="protected"){
                p.Protected.Add(f.path);
                p.Items.Add(new PlanItem{Path=f.path,Sha256=f.sha256,Asset=f.asset,Policy=f.policy,Kind=ChangeKind.Skip,Size=f.size,Offset=f.offset,LocalSize=localSize});
                continue;
            }
            if(repairOnly){
                // Repair only restores missing or damaged managed files of the SAME version.
                if(!owned.ContainsKey(f.path)||!damaged)continue;
            }
            ChangeKind kind;
            if(!exists)kind=ChangeKind.Add;
            else if(config)kind=owned.ContainsKey(f.path)&&String.Equals(owned[f.path],f.sha256,StringComparison.OrdinalIgnoreCase)
                ?ChangeKind.Skip:ChangeKind.Migrate;
            else if(String.Equals(actual,f.sha256,StringComparison.OrdinalIgnoreCase))kind=ChangeKind.Skip;
            else kind=ChangeKind.Replace;
            var item=new PlanItem{Path=f.path,Sha256=f.sha256,Asset=f.asset,Policy=f.policy,Kind=kind,
                Size=f.size,Offset=f.offset,LocalSize=localSize,OldSha=owned.ContainsKey(f.path)?owned[f.path]:actual};
            p.Items.Add(item);
            if(kind==ChangeKind.Skip)p.SkippedBytes+=f.size;
            else{
                p.DownloadBytes+=f.size;
                if(exists)p.BackupBytes+=localSize;
            }
        }
        foreach(var pair in owned){
            if(target.ContainsKey(pair.Key))continue;
            string full=ManifestPaths.Safe(root,pair.Key);
            if(LocalState.Protected(pair.Key)){p.Protected.Add(pair.Key);continue;}
            if(!File.Exists(full))continue;
            string actual=Hash(full);
            if(!String.Equals(actual,pair.Value,StringComparison.OrdinalIgnoreCase)){
                p.Warnings.Add("新版不再包含但已被修改，已保留："+pair.Key);
                p.Protected.Add(pair.Key);
                continue;
            }
            long size=new FileInfo(full).Length;
            p.Items.Add(new PlanItem{Path=pair.Key,Sha256=pair.Value,Kind=ChangeKind.Delete,LocalSize=size,OldSha=pair.Value});
            p.BackupBytes+=size;
        }
        p.TempBytes=p.DownloadBytes+4194304L;
        p.Items=p.Items.OrderBy(i=>i.Path,StringComparer.OrdinalIgnoreCase).ToList();
        return p;
    }
    internal string Summary(){
        return "新增 "+AddCount+" / 替换 "+ReplaceCount+" / 删除 "+DeleteCount+" / 跳过 "+SkipCount+
            " · 下载 "+(DownloadBytes/1048576.0).ToString("0.0")+" MB · 备份 "+(BackupBytes/1048576.0).ToString("0.0")+" MB";
    }
}
}
