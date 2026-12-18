using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Mousse;
namespace KaJn {
internal static class Packages {
    public static string Safe(string root,string rel) {
        string path=root;
        foreach(var piece in rel.Replace('\\','/').Split('/')){
            if(piece.Length==0||piece.TrimEnd(' ','.')!=piece||piece.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
              Regex.IsMatch(piece,@"^(CON|AUX|NUL|PRN|LPT\d|COM\d)(\.|$)",RegexOptions.IgnoreCase))
                throw new IOException("压缩包路径无效。");
            path=Path.Combine(path,piece);
            if((Directory.Exists(path)||File.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("请移除链接后重试。");
        }
        return path;
    }
    public static void Unpack(string file,string dir,long limit){
        using(var z=ZipFile.OpenRead(file)){
            if(z.Entries.Count>20000)throw new IOException("压缩包文件过多。");
            foreach(var e in z.Entries) {
                if(e.Name.Length==0)continue;
                string dest=Safe(dir,e.FullName);
                if(e.Length>limit)throw new IOException("压缩包超过大小限制。");
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using(var s=e.Open())using(var w=File.Open(dest,FileMode.CreateNew,FileAccess.Write)){
                    byte[] b=new byte[81920];int n;
                    while((n=s.Read(b,0,b.Length))>0){
                        limit-=n;if(limit<0)throw new IOException("解压大小超过限制。");
                        w.Write(b,0,n);
                    }
                    if(w.Length!=e.Length)throw new IOException("压缩包数据不完整。");
                }
            }
        }
    }
    public static void Clean(string temp){
        var dir=new DirectoryInfo(temp);
        if(dir.Exists&&dir.Parent.FullName.Equals(new DirectoryInfo(Core.P("KaJn")).FullName,StringComparison.OrdinalIgnoreCase)
          &&Regex.IsMatch(dir.Name,"^stage-[0-9a-f]{32}$")&&(dir.Attributes&FileAttributes.ReparsePoint)==0)
            try{dir.Delete(true);}catch(IOException){}
    }
    public static string Stage(){
        return Directory.CreateDirectory(Core.P(@"KaJn\stage-"+Guid.NewGuid().ToString("N"))).FullName;
    }
    public static void Import(Config c,string source){
        Library.Ready();
        var tmp=Stage();
        try{
            if(File.Exists(source)){string d=Path.Combine(tmp,"data");Unpack(source,d,1073741824);source=d;}
            string src=source;
            if(!Path.GetFileName(src).Equals("saves",StringComparison.OrdinalIgnoreCase)){
                var dirs=new List<string>{src};
                for(int i=0;i<5;i++){
                    var candidates=dirs.Select(d=>Path.Combine(d,"saves")).Where(Directory.Exists).ToList();
                    if(candidates.Count>1)throw new IOException("发现多组存档，请单独选择其中一个 saves 目录。");
                    if(candidates.Count==1){src=candidates[0];break;}
                    dirs=dirs.SelectMany(d=>Directory.GetDirectories(d)).Where(d=>(File.GetAttributes(d)&FileAttributes.ReparsePoint)==0).Take(1001).ToList();
                    if(dirs.Count>1000)break;
                }
            }
            if(!Path.GetFileName(src).Equals("saves",StringComparison.OrdinalIgnoreCase)||!Directory.GetDirectories(src).Any(d=>Regex.IsMatch(Path.GetFileName(d),"^[0-9a-fA-F]{16}$")))
                throw new IOException("未找到 LMB 存档，请选择包含 saves 和用户编号目录的文件夹或 ZIP。");
            var home=Path.GetDirectoryName(c.Game.PathName);
            Directory.CreateDirectory(home);
            string target=Safe(home,"saves");
            if(src.Equals(target,StringComparison.OrdinalIgnoreCase))throw new IOException("来源就是当前存档。");
            if(home.StartsWith(src+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("存档目录不能互相嵌套。");
            string incoming=Path.Combine(home,"import-"+Guid.NewGuid().ToString("N"));
            int count=0;
            try{
                CopyTree(src,incoming,0,ref count);
                if(count<1)throw new IOException("存档为空。");
                var archive=Safe(home,@"save-backups\"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+@"\saves");
                if(Directory.Exists(target)){Directory.CreateDirectory(Path.GetDirectoryName(archive));Directory.Move(target,archive);}
                try{Directory.Move(incoming,target);}catch{if(Directory.Exists(archive))Directory.Move(archive,target);throw;}
            }finally{if(Directory.Exists(incoming)&&Path.GetDirectoryName(incoming)==home)Directory.Delete(incoming,true);}
        }finally{Clean(tmp);}
    }
    static void CopyTree(string from,string to,int depth,ref int count){
        if(depth>15||count>20000||(File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new IOException("无效的存档结构。");
        Directory.CreateDirectory(to);
        foreach(string f in Directory.GetFiles(from)){
            if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0||Regex.IsMatch(f,@"\.(exe|dll|asi|cmd|bat|ps1|lnk|vbs|js|scr)$",RegexOptions.IgnoreCase))throw new IOException("存档中存在程序或链接。");
            File.Copy(f,Path.Combine(to,Path.GetFileName(f)));count++;
        }
        foreach(string d in Directory.GetDirectories(from))CopyTree(d,Path.Combine(to,Path.GetFileName(d)),depth+1,ref count);
    }
}
internal class Release {
    public string tag_name { get; set; }
    public bool draft { get; set; } public bool prerelease { get; set; }
    public Asset[] assets { get; set; }
    public class Asset{public string name { get; set; } public string digest { get; set; }}
    public string VersionText {get{return tag_name.TrimStart('v');}}
    public static Release Parse(string json){
        var r=new JavaScriptSerializer().Deserialize<Release>(json);
        if(r==null||r.draft||r.prerelease||!Regex.IsMatch(r.tag_name??"",@"^v?\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$"))throw new IOException("未识别稳定版本。");
        Core.CompareVersion(r.VersionText,"0.0.0"); return r;
    }
}
internal static class Update {
    const string repo="larp-more-better/larp-more-better";
    static string[] apis={"https://api.github.com/repos/","https://git.gtahub.st/api/v1/repos/"};
    static string[] sites={"https://github.com/","https://git.gtahub.st/"};
    static void Download(string url,string file,long max,Action<string> status=null){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="GTA6lmb-KaJn/1.0";req.Timeout=status==null?9000:30000;req.ReadWriteTimeout=req.Timeout;
        using(var response=req.GetResponse()){
            if(response.ResponseUri.Scheme!="https")throw new IOException("需要 HTTPS 下载连接。");
            using(var s=response.GetResponseStream())using(var w=File.Create(file)){
                int n;var b=new byte[131072];long last=-1;
                while((n=s.Read(b,0,b.Length))>0){
                    if(w.Length+n>max)throw new IOException("下载大小超过限制。");
                    w.Write(b,0,n);
                    if(status!=null&&last!=w.Length/1048576){
                        last=w.Length/1048576;status("正在下载 "+Path.GetExtension(file)+"  ·  "+last+" MB");
                    }
                }
                if(response.ContentLength>=0&&response.ContentLength!=w.Length)throw new IOException("下载不完整。");
            }
        }
    }
    public static Release Check(){
        string temp=Packages.Stage();
        try{
            foreach(var api in apis)try{
                string path=Path.Combine(temp,"latest.json");
                Download(api+repo+"/releases/latest",path,4194304);
                return Release.Parse(File.ReadAllText(path));
            }catch(Exception){}
            throw new IOException("GitHub 和备用站暂时不可用。");
        }finally{Packages.Clean(temp);}
    }
    static Dictionary<string,string> Sums(string f){
        var sums=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var l in File.ReadAllLines(f)){
            var m=Regex.Match(l,@"^([0-9A-Fa-f]{64})\s+\*?(.+)$");
            if(m.Success)sums.Add(m.Groups[2].Value.Trim().Replace('\\','/'),m.Groups[1].Value.ToUpperInvariant());
        }
        return sums;
    }
    public static string Merge(string first,string stage){
        if(!first.EndsWith(".001",StringComparison.OrdinalIgnoreCase))return first;
        string path=first.Substring(0,first.Length-3),zip=Path.Combine(stage,"joined.zip");
        using(var w=File.Create(zip)){
            for(int i=1;i<=64;i++){
                string part=path+i.ToString("000");if(!File.Exists(part))break;
                using(var s=File.OpenRead(part)){
                    if(w.Length+s.Length>2147483648L)throw new IOException("分卷超出限制。");
                    s.CopyTo(w);
                }
            }
        }
        return zip;
    }
    public static void Fetch(Release r,Action<string> status){
        string stage=Packages.Stage(),tag=r.tag_name,baseName="larp-more-better-"+tag,zipName=baseName+"-universal.zip";
        try{
            string verified=null;string err="";
            string pinned=(r.assets??new Release.Asset[0]).Where(a=>a.name==zipName).Select(a=>a.digest??"").FirstOrDefault(x=>x.StartsWith("sha256:"));
            foreach(var site in sites)try{
                string baseUrl=site+repo+"/releases/download/"+tag+"/";
                status(site==sites[0]?"正在连接 GitHub…":"正在连接备用站 git.gtahub.st…");
                var dir=Directory.CreateDirectory(Path.Combine(stage,site==sites[0]?"github":"mirror")).FullName;
                string manifest=baseName+"-SHA256SUMS.txt",mf=Path.Combine(dir,manifest);
                var sums=new Dictionary<string,string>();
                try{Download(baseUrl+manifest,mf,1048576);sums=Sums(mf);}catch{if(pinned==null)throw;}
                if(pinned!=null)sums[zipName]=pinned.Substring(7).ToUpperInvariant();
                if(!sums.ContainsKey(zipName))throw new IOException("缺少完整包的 SHA-256。");
                string zip=Path.Combine(dir,zipName);
                bool whole=r.assets!=null&&r.assets.Any(a=>a.name==zipName);
                if(whole||!sums.ContainsKey(zipName+".001")){
                    try{Download(baseUrl+zipName,zip,2147483648L,status);}
                    catch{if(!sums.ContainsKey(zipName+".001"))throw;whole=false;}
                }
                if(!whole&&sums.ContainsKey(zipName+".001")){
                    for(int i=1;i<=64;i++){
                        string name=zipName+"."+i.ToString("000");if(!sums.ContainsKey(name))break;
                        var part=Path.Combine(dir,name);Download(baseUrl+name,part,536870912,status);
                        if(Core.Hash(part)!=sums[name])throw new IOException("分卷校验失败。");
                    }
                    zip=Merge(zip+".001",dir);
                }
                if(Core.Hash(zip)!=sums[zipName])throw new IOException("完整包校验失败。");
                verified=zip;break;
            }catch(Exception e){err=e.Message;}
            if(verified==null)throw new IOException("两个下载源均不可用或校验失败。\n"+err);
            status("正在验证并安装…");Install(verified,r.VersionText);
        }finally{Packages.Clean(stage);}
    }
    public static void Install(string file,string required=null,bool testSame=false){
        Library.Ready();
        string stage=Packages.Stage();
        try{
            var dir=Path.Combine(stage,"unpacked");
            Packages.Unpack(Merge(file,stage),dir,3221225472L);
            if(!File.Exists(Path.Combine(dir,"BUILD.txt"))&&!File.Exists(Path.Combine(dir,"bin","BUILD.txt"))){
                var folders=Directory.GetDirectories(dir);
                if(folders.Length!=1)throw new IOException("请选择 LMB 通用版安装包。");
                dir=folders[0];
            }
            string ver=Core.VersionName(dir);
            if((required!=null&&required!=ver)||(!testSame&&Core.CompareVersion(ver,Core.VersionName(Core.Root))<=0))throw new IOException("请使用比当前版本更新的 LMB 通用版。");
            var sums=Sums(Core.SumsFile(dir));
            var rels=new List<string>();
            if(File.Exists(Path.Combine(dir,"BUILD.txt")))rels.Add("BUILD.txt");
            foreach(var f in Directory.GetFiles(Path.Combine(dir,"bin"),"*",SearchOption.AllDirectories)){
                var rel=f.Substring(dir.Length+1).Replace('\\','/');
                if(Regex.IsMatch(rel,@"^bin/(mods/|mfg/|menyooStuff/|larp(-znver5)?-cn\.exe|dlssg_sm86|version\.dll|KaJn-run\.ps1|shader-replace/)",RegexOptions.IgnoreCase))continue;
                rels.Add(rel);
            }
            foreach(string needed in new[]{"bin/larp.exe","bin/larp-znver5.exe","bin/version.json"})
                if(!rels.Contains(needed))throw new IOException("安装包缺少 "+needed);
            bool hasLaunch=rels.Contains("bin/launch.ps1");
            if(hasLaunch&&!rels.Contains("bin/settings-template.ini"))throw new IOException("安装包缺少 bin/settings-template.ini");
            foreach(var rel in rels){
                if(rel.Equals("bin/SHA256SUMS.txt",StringComparison.OrdinalIgnoreCase))continue;
                if(!sums.ContainsKey(rel)||Core.Hash(Packages.Safe(dir,rel))!=sums[rel])throw new IOException("文件校验失败 "+rel);
            }
            if(hasLaunch)Core.Runner(File.ReadAllText(Path.Combine(dir,"bin/launch.ps1")));

            if(File.Exists(Path.Combine(dir,"SHA256SUMS.txt")))rels.Add("SHA256SUMS.txt");
            bool syncRootBuild=!rels.Contains("BUILD.txt")&&rels.Contains("bin/BUILD.txt");
            var staleDlss=new List<string>();
            if(rels.Contains("bin/streamline/nvngx_dlss.dll")){
                foreach(string stale in new[]{"bin/dlss/nvngx_dlss.dll","bin/dlss/nvngx_dlssg.dll"})
                    if(!rels.Contains(stale)&&File.Exists(Core.P(stale)))staleDlss.Add(stale);
            }
            var tracked=new List<string>(rels);
            if(syncRootBuild)tracked.Add("BUILD.txt");
            tracked.AddRange(staleDlss);
            string backup=Core.Backup("LMB-"+Core.VersionName(Core.Root));
            var done=new List<string>();
            foreach(string rel in tracked){
                string path=Packages.Safe(Core.Root,rel);
                if(File.Exists(path)){
                    string bak=Packages.Safe(backup,rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(bak));File.Copy(path,bak);
                }
            }
            foreach(var rel in new[]{"bin/larp-cn.exe","bin/larp-znver5-cn.exe","KaJn/language/engine.ini"}){
                if(File.Exists(Core.P(rel))){
                    var keep=Path.Combine(backup,rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(keep));File.Copy(Core.P(rel),keep);
                }
            }
            File.WriteAllLines(Path.Combine(backup,"installed.txt"),tracked);
            try{
                foreach(var rel in rels){
                    string path=Packages.Safe(Core.Root,rel);Directory.CreateDirectory(Path.GetDirectoryName(path));
                    done.Add(rel);File.Copy(Packages.Safe(dir,rel),path,true);
                }
                if(syncRootBuild){done.Add("BUILD.txt");File.Copy(Packages.Safe(dir,"bin/BUILD.txt"),Core.P("BUILD.txt"),true);}
                foreach(var stale in staleDlss){done.Add(stale);if(File.Exists(Core.P(stale)))File.Delete(Core.P(stale));}
                Core.Write(Core.P(@"KaJn\last-update.txt"),Path.GetFileName(backup));
            }catch{Restore(backup,done);throw;}
        }finally{Packages.Clean(stage);}
    }
    static void Restore(string backup,IEnumerable<string> files){
        foreach(var rel in files.Reverse()){
            if(!rel.StartsWith("bin/")&&rel!="BUILD.txt"&&rel!="SHA256SUMS.txt")throw new IOException("备份清单异常。");
            string src=Packages.Safe(backup,rel),target=Packages.Safe(Core.Root,rel);
            if(File.Exists(src))File.Copy(src,target,true);else if(File.Exists(target))File.Delete(target);
        }
    }
    public static void Rollback(){
        Library.Ready();
        string f=Core.P(@"KaJn\last-update.txt"),name=Core.Text(f);
        if(!Regex.IsMatch(name,@"^LMB-[\dA-Za-z._-]+$"))throw new IOException("没有可用的更新备份。");
        string backup=Packages.Safe(Core.P(@"KaJn\backups"),name);
        Restore(backup,File.ReadAllLines(Path.Combine(backup,"installed.txt")));
        foreach(var rel in new[]{"bin/larp-cn.exe","bin/larp-znver5-cn.exe","KaJn/language/engine.ini"}){
            if(File.Exists(Path.Combine(backup,rel)))File.Copy(Path.Combine(backup,rel),Core.P(rel),true);
        }
        File.Delete(f);
    }
}
}
