using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KaJn {
// Verified DX12 components and the optional 20/30 series runtime.
// Files are renamed on the same volume. An interrupted session is recovered on the next launch.
internal static class Neural {
    const string Folder=@"KaJn\zeXPro\";
    const string Proxy="ReShade64.bin", Addon="zeXPro-v1.0.8.bin", R50="RTX50.bin", R40="RTX20_40.bin";
    const string Marker="active.txt", Profile="profile.ini";
    // Derived only from the pinned 6.8.0 proxy, with its version-query URL empty.
    const string OfflineHash="18C7A89748C5AA4EC219276165D265D84B64CA56BF43B131A0AEBAA0BFED04A9";
    static readonly string[] assets={Proxy,Addon,R50,R40};
    static readonly string[] pins={
        "0CEE63F9C9F13F3AC909C5B4903F4DBB4B719A7AB3B4F13B0DEAF83C814B94F7",
        "948ACE3166F638E883EEDF228276A6522C21D4B8890F532A3AA5E942EA02F74F",
        "2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F",
        "A8A237A967469C455A84654932B513AB656FBAA1E0C44504B1E1BF0890F902B8"};
    const string R2030="RTX2030.bin";
    const string DedicatedHash="E92CB312684E4C5F34D34DBBC7510AA83F57218C4AC101FE1B4D505E5D268F59";
    internal static readonly string[] Modes={"off","auto","manual","diagnose"};
    internal static string Mode(Config c){
        var m=c.Prefs.Read("zexpro_nr","off");
        return Modes.Contains(m)?m:"off";
    }
    internal static string Card(Hardware h){
        if(!h.Rtx)return "";
        var match=Regex.Match(h.Gpu,@"\bRTX\s*(20|30|40|50)[5-9]\d\b",RegexOptions.IgnoreCase);
        return match.Success?match.Groups[1].Value:"";
    }
    static string Private(string n){return Core.P(Folder+n);}
    static string Target(string n){
        return Core.P(@"bin\"+(n==Proxy?"dxgi.dll":n==Addon?"zeXPro-dlss5-v1.0.8.addon64":
            n==Profile?"ReShade.ini":@"zeXPro-dlss5nr\nvngx_dlssnr.dll"));
    }
    static void Safe(string path){
        for(string p=path;p!=null&&p.Length>=Core.Root.TrimEnd('\\').Length;p=Path.GetDirectoryName(p)){
            try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("神经渲染目录含链接，未更改文件。"+p);}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
    }
    static void Verify(string n,string path){
        Safe(path);
        if(!File.Exists(path)||Core.Hash(path)!=(n==R2030?DedicatedHash:pins[Array.IndexOf(assets,n)]))
            throw new IOException("zeXPro 组件缺失或校验失败，请修复安装。"+Path.GetFileName(path));
    }
    static void CheckFree(){
        foreach(string n in new[]{Proxy,Addon,R50,Profile}){
            string dest=Target(n); Safe(dest);
            if(File.Exists(dest)||Directory.Exists(dest))Conflict(dest);
        }
        foreach(var f in Directory.GetFiles(Core.P("bin"))){
            if(Regex.IsMatch(Path.GetFileName(f),@"^(?:ReShade(?:64)?\.(?:dll|asi)|OptiScaler\..*|nvngx_dlssnr\.dll|d3d12\.dll|version\.dll|winmm\.dll|dinput8\.dll|.*\.addon(?:64)?)$",RegexOptions.IgnoreCase))Conflict(f);
        }
    }
    static void Conflict(string path){
        throw new IOException("检测到已有组件 "+path+"。\n请先用原工具还原，或关闭启动器里的 DLSS 5 神经渲染。原文件已保留。");
    }
    internal static void Configure(Config c,Hardware h,System.Diagnostics.ProcessStartInfo info){
        string mode=Mode(c);
        if(c.Radeon(h)||Card(h)=="")mode="off";
        // Legacy frame-generation proxy modes (CUDA XeSS / old DLSS proxies) cannot run the old zeXPro neural rendering.
        // Skip that optional renderer automatically instead of blocking the launch with a misleading "DLSS 5" error.
        if(mode!="off"&&Config.Legacy(c.Mode))mode="off";
        info.EnvironmentVariables["KAJN_NR"]=mode;
        info.EnvironmentVariables["KAJN_NR_ONLINE"]=c.Prefs.Read("nr_online","off")=="on"?"1":"0";
        info.EnvironmentVariables["KAJN_NR_CARD"]=Card(h);
    }
    static string SectionValue(string s,string section,string key,string value){
        var header=Regex.Match(s,@"(?im)^[ \t]*\["+Regex.Escape(section)+@"\][ \t]*\r?$");
        if(!header.Success)return s.TrimEnd()+"\r\n["+section+"]\r\n"+key+"="+value+"\r\n";
        int start=header.Index+header.Length;
        var next=Regex.Match(s.Substring(start),@"(?m)^[ \t]*\[");
        int end=next.Success?start+next.Index:s.Length;
        var entry=new Regex(@"(?im)^[ \t]*"+Regex.Escape(key)+@"[ \t]*=[^\r\n]*");
        var body=s.Substring(start,end-start);
        string line=key+"="+value;
        return s.Substring(0,start)+(entry.IsMatch(body)?entry.Replace(body,line):body.TrimEnd()+"\r\n"+line+"\r\n")+s.Substring(end);
    }
    static void SetProfile(string mode){
        string file=Private(Profile);
        Safe(file);
        var s=Core.Text(file);
        if(s=="")s="[INPUT]\r\nKeyOverlay=36,0,1,0\r\n[OVERLAY]\r\nLanguage=zh-CN\r\nTutorialProgress=4\r\n";
        s=SectionValue(s,"GENERAL","NoReloadOnInit","1");
        s=SectionValue(s,"GENERAL","SkipLoadingDisabledEffects","1");
        s=SectionValue(s,"ADDON","AddonPath",@".\");
        s=SectionValue(s,"Uplift","Enabled","1");
        s=SectionValue(s,"Uplift","StartEnabled",mode=="manual"?"0":"1");
        Core.Write(file,s.TrimStart().TrimEnd()+"\r\n");
    }
    internal static void Prepare(string mode,string card){
        Restore();
        if(mode=="off")return;
        if(!Modes.Contains(mode)||!new[]{"20","30","40","50"}.Contains(card))throw new IOException("无法匹配 NVIDIA 运行库。");
        string rt=card=="50"?R50:R40;
        if((card=="20"||card=="30")&&File.Exists(Private(R2030)))rt=R2030;
        CheckFree();
        foreach(string n in new[]{Proxy,Addon,rt})Verify(n,Private(n));
        SetProfile(mode);
        Directory.CreateDirectory(Path.GetDirectoryName(Target(rt)));
        Core.Write(Private(Marker),rt);
        try{
            foreach(string n in new[]{rt,Addon,Profile})File.Move(Private(n),Target(n));
            // The script activates the proxy only after CPU detection, just before launching LMB.
        }catch{Restore();throw;}
    }
    internal static void Restore(){
        if(!File.Exists(Private(Marker)))return;
        Safe(Private(Marker));
        string rt=Core.Text(Private(Marker));
        if(rt!=R40&&rt!=R50&&rt!=R2030)throw new IOException("神经渲染恢复记录无效，请检查 KaJn\\zeXPro。");
        foreach(string n in new[]{Proxy,Addon,rt,Profile}){
            string from=Target(n),to=Private(n);
            Safe(from);Safe(to);
            if(File.Exists(to)){
                // The offline file is session-only. Never remove a third-party dxgi.dll.
                if(n==Proxy&&File.Exists(from)&&Core.Hash(from)==OfflineHash)File.Delete(from);
                continue;
            }
            if(!File.Exists(from))continue;
            if(n!=Profile)Verify(n,from);
            File.Move(from,to);
        }
        File.Delete(Private(Marker));
    }
    internal static string Runner(string script){
        const string start="$p = Start-Process -FilePath $exe -ArgumentList $args_ -NoNewWindow -PassThru";
        string nl=script.Contains("\r\n")?"\r\n":"\n";
        string spawn=start+" "+(char)96+nl+"    -RedirectStandardOutput $log -RedirectStandardError \"$log.err\"";
        string wait="$p.WaitForExit()"+nl+"Get-Content -LiteralPath \"$log.err\" | Add-Content -LiteralPath $log"+nl+"Remove-Item -LiteralPath \"$log.err\"";
        if(script.Split(new[]{spawn},StringSplitOptions.None).Length!=2||script.Split(new[]{wait},StringSplitOptions.None).Length!=2)
            throw new IOException("新版 LMB 进程接口已变化，请更新启动器。");
        int rotate=script.IndexOf("elseif (Test-Path -LiteralPath $log) {",StringComparison.Ordinal);
        int end=rotate<0?-1:script.IndexOf("# logs\\system.log:",rotate,StringComparison.Ordinal);
        if(rotate<0||end<=rotate||end-rotate>640||!script.Substring(rotate,end-rotate).Contains("Move-Item -LiteralPath $log $one -Force"))
            throw new IOException("新版 LMB 日志接口已变化，请更新启动器。");
        script=script.Substring(0,rotate)+@"else {
    $kLogId = [Guid]::NewGuid().ToString('N')
    $kNextLog = Join-Path $logs ('play-run-' + $kLogId + '.log')
    try {
        if ([IO.File]::Exists($log)) {
            $kHistory = Join-Path $logs ('play-history-' + $kLogId + '.log')
            [IO.File]::Move($log,$kHistory)
            $one = Join-Path $logs 'play-1.log'
            if ([IO.File]::Exists($one)) { Move-Item -LiteralPath $one (Join-Path $logs 'play-2.log') -Force -ErrorAction Stop }
            [IO.File]::Move($kHistory,$one)
        }
        if ([IO.File]::Exists($log + '.err')) {
            [IO.File]::Move($log + '.err',(Join-Path $logs ('play-history-' + $kLogId + '.log.err')))
        }
    } catch {
        $log = $kNextLog
        Write-Host ('KaJn: previous game log unavailable, using ' + $log + ' / ' + $_.Exception.Message)
    }
}

"+script.Substring(end);
        return script.Replace(spawn,@"$kStop = $null
$kForce = $null
if ($env:KAJN_SESSION -match '^[a-f0-9]{32}$') {
    $kStop = [Threading.EventWaitHandle]::OpenExisting('Local\KaJnStop-' + $env:KAJN_SESSION)
    $kForce = [Threading.EventWaitHandle]::OpenExisting('Local\KaJnForce-' + $env:KAJN_SESSION)
    if ($kStop.WaitOne(0)) { Write-Host 'KaJn: cancelled before launch'; exit 0 }
}
if ($env:KAJN_NR -in @('auto','manual','diagnose')) {
    if (-not $kStop) { throw 'Start DLSS 5 through the launcher.' }
    $store = Join-Path $here 'KaJn\zeXPro'
    $proxy = Join-Path $store 'ReShade64.bin'
    $check = [Security.Cryptography.SHA256]::Create()
    $kProxyBytes = [IO.File]::ReadAllBytes($proxy)
    try { $digest = [BitConverter]::ToString($check.ComputeHash($kProxyBytes)).Replace('-','') }
    finally { $check.Dispose() }
    if (-not [IO.File]::Exists((Join-Path $store 'active.txt')) -or
        $digest -ne '"+pins[0]+@"') {throw 'ReShade validation failed.'}
    $kDxgi = Join-Path $bin 'dxgi.dll'
    if ($env:KAJN_NR_ONLINE -eq '1') {
        [IO.File]::Move($proxy,$kDxgi)
        Write-Host 'KaJn NR: original ReShade update check'
    } else {
        # The original proxy stays in private storage. Only omit its synchronous version query.
        $kUrl = 'https://api.github.com/repos/crosire/reshade/tags'
        $kOffset = 4392624
        if ([Text.Encoding]::Unicode.GetString($kProxyBytes,$kOffset,2*$kUrl.Length) -cne $kUrl) { throw 'ReShade URL verification failed.' }
        [Array]::Clear($kProxyBytes,$kOffset,2*$kUrl.Length)
        $check = [Security.Cryptography.SHA256]::Create()
        try { $kOffline = [BitConverter]::ToString($check.ComputeHash($kProxyBytes)).Replace('-','') }
        finally { $check.Dispose() }
        if ($kOffline -ne '"+OfflineHash+@"') {throw 'ReShade offline copy verification failed.'}
        $kTemp = Join-Path $store ('session-' + $env:KAJN_SESSION + '.tmp')
        $kFile = [IO.File]::Open($kTemp,'CreateNew','Write','None')
        try {
            try { $kFile.Write($kProxyBytes,0,$kProxyBytes.Length) } finally { $kFile.Dispose() }
            [IO.File]::Move($kTemp,$kDxgi)
        } finally { if ([IO.File]::Exists($kTemp)) { [IO.File]::Delete($kTemp) } }
        Write-Host 'KaJn NR: ReShade offline version check disabled for this session'
    }
    $kProxyBytes = $null
    Write-Host ('KaJn NR: zeXPro 1.0.8 / DX12 proxy staged after CPU detection, mode=' + $env:KAJN_NR + ' / RTX ' + $env:KAJN_NR_CARD + ' / ' + (Get-Date -Format HH:mm:ss.fff))
}
if ($kStop -and $kStop.WaitOne(0)) { exit 0 }
# Keep both log files in this process. A helper spawned by the GPU runtime
# can inherit the pipe ends, but never a writable handle to either log.
$kStart = New-Object System.Diagnostics.ProcessStartInfo
$kStart.FileName = $exe
$kStart.Arguments = ($args_ -join ' ')
$kStart.WorkingDirectory = (Get-Location).ProviderPath
$kStart.UseShellExecute = $false
$kStart.CreateNoWindow = $true
$kStart.RedirectStandardOutput = $true
$kStart.RedirectStandardError = $true
for ($kAttempt=0; $kAttempt -lt 2; $kAttempt++) {
    $kLogFile = $null
    try {
        $kLogFile = [IO.File]::Open($log,'CreateNew','Write','Read')
        $kErrorFile = [IO.File]::Open($log + '.err','CreateNew','Write','Read')
        break
    } catch {
        if ($null -ne $kLogFile) { $kLogFile.Dispose() }
        if ($kAttempt -gt 0) { throw }
        $log = Join-Path (Split-Path -Parent $log) ('play-run-' + [Guid]::NewGuid().ToString('N') + '.log')
        Write-Host ('KaJn: log name occupied, using ' + $log)
    }
}
try {
    try {
        $p = [Diagnostics.Process]::Start($kStart)
        $kOutRead = $p.StandardOutput.BaseStream.CopyToAsync($kLogFile)
        $kErrRead = $p.StandardError.BaseStream.CopyToAsync($kErrorFile)
    } catch { $kErrorFile.Dispose(); throw }
} catch { $kLogFile.Dispose(); throw }").Replace(wait,@"if ($kStop) {
    $closing = $false
    $kCanPost = $true
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $shown = $false
    Write-Host ('KaJn game PID=' + $p.Id + ' / ' + (Get-Date -Format HH:mm:ss.fff))
    while (-not $p.WaitForExit(250)) {
        if (-not $shown) {
            try {
                $p.Refresh()
                if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
                    $shown = $true
                    Write-Host ('KaJn main window after ' + $clock.ElapsedMilliseconds + ' ms')
                }
            } catch { if ($p.HasExited) { break } }
        }
        if ($kStop.WaitOne(0)) {
            if ($p.HasExited) { break }
            $kHard = $kForce.WaitOne(0)
            if (-not $closing -or $kHard) {
                try {
                    $p.Refresh()
                    if ($p.HasExited) { break }
                    if ($kHard) {
                        Write-Host 'KaJn: force close requested for this game'
                        $p.Kill()
                        $closing = $true
                        continue
                    }
                    if ($p.MainWindowHandle -eq [IntPtr]::Zero) { continue }
                    if ($kCanPost) {
                        try {
                            if (-not ('KaJn.WindowClose' -as [type])) {
                                Add-Type -Namespace KaJn -Name WindowClose -MemberDefinition @'
[DllImport(""user32.dll"")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
[DllImport(""user32.dll"", EntryPoint=""PostMessageW"")] static extern bool Post(IntPtr h, uint m, IntPtr w, IntPtr l);
public static bool Request(IntPtr window, int pid) {
    uint owner;
    return GetWindowThreadProcessId(window, out owner)!=0 && owner==(uint)pid &&
        Post(window, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
}
'@
                            }
                            $closing = [KaJn.WindowClose]::Request($p.MainWindowHandle,$p.Id)
                            if ($closing) { Write-Host 'KaJn: SC_CLOSE sent to game window' }
                        } catch { $kCanPost = $false }
                    }
                    if (-not $closing -and -not $p.HasExited) {
                        $closing = $p.CloseMainWindow()
                        if ($closing) { Write-Host 'KaJn: WM_CLOSE fallback sent' }
                    }
                } catch { if (-not $p.HasExited) { Write-Warning $_.Exception.Message } }
            }
        }
    }
}
while (-not $p.WaitForExit(250)) {}
Write-Host ('KaJn: game exited, code=' + $p.ExitCode)
if ($null -ne $kLogFile) {
    try {
        $kFinished = [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($kOutRead,$kErrRead),500)
        if (-not $kFinished) { Write-Host 'KaJn: game exited, detached from remaining output handles.' }
    } catch { Write-Warning ('Game output: ' + $_.Exception.Message) }
    finally { $kLogFile.Dispose(); $kErrorFile.Dispose() }
}
try {
    $targetLog = [IO.File]::Open($log,'Append','Write','ReadWrite, Delete')
    try {
        $errLog = [IO.File]::Open($log + '.err','Open','Read','ReadWrite, Delete')
        try { $errLog.CopyTo($targetLog) } finally { $errLog.Dispose() }
    } finally { $targetLog.Dispose() }
    [IO.File]::Delete($log + '.err')
} catch { Write-Warning ('Kept separate stderr log: ' + $log + '.err / ' + $_.Exception.Message) }");
    }
}
}
