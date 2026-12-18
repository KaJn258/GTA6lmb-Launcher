using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KaJn {
// Native LMB 0.7.0 DLSS 5 neural rendering runtime manager.
// Reuses verified RTX50.bin (standard) and RTX20_40.bin (fp16) without ReShade / zeXPro injection.
internal static class Neural {
    const string Folder=@"KaJn\zeXPro\";
    internal const string R50="RTX50.bin", R40="RTX20_40.bin", R2030="RTX2030.bin";
    const string Marker="active.txt";
    const string R50Hash="2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F";
    const string R40Hash="A8A237A967469C455A84654932B513AB656FBAA1E0C44504B1E1BF0890F902B8";
    const string DedicatedHash="E92CB312684E4C5F34D34DBBC7510AA83F57218C4AC101FE1B4D505E5D268F59";
    // Legacy ReShade offline proxy hash for safe one-time cleanup when upgrading from v1.2.3.x.
    const string LegacyOfflineProxy="18C7A89748C5AA4EC219276165D265D84B64CA56BF43B131A0AEBAA0BFED04A9";
    const string LegacyRawProxy="0CEE63F9C9F13F3AC909C5B4903F4DBB4B719A7AB3B4F13B0DEAF83C814B94F7";

    internal static bool Enabled(Config c){
        return c.Opt.Read("dlss_nr","off")=="on";
    }
    internal static bool Active(Config c,Hardware h){
        return Enabled(c)&&!c.Radeon(h)&&Card(h)!=""&&!Config.Legacy(c.Mode);
    }
    internal static string Card(Hardware h){
        if(!h.Rtx)return "";
        var match=Regex.Match(h.Gpu,@"\bRTX\s*(20|30|40|50)\d{2}\b",RegexOptions.IgnoreCase);
        return match.Success?match.Groups[1].Value:"";
    }
    internal static string ResolveBuild(Config c,string card){
        string chosen=c.Opt.Read("dlss_nr_build","auto");
        if(chosen=="fp16")return "fp16";
        if(chosen=="standard")return "standard";
        return card=="50"?"standard":"fp16";
    }
    internal static string SelectModelFile(string build,string card){
        if(build=="standard")return R50;
        if((card=="20"||card=="30")&&File.Exists(Private(R2030)))return R2030;
        return R40;
    }
    static string ExpectedHash(string file){
        return file==R50?R50Hash:file==R2030?DedicatedHash:R40Hash;
    }
    static string Private(string n){return Core.P(Folder+n);}
    // NGX core only loads nvngx_dlssnr.dll from its registered search paths. Streamline initialises
    // NGX before the engine does, registering bin\streamline and bin\dlss; bin\dlss is therefore the
    // one folder both NGX and the engine find the runtime in. bin\dlssnr\<build> is NOT searched by
    // NGX (capability reports available=0 / FeatureNotFound), so it is only kept for migration.
    internal static string NativeTarget(string build){return Core.P(@"bin\dlss\nvngx_dlssnr.dll");}
    static string PreviousNativeTarget(string build){return Core.P(@"bin\dlssnr\"+build+@"\nvngx_dlssnr.dll");}
    internal static bool HasModel(string build,string card){
        string bin=SelectModelFile(build,card);
        return File.Exists(Private(bin))||File.Exists(NativeTarget(build))||File.Exists(PreviousNativeTarget(build))||
            File.Exists(Core.P(@"bin\dlssnr\nvngx_dlssnr.dll"))||File.Exists(Core.P(@"bin\dlss\nvngx_dlssnr.dll"));
    }
    static void Safe(string path){
        for(string p=path;p!=null&&p.Length>=Core.Root.TrimEnd('\\').Length;p=Path.GetDirectoryName(p)){
            try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("神经渲染目录含链接，未更改文件。"+p);}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
    }
    static void Verify(string binName,string path){
        Safe(path);
        if(!File.Exists(path)||Core.Hash(path)!=ExpectedHash(binName))
            throw new IOException("DLSS 5 神经渲染运行库缺失或校验失败，请检查安装文件："+Path.GetFileName(path));
    }
    internal static void Configure(Config c,Hardware h,System.Diagnostics.ProcessStartInfo info){
        string card=Card(h);
        bool on=Active(c,h);
        string build=ResolveBuild(c,card);
        info.EnvironmentVariables["KAJN_NR"]=on?"on":"off";
        info.EnvironmentVariables["KAJN_NR_CARD"]=card;
        info.EnvironmentVariables["KAJN_NR_BUILD"]=on?build:"";
        info.EnvironmentVariables["KAJN_NR_BIN"]=on?SelectModelFile(build,card):"";
        info.EnvironmentVariables["KAJN_NR_PATH"]=on?Path.GetDirectoryName(NativeTarget(build)):"";
    }
    internal static void Prepare(string mode,string build,string binName){
        Restore();
        if(mode!="on")return;
        if(build!="standard"&&build!="fp16")throw new IOException("不支持的神经渲染构建类型。");
        if(binName!=R50&&binName!=R40&&binName!=R2030)throw new IOException("无法匹配 NVIDIA DLSS 5 运行库。");
        string src=Private(binName),dest=NativeTarget(build),previous=PreviousNativeTarget(build);
        Safe(src);Safe(dest);Safe(previous);
        if(File.Exists(dest)){
            if(Core.Hash(dest)==ExpectedHash(binName))return;
            throw new IOException("检测到已有第三方组件 "+dest+"。\n请先移出或还原该文件，再启用内置 DLSS 5 神经渲染。");
        }
        if(File.Exists(src)){
            Verify(binName,src);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            Core.Write(Private(Marker),"native|"+build+"|"+binName);
            try{File.Move(src,dest);}
            catch{Restore();throw;}
            return;
        }
        // Migrate a model placed by an older launcher into the folder NGX actually searches.
        foreach(string installed in new[]{previous,Core.P(@"bin\dlssnr\nvngx_dlssnr.dll")}){
            if(!File.Exists(installed))continue;
            Verify(binName,installed);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            Core.Write(Private(Marker),"native|"+build+"|"+binName);
            try{File.Move(installed,dest);}
            catch{Restore();throw;}
            return;
        }
        throw new IOException("未找到 DLSS 5 神经渲染运行库 "+binName+"。请检查 KaJn\\zeXPro 目录或关闭神经渲染。");
    }
    internal static void Restore(){
        if(!File.Exists(Private(Marker)))return;
        Safe(Private(Marker));
        string raw=Core.Text(Private(Marker));
        if(raw.StartsWith("native|",StringComparison.Ordinal)){
            var parts=raw.Split('|');
            if(parts.Length!=3||(parts[1]!="standard"&&parts[1]!="fp16")||(parts[2]!=R40&&parts[2]!=R50&&parts[2]!=R2030))
                throw new IOException("神经渲染恢复记录无效，请检查 KaJn\\zeXPro。");
            string from=NativeTarget(parts[1]);
            string previous=PreviousNativeTarget(parts[1]),flatPrevious=Core.P(@"bin\dlssnr\nvngx_dlssnr.dll");
            if(!File.Exists(from)&&File.Exists(previous))from=previous;
            if(!File.Exists(from)&&File.Exists(flatPrevious))from=flatPrevious;
            string to=Private(parts[2]);
            Safe(from);Safe(to);
            if(!File.Exists(to)&&File.Exists(from)){
                Verify(parts[2],from);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Move(from,to);
            }
            File.Delete(Private(Marker));
            try{foreach(string oldDir in new[]{Core.P(@"bin\dlssnr\standard"),Core.P(@"bin\dlssnr\fp16"),Core.P(@"bin\dlssnr")})
                if(Directory.Exists(oldDir)&&!Directory.EnumerateFileSystemEntries(oldDir).Any())Directory.Delete(oldDir);}catch{}
            return;
        }
        // Recover cleanly from an interrupted legacy v1.2.3.x zeXPro session if present.
        if(raw!=R40&&raw!=R50&&raw!=R2030)throw new IOException("神经渲染恢复记录无效，请检查 KaJn\\zeXPro。");
        string legacyModel=Core.P(@"bin\zeXPro-dlss5nr\nvngx_dlssnr.dll"),modelHome=Private(raw);
        Safe(legacyModel);Safe(modelHome);
        if(!File.Exists(modelHome)&&File.Exists(legacyModel)){Verify(raw,legacyModel);File.Move(legacyModel,modelHome);}
        string dxgi=Core.P(@"bin\dxgi.dll");Safe(dxgi);
        if(File.Exists(dxgi)){
            string h=Core.Hash(dxgi);
            if(h==LegacyOfflineProxy||h==LegacyRawProxy)File.Delete(dxgi);
        }
        foreach(string stale in new[]{Core.P(@"bin\zeXPro-dlss5-v1.0.8.addon64"),Core.P(@"bin\zeXPro-dlss5-v1.0.7.addon64"),Core.P(@"bin\ReShade.ini")}){
            Safe(stale);
            if(!File.Exists(stale))continue;
            // Preserve any customized legacy file for manual recovery.
            string archive=Core.Backup("legacy-nr");
            File.Move(stale,Path.Combine(archive,Path.GetFileName(stale)));
        }
        try{string oldDir=Core.P(@"bin\zeXPro-dlss5nr");if(Directory.Exists(oldDir)&&!Directory.EnumerateFileSystemEntries(oldDir).Any())Directory.Delete(oldDir);}catch{}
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
