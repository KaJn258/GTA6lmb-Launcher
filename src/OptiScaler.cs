using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KaJn {
// XeSS 帧生成（OptiScaler v10.0.0-pre1 + XeMFG XMX）组件：随包放在 KaJn\optiscaler，
// 安装时按官方目录布局把 OptiScaler.dll→bin\dxgi.dll、OptiScaler.ini、OptiScaler\、Licenses\ 放进 bin，
// 由 bin\larp*.exe 启动时自动加载；可随时卸载（只删除与清单哈希一致的内置文件）。
internal static class OptiScaler {
    public const string Dir=@"KaJn\optiscaler";
    const string ManifestPin="53EA4F35EF5DC0CFDEA3738CC87E1A285D0C4E3A055E0ACC1E1B1B1BA4C323ED";
    public static string Folder{get{return Core.P(Dir);}}
    public static string Store(string rel){return Path.Combine(Folder,rel);}
    public static string Manifest{get{return Store("SHA256SUMS.txt");}}
    public static bool StoreReady(){
        try{
            return File.Exists(Manifest)&&String.Equals(Core.Hash(Manifest),ManifestPin,StringComparison.OrdinalIgnoreCase)
                &&File.Exists(Store("OptiScaler.dll"))
                &&File.Exists(Store(@"OptiScaler\custom\XeMFG XMX\dlssg\dlssg_to_xefg_intel_is_better.dll"));
        }catch(Exception){return false;}
    }
    static IEnumerable<KeyValuePair<string,string>> Files(){
        foreach(string line in File.ReadAllLines(Manifest)){
            int i=line.IndexOf("  ",StringComparison.Ordinal);
            if(i<=0)continue;
            yield return new KeyValuePair<string,string>(line.Substring(i+2).Replace('/',Path.DirectorySeparatorChar),line.Substring(0,i));
        }
    }
    static string Destination(string rel){
        if(String.Equals(rel,"OptiScaler.dll",StringComparison.OrdinalIgnoreCase))return Core.P(@"bin\dxgi.dll");
        return Path.Combine(Core.P("bin"),rel);
    }
    public static bool Installed(){
        try{
            if(!StoreReady())return false;
            string dxgi=Core.P(@"bin\dxgi.dll");
            return File.Exists(dxgi)&&Core.Hash(dxgi)==Core.Hash(Store("OptiScaler.dll"))
                &&File.Exists(Core.P(@"bin\OptiScaler.ini"))
                &&File.Exists(Core.P(@"bin\OptiScaler\custom\XeMFG XMX\dlssg\dlssg_to_xefg_intel_is_better.dll"));
        }catch(Exception){return false;}
    }
    public static bool Preset(){
        try{
            string ini=Core.P(@"bin\OptiScaler.ini");
            return File.Exists(ini)&&Core.Hash(ini)==Core.Hash(Store("OptiScaler.ini"));
        }catch(Exception){return false;}
    }
    static void VerifyStore(){
        if(!StoreReady())throw new IOException("OptiScaler 组件缺失或校验失败（KaJn\\optiscaler）。请重新解压完整发布包。");
        var bad=new List<string>();
        foreach(var kv in Files()){
            string p=Store(kv.Key);
            if(!File.Exists(p)||Core.Hash(p)!=kv.Value)bad.Add(kv.Key);
        }
        if(bad.Count>0)throw new IOException("OptiScaler 组件文件不完整："+String.Join("、",bad.Take(3))+(bad.Count>3?" 等":"")+"。请重新解压完整发布包。");
    }
    public static void Install(Config c){
        VerifyStore();
        string dxgi=Core.P(@"bin\dxgi.dll"),ver=Core.P(@"bin\version.dll"),storeDll=Store("OptiScaler.dll");
        if(File.Exists(dxgi)&&Core.Hash(dxgi)!=Core.Hash(storeDll))
            throw new IOException("bin 目录已有其他 dxgi.dll，已停止安装以免覆盖。");
        if(File.Exists(ver)){
            if(Core.Hash(ver)!=Core.Proxy)throw new IOException("bin 目录存在未知 version.dll，请先移除后再安装 OptiScaler。");
            if(!Config.Legacy(c.Mode))throw new IOException("检测到旧代理 version.dll，请先在「超分与帧生成」切回 LMB 原生。");
            c.RemoveLegacy();
        }
        foreach(var kv in Files()){
            string dst=Destination(kv.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(Store(kv.Key),dst,true);
        }
        Directory.CreateDirectory(Core.P(@"bin\OptiScaler\plugins"));
        if(Config.Legacy(c.Mode))c.RemoveLegacy();
        var gen=c.Get("frame_generator");if(gen!=null)gen.Value="dlss";
        var warp=c.Get("frame_warp");if(warp!=null)warp.Value="off";
        c.Save();
    }
    public static void ApplyPreset(){
        VerifyStore();
        if(!File.Exists(Core.P(@"bin\dxgi.dll")))throw new IOException("请先安装 OptiScaler。");
        File.Copy(Store("OptiScaler.ini"),Core.P(@"bin\OptiScaler.ini"),true);
    }
    public static void Uninstall(){
        if(!StoreReady())throw new IOException("OptiScaler 组件缺失（KaJn\\optiscaler）。");
        foreach(var kv in Files()){
            string dst=Destination(kv.Key);
            try{
                if(File.Exists(dst)&&Core.Hash(dst)==kv.Value)File.Delete(dst);
            }catch(IOException){}
        }
        // 只清理空目录；用户自己放进来的文件或改过的配置保留。
        foreach(string root in new[]{Core.P(@"bin\OptiScaler"),Core.P(@"bin\Licenses")}){
            if(!Directory.Exists(root))continue;
            foreach(string dir in Directory.GetDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length)){
                try{if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);}catch(IOException){}
            }
            try{if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root);}catch(IOException){}
        }
    }
}
}
