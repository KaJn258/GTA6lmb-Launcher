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
    internal static bool StandalonePreview=false;
    public static string Root=AppDomain.CurrentDomain.BaseDirectory;
    public static string P(string sub){return Path.Combine(Root,sub);}
    public const string Name="GTA6lmb启动器v1.2.1";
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
    public static string VersionName(string dir){
        if(StandalonePreview&&dir==Root)return "0.6.3 预览";
        var m=Regex.Match(Text(Path.Combine(dir,"BUILD.txt")),@"(?im)^version\s*=\s*v?(\d+\.\d+\.\d+)\s*$");
        if(!m.Success)throw new IOException("未识别 BUILD.txt 版本号。");
        return m.Groups[1].Value;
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
    public static void Run(ProcessStartInfo info,string log){
        Directory.CreateDirectory(Path.GetDirectoryName(log));
        using(var w=new StreamWriter(log,false,Encoding.UTF8))
        using(var p=new Process{StartInfo=info}){
            w.AutoFlush=true;
            DataReceivedEventHandler output=(s,e)=>{if(e.Data!=null)lock(w)w.WriteLine(e.Data);};
            p.OutputDataReceived+=output;p.ErrorDataReceived+=output;
            p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();p.WaitForExit();
            if(p.ExitCode!=0)throw new IOException("程序退出，错误码 "+p.ExitCode+"。请查看日志\n"+log);
        }
    }
    public static string LanguageFolder {get{return P(@"KaJn\language\zh-CN");}}
    public static bool Localized(){
        if(!File.Exists(P("KaJn/language/engine.ini")))return false;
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
        string[] anchors={"$gameIniPath = Get-GameSettingsPath $dataRoot","$env:LARP_DATA_DIR = Join-Path $dataRoot 'data'",
            "$logs = Join-Path $here 'logs'","Set-EnvIni (Join-Path $here 'env.ini') $environmentOverrides"};
        foreach(var a in anchors)if(source.IndexOf(a,StringComparison.Ordinal)<0)
            throw new IOException("新版启动脚本的目录接口已变化。为保护存档，已停止操作。");
        // The Chinese launcher owns the prompt, including the decision to skip it.
        const string heap="if ($presetCacheDir -and -not $tool -and -not $onLinux) {";
        if(source.Contains(heap))source=source.Replace(heap,@"if ($env:KAJN_HEAP_UI -eq '1') {
    Write-Host ('KaJn shader heap: handled in launcher / ' + (Split-Path -Leaf $exe))
} else"+heap);
        else if(source.Contains("Set-ShaderHeap -Yes"))throw new IOException("新版着色器堆接口有变化，请先更新启动器。");
        // Install the policy before the upstream backend choice, after env.ini and GPU detection.
        const string beforeFg="Set-FrameGenerationEnvironment $opt $gameIniPath $bin $primaryGpuName";
        if(!source.Contains(beforeFg))throw new IOException("当前启动脚本缺少帧生成接口，请检查版本或恢复兼容层备份。");
        if(source.Contains(beforeFg))source=source.Replace(beforeFg,@"# KaJn MFG begin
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
    Write-Host ('KaJn AMD safe: 1080p / cap=' + $env:KAJN_RATE + ' / game scaling / FG off / mods paused / DRED on')
}
if ($env:KAJN_RT_OFF -eq '1') {
    if ($exe -notmatch '-cn\.exe$') { throw 'KaJn RT off requires the matching Chinese engine' }
    $env:LARP_SHADER_REPLACE = '0'
    $env:LARP_RT_ULTRA = 'off'
    $env:LARP_RT_EXPERIMENTAL = 'off'
    $env:LARP_RR_RT_BLEND = 'off'
    if ($env:KAJN_AMD -ne '1' -and $kUpscale -eq 'dlss-rr') { $env:LARP_UPSCALER = 'dlss' }
}
Write-Host ('KaJn v1.2.1: AMD policy=' + $env:KAJN_AMD + ' / safe=' + $env:KAJN_AMD_SAFE + ' / RT off=' + $env:KAJN_RT_OFF)
"+beforeFg);
        return source.Replace("$exe = $pickedCpu.Exe",@"$exe = $pickedCpu.Exe
    if ($env:KAJN_LOCALIZED -eq '1') {
        $candidate = $exe -replace '\.exe$', '-cn.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $exe = $candidate }
    }").Replace(anchors[0],"$gameIniPath = $env:KAJN_INI")
            .Replace(anchors[1],"$env:LARP_DATA_DIR = $env:KAJN_DATA")
            .Replace(anchors[2],"$logs = $env:KAJN_LOGS")
            .Replace(anchors[3],anchors[3]+@"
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
if ($env:KAJN_PROXY -eq '1') {
    $env:LARP_MFG_UNLOCKER_DLL = $null
    $env:LARP_MFG_UNLOCKER = '0'
    $env:LARP_FG_BACKEND = 'native'
    $env:LARP_FRAME_GENERATOR = 'dlss'
    $env:LARP_XESS_FG = 'off'
    $env:LARP_PRESENT_QUEUE = '1'
}");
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
    public Ini Opt,Game,Prefs,Keys;
    public string GameFolder,Data,Cache,Pipeline,Logs,Tid,Mode,OriginalMode;
    public List<Field> Fields=new List<Field>();
    public Field Get(string key){return Fields.First(f=>f.Key==key);}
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
            if(a[1]=="borderless"&&v=="menu"&&Game.Read("borderless")!="default")v=Game.Read("borderless");
            Fields.Add(new Field(new[]{a[0],"option",a[1],a[2],a[4],a[3]},v));
        }
        ReadInput();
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
    void AcceptChanges(){
        OriginalMode=Mode;
        foreach(var f in Fields)f.Original=f.Value;
    }
    public void Save(bool preset=false){
        Library.Ready();
        var changedKeys=Fields.Where(f=>f.Section=="bind"&&f.Value!=f.Original).ToList();
        foreach(var f in changedKeys)
            if(f.Items[0]=="none"&&!ValidBinding(f.Value,f.Key))throw new IOException("请检查键位 "+f.Label);
        if(!preset&&changedKeys.Count>0&&Mode==OriginalMode&&!Fields.Any(f=>f.Section!="bind"&&f.Value!=f.Original)){
            SaveBindings(changedKeys);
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
        var files=new List<string>{Opt.PathName,Game.PathName};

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
                if(!legacy)Opt.Set("streamline","on");
                Opt.Set("xess_fg","off");
            }
            foreach(var f in Fields.Where(f=>f.Value!=f.Original||f.Key=="resolution")){
                if(f.Section=="bind")continue;
                else if(f.Section=="option"){
                    if(f.Key=="borderless"){
                        Opt.Set(f.Key,"menu");Game.Set(f.Key,f.Value=="menu"?"default":f.Value,"picture");
                    }else Opt.Set(f.Key,f.Value);
                }
                else {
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
            Game.Save();Opt.Save();if(changedKeys.Count>0)SaveBindings(changedKeys);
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
        if(amd&&Legacy(Mode))throw new IOException("请先在「超分与帧生成」切回 LMB 原生。");
        if(WantsRayOff(h)&&RayMode=="off"&&!RaySupported)throw new IOException("无法关闭光线追踪。请在「检查更新」启用匹配的外置中文引擎，或将光追改回自动。");
        foreach(string p in new[]{Data,Logs,Cache,Pipeline})if(p!="")Directory.CreateDirectory(p);
        Core.Write(Core.P(@"bin\KaJn-run.ps1"),Core.Runner(File.ReadAllText(Core.P(@"bin\launch.ps1"))),true);
        var info=Core.Script(@"bin\KaJn-run.ps1","-NoAutoPreset"+(Opt.Read("_console")=="s"?" -SeriesS":""));
        var vars=info.EnvironmentVariables;
        vars["KAJN_INI"]=Game.PathName;vars["KAJN_DATA"]=Data;vars["KAJN_LOGS"]=Logs;
        vars["KAJN_PROXY"]=Legacy(Mode)?"1":"0";
        vars["KAJN_DRIVE"]=Driving?"1":"0";
        vars["KAJN_CAMERA"]=Get("NativeAim").Value=="on"?"direct":"stick";
        vars["KAJN_MAP"]=Get("MenuMouse").Value=="on"?"1":"0";
        vars["KAJN_MFG"]=amd?"off":Opt.Read("mfg_unlocker","auto");
        vars["KAJN_AMD"]=amd?"1":"0";
        vars["KAJN_AMD_SAFE"]=safe?"1":"0";
        vars["KAJN_RATE"]=SafeRate(h);
        vars["KAJN_UPSCALE"]=Get("upscaler").Value;
        vars["KAJN_RT_OFF"]=WantsRayOff(h)&&RaySupported?"1":"0";
        vars["KAJN_MFG_DLL"]=HasMfg()?Core.P(MfgPath):"";
        vars["KAJN_CACHE"]=Cache;
        vars["KAJN_PSO"]=Pipeline;
        vars["KAJN_LANG"]=Core.LanguageFolder;
        vars["KAJN_LOCALIZED"]=UseChinese?"1":"0";
        vars["KAJN_TREES"]=Trees?"1":"0";
        vars["KAJN_MOIRE"]=vars["KAJN_LOCALIZED"]=="1"?Moire:"off";
        vars["KAJN_HEAP_UI"]="1";
        if(Cache!="")vars["LARP_CACHE_DIR"]=Cache;
        vars["LARP_LANGUAGE"]="zh-CN";
        return info;
    }
}
}
