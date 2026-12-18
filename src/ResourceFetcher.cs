using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KaJn {
internal interface IAssetSource {
    // Returns exactly the requested byte range of a release asset.
    Stream Open(string asset,long start,long count,int attempt);
}
// Production source: HTTPS Range requests against GitHub Releases assets.
// The content asset is a STORED zip, so a file's bytes are a contiguous range.
internal sealed class HttpRangeSource:IAssetSource {
    readonly VersionManifest manifest;
    internal HttpRangeSource(VersionManifest m){manifest=m;}
    public Stream Open(string asset,long start,long count,int attempt) {
        if(count<=0)return new MemoryStream();
        var urls=ManifestReader.AssetSources(manifest,new ManifestFile{asset=asset});
        string url=urls[Math.Min(attempt,urls.Length-1)];
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="KaJn-Launcher/"+LauncherUpdate.Current;
        req.Timeout=20000;req.ReadWriteTimeout=30000;req.KeepAlive=false;
        req.MaximumAutomaticRedirections=6;
        req.AddRange(start,start+count-1);
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        var r=(HttpWebResponse)req.GetResponse();
        if(r.ResponseUri.Scheme!="https"||(r.StatusCode!=HttpStatusCode.PartialContent&&r.StatusCode!=HttpStatusCode.OK))
            throw new IOException("下载源没有返回正确的文件区间。");
        long len=r.ContentLength;
        if(len>count)throw new IOException("下载区间超出预期大小。");
        return new ResponseStream(r,r.GetResponseStream());
    }
    sealed class ResponseStream:Stream {
        readonly HttpWebResponse response;readonly Stream inner;
        internal ResponseStream(HttpWebResponse r,Stream s){response=r;inner=s;}
        public override bool CanRead{get{return true;}}
        public override bool CanSeek{get{return false;}}
        public override bool CanWrite{get{return false;}}
        public override long Length{get{throw new NotSupportedException();}}
        public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
        public override int Read(byte[] b,int o,int c){return inner.Read(b,o,c);}
        public override void Flush(){}
        public override long Seek(long a,SeekOrigin b){throw new NotSupportedException();}
        public override void SetLength(long a){throw new NotSupportedException();}
        public override void Write(byte[] b,int o,int c){throw new NotSupportedException();}
        protected override void Dispose(bool disposing){try{if(disposing){inner.Dispose();response.Dispose();}}finally{base.Dispose(disposing);}}
    }
}
internal sealed class FetchProgress {
    public string Current,Stage;
    public long Done,Total;
    public double Speed;
    public int Files,TotalFiles;
}
internal static class ResourceFetcher {
    internal const int Concurrency=4,Retries=3;
    static readonly byte[] Buffer=new byte[131072];
    static byte[] NewBuffer(){return new byte[131072];}
    internal static string TempRoot(string transactionId) {
        return Core.P(@"KaJn\update\tmp-"+transactionId);
    }
    internal static void Space(long needed,string root) {
        try{
            var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root)));
            if(drive.AvailableFreeSpace<needed+8388608L)
                throw new IOException("磁盘剩余空间不足，需要 "+((needed+8388608L)/1048576.0).ToString("0.0")+" MB 可用空间。");
        }catch(ArgumentException){}catch(UnauthorizedAccessException){}
    }
    static string Files(string temp){return Path.Combine(temp,"files");}
    static string Cache(string temp){return Path.Combine(temp,"cache");}
    static string Parts(string temp){return Path.Combine(temp,"parts");}
    internal static bool Verified(string temp,PlanItem i) {
        string f=ManifestPaths.Safe(Files(temp),i.Path);
        return File.Exists(f)&&new FileInfo(f).Length==i.Size&&
            String.Equals(Core.Hash(f),i.Sha256,StringComparison.OrdinalIgnoreCase);
    }
    internal static void Fetch(UpdatePlan plan,string temp,IAssetSource source,Action<FetchProgress> report,
                              CancellationToken token,int concurrency) {
        Directory.CreateDirectory(Files(temp));Directory.CreateDirectory(Cache(temp));Directory.CreateDirectory(Parts(temp));
        var items=plan.Downloads.ToList();
        long total=plan.DownloadBytes,done=0;int files=0;
        var clock=Stopwatch.StartNew();
        var gate=new object();
        Action<PlanItem,long> progress=(i,n)=>{
            lock(gate){
                done+=n;long d=done;
                report(new FetchProgress{Current=i.Path,Stage="下载文件",Done=d,Total=total,
                    Speed=clock.Elapsed.TotalSeconds>0?d/clock.Elapsed.TotalSeconds:0,Files=files,TotalFiles=items.Count});
            }
        };
        Action<string> Status=s=>report(new FetchProgress{Current=s,Stage=s,Done=done,Total=total,
            Speed=clock.Elapsed.TotalSeconds>0?done/clock.Elapsed.TotalSeconds:0,Files=files,TotalFiles=items.Count});
        Space(plan.TempBytes,temp);
        var sem=new SemaphoreSlim(Math.Max(1,Math.Min(Concurrency,concurrency)));
        var tasks=new List<Task>();
        Exception failure=null;
        foreach(var item in items){
            sem.Wait(token);
            token.ThrowIfCancellationRequested();
            if(failure!=null){sem.Release();break;}
            var current=item;
            tasks.Add(Task.Run(()=>{
                try{
                    if(failure!=null)return;
                    token.ThrowIfCancellationRequested();
                    FetchOne(current,temp,source,token,n=>progress(current,n));
                    lock(gate){files++;}
                    progress(current,0);
                }catch(Exception e){lock(gate){if(failure==null)failure=e;}}
                finally{sem.Release();}
            },token));
        }
        try{Task.WaitAll(tasks.ToArray());}catch(AggregateException){}
        if(failure!=null)throw new IOException("更新资源下载或校验失败，未开始安装："+failure.Message,failure);
        token.ThrowIfCancellationRequested();
        foreach(var i in items)if(!Verified(temp,i))throw new IOException("更新资源不完整："+i.Path);
        Status("全部更新资源已通过 SHA-256 校验");
    }
    static void FetchOne(PlanItem item,string temp,IAssetSource source,CancellationToken token,Action<long> tick) {
        long reported=0;
        Action<long> add=n=>{reported+=n;tick(n);};
        string cache=Path.Combine(Cache(temp),item.Sha256.ToLowerInvariant());
        string dest=ManifestPaths.Safe(Files(temp),item.Path);
        if(File.Exists(cache)&&new FileInfo(cache).Length==item.Size&&
           String.Equals(Core.Hash(cache),item.Sha256,StringComparison.OrdinalIgnoreCase)){
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(cache,dest,true);add(item.Size);return;
        }
        string part=Path.Combine(Parts(temp),item.Sha256.ToLowerInvariant()+".part");
        for(int attempt=0;attempt<Retries;attempt++){
            token.ThrowIfCancellationRequested();
            long have=File.Exists(part)?new FileInfo(part).Length:0;
            if(have>item.Size){File.Delete(part);have=0;}
            if(have==item.Size)break;
            try{
                var buf=new byte[131072];
                using(var input=source.Open(item.Asset,item.Offset+have,item.Size-have,attempt))
                using(var output=new FileStream(part,have==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None)){
                    int n;long got=0;
                    while((n=input.Read(buf,0,buf.Length))>0){
                        token.ThrowIfCancellationRequested();
                        if(got+n>item.Size-have)throw new IOException("下载数据超出文件大小。");
                        output.Write(buf,0,n);
                        got+=n;add(n);
                    }
                }
            }catch(Exception){
                try{if(File.Exists(part))File.Delete(part);}catch{}
                tick(-reported);reported=0;
                if(attempt==Retries-1)throw;
                continue;
            }
        }
        if(!File.Exists(part)||new FileInfo(part).Length!=item.Size||!String.Equals(Core.Hash(part),item.Sha256,StringComparison.OrdinalIgnoreCase)){
            try{if(File.Exists(part))File.Delete(part);}catch{}
            throw new IOException("SHA-256 校验失败："+item.Path);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        File.Copy(part,dest,true);
        File.Copy(part,cache,true);
        File.Delete(part);
    }
}
}
