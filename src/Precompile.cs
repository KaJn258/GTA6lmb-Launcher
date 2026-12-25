using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace KaJn {
// Progress parsed from larp.exe precompile's own output (stdout/stderr are copied to logs\precompile.log).
internal sealed class PrecompileProgress {
    public long Done,Total;
    public double Rate,WallSeconds;
    public int Percent;
    public long Compiled,SkippedWarm;
    public bool HasFinal;
    public string Phase="";
    public string LastLine="";
    public static readonly PrecompileProgress Empty=new PrecompileProgress();
}

// Shader cache precompilation: runs the engine's own `precompile --cache-dir <dir>` in the
// background, mirrors its output to logs\precompile.log, and lets the launcher cancel the whole
// worker tree. It never touches or deletes the cache itself: finished pipelines stay in place.
internal static class Precompile {
    public const string LogName="precompile.log";
    static readonly Regex ListedRegex=new Regex(@"precompile:\s+(\d+) recipes listed,\s+(\d+) chosen,\s+(\d+) already compiled,\s+(\d+) to compile",RegexOptions.CultureInvariant);
    static readonly Regex ProgressRegex=new Regex(@"precompile:\s+(\d+)/(\d+) compiled,\s+(\d+) made,\s+(\d+) faulty,\s+([0-9]+(?:\.[0-9]+)?)/s",RegexOptions.CultureInvariant);
    static readonly Regex SummaryRegex=new Regex(@"precompile:\s+compiled=(\d+) made=(\d+) skipped_warm=(\d+) faulty_skipped=(\d+) wall_s=([0-9]+(?:\.[0-9]+)?) rate_per_s=([0-9]+(?:\.[0-9]+)?)",RegexOptions.CultureInvariant);
    public static string LogPath(Config c){
        string dir=String.IsNullOrEmpty(c.Logs)?Core.P("logs"):c.Logs;
        return Path.Combine(dir,LogName);
    }
    public static bool ValidCache(string dir){
        try{
            if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return false;
            return File.Exists(Path.Combine(dir,"pipelines","created-pipelines.bin"))&&Directory.Exists(Path.Combine(dir,"shaders"));
        }catch(Exception){return false;}
    }
    static string Full(string dir){
        try{return String.IsNullOrEmpty(dir)?"":Path.GetFullPath(dir);}catch(Exception){return "";}
    }
    public static List<string> Caches(Config c){
        var result=new List<string>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] raw={
            c.Prefs.Read("precompile_cache",""),
            c.Cache,
            c.Pipeline,
            c.AutoCache(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"larp-epoch3-frontier\cache-v06"),
            Core.P("cache-v06")
        };
        foreach(string item in raw){
            string dir=Full(item);
            if(dir=="")continue;
            foreach(string candidate in new[]{dir,Path.GetDirectoryName(dir)}){
                if(candidate==null)continue;
                string full=Full(candidate);
                if(full!=""&&ValidCache(full)&&seen.Add(full))result.Add(full);
            }
        }
        return result;
    }
    public static string FindCache(Config c){
        var list=Caches(c);
        return list.Count>0?list[0]:"";
    }
    // The cache root the launcher's game launch actually uses: LARP_CACHE_DIR (paths.ini cache,
    // else the engine's default) and LARP_PIPELINE_CACHE_DIR (paths.ini pipeline, else
    // <cache>\pipelines). precompile expects a root with pipelines\ and shaders\ beside each other.
    public static string GameCache(Config c){
        return Full(String.IsNullOrEmpty(c.Cache)?c.AutoCache():c.Cache);
    }
    public static bool MatchesGame(Config c,string cache){
        string game=GameCache(c),chosen=Full(cache),pipelines=Full(c.Pipeline);
        if(game==""||chosen==""||!String.Equals(game,chosen,StringComparison.OrdinalIgnoreCase))return false;
        return pipelines==""||String.Equals(pipelines,Path.Combine(game,"pipelines"),StringComparison.OrdinalIgnoreCase);
    }
    static string CpuVariant(){
        string value=Environment.GetEnvironmentVariable("LARP_CPU_VARIANT")??"";
        try{
            string path=Core.P("env.ini");
            if(File.Exists(path))foreach(string line in File.ReadAllLines(path)){
                var m=Regex.Match(line.Split('#')[0],@"^\s*LARP_CPU_VARIANT\s*=\s*(.*?)\s*$");
                if(m.Success)value=m.Groups[1].Value;
            }
        }catch(Exception){}
        return value.Trim().ToLowerInvariant()=="znver5"?"znver5":"x86-64-v3";
    }
    // Use the same CPU variant the launcher would run when env.ini names one; otherwise the
    // baseline binary is safe on every x64 CPU and fills the same cache format.
    public static string Engine(Config c){
        bool cn=c.UseChinese,znver5=CpuVariant()=="znver5";
        string[] names=cn
            ?(znver5?new[]{"larp-znver5-cn.exe","larp-cn.exe","larp-znver5.exe","larp.exe"}:new[]{"larp-cn.exe","larp-znver5-cn.exe","larp.exe","larp-znver5.exe"})
            :(znver5?new[]{"larp-znver5.exe","larp.exe","larp-znver5-cn.exe","larp-cn.exe"}:new[]{"larp.exe","larp-znver5.exe","larp-cn.exe","larp-znver5-cn.exe"});
        foreach(string name in names){
            string path=Core.P(@"bin\"+name);
            if(File.Exists(path))return path;
        }
        return "";
    }
    static string QuoteArgument(string value){
        string text=value??"";
        while(text.Length>3&&(text.EndsWith("\\",StringComparison.Ordinal)||text.EndsWith("/",StringComparison.Ordinal)))text=text.Substring(0,text.Length-1);
        text=text.Replace("/","\\").Replace("\"","\\\"");
        // A trailing backslash would escape the closing quote on Windows' command line.
        if(text.EndsWith("\\",StringComparison.Ordinal))text+="\\";
        return "\""+text+"\"";
    }
    public static string BuildArgs(string cacheDir){
        return "precompile --cache-dir "+QuoteArgument(cacheDir);
    }
    public static bool RunningGame(){
        foreach(string name in new[]{"larp","larp-cn","larp-znver5","larp-znver5-cn","GTA6"}){
            Process[] running;
            try{running=Process.GetProcessesByName(name);}catch(Exception){continue;}
            foreach(var p in running)using(p){return true;}
        }
        return false;
    }
    static long IntValue(string value){
        long n;
        return Int64.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:0;
    }
    static double DoubleValue(string value){
        double n;
        return Double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;
    }
    public static PrecompileProgress ParseProgress(string text){
        var p=new PrecompileProgress();
        if(String.IsNullOrEmpty(text))return p;
        string normalized=text.Replace("\r\n","\n").Replace('\r','\n');
        foreach(string raw in normalized.Split('\n')){
            string line=raw.Trim();
            if(line.Length>0&&!line.StartsWith("KaJn:",StringComparison.Ordinal))p.LastLine=line;
        }
        var listed=ListedRegex.Match(normalized);
        if(listed.Success){
            p.Total=IntValue(listed.Groups[2].Value);
            p.Done=IntValue(listed.Groups[3].Value);
            p.Phase="准备编译";
        }
        var progress=ProgressRegex.Matches(normalized);
        if(progress.Count>0){
            var m=progress[progress.Count-1];
            p.Done=IntValue(m.Groups[1].Value);
            p.Total=IntValue(m.Groups[2].Value);
            p.Rate=DoubleValue(m.Groups[5].Value);
            p.Phase="编译管线";
        }
        if(normalized.IndexOf("precompile: translated ",StringComparison.Ordinal)>=0)p.Phase="翻译着色器";
        if(normalized.IndexOf("precompile: merging",StringComparison.Ordinal)>=0||normalized.IndexOf("precompile: merged",StringComparison.Ordinal)>=0)p.Phase="合并缓存";
        var summary=SummaryRegex.Match(normalized);
        if(summary.Success){
            p.HasFinal=true;
            p.Compiled=IntValue(summary.Groups[1].Value);
            p.SkippedWarm=IntValue(summary.Groups[3].Value);
            p.WallSeconds=DoubleValue(summary.Groups[5].Value);
            p.Rate=DoubleValue(summary.Groups[6].Value);
            p.Done=p.Compiled+p.SkippedWarm;
            if(p.Total<p.Done)p.Total=p.Done;
            p.Percent=100;
            p.Phase="完成";
        }else if(p.Total>0){
            double percent=Math.Min(100.0,Math.Max(0.0,p.Done*100.0/p.Total));
            p.Percent=(int)Math.Round(percent);
        }
        return p;
    }
}

// One running or finished precompile invocation. Start() returns immediately; Cancel() kills the
// engine and its worker process tree so no compiler child keeps writing the cache after the UI stops.
internal sealed class PrecompileJob : IDisposable {
    public readonly Config Config;
    public readonly string EnginePath,CacheDir,LogPath;
    readonly DateTime started=DateTime.UtcNow;
    DateTime finishedAt;
    readonly object writeGate=new object();
    StreamWriter writer;
    Process process;
    volatile bool cancelRequested,running,finished,success,cancelled;
    int exitCode;
    string error="";
    PrecompileProgress progress=PrecompileProgress.Empty;
    public PrecompileJob(Config c,string engine,string cache){
        Config=c;EnginePath=engine;CacheDir=cache;LogPath=Precompile.LogPath(c);
    }
    public bool IsRunning{get{return running;}}
    public bool Finished{get{return finished;}}
    public bool Success{get{return success;}}
    public bool Cancelled{get{return cancelled;}}
    public int ExitCode{get{return exitCode;}}
    public string Error{get{return error;}}
    public PrecompileProgress Progress{get{return progress;}}
    public TimeSpan Elapsed{get{return (finished?finishedAt:DateTime.UtcNow)-started;}}
    void WriteLine(string line){
        lock(writeGate){
            if(writer==null)return;
            try{writer.WriteLine(line);}catch(IOException){}
        }
    }
    void Drain(StreamReader reader){
        try{
            string line;
            while((line=reader.ReadLine())!=null)WriteLine(line);
        }catch(Exception){}
    }
    static void KillTree(Process p){
        if(p==null)return;
        try{
            if(p.HasExited)return;
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),"/PID "+p.Id+" /T /F"){
                UseShellExecute=false,CreateNoWindow=true};
            using(var killer=Process.Start(info)){if(killer!=null)killer.WaitForExit(10000);}
        }catch(Exception){}
        try{if(!p.HasExited)p.Kill();}catch(Exception){}
    }
    public void Start(){
        if(running||finished)return;
        running=true;
        Task.Factory.StartNew(Run,TaskCreationOptions.LongRunning);
    }
    void Run(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            lock(writeGate)writer=new StreamWriter(LogPath,false,new UTF8Encoding(false)){AutoFlush=true};
            WriteLine("KaJn: precompile started "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" / "+Path.GetFileName(EnginePath)+" / "+CacheDir);
            var info=new ProcessStartInfo(EnginePath,Precompile.BuildArgs(CacheDir)){
                WorkingDirectory=Path.GetDirectoryName(EnginePath)??Core.Root,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            using(var p=new Process{StartInfo=info}){
                p.Start();
                process=p;
                if(cancelRequested)KillTree(p);
                var output=Task.Factory.StartNew(()=>Drain(p.StandardOutput),TaskCreationOptions.LongRunning);
                var errors=Task.Factory.StartNew(()=>Drain(p.StandardError),TaskCreationOptions.LongRunning);
                p.WaitForExit();
                try{Task.WaitAll(new[]{output,errors},5000);}catch(Exception){}
                exitCode=p.ExitCode;
            }
            success=exitCode==0&&!cancelRequested;
            cancelled=cancelRequested;
        }catch(Exception ex){
            error=ex.GetBaseException().Message;
            exitCode=-1;
            cancelled=cancelRequested;
            success=false;
        }finally{
            WriteLine("KaJn: precompile "+(cancelled?"cancelled":success?"completed":"failed")+" code="+exitCode);
            lock(writeGate){
                if(writer!=null){try{writer.Dispose();}catch(Exception){}writer=null;}
            }
            finishedAt=DateTime.UtcNow;
            finished=true;
            running=false;
            Refresh();
        }
    }
    public void Cancel(){
        if(!running)return;
        cancelRequested=true;
        Process p=process;
        if(p!=null)KillTree(p);
    }
    public void Refresh(){
        try{
            if(!File.Exists(LogPath)){progress=PrecompileProgress.Empty;return;}
            using(var stream=new FileStream(LogPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream,Encoding.UTF8)){
                long length=stream.Length;
                if(length>1048576)stream.Position=length-1048576;
                progress=Precompile.ParseProgress(reader.ReadToEnd());
            }
        }catch(Exception){}
    }
    public void Dispose(){
        if(running)Cancel();
    }
}
}
