using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace KaJn {
// A remote manifest describes the COMPLETE managed file set of the latest package.
// It is never a delta between two neighbouring versions.
internal sealed class ManifestFile {
    public string path { get; set; }
    public long size { get; set; }
    public string sha256 { get; set; }
    public string asset { get; set; }
    public long offset { get; set; }
    public string policy { get; set; }
}
internal sealed class VersionManifest {
    public int schemaVersion { get; set; }
    public string version { get; set; }
    public string minimumUpdaterVersion { get; set; }
    public string notes { get; set; }
    public string project { get; set; }
    public ManifestFile[] files { get; set; }
    internal Dictionary<string,ManifestFile> ByPath() {
        var d=new Dictionary<string,ManifestFile>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in files)d.Add(f.path,f);
        return d;
    }
}
// Path checks are shared by the launcher, the downloader and the updater.
// Absolute paths, traversal, reserved names, reparse points and case collisions are rejected.
internal static class ManifestPaths {
    internal static bool Valid(string rel) {
        if(String.IsNullOrEmpty(rel)||rel.Length>260||rel[0]=='/'||rel[0]=='\\'||rel.IndexOf(':')>=0||
           rel.IndexOf('\0')>=0||rel.Contains("..")||rel.EndsWith(" ")||rel.EndsWith("."))return false;
        foreach(var piece in rel.Replace('\\','/').Split('/')){
            if(piece.Length==0||piece.TrimEnd(' ','.')!=piece||piece.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
               Regex.IsMatch(piece,@"^(CON|AUX|NUL|PRN|LPT\d|COM\d)(\.|$)",RegexOptions.IgnoreCase))return false;
        }
        return true;
    }
    internal static string Safe(string root,string rel) {
        if(!Valid(rel))throw new IOException("清单路径无效："+rel);
        string full=Path.GetFullPath(Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar)));
        string prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("清单路径越出安装目录："+rel);
        for(string p=full;p.Length>prefix.Length;p=Path.GetDirectoryName(p)){
            try{
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("目标路径包含链接或联接："+p);
            }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
        return full;
    }
    // A directory is only removed when it is empty and inside the allowed root.
    internal static void PruneEmpty(string root,string rel) {
        string dir=Path.GetDirectoryName(Safe(root,rel));
        string prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        while(dir.Length>prefix.Length){
            try{if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);else break;}
            catch(IOException){break;}
            dir=Path.GetDirectoryName(dir);
        }
    }
}
internal static class ManifestReader {
    internal const int Schema=1;
    internal const int MaxFiles=20000;
    const int MaxBytes=8388608;
    static readonly string[] SourcesList={
        "https://raw.githubusercontent.com/"+LauncherUpdate.Repo+"/main/updates/manifest.json",
        "https://cdn.jsdelivr.net/gh/"+LauncherUpdate.Repo+"@main/updates/manifest.json"};
    static bool HashText(string s){return Regex.IsMatch(s??"",@"\A[0-9A-Fa-f]{64}\z");}
    static VersionManifest Verify(byte[] bytes) {
        var json=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=10};
        var utf=new UTF8Encoding(false,true);
        if(bytes==null||bytes.Length>MaxBytes)throw new InvalidDataException("文件清单过长。");
        var env=json.Deserialize<LauncherUpdate.Envelope>(utf.GetString(bytes));
        if(env==null||String.IsNullOrEmpty(env.body)||String.IsNullOrEmpty(env.signature))
            throw new InvalidDataException("文件清单格式无效。");
        byte[] data;
        try{data=Convert.FromBase64String(env.body);}catch{throw new InvalidDataException("文件清单编码无效。");}
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
            rsa.PersistKeyInCsp=false;
            rsa.FromXmlString(LauncherUpdate.PublicKey);
            if(!rsa.VerifyData(data,CryptoConfig.MapNameToOID("SHA256"),Convert.FromBase64String(env.signature)))
                throw new InvalidDataException("启动器更新清单签名无效。");
        }
        var m=json.Deserialize<VersionManifest>(utf.GetString(data));
        Validate(m);
        return m;
    }
    internal static void Validate(VersionManifest m) {
        if(m==null||m.schemaVersion!=Schema||m.project!=LauncherUpdate.Repo)throw new InvalidDataException("不支持的文件清单版本。");
        Version v;
        if(!Version.TryParse(m.version,out v)||v.Revision<0||v.ToString()!=m.version)
            throw new InvalidDataException("文件清单版本号无效。");
        Version min;
        if(!Version.TryParse(m.minimumUpdaterVersion,out min)||min.Revision<0)
            throw new InvalidDataException("更新程序兼容性信息无效。");
        if(Core.CompareVersion(m.minimumUpdaterVersion,LauncherUpdate.Current.ToString())>0)
            throw new InvalidDataException("当前启动器版本过旧，请先使用完整安装包。");
        if(m.notes==null||m.notes.Length>4096||m.files==null||m.files.Length<1||m.files.Length>MaxFiles)
            throw new InvalidDataException("文件清单内容无效。");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exact=new HashSet<string>(StringComparer.Ordinal);
        long total=0;
        foreach(var f in m.files){
            if(f==null||!ManifestPaths.Valid(f.path)||!HashText(f.sha256)||f.size<0||f.size>2147483647L||
               f.offset<0||f.offset>2147483647L||
               !Regex.IsMatch(f.asset??"",@"\A[A-Za-z0-9._-]{1,92}\.zip\z")||
               (f.policy!="managed"&&f.policy!="config"&&f.policy!="protected"))
                throw new InvalidDataException("清单文件信息无效："+(f==null?"":f.path));
            if(!seen.Add(f.path)||!exact.Add(f.path))throw new InvalidDataException("清单包含重复或大小写冲突的路径："+f.path);
            total+=f.size;
            if(total>4294967296L)throw new InvalidDataException("文件清单总大小超限。");
        }
    }
    internal static VersionManifest Parse(byte[] bytes){return Verify(bytes);}
    internal static VersionManifest ParseFile(string file){return Verify(File.ReadAllBytes(file));}
    static void Read(string url,Stream output) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="KaJn-Launcher/"+LauncherUpdate.Current;
        req.Timeout=12000;req.ReadWriteTimeout=12000;req.KeepAlive=false;req.MaximumAutomaticRedirections=6;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using(var r=(HttpWebResponse)req.GetResponse()){
            if(r.StatusCode!=HttpStatusCode.OK||r.ResponseUri.Scheme!="https"||r.ContentLength>MaxBytes)
                throw new IOException("服务器没有返回预期的文件清单。");
            using(var input=r.GetResponseStream()){
                var buf=new byte[32768];int n;
                while((n=input.Read(buf,0,buf.Length))!=0){
                    if(output.Length+n>MaxBytes)throw new IOException("文件清单超过大小限制。");
                    output.Write(buf,0,n);
                }
            }
        }
    }
    // Returns the signed envelope bytes. The updater re-verifies them later,
    // so the launcher must keep the exact bytes it validated.
    internal static byte[] CheckBytes() {
        Exception last=null;
        foreach(string url in SourcesList){
            try{
                using(var m=new MemoryStream()){
                    Read(url,m);byte[] bytes=m.ToArray();Verify(bytes);return bytes;
                }
            }catch(Exception e){last=e;}
        }
        throw new IOException("无法取得已签名的完整文件清单。",last);
    }
    internal static VersionManifest Check() {return Verify(CheckBytes());}
    internal static string AssetUrl(VersionManifest m,ManifestFile f) {
        return LauncherUpdate.Home+"/releases/download/v"+m.version+"/"+f.asset;
    }
    internal static string[] AssetSources(VersionManifest m,ManifestFile f) {
        string direct=AssetUrl(m,f);
        return new[]{direct,"https://gh-proxy.com/"+direct};
    }
}
}
