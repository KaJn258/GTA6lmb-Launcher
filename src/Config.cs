using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Xml;
using Mousse;

namespace KaJn {
internal class Ini {
    public string PathName;
    List<string> lines;
    public Ini(string file) {
        PathName=file;
        lines=File.Exists(file)?File.ReadAllLines(file).ToList():new List<string>();
    }
    static string Key(string l) {
        int pos=l.IndexOf('=');
        return pos<1?"":l.Substring(0,pos).Trim();
    }
    public string Read(string key,string fallback="default") {
        var line=lines.LastOrDefault(l=>Key(l).Equals(key,StringComparison.OrdinalIgnoreCase));
        if(line==null)return fallback;
        string part=line.Substring(line.IndexOf('=')+1);
        return (System.IO.Path.GetFileName(PathName)=="paths.ini"?part:part.Split(';')[0]).Trim();
    }
    public void Set(string key,string value,string section="") {
        if(value.IndexOfAny(new[]{'\r','\n','\0'})>=0)throw new IOException("设置包含无效字符。");
        int idx=lines.FindLastIndex(l=>Key(l).Equals(key,StringComparison.OrdinalIgnoreCase));
        string row=key+" = "+value;
        if(idx>=0)lines[idx]=row;
        else if(section=="")lines.Add(row);
        else {
            int first=lines.FindIndex(l=>l.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase));
            if(first<0){lines.Add("["+section+"]");lines.Add(row);}
            else {
                int end=lines.FindIndex(first+1,l=>l.TrimStart().StartsWith("["));
                lines.Insert(end<0?lines.Count:end,row);
            }
        }
    }
    public void Remove(string key){lines.RemoveAll(l=>Key(l).Equals(key,StringComparison.OrdinalIgnoreCase));}
    public bool Has(string key){return lines.Any(l=>Key(l).Equals(key,StringComparison.OrdinalIgnoreCase));}
    public void Save(){Core.Write(PathName,String.Join("\r\n",lines)+"\r\n");}
}
internal class Field {
    public string Tab,Section,Key,Label,Help,Value,Original;
    public List<string> Items;
    public Field(string[] a,string v){
        Tab=a[0];Section=a[1];Key=a[2];Label=a[3];Help=a[4];Items=a[5].Split(',').ToList();
        Original=Value=v;
        if(!Items.Contains(v))Items.Add(v);
    }
}
internal static class Core {
    public static string Root=AppDomain.CurrentDomain.BaseDirectory;
    public static string P(string sub){return Path.Combine(Root,sub);}
    public const string Name="GTA6lmb启动器v1.3.2.0";
    public const string Site="https://github.com/larp-more-better/larp-more-better";
    public const string Proxy="4F0C77856F902FCB704EEE4FCD58327244E3A00B4736A515614806D82C631F86";
    public static string Hash(string file){
        using(var s=File.OpenRead(file))using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");
    }
    public static void Write(string path,string text,bool bom=false) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllText(tmp,text,new UTF8Encoding(bom));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static string Text(string path){return File.Exists(path)?File.ReadAllText(path).Trim():"";}
    public static string BuildFile(string dir){
        string sub=Path.Combine(dir,"bin","BUILD.txt");
        return File.Exists(sub)?sub:Path.Combine(dir,"BUILD.txt");
    }
    public static string SumsFile(string dir){
        string sub=Path.Combine(dir,"bin","SHA256SUMS.txt");
        return File.Exists(sub)?sub:Path.Combine(dir,"SHA256SUMS.txt");
    }
    public static string VersionName(string dir){
        var m=Regex.Match(Text(BuildFile(dir)),@"(?im)^version\s*=\s*v?(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\s*$");
        if(m.Success)return m.Groups[1].Value;
        var jm=Regex.Match(Text(Path.Combine(dir,"bin","version.json")),@"""version""\s*:\s*""v?(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)""");
        if(jm.Success)return jm.Groups[1].Value;
        throw new IOException("未识别 BUILD.txt 版本号。");
    }
    public static int CompareVersion(string a,string b){
        string[] pa=(a??"").TrimStart('v','V').Split(new[]{'-'},2);
        string[] pb=(b??"").TrimStart('v','V').Split(new[]{'-'},2);
        int c=Version.Parse(pa[0]).CompareTo(Version.Parse(pb[0]));
        if(c!=0)return c;
        bool ha=pa.Length>1&&pa[1].Length>0,hb=pb.Length>1&&pb[1].Length>0;
        if(ha==hb)return ha?String.CompareOrdinal(pa[1],pb[1]):0;
        return ha?-1:1;
    }
    public static string Backup(string kind){
        string d=P(@"KaJn\backups\"+kind+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(d); return d;
    }
    public static void SaveCopy(string f,string dir){
        if(File.Exists(f))File.Copy(f,Path.Combine(dir,Path.GetFileName(f)),true);
    }
    public static ProcessStartInfo Script(string file,string args) {
        return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+P(file)+"\" "+args){
            WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true};
    }
    static StreamWriter StartLog(ref string log){
        if(!String.Equals(Path.GetFileName(log),"launch.log",StringComparison.OrdinalIgnoreCase))return new StreamWriter(log,false,Encoding.UTF8);
        try{return new StreamWriter(log,false,Encoding.UTF8);}
        catch(IOException){}catch(UnauthorizedAccessException){}
        log=Path.Combine(Path.GetDirectoryName(log),"launch-run-"+Guid.NewGuid().ToString("N")+".log");
        return new StreamWriter(new FileStream(log,FileMode.CreateNew,FileAccess.Write,FileShare.Read),Encoding.UTF8);
    }
    public static string LatestLog(string dir,string name){
        string normal=Path.Combine(dir,name);
        if(!Directory.Exists(dir))return normal;
        string prefix=Path.GetFileNameWithoutExtension(name)+"-run-";
        return Directory.EnumerateFiles(dir,prefix+"*.log").Where(file=>Regex.IsMatch(Path.GetFileName(file),
            "^"+Regex.Escape(prefix)+@"[0-9a-f]{32}\.log$",RegexOptions.IgnoreCase)).Concat(new[]{normal})
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()??normal;
    }
    public static string XeSummary(string dir){
        const string none="暂无采样。用中文引擎和 CUDA XeSS 连续游玩后，正常退出再查看。倍率被限制到 1× 时也不会生成样本。";
        string file=LatestLog(dir,"play.log");
        if(!File.Exists(file))return none;
        string text;
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            f.Position=Math.Max(0,f.Length-2097152);
            using(var r=new StreamReader(f,Encoding.UTF8))text=r.ReadToEnd();
        }
        var m=Regex.Match(text,@"KaJn XeSS sample: base=([0-9]{1,7}\.[0-9]) generated=([0-9]{1,7}\.[0-9]) submitted=([0-9]{1,7}\.[0-9]) skipped=(\d+) late=(\d+) failed=(\d+) mode=([2-4])x p95ms=(100|\d{1,2})\b",RegexOptions.RightToLeft);
        if(!m.Success)return none;
        var g=m.Groups;
        Func<int,double> num=i=>Double.Parse(g[i].Value,System.Globalization.CultureInfo.InvariantCulture);
        string note=num(6)>0||num(2)==0?"生成异常或暂时没有插帧，请查游戏日志。":
            num(1)<40?"基础帧偏低，建议先试 2× 或降低光追、分辨率。":
            num(4)>0||num(5)>0||num(3)+2<num(1)+num(2)?"存在丢帧、迟到或提交不足，建议降低倍率再比较。":
            num(3)>0&&num(8)>1800/num(3)?"提交间隔波动偏大，建议先试 2×。":"这一段未发现明显的提交不足。";
        return "上次采样  "+g[7].Value+"×   基础 "+g[1].Value+"   生成 "+g[2].Value+"   成功提交 "+g[3].Value+" 帧/秒\n"+
            "跳过 "+g[4].Value+"   迟到 "+g[5].Value+"   生成失败 "+g[6].Value+"   提交间隔 P95 "+(num(3)==0?"无":g[8].Value+(num(8)==100?"+":"")+" 毫秒")+
            "\n"+note+" 成功提交不代表显示器实际显示了每一帧。";
    }
    public static void Run(ProcessStartInfo info,string log){
        Directory.CreateDirectory(Path.GetDirectoryName(log));
        using(var w=StartLog(ref log))
        using(var p=new Process{StartInfo=info}){
            w.AutoFlush=true;
            // A driver subprocess may retain an inherited pipe long after PowerShell has exited.
            // Keep the process lifetime separate from the (bounded) log drain.
            object gate=new object();
            int ended=0;
            bool accepting=true;
            DataReceivedEventHandler output=(s,e)=>{
                lock(gate){
                    if(!accepting)return;
                    if(e.Data==null){ended++;System.Threading.Monitor.PulseAll(gate);}
                    else try{w.WriteLine(e.Data);}catch(IOException){accepting=false;}
                }
            };
            p.OutputDataReceived+=output;p.ErrorDataReceived+=output;
            try{
                p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
                while(!p.WaitForExit(1000)){}
                var elapsed=Stopwatch.StartNew();
                lock(gate){
                    while(ended<2&&accepting){
                        int remaining=500-(int)elapsed.ElapsedMilliseconds;
                        if(remaining<=0)break;
                        System.Threading.Monitor.Wait(gate,remaining);
                    }
                    if(ended<2&&accepting)w.WriteLine("KaJn: script exited, detached from remaining log handles.");
                }
            }finally{
                lock(gate)accepting=false;
                p.OutputDataReceived-=output;p.ErrorDataReceived-=output;
            }
            if(p.ExitCode!=0)throw new IOException("程序退出，错误码 "+p.ExitCode+"。请查看日志\n"+log);
        }
    }
    public static string LanguageFolder {get{return P(@"KaJn\language\zh-CN");}}
    public static bool Localized(){
        var manifest=new Ini(P(@"KaJn\language\engine.ini"));
        if(manifest.Read("version","")!=VersionName(Root))return false;
        foreach(string n in new[]{"larp","larp-znver5"}){
            string cn=P("bin/"+n+"-cn.exe");
            if(!File.Exists(cn)||manifest.Read(n)!=Hash(P("bin/"+n+".exe"))||manifest.Read(n+"-cn")!=Hash(cn))return false;
        }
        return true;
    }
    public static string Runner(string source) {
        // Keep upstream scripts intact. Patch the launch copy only at known integration points.
        // The injected blocks follow the script's own newline style so a CRLF or LF checkout of
        // either file still passes the downstream process/log interface checks.
        string nl=source.Contains("\r\n")?"\r\n":"\n";
        Func<string,string> lines=text=>(nl=="\n"?text.Replace("\r\n","\n"):text.Replace("\r\n","\n").Replace("\n",nl));
        string[] anchors={"$gameIniPath = Get-GameSettingsPath $dataRoot","$env:LARP_DATA_DIR = Join-Path $dataRoot 'data'",
            "$logs = Join-Path $here 'logs'","Set-EnvIni (Join-Path $here 'env.ini') $environmentOverrides"};
        foreach(var a in anchors)if(source.IndexOf(a,StringComparison.Ordinal)<0)
            throw new IOException("新版启动脚本的目录接口已变化。为保护存档，已停止操作。");
        // Extend just the generated runner. Keep the distribution script byte-for-byte unchanged.
        const string nrBuild="dlss_nr_build   = @('standard', '^(standard|fp16)$', 'standard or fp16')";
        if(source.Contains(nrBuild)){
            source=source.Replace(nrBuild,lines(@"dlss_nr_build   = @('auto', '^(auto|standard|fp16)$', 'auto, standard or fp16')
    sharpen_mode    = @('nis', '^(nis|cas)$', 'nis or cas')
    hdr_brightness  = @('1.00', '^(0\.[5-9][0-9]?|1(\.[0-9]+)?|2(\.0+)?)$', '0.50 to 2.00')
    pad_first_person = @('stick_clicks', '^(off|stick_clicks|steam_grip)$', 'off, stick_clicks or steam_grip')
    pad_chord       = @('on', '^(on|off)$', 'on or off')
    perf_overlay    = @('default', '^(default|off|compact|full)$', 'default, off, compact or full')"));
        }
        // The Chinese launcher owns the prompt, including the decision to skip it.
        const string heap="if ($presetCacheDir -and -not $tool -and -not $onLinux) {";
        if(source.Contains(heap))source=source.Replace(heap,lines(@"if ($env:KAJN_HEAP_UI -eq '1') {
    Write-Host ('KaJn shader heap: handled in launcher / ' + (Split-Path -Leaf $exe))
} else")+heap);
        else if(source.Contains("Set-ShaderHeap -Yes"))throw new IOException("新版着色器堆接口有变化，请先更新启动器。");
        // Install the policy before the upstream backend choice, after env.ini and GPU detection.
        const string beforeFg="Set-FrameGenerationEnvironment $opt $gameIniPath $bin $primaryGpuName";
        if(!source.Contains(beforeFg))throw new IOException("当前启动脚本缺少帧生成接口，请检查版本或恢复兼容层备份。");
        if(source.Contains(beforeFg))source=source.Replace(beforeFg,lines(@"# KaJn MFG begin
$env:LARP_MFG_UNLOCKER_DLL = $null
$env:LARP_MFG_UNLOCKER = '0'
$kMode = $env:KAJN_MFG
$kGpu = $primaryGpuName -match 'RTX\s*(20|30|40)\d{2}'
$kFg = Get-GameFrameGenSettings $gameIniPath
$kGen = if ($env:LARP_FRAME_GENERATOR) { $env:LARP_FRAME_GENERATOR } else { $kFg.FrameGenerator }
$kMult = if ($env:LARP_FRAME_GENERATION) { $env:LARP_FRAME_GENERATION } else { $kFg.FrameGeneration }
if ($env:KAJN_PROXY -ne '1' -and $env:KAJN_MFG_DLL -and
    ($kMode -eq 'on' -or ($kMode -eq 'auto' -and $kGpu)) -and
    $kGen -in @('', 'default', 'dlss') -and $kMult -match '^[2-6]x$' -and
    $env:LARP_FRAME_WARP -notin @('1','on','true','native','ngx') -and
    (Test-Path -LiteralPath $env:KAJN_MFG_DLL -PathType Leaf)) {
    $env:LARP_MFG_UNLOCKER_DLL = $env:KAJN_MFG_DLL
    $env:LARP_MFG_UNLOCKER = '1'
    $env:LARP_FG_BACKEND = 'streamline'
    $env:LARP_FRAME_GENERATOR = 'dlss'
    $env:LARP_XESS_FG = 'off'
}
if ($env:LARP_DLSS_NR -eq '1' -and $kUpscale -notin @('dlss','dlss-rr')) { $env:LARP_UPSCALER = 'dlss' }
Write-Host ('KaJn MFG 1.7.3: ' + $env:LARP_MFG_UNLOCKER + ' / ' + $primaryGpuName + ' / ' + $kMult)
# KaJn MFG end
# Apply only to the child process. Keep the saved picture profile available for rollback.
$kUpscale = if ($env:LARP_UPSCALER) { $env:LARP_UPSCALER } else { $env:KAJN_UPSCALE }
if ($env:KAJN_AMD -eq '1') {
    $env:LARP_MFG_UNLOCKER_DLL = $null
    $env:LARP_MFG_UNLOCKER = '0'
    $env:LARP_FG_BACKEND = 'native'
    $env:LARP_XESS_FG = 'off'
    $env:LARP_FRAME_WARP = 'off'
    $env:LARP_REFLEX = 'off'
    $env:LARP_NVAPI_CVV = 'off'
    if ($kUpscale -in @('dlss','dlss-rr')) { $env:LARP_UPSCALER = 'fsr' }
    if ($kGen -notin @('fsr','mvfg','ditto')) {
        $env:LARP_FRAME_GENERATOR = 'fsr'
        $env:LARP_FRAME_GENERATION = 'off'
    } elseif ($kGen -ne 'mvfg' -and $kMult -match '^[3-6]x$') {
        $env:LARP_FRAME_GENERATION = 'off'
    }
}
if ($env:KAJN_AMD_SAFE -eq '1') {
    $env:LARP_D3D12_DRED = '1'
    $env:LARP_NO_MODS = '1'
    $env:LARP_SHADER_REPLACE = '0'
    $env:LARP_NATIVE_OUTPUT = $null
    $env:LARP_NATIVE_SIZE = $null
    $env:LARP_RESOLUTION = '1920x1080'
    $env:LARP_FRAME_RATE = $env:KAJN_RATE
    $env:LARP_FRAME_CAP = $env:KAJN_RATE
    $env:LARP_UPSCALER = 'off'
    $env:LARP_FRAME_GENERATOR = 'fsr'
    $env:LARP_FRAME_GENERATION = 'off'
    $env:LARP_RT_PARALLEL_BLAS = '0'
    $env:LARP_V2_NARROW_RT_BARRIERS = '0'
    $env:LARP_RT_OWN_COMPACTION = '0'
    $env:LARP_HEAP_PASS_CLAIM = '0'
    $env:LARP_COPY_BATCH_BARRIERS = '0'
    $env:LARP_DEEP_BARRIERS = '0'
    Write-Host ('KaJn AMD safe: 1080p / base cap=' + $env:KAJN_RATE + ' / mods paused / DRED on')
}
# Keep the position pool populated from the first BLAS. Use the bounded,
# split path for large indirect dispatches, including at lower resolutions.
if ($env:KAJN_RT_GUARD -eq '1') {
    $env:LARP_BVH_FENCES = '1'
    $env:LARP_HEAP_FIRST_LANE = '1'
    $env:LARP_RT_SANITIZE = '1'
    $env:LARP_OPT_RT_NO_POSITIONS = '0'
    $env:LARP_RT_LIVE_CACHE = '0'
    $env:LARP_RT_LIVE_CHUNKED = '0'
    $env:LARP_FAST_HEAP_TABLES = '0'
    $env:LARP_RT_PARALLEL_BLAS = '0'
    $env:LARP_RT_OWN_COMPACTION = '0'
    $env:LARP_V2_NARROW_RT_BARRIERS = '0'
    $env:LARP_LIGHTING_SPLIT = '0'
    $env:LARP_P11_SPLIT = '0'
    $env:LARP_SMART_SPLIT = '0'
    $env:LARP_OPT_ACTIVE = ([string]$env:LARP_OPT_ACTIVE + ',W7-INDIRECT-NOSPLIT=0').Trim(',')
    $env:LARP_RT_EXPERIMENTAL = 'off'
    $env:LARP_RT_ULTRA = 'off'
    $env:LARP_RR_RT_BLEND = 'off'
    Write-Host 'KaJn Radeon RT: geometry validation / position copies / bounded dispatch / conservative barriers'
}
if ($env:KAJN_AMD -eq '1') {
    if ($env:KAJN_FSR2X -eq '1') {
        $env:LARP_FSR_PATH = Join-Path $bin 'fsr'
        $env:LARP_UPSCALER = 'fsr'
        $env:LARP_FRAME_GENERATOR = 'fsr'
        $env:LARP_FRAME_GENERATION = '2x'
        $env:LARP_FG_MIN_FPS = 'off'
        $env:LARP_FG_TARGET = 'off'
        if ($env:KAJN_AMD_SAFE -eq '1') {
            $env:LARP_FRAME_CAP = [string](2 * [int]$env:KAJN_RATE)
        }
    } elseif ($env:KAJN_FSR2X -eq '0') {
        $env:LARP_FRAME_GENERATION = 'off'
    }
    $kActualFg = if ($env:LARP_FRAME_GENERATION) { $env:LARP_FRAME_GENERATION } else { $kMult }
    $kActualGen = if ($env:LARP_FRAME_GENERATOR) { $env:LARP_FRAME_GENERATOR } else { $kGen }
    Write-Host ('KaJn AMD FG request: ' + $kActualGen + ' / ' + $kActualFg + ' / FSR 3.1 preferred=' + $env:KAJN_FSR31 + ' / shown cap=' + $env:LARP_FRAME_CAP)
}
if ($env:KAJN_AUDIO -in @('balanced','strong')) {
    $env:LARP_AUDIO_PRIORITY = '1'
    $env:LARP_AUDIO_PACER_HIRES = '1'
    $env:LARP_AUDIO_TELEMETRY = '1'
    $env:LARP_AUDIO_BUFFER_MS = if ($env:KAJN_AUDIO -eq 'strong') { '180' } else { '120' }
    $env:LARP_AUDIO_DEVICE_MS = if ($env:KAJN_AUDIO -eq 'strong') { '120' } else { '80' }
    Write-Host ('KaJn audio: XMA ahead=' + $env:LARP_AUDIO_BUFFER_MS + ' / WASAPI floor=' + $env:LARP_AUDIO_DEVICE_MS + ' / spatial guard=' + $env:KAJN_AUDIO_GUARD)
}
if ($env:KAJN_RT_OFF -eq '1') {
    if ($exe -notmatch '-cn\.exe$') { throw 'KaJn RT off requires the matching Chinese engine' }
    $env:LARP_SHADER_REPLACE = '0'
    $env:LARP_RT_ULTRA = 'off'
    $env:LARP_RT_EXPERIMENTAL = 'off'
    $env:LARP_RR_RT_BLEND = 'off'
    if ($env:KAJN_AMD -ne '1' -and $kUpscale -eq 'dlss-rr') { $env:LARP_UPSCALER = 'dlss' }
}
if ($env:KAJN_AMD -ne '1' -and $env:KAJN_NR -in @('auto','manual','diagnose')) {
    if ($kUpscale -notin @('dlss','dlss-rr')) { $env:LARP_UPSCALER = 'dlss' }
    if ($env:KAJN_NR -eq 'diagnose') {
        $env:LARP_UPSCALER = 'dlss'
        $env:LARP_FRAME_GENERATION = 'off'
        $env:LARP_FRAME_GENERATOR = 'dlss'
        $env:LARP_FG_BACKEND = 'native'
        $env:LARP_MFG_UNLOCKER_DLL = $null
        $env:LARP_MFG_UNLOCKER = '0'
        $env:LARP_XESS_FG = 'off'
        $env:LARP_FRAME_WARP = 'off'
    }
    Write-Host ('KaJn NR: mode=' + $env:KAJN_NR + ' / FG=' + $env:LARP_FRAME_GENERATION + ' / MFG=' + $env:LARP_MFG_UNLOCKER)
}
Write-Host ('KaJn v1.3.2.0: AMD policy=' + $env:KAJN_AMD + ' / safe=' + $env:KAJN_AMD_SAFE + ' / RT off=' + $env:KAJN_RT_OFF)
if ($env:KAJN_XESS_TRACK -eq '1') {
    if ($env:KAJN_XESS_BALANCE -eq '1') {
        $env:LARP_FRAME_CAP = 'auto'
        $env:LARP_FRAME_PACING = 'cap'
        $env:LARP_FG_TARGET = 'off'
        $env:LARP_FG_MIN_FPS = '40'
        $env:LARP_FG_PACE_MADE = '1'
    }
    Write-Host ('KaJn CUDA XeSS: requested=' + $kMult + ' / balance=' + $env:KAJN_XESS_BALANCE + ' / cap=' + $env:LARP_FRAME_CAP + ' / minimum=' + $env:LARP_FG_MIN_FPS)
    Write-Host 'KaJn CUDA XeSS: 旧代理沿用 DLSS-G (NGX) 接口，实际由 XeSS 模型生成；play.log 中的 DLSS/NGX 标签属正常'
}
# KaJn generator backend guard: FSR, MVFG, DittoSR and Skodar present through their own path.
# With streamline = on the upstream block below would force the Streamline backend even for those
# generators; its proxy swap chain then runs DLSS-G instead of the generator chosen in the launcher.
$kXessOn = $env:LARP_XESS_FG -and $env:LARP_XESS_FG -notin @('off', '0')
$kChosenGen = ([string]$env:LARP_FRAME_GENERATOR).Trim().ToLowerInvariant()
if (-not $kChosenGen) { $kChosenGen = ([string](Get-GameFrameGenSettings $gameIniPath).FrameGenerator).Trim().ToLowerInvariant() }
if (-not $kXessOn -and $kChosenGen -in @('fsr', 'mvfg', 'ditto', 'skodar')) {
    $env:LARP_FG_BACKEND = 'native'
}
Write-Host ('KaJn frame generator: ' + $kChosenGen + ' / backend=' + $(if ($env:LARP_FG_BACKEND) { $env:LARP_FG_BACKEND } else { 'auto' }) + ' / XeSS FG=' + $(if ($kXessOn) { $env:LARP_XESS_FG } else { 'off' }))
")+beforeFg);
        return Neural.Runner(source).Replace("$exe = $pickedCpu.Exe",@"$exe = $pickedCpu.Exe
    if ($env:KAJN_LOCALIZED -eq '1') {
        $candidate = $exe -replace '\.exe$', '-cn.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $exe = $candidate }
    }").Replace(anchors[0],"$gameIniPath = $env:KAJN_INI")
            .Replace(anchors[1],"$env:LARP_DATA_DIR = $env:KAJN_DATA")
            .Replace(anchors[2],"$logs = $env:KAJN_LOGS")
            .Replace(anchors[3],anchors[3]+@"
# The WPF launcher uses the script path, so set the equivalent of lmb.toml [overrides] here.
$env:LARP_MENU_FG_PAUSE = '0'
Write-Host ('KaJn: LARP_MENU_FG_PAUSE=' + $env:LARP_MENU_FG_PAUSE)
if ($env:KAJN_SHARPEN_MODE -in @('nis','cas')) { $env:LARP_SHARPEN_MODE = $env:KAJN_SHARPEN_MODE }
if ($env:KAJN_HDR_BRIGHTNESS -match '^(0\.[5-9][0-9]?|1(\.[0-9]+)?|2(\.0+)?)$' -and $env:KAJN_HDR_BRIGHTNESS -ne '1.00') { $env:LARP_HDR_BRIGHTNESS = $env:KAJN_HDR_BRIGHTNESS }
if ($env:KAJN_PAD_FP -in @('off','stick_clicks','steam_grip')) { $env:LARP_PAD_FIRST_PERSON = $env:KAJN_PAD_FP }
if ($env:KAJN_PAD_CHORD -in @('on','off')) { $env:LARP_OVERLAY_PAD_CHORD = if ($env:KAJN_PAD_CHORD -eq 'on') { '1' } else { '0' } }
if ($env:KAJN_PERF_HUD -in @('off','compact','full')) {
    $env:LARP_PERF_OVERLAY = switch ($env:KAJN_PERF_HUD) { 'compact' { 'mini' } 'full' { 'medium' } default { 'off' } }
}
# LMB 0.8.1 has native DLSS 5 neural rendering (options.ini dlss_nr / LARP_DLSS_NR).
# Only switch it off while the legacy zeXPro ReShade transport is staged; otherwise launch.ps1 applies dlss_nr.
if ($env:KAJN_NR -in @('auto','manual','diagnose')) { $env:LARP_DLSS_NR = '0' }
# LarpSandwich QoL switches. The launcher leaves KAJN_* empty when the current engine does not
# advertise the capability, so the stock engine and older Chinese builds keep their defaults.
if ($env:KAJN_MOUSE_SMOOTH -in @('auto','off','realcam')) { $env:LARP_MOUSE_SMOOTH = $env:KAJN_MOUSE_SMOOTH }
if ($env:KAJN_RR_RAW -in @('on','off')) { $env:LARP_RR_RAW = if ($env:KAJN_RR_RAW -eq 'on') { '1' } else { '0' } }
if ($env:KAJN_DSP -in @('on','dry','off')) { $env:LARP_DSP_CONVOLVE = switch ($env:KAJN_DSP) { 'dry' { 'dry' } 'off' { '0' } default { '1' } } }
if ($env:KAJN_WC_NO_BACK -in @('on','off')) { $env:LARP_WC_NO_BACK = if ($env:KAJN_WC_NO_BACK -eq 'on') { '1' } else { '0' } }
if ($env:KAJN_MOUSE_SMOOTH -or $env:KAJN_RR_RAW -or $env:KAJN_DSP -or $env:KAJN_WC_NO_BACK -or $env:KAJN_SCOPE_ZOOM) {
    Write-Host ('KaJn QoL: mouse_smooth=' + $env:KAJN_MOUSE_SMOOTH + ' / rr_raw=' + $env:KAJN_RR_RAW + ' / dsp=' + $env:KAJN_DSP + ' / wc_no_back=' + $env:KAJN_WC_NO_BACK + ' / scope_zoom=' + $env:KAJN_SCOPE_ZOOM)
}
$env:LARP_LANGUAGE = 'zh-CN'
$env:LARP_BINDINGS_INI = Join-Path $here 'bindings.ini'
$env:LARP_CONTROLS_INI = Join-Path $here 'controls.ini'
$env:LARP_KEYBOARD_DRIVING = $env:KAJN_DRIVE
$env:LARP_MOUSE_CAMERA = $env:KAJN_CAMERA
$env:LARP_MAP_MOUSE = $env:KAJN_MAP
if ($env:KAJN_TREES -eq '1') {
    $env:LARP_CULL_FIRST = '1'
    $env:LARP_SHADOW_WAIT = '1'
    $env:LARP_HEAP_PASS_CLAIM = '0'
    $env:LARP_COPY_BATCH_BARRIERS = '0'
    $env:LARP_DEEP_BARRIERS = '0'
    $env:LARP_PIPELINE_WAIT = '1'
    $env:LARP_PIPELINE_WAIT_MS = '0'
    $env:VIKING_PIPELINE_DROP_MS = '0'
}
if ($env:KAJN_MOIRE -eq 'strong') { $env:LARP_SHARPENING = 'off' }
Write-Host ('KaJn graphics: adaptive_bias=' + $env:KAJN_MOIRE + ' / stable_trees=' + $env:KAJN_TREES + ' / Chinese engine=' + $env:KAJN_LOCALIZED)
Write-Host ('KaJn keyboard_driving=' + $env:LARP_KEYBOARD_DRIVING + ' / ' + $env:LARP_BINDINGS_INI)
$env:LARP_DATA_DIR = $env:KAJN_DATA
if ($env:KAJN_CACHE) { $env:LARP_CACHE_DIR = $env:KAJN_CACHE }
if ($env:KAJN_PSO) { $env:LARP_PIPELINE_CACHE_DIR = $env:KAJN_PSO }
if ($env:KAJN_LOCALIZED -ne '1') { $env:LARP_OVERLAY_LEGACY = '1' }
if ($env:KAJN_RT_GI_ULTRA -eq '1' -and -not $env:LARP_RT_GI_ULTRA) { $env:LARP_RT_GI_ULTRA = '1' }
if ($env:KAJN_HEATWAVE -eq 'off' -and -not ($environmentOverrides.Contains('LARP_SKIP_PIPELINES') -and -not $env:LARP_SKIP_PIPELINES)) {
    $hw = @('0ae87df57872cddb','a9f81cb27f8acf70','731a39171b568298')
    $cur = @(([string]$env:LARP_SKIP_PIPELINES) -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    foreach ($h in $hw) { if ($cur -notcontains $h) { $cur += $h } }
    $env:LARP_SKIP_PIPELINES = ($cur -join ',')
}
if ($env:KAJN_CORES -in @('no-lpe','free','title') -and -not $environmentOverrides.Contains('LARP_CORES') -and -not $env:LARP_CORES) { $env:LARP_CORES = $env:KAJN_CORES }
if ($env:KAJN_PROXY -eq '1') {
    $env:LARP_MFG_UNLOCKER_DLL = $null
    $env:LARP_MFG_UNLOCKER = '0'
    $env:LARP_FG_BACKEND = 'native'
    $env:LARP_FRAME_GENERATOR = 'dlss'
    $env:LARP_XESS_FG = 'off'
    $env:LARP_PRESENT_QUEUE = '1'
}
# KaJn window / effects / movie policy: make the launcher's choices win once and for all.
# The engine accepts only 'windowed' and 'borderless' from LARP_DISPLAY_MODE and keeps its
# own choice in menu_style.ini (F10, Alt+Enter). settings.ini's legacy `borderless` key is
# ignored by the engine, but the upstream Get-LaunchDisplayMode above still reads it, so it
# used to force 'windowed' on every start and lock the in-game menu out of saving changes.
$kStylePath = Join-Path (Split-Path -Parent $gameIniPath) 'menu_style.ini'
$kKept = ''
if (Test-Path -LiteralPath $kStylePath) {
    foreach ($kl in [IO.File]::ReadAllLines($kStylePath)) {
        if ($kl -match '^\s*display_mode\s*=\s*([A-Za-z]+)') { $kKept = $Matches[1].ToLowerInvariant() }
    }
}
$kChosen = switch ([string]$opt['display_mode']) {
    'borderless' { 'borderless' }
    'fullscreen' { 'borderless' }
    'windowed'   { 'windowed' }
    default      { if ($kKept -in @('windowed', 'borderless')) { $kKept } else { '' } }
}
if ($kChosen) { $env:LARP_DISPLAY_MODE = $kChosen } else { $env:LARP_DISPLAY_MODE = $null }
if ($kChosen -and $kChosen -ne $kKept) {
    $kLines = if (Test-Path -LiteralPath $kStylePath) { @([IO.File]::ReadAllLines($kStylePath)) } else { @() }
    $kOut = [Collections.Generic.List[string]]::new()
    $kFound = $false
    foreach ($kl in $kLines) {
        if ($kl -match '^\s*display_mode\s*=') { $kOut.Add('display_mode = ' + $kChosen); $kFound = $true }
        else { $kOut.Add($kl) }
    }
    if (-not $kFound) { $kOut.Add('display_mode = ' + $kChosen) }
    [IO.File]::WriteAllLines($kStylePath, $kOut)
}
Write-Host ('KaJn display: ' + $(if ($kChosen) { $kChosen } else { 'game default' }) + ' / menu_style.ini=' + $(if ($kKept) { $kKept } else { 'unset' }))
$kGameLines = @([IO.File]::ReadAllLines($gameIniPath))
$kClean = @($kGameLines | Where-Object { $_ -notmatch '^\s*borderless\s*=' })
if ($kClean.Count -ne $kGameLines.Count) {
    [IO.File]::WriteAllLines($gameIniPath, [string[]]$kClean)
    Write-Host 'KaJn display: removed the legacy borderless key from settings.ini'
}
if ($opt['vignette'] -eq 'off') {
    $env:LARP_VIGNETTE = '0'
    $env:LARP_NO_VIGNETTE = '1'
    $env:LARP_HDR_VIGNETTE = '0'
    Write-Host 'KaJn vignette: off (SDR and HDR)'
} else {
    $env:LARP_VIGNETTE = '1'
    $env:LARP_NO_VIGNETTE = $null
    $env:LARP_HDR_VIGNETTE = $null
    Write-Host 'KaJn vignette: on (the game''s)'
}
switch ([string]$opt['movies']) {
    'all'   { $env:LARP_SKIP_BINK = 'all'; $env:LARP_SKIP_INTRO = '1' }
    'once'  { $env:LARP_SKIP_BINK = '1'; $env:LARP_SKIP_INTRO = '1' }
    'intro' { $env:LARP_SKIP_BINK = $null; $env:LARP_SKIP_INTRO = '1' }
    default { $env:LARP_SKIP_BINK = $null; $env:LARP_SKIP_INTRO = $null }
}
Write-Host ('KaJn movies: ' + $opt['movies'] + ' / skip_bink=' + $(if ($env:LARP_SKIP_BINK) { $env:LARP_SKIP_BINK } else { 'off' }) + ' / skip_intro=' + $(if ($env:LARP_SKIP_INTRO) { $env:LARP_SKIP_INTRO } else { 'off' }))");
    }
    public static string ReadResource(string name) {
        using(var reader=new StreamReader(typeof(Core).Assembly.GetManifestResourceStream(name))){
            string orig=reader.ReadToEnd();
            if(name!="catalog"&&name!="options")return orig;
            var file=Path.Combine(LanguageFolder,name+".tsv");
            if(!File.Exists(file))return orig;
            char separator=name=="catalog"?'\t':'|';
            int label=name=="catalog"?3:2,help=4;
            var rows=File.ReadAllLines(file);
            var defaults=orig.Split('\n');
            for(int i=0;i<Math.Min(rows.Length,defaults.Length);i++){
                var a=defaults[i].TrimEnd('\r').Split(separator);var b=rows[i].Split(separator);
                if(a.Length<=help||a.Length!=b.Length||a[label-1]!=b[label-1])continue;
                a[label]=b[label];a[help]=b[help];defaults[i]=string.Join(separator.ToString(),a);
            }
            return string.Join("\n",defaults);
        }
    }
}
internal partial class Config {
    public Ini Opt,Game,Prefs,Keys,Style;
    public string GameFolder,Data,Cache,Pipeline,Logs,Tid,Mode,OriginalMode;
    public List<Field> Fields=new List<Field>();
    // 树木与贴图防闪烁开启时覆盖并锁定的游戏选项。
    public static readonly string[] TreeKeys={"rt_lod_light_shadows","volumetrics_raymarch_resolution_unclamped","rt_local_shadows","tree_tessellation_enabled"};
    bool persistPrefs;
    public Field Get(string key){return Fields.First(f=>f.Key==key);}
    public static bool LockedByTrees(string key){return Array.IndexOf(TreeKeys,key)>=0;}
    public static string TreeValue(string key){return key=="tree_tessellation_enabled"?"off":"default";}
    static string TreeSaved(string key){return "trees_saved_"+key;}
    public bool Changed{get{return Mode!=OriginalMode||Fields.Any(f=>f.Value!=f.Original);}}
    public static bool Legacy(string m){return new[]{"cuda","rtx50","rtx40","sm86"}.Contains(m);}
    public static string Normalize(string id,string path,string tid){
        string d=Path.GetFullPath(path);
        if(d.Length>Path.GetPathRoot(d).Length)d=d.TrimEnd('\\');
        if(id=="data"){
            // Accept the installation, data, title, saves, or a particular XUID directory.
            if(Directory.Exists(Path.Combine(d,"data",tid)))d=Path.Combine(d,"data");
            if(Regex.IsMatch(Path.GetFileName(d),@"^[\da-fA-F]{16}$")&&Directory.GetParent(d).Name.Equals("saves",StringComparison.OrdinalIgnoreCase))d=Directory.GetParent(d).FullName;
            if(Path.GetFileName(d).Equals("saves",StringComparison.OrdinalIgnoreCase)&&Directory.GetParent(d).Name.Equals(tid,StringComparison.OrdinalIgnoreCase))d=Directory.GetParent(d).FullName;
            if(Path.GetFileName(d).Equals(tid,StringComparison.OrdinalIgnoreCase))d=Directory.GetParent(d).FullName;
        }else if(id=="cache"&&Path.GetFileName(d).Equals("shaders",StringComparison.OrdinalIgnoreCase)){
            d=Directory.GetParent(d).FullName;
        }else if(id=="pipeline"&&Directory.Exists(Path.Combine(d,"pipelines")))d=Path.Combine(d,"pipelines");
        return d;
    }
    public string AutoCache(){
        if(Cache!="")return Cache;
        var d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"larp-epoch3-frontier\cache-v06");
        return Directory.Exists(d)?d:Core.P("cache-v06");
    }
    public static string Title(string path){
        var f=Path.Combine(path,"MicrosoftGame.config");
        if(File.Exists(f)){
            var doc=new XmlDocument{XmlResolver=null};
            try{doc.Load(f);var n=doc.SelectSingleNode("//*[local-name()='TitleId']");
                if(n!=null&&Regex.IsMatch(n.InnerText.Trim(),@"^[\dA-Fa-f]{8}$"))return n.InnerText.Trim().ToUpperInvariant();
            }catch(XmlException){}
        }
        return "7952987A";
    }
    public static bool ValidGame(string path){
        return Directory.Exists(path)&&(File.Exists(Path.Combine(path,"MicrosoftGame.config"))||File.Exists(Path.Combine(path,"GTA6.exe")));
    }
    public Config(){
        GameFolder=Core.Text(Core.P("game-dir.txt"));
        Tid=Title(GameFolder);
        Prefs=new Ini(Core.P(@"KaJn\paths.ini"));
        Data=Prefs.Read("data",Core.P("data"));Cache=Prefs.Read("cache","");Pipeline=Prefs.Read("pipeline","");Logs=Prefs.Read("logs",Core.P("logs"));
        Game=new Ini(Path.Combine(Data,Tid,"settings.ini"));
        // The engine keeps its own start options (window mode, panels, prompts) here.
        // F10 and Alt+Enter write it; settings.ini's old `borderless` key is no longer read by the engine.
        Style=new Ini(Path.Combine(Data,Tid,"menu_style.ini"));
        Opt=new Ini(Core.P("options.ini")); Keys=new Ini(Core.P("bindings.ini"));
        string proxy=Core.P(@"bin\version.dll");
        Mode="native";
        if(File.Exists(proxy)&&Core.Hash(proxy)==Core.Proxy){
            var ini=new Ini(Core.P(@"bin\dlssg_sm86.ini"));
            Mode=ini.Read("Engine")=="XeSS"?"cuda":ini.Read("KernelImage")=="Auto"?"sm86":"rtx40";
            if(Mode=="rtx40"&&Core.Text(Core.P("fg-switch/state.json")).Contains("rtx50"))Mode="rtx50";
        }
        OriginalMode=Mode;
        foreach(string line in Core.ReadResource("catalog").Split('\n').Select(l=>l.TrimEnd('\r')).Where(l=>l.Length>0)){
            var a=line.Split('\t');string k=a[2],v=Game.Read(k);
            if(k=="resolution"&&Opt.Read(k)!="default")v=Opt.Read(k);
            if(k=="frame_rate"&&Opt.Read(k,"menu")!="menu")v=Opt.Read(k);
            if(k=="vram_limit"&&Opt.Read(k,"menu")!="menu")v=Opt.Read(k)=="off"?"off":Opt.Read(k)+"%";
            if(k=="hdr_tonemap"&&Opt.Read(k)!="default")v=Opt.Read(k);
            if(k=="nvapi_cvv"&&Opt.Read(k)=="on")v="on";
            if(k=="hdr_peak_nits"&&Opt.Read("hdr_max_nits","display")!="display")v=Opt.Read("hdr_max_nits");
            if(k=="frame_generation"&&String.IsNullOrEmpty(a[4]))a[4]="选择输出倍率。CUDA XeSS 旧代理支持 2× 至 4×，原生 DLSS 最高 6×，实际支持取决于显卡和驱动。";
            if(k=="frame_generator"&&String.IsNullOrEmpty(a[4]))a[4]="原生模式选择插帧算法。旧代理必须保留 DLSS 接口，实际由上方选择的内核生成画面。";
            if(k=="upscaler"&&String.IsNullOrEmpty(a[4]))a[4]="DLSS 适合 NVIDIA，FSR 可跨品牌使用。XeSS 超分和 DittoSR 需要另外的运行库。CUDA XeSS 插帧可独立选择。";
            Fields.Add(new Field(a,v));
        }
        foreach(string line in Core.ReadResource("options").Split('\n').Select(l=>l.Trim()).Where(l=>l.Length>0)){
            var a=line.Split('|'); string v=Opt.Read(a[1],a[3].Split(',')[0]);
            if(a[1]=="borderless"&&v=="menu"){
                string kept=Style.Read("display_mode","");
                if(kept=="borderless")v="on";else if(kept=="windowed")v="off";
            }
            Fields.Add(new Field(new[]{a[0],"option",a[1],a[2],a[4],a[3]},v));
        }
        ReadInput();
        ReadScopeZoom();
        if(Trees)foreach(string key in TreeKeys)Get(key).Value=TreeValue(key);
    }
    public void Preset(string name){
        var preset=new Ini(Core.P(@"bin\presets\launcher\"+name+".ini"));
        if(!File.Exists(preset.PathName))throw new IOException("未找到该预设。");
        foreach(var f in Fields.Where(x=>x.Section!="bind")){
            string value=preset.Read(f.Section=="option"?"launcher."+f.Key:f.Key,f.Section=="picture"||f.Section=="untested"?"default":f.Value);
            if(f.Key=="resolution")value=preset.Read("launcher.resolution",value);
            if(!f.Items.Contains(value))f.Items.Add(value);
            f.Value=value;
        }
        Opt.Set("_console",preset.Read("launcher._console","x"));
        Opt.Set("launcher_preset",name);
        if(Legacy(Mode))Get("frame_generator").Value="dlss";
    }
    public bool ProxyMismatch(){
        if(!Legacy(Mode))return false;
        string value=Get("frame_generation").Value;
        if(value=="off")return false;
        var file=new Ini(Core.P(@"bin\dlssg_sm86.ini"));
        return Get("frame_generator").Value!="dlss"||Opt.Read("streamline")!="off"||Opt.Read("xess_fg")!="off"||
            value=="5x"||value=="6x"||file.Read("MaxGeneratedFrames")!=(value=="4x"?"3":value=="3x"?"2":"1");
    }
    public void SetTrees(bool on){
        if(on==Trees)return;
        string[] values=TreeKeys.Select(key=>Get(key).Value).ToArray();
        string[] originals=TreeKeys.Select(key=>Get(key).Original).ToArray();
        string[] saved=TreeKeys.Select(key=>Prefs.Has(TreeSaved(key))?Prefs.Read(TreeSaved(key),TreeValue(key)):null).ToArray();
        bool hadTrees=Prefs.Has("trees");
        string oldTrees=Prefs.Read("trees","on");
        try{
            for(int i=0;i<TreeKeys.Length;i++){
                string key=TreeKeys[i];
                if(on){
                    if(saved[i]==null)Prefs.Set(TreeSaved(key),values[i]);
                    Get(key).Value=TreeValue(key);
                }else{
                    string value=saved[i]??originals[i];
                    if(!Get(key).Items.Contains(value))Get(key).Items.Add(value);
                    Get(key).Value=value;
                    Prefs.Remove(TreeSaved(key));
                }
            }
            Prefs.Set("trees",on?"on":"off");
            persistPrefs=true;
            Save();
        }catch{
            persistPrefs=false;
            for(int i=0;i<TreeKeys.Length;i++){
                var f=Get(TreeKeys[i]);
                f.Value=values[i];f.Original=originals[i];
                if(saved[i]==null)Prefs.Remove(TreeSaved(TreeKeys[i]));else Prefs.Set(TreeSaved(TreeKeys[i]),saved[i]);
            }
            if(hadTrees)Prefs.Set("trees",oldTrees);else Prefs.Remove("trees");
            throw;
        }
    }
    void AcceptChanges(){
        OriginalMode=Mode;
        foreach(var f in Fields)f.Original=f.Value;
    }
    public void Save(bool preset=false){
        Library.Ready();
        bool savePrefs=persistPrefs;
        if(Trees){
            foreach(string key in TreeKeys){
                var f=Get(key);string saved=TreeSaved(key);
                if(!Prefs.Has(saved)){Prefs.Set(saved,f.Original);savePrefs=true;}
                f.Value=TreeValue(key);
            }
        }
        var changedKeys=Fields.Where(f=>f.Section=="bind"&&f.Value!=f.Original).ToList();
        foreach(var f in changedKeys)
            if(f.Items[0]=="none"&&!ValidBinding(f.Value,f.Key))throw new IOException("请检查键位 "+f.Label);
        if(!preset&&changedKeys.Count>0&&Mode==OriginalMode&&!Fields.Any(f=>f.Section!="bind"&&f.Value!=f.Original)){
            SaveBindings(changedKeys);
            if(savePrefs){Prefs.Save();persistPrefs=false;}
            AcceptChanges();
            return;
        }
        string mult=Get("frame_generation").Value;
        bool legacy=Legacy(Mode);
        if(legacy&&(mult=="5x"||mult=="6x"))throw new IOException("旧代理最高支持 4×。请降低倍率或改用原生模式。");
        if(legacy&&Get("frame_warp").Value=="on")throw new IOException("使用旧代理时请关闭 Reflex 2 帧变形。");
        string proxy=Core.P(@"bin\version.dll");
        bool switchFg=Mode!=OriginalMode || ProxyMismatch() || (legacy && mult!="off" && (Get("frame_generation").Original!=mult||Get("frame_generator").Value!="dlss"));
        if(switchFg&&File.Exists(proxy)&&Core.Hash(proxy)!=Core.Proxy)throw new IOException("发现其他 version.dll，已停止切换以免覆盖。");
        var backup=Core.Backup("settings");
        var files=new List<string>{Opt.PathName,Game.PathName,Style.PathName,Core.P("controls.ini")};
        if(File.Exists(Core.P("lmb.toml")))files.Add(Core.P("lmb.toml"));

        if(switchFg)files.AddRange(new[]{proxy,Core.P(@"bin\dlssg_sm86.ini"),Core.P(@"fg-switch\state.json"),Core.P("env.ini")});
        foreach(var path in files)Core.SaveCopy(path,backup);
        try{
            if(switchFg) {
                if(!File.Exists(Game.PathName))Core.Write(Game.PathName,"[picture]\r\n");
                var proc=Core.Script(@"fg-switch\fg-switch.ps1","-Mode "+(legacy?Mode:"dlss")+" -Multiplier "+(Regex.IsMatch(mult,"^[2-6]x$")?mult:"2x")+" -Root \""+Core.Root.TrimEnd('\\')+"\" -Settings \""+Game.PathName+"\"");
                Core.Run(proc,Path.Combine(Logs,"fg-switch.log"));
                if(legacy&&(!File.Exists(proxy)||Core.Hash(proxy)!=Core.Proxy))throw new IOException("旧代理未通过校验。");
                if(Mode=="cuda") {
                    var ini=new Ini(Core.P(@"bin\dlssg_sm86.ini"));
                    if(ini.Read("Engine")!="XeSS"||ini.Read("MaxGeneratedFrames")!=(mult=="4x"?"3":mult=="3x"?"2":"1"))throw new IOException("CUDA XeSS 倍率验证失败。");
                }
                if(!legacy&&(Get("frame_generator").Value=="dlss"||Get("frame_generator").Value=="default")&&Get("streamline").Value=="off")Get("streamline").Value="on";
                Opt.Set("xess_fg","off");
            }
            if(legacy)Get("streamline").Value="off";
            foreach(var f in Fields.Where(f=>f.Value!=f.Original||f.Key=="resolution")){
                if(f.Section=="bind")continue;
                else if(f.Section=="option"){
                    if(f.Key=="borderless"){
                        // The engine moved the window mode from settings.ini to menu_style.ini.
                        // Writing the legacy key back only made the launch script force windowed.
                        Opt.Set(f.Key,"menu");
                        string mode=f.Value=="on"||f.Value=="borderless"?"borderless":
                                    f.Value=="off"||f.Value=="windowed"?"windowed":"";
                        if(mode=="")Style.Remove("display_mode");else Style.Set("display_mode",mode);
                    }else Opt.Set(f.Key,f.Value);
                }
                else {
                    // The stock engine does not know these keys; keep the file clean until a
                    // matching Chinese engine advertises the capability.
                    if(!Available(f.Key))continue;
                    if(f.Key=="resolution")Opt.Set("resolution",f.Value);
                    if(f.Key=="nvapi_cvv")Opt.Set("nvapi_cvv",f.Value=="on"?"on":"off");
                    if(f.Key=="vram_limit"||f.Key=="frame_rate")Opt.Set(f.Key,"menu");
                    if(f.Key=="hdr_tonemap")Opt.Set(f.Key,f.Value=="default"?"game":f.Value);
                    if(f.Key=="hdr_peak_nits")Opt.Set("hdr_max_nits",f.Value=="default"||f.Value=="100"||f.Value=="125"||f.Value=="150"||f.Value=="175"?"display":f.Value);
                    Game.Set(f.Key,f.Value=="monitor"?"default":f.Value,f.Section);
                }
            }
            if(legacy){Opt.Set("streamline","off");Opt.Set("xess_fg","off");Game.Set("frame_generator","dlss","picture");}
            if(switchFg)Game.Set("frame_generation",mult,"picture");
            Game.Set("language","zh-CN","untested");
            Opt.Set("launcher_language","zh-CN");
            EnsureScopeZoom();
            Game.Save();Opt.Save();Style.Save();if(changedKeys.Count>0)SaveBindings(changedKeys);
            if(savePrefs){Prefs.Save();persistPrefs=false;}
            AcceptChanges();
        }catch{
            foreach(var path in files){
                var bak=Path.Combine(backup,Path.GetFileName(path));
                if(File.Exists(bak))File.Copy(bak,path,true);else if(File.Exists(path))File.Delete(path);
            }
            throw;
        }
    }
    public ProcessStartInfo Launch(Hardware h=null){
        if(!ValidGame(GameFolder))throw new IOException("先选择包含 MicrosoftGame.config 的游戏目录。");
        h=h??Hardware.Read();
        bool safe=AmdSafe(h),amd=h.Amd||safe;
        bool wantFsr=FsrRequested(h);
        if(wantFsr&&!FsrReady())throw new IOException("FSR 2× 需要 bin\\fsr 下完整的 FidelityFX 加载器、超分与帧生成组件。请修复安装或在「超分与帧生成」关闭 AMD 插帧。");
        if(amd&&Legacy(Mode))throw new IOException("请先在「超分与帧生成」切回 LMB 原生。");
        if(WantsRayOff(h)&&RayMode=="off"&&!RaySupported)throw new IOException("无法关闭光线追踪。请在「检查更新」启用匹配的外置中文引擎，或将光追改回自动。");
        foreach(string p in new[]{Data,Logs,Cache,Pipeline})if(p!="")Directory.CreateDirectory(p);
        EnsureScopeZoom();
        Core.Write(Core.P(@"bin\KaJn-run.ps1"),Core.Runner(File.ReadAllText(Core.P(@"bin\launch.ps1"))),true);
        var info=Core.Script(@"bin\KaJn-run.ps1","-NoAutoPreset"+(Opt.Read("_console")=="s"?" -SeriesS":""));
        var vars=info.EnvironmentVariables;
        // RTX 50 原生支持 3×–6× MFG，不需要 MFG Unlocker；该解锁器在 RTX 50 + Streamline 下会卡住启动。
        bool rtx50=Regex.IsMatch(h.Gpu??"",@"\bRTX\s*50\d\d",RegexOptions.IgnoreCase);
        vars["KAJN_INI"]=Game.PathName;vars["KAJN_DATA"]=Data;vars["KAJN_LOGS"]=Logs;
        vars["KAJN_PROXY"]=Legacy(Mode)?"1":"0";
        bool cuda=!amd&&Mode=="cuda"&&new[]{"2x","3x","4x"}.Contains(Get("frame_generation").Value);
        vars["KAJN_XESS_TRACK"]=cuda?"1":"0";
        vars["KAJN_XESS_BALANCE"]=cuda&&Prefs.Read("xess_pacing","manual")=="balanced"?"1":"0";
        vars["KAJN_DRIVE"]=Driving?"1":"0";
        vars["KAJN_CAMERA"]=Get("NativeAim").Value=="on"?"direct":"stick";
        vars["KAJN_MAP"]=Get("MenuMouse").Value=="on"?"1":"0";
        vars["KAJN_MFG"]=amd||rtx50?"off":Opt.Read("mfg_unlocker","auto");
        vars["KAJN_AMD"]=amd?"1":"0";
        vars["KAJN_AMD_SAFE"]=safe?"1":"0";
        vars["KAJN_RATE"]=SafeRate(h);
        vars["KAJN_UPSCALE"]=Get("upscaler").Value;
        vars["KAJN_RT_OFF"]=WantsRayOff(h)&&RaySupported?"1":"0";
        vars["KAJN_RT_GUARD"]=RtGuard(h)?"1":"0";
        vars["KAJN_FSR2X"]=wantFsr&&(safe||FsrMode=="on")?"1":amd&&FsrMode=="off"?"0":"follow";
        vars["KAJN_FSR31"]=Prefer31(h)&&Feature("kajn_fsr31")?"1":"0";
        vars["KAJN_AUDIO"]=AudioGuard(h);
        vars["KAJN_AUDIO_GUARD"]=AudioGuard(h)!="off"&&Feature("kajn_audio_guard")?AudioGuard(h):"off";
        vars["KAJN_MFG_DLL"]=HasMfg()?Core.P(MfgPath):"";
        vars["KAJN_CACHE"]=Cache;
        vars["KAJN_PSO"]=Pipeline;
        vars["KAJN_LANG"]=Core.LanguageFolder;
        vars["KAJN_LOCALIZED"]=UseChinese?"1":"0";
        vars["KAJN_TREES"]=Trees?"1":"0";
        vars["KAJN_MOIRE"]=vars["KAJN_LOCALIZED"]=="1"?Moire:"off";
        vars["KAJN_RT_GI_ULTRA"]=Opt.Read("rt_gi_ultra","off")=="on"?"1":"0";
        vars["KAJN_HEATWAVE"]=Opt.Read("launcher_heatwave","on");
        vars["KAJN_CORES"]=Opt.Read("cpu_cores","fast");
        vars["KAJN_SHARPEN_MODE"]=Get("sharpen_mode").Value;
        vars["KAJN_HDR_BRIGHTNESS"]=Get("hdr_brightness").Value;
        vars["KAJN_PAD_FP"]=Get("pad_first_person").Value;
        vars["KAJN_PAD_CHORD"]=Get("pad_chord").Value;
        vars["KAJN_PERF_HUD"]=Get("perf_overlay").Value;
        vars["KAJN_MOUSE_SMOOTH"]=Sandwich("kajn_mouse_smooth")?Get("mouse_smooth").Value:"";
        vars["KAJN_RR_RAW"]=Sandwich("kajn_rr_raw")?Get("rr_raw").Value:"";
        vars["KAJN_DSP"]=Sandwich("kajn_dsp_reverb")?Get("dsp_reverb").Value:"";
        vars["KAJN_WC_NO_BACK"]=Sandwich("kajn_wc_no_back")?Get("wc_no_back").Value:"";
        vars["KAJN_SCOPE_ZOOM"]=Sandwich("kajn_scroll_scope_zoom")?Get("scroll_scope_zoom").Value:"";
        vars["KAJN_HEAP_UI"]="1";
        if(Cache!="")vars["LARP_CACHE_DIR"]=Cache;
        vars["LARP_LANGUAGE"]="zh-CN";
        // OptiScaler 以 DXGI 代理加载后会 Hook Streamline 的 interposer；LMB 0.8.1 的 Streamline 后端
        // (LARP_FG_BACKEND=streamline) 在其 slInit/设备创建阶段会卡死。安装 OptiScaler 时改用原生 NGX
        // 帧生成路径（LARP_FG_BACKEND=ngx），由 OptiScaler 接管 DLSS-G / 用 XeMFG XMX 生成帧。
        if(OptiScaler.Installed()||rtx50)vars["LARP_FG_BACKEND"]="ngx";
        Neural.Configure(this,h,info);
        return info;
    }
}
}
