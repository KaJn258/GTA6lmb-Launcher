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
// The repository and the two download paths are fixed. No unsigned URL or launch arguments.
internal static class LauncherUpdate {
    internal const string Repo="a2754657068/GTA6lmb-Launcher";
    internal const string Home="https://github.com/"+Repo;
    internal const string PublicKey="<RSAKeyValue><Modulus>xtIRtLVQKAEfKp3ClXHtMGKbA2PHA7YbdmC18cKH2cFAvl9+mLsAmnLdyh0x57ewH3tuyjAvvhS0g8O6/FxpSmgv7o/UJL+F1zs2Ck9rhiL7feLh7zKwPv2LG4gTmZ9kN/feBIf5byeYO01feErXhmjph1iVUahuRsBAx3tlcHfAJnYP6t7I3yOjmaBA6cKO7BJG2p70pQDpL455eSOLwoBpOR/Pd2UE/wzP+2zoJHMNPTZ+fWWz1PZG5rUtmboh+i5iStRuHudvBWrH9MLux/dBtD9lavPTsHzdn0G7LClUkMslQYbWcEZxSjnGBssbzaVDFf08LV1ZWMCvgr0m3LcAJ8h85FrRcYQK9/62mnnTbX/mJf5jG4X347RUL5r8WM7/vV6W97Bm7h8YilOFwAyHIRT1vlSBrCo0kRKJAR6Isp0nEwP4AxuweoeAuRxXH76nGrPTpiqxgMxaiVD6dbLebcZKSIMKRFg7fWo8q70X1bDzJc8HaE7g2lQm0NlV</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    internal static Version Current { get {return Version.Parse(FileVersionInfo.GetVersionInfo(typeof(LauncherUpdate).Assembly.Location).FileVersion);} }
    internal sealed class Envelope {public string body{get;set;} public string signature{get;set;}}
    internal sealed class Package {
        public string type{get;set;} public string[] bases{get;set;}
        public long size{get;set;} public string sha256{get;set;}
        public string name{get;set;} public string host{get;set;}
        public bool Matches(string hash){
            return type=="full" || (bases!=null && bases.Contains(hash,StringComparer.OrdinalIgnoreCase));
        }
    }
    internal sealed class Plan {
        public string version{get;set;} public string notes{get;set;}
        public string project{get;set;} public Package[] packages{get;set;}
        internal Package Select(string hash){
            return packages.Where(p=>p.Matches(hash)).OrderBy(p=>p.type=="patch"?0:1).ThenBy(p=>p.size).FirstOrDefault();
        }
    }
    static bool ValidHash(string s){return Regex.IsMatch(s??"",@"\A[0-9A-Fa-f]{64}\z");}
    internal static Plan Parse(byte[] bytes){
        var json=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=10};
        var utf=new UTF8Encoding(false,true);
        if(bytes.Length>65536)throw new InvalidDataException("清单过长。");
        var env=json.Deserialize<Envelope>(utf.GetString(bytes));
        byte[] data=Convert.FromBase64String(env.body);
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
            rsa.PersistKeyInCsp=false;
            rsa.FromXmlString(PublicKey);
            if(!rsa.VerifyData(data,CryptoConfig.MapNameToOID("SHA256"),Convert.FromBase64String(env.signature)))
                throw new InvalidDataException("启动器更新签名无效。");
        }
        var p=json.Deserialize<Plan>(utf.GetString(data));
        Version v;
        if(p==null||p.project!=Repo||!Version.TryParse(p.version,out v)||v.Revision<0||v.ToString()!=p.version||
            p.packages==null||p.packages.Length<1||p.packages.Length>32||p.notes==null||p.notes.Length>550)
            throw new InvalidDataException("不支持的更新清单。");
        foreach(var q in p.packages){
            if(q==null||!ValidHash(q.sha256)||q.size<1||q.size>2000000000L||
                !Regex.IsMatch(q.name??"",@"\AGTA6lmb-[a-zA-Z0-9._-]{1,92}\.exe\z")||
                (q.type!="patch"&&q.type!="full")||(q.host!="release"&&q.host!="git")||
                (q.type=="patch"&&(q.bases==null||q.bases.Length==0||!q.bases.All(ValidHash))))
                throw new InvalidDataException("安装包信息无效。");
        }
        return p;
    }
    static string[] GitSources(string file){
        return new[]{"https://raw.githubusercontent.com/"+Repo+"/main/updates/"+file,
            "https://cdn.jsdelivr.net/gh/"+Repo+"@main/updates/"+file};
    }
    static void Read(string url,Stream outFile,long limit,Action<string> status){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="KaJn-Launcher/"+Current;
        req.Timeout=status==null?8000:22000;req.ReadWriteTimeout=req.Timeout;
        req.KeepAlive=false;req.MaximumAutomaticRedirections=6;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        var clock=Stopwatch.StartNew();
        using(var r=(HttpWebResponse)req.GetResponse()){
            if(r.StatusCode!=HttpStatusCode.OK||r.ResponseUri.Scheme!="https"||r.ContentLength>limit)
                throw new IOException("服务器没有返回预期的安装文件。");
            using(var input=r.GetResponseStream()){
                var buf=new byte[131072];int n;long last=-1;
                while((n=input.Read(buf,0,buf.Length))!=0){
                    if(outFile.Length+n>limit||clock.Elapsed.TotalSeconds>(status==null?20:1800))
                        throw new IOException("下载大小超限或连接超时。");
                    outFile.Write(buf,0,n);
                    long pct=outFile.Length*100/limit;
                    if(status!=null&&pct!=last){last=pct;status("正在下载启动器更新   "+pct+"%");}
                }
            }
        }
    }
    internal static Plan Check(){
        Exception last=null;
        foreach(string url in GitSources("stable.json")){
            try{using(var m=new MemoryStream()){Read(url,m,65536,null);return Parse(m.ToArray());}}
            catch(Exception e){last=e;}
        }
        throw new IOException("无法取得已签名的更新清单。",last);
    }
    static IEnumerable<string> Sources(Plan plan,Package p){
        if(p.host=="git"){
            foreach(string s in GitSources(p.name))yield return s;
        }else{
            string direct=Home+"/releases/download/v"+plan.version+"/"+p.name;
            yield return direct;
            yield return "https://gh-proxy.com/"+direct;
        }
    }
    internal static void Verify(Package p,string file){
        if(new FileInfo(file).Length!=p.size||!String.Equals(Core.Hash(file),p.sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("下载内容校验失败，未执行安装包。");
    }
    internal static string Fetch(Plan plan,Package p,Action<string> status){
        if(Version.Parse(plan.version)<=Current||p==null||!plan.packages.Contains(p)||
            !p.Matches(Core.Hash(typeof(LauncherUpdate).Assembly.Location)))throw new IOException("当前版本与更新不匹配，请重新检查。");
        string dir=Path.Combine(Path.GetTempPath(),"KaJn-update-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string dest=Path.Combine(dir,p.name);
        Exception last=null;
        foreach(string url in Sources(plan,p)){
            string file=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
            try{
                if(last!=null)status("正在尝试备用下载地址…");
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    Read(url,output,p.size,status);
                Verify(p,file);File.Move(file,dest);return dest;
            }catch(Exception ex){last=ex;}
            finally{if(File.Exists(file))File.Delete(file);}
        }
        throw new IOException("主站和备用下载都没有通过校验。",last);
    }
    internal static void Start(string file,Package p){
        // Keep a read lock across verification and CreateProcess.
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Verify(p,file);
            string args="--launcher-update "+Process.GetCurrentProcess().Id+" \""+Core.Root.TrimEnd('\\')+"\"";
            using(var child=Process.Start(new ProcessStartInfo(file,args){
                WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false})){
                if(child==null)throw new IOException("未能启动升级程序。");
            }
        }
    }
}
}
