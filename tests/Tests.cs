using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using Mousse;
namespace KaJn {
class Tests {
    static int count;
    static void Assert(bool yes,string m){if(!yes)throw new Exception(m);Console.WriteLine("OK "+m);count++;}
    static void Main(string[] args){
        try{Execute(args);}catch(Exception ex){Console.WriteLine("FAILED "+ex.GetBaseException().Message);Environment.ExitCode=1;}
    }
    static void Execute(string[] args){
        string path=Core.Root;
        if(!File.Exists(Core.P("test-only.marker"))||!Path.GetFileName(path.TrimEnd('\\')).StartsWith("test-"))throw new Exception("Only run in an isolated test directory");
        if(args.Length==1&&args[0]=="network"){var release=Update.Check();Console.WriteLine(release.tag_name);Core.Write(Core.P("BUILD.txt"),"version=v0.6.2"); Update.Fetch(release,s=>{if(!s.EndsWith("MB"))Console.WriteLine(s);});Assert(Core.VersionName(path)==release.VersionText,"online download + install"); Update.Rollback();Assert(Core.VersionName(path)=="0.6.2","online rollback");return;}
        var test=new Config();
        var host=Hardware.Read();
        Console.WriteLine("Hardware: "+host.Summary+" -> "+host.Suggested);
        var gpu=new Hardware{RamMiB=16384};
        Assert(gpu.Suggested==""&&gpu.HeapMB==0&&!gpu.Low,"unknown GPU does not force a preset");
        gpu.Consider("NVIDIA GeForce RTX 5070 Ti",0x10de,15995L*1048576,0);
        gpu.Consider("Software GPU",0,32L<<30,2);
        gpu.Consider("AMD iGPU",0x1002,512L*1048576,0);
        Assert(gpu.Suggested=="PS5 Pro"&&gpu.HeapMB==2048&&gpu.Rtx,"16 GB card with reserved memory, mixed adapters and exactly 16 GB RAM");
        foreach(int gb in new[]{4,6,8,9,10,11,12,14,16,24}){
            gpu.VramMiB=gb*1024;
            Assert(gpu.Suggested==(gb>=16?"PS5 Pro":gb>=12?"XSX":"Series S")&&gpu.HeapMB==(gb>8?2048:1024),"recommendation "+gb+" GB");
        }
        gpu.RamMiB=0;
        Assert(!test.NeedLow(gpu)&&gpu.Suggested=="PS5 Pro","unknown RAM does not trigger auto-apply");
        Assert(ShaderHeap.Select(15,"",true)=="larp-znver5-cn.exe"&&ShaderHeap.Select(15,"x86-64-v3",false)=="larp.exe"&&ShaderHeap.Select(13,"",true)=="larp-cn.exe","target actual Chinese, forced, and standard engines");
        Assert(test.Fields.Count>=200,"catalog "+test.Fields.Count);
        Assert(test.Get("resolution").Value=="1920x1080","launcher resolution wins");
        test.Get("resolution").Value="2560x1440";test.Get("Sensitivity").Value="1.25";test.Save();test=new Config();
        Assert(test.Game.Read("resolution")==test.Opt.Read("resolution")&&test.Keys.Read("Sensitivity")=="1.25","resolution + key round trip");
        Assert(Config.HasMfg(),"MFGUnlocker 1.7.3 checksum");
        Config.Profile("Vodka");test=new Config();
        Assert(test.Driving&&test.Get("INPUT_VEH_ACCELERATE").Value=="W"&&test.Get("INPUT_VEH_BRAKE").Value=="S"&&test.Get("Y").Value=="F","Vodka driver");
        Config.Profile("Frontier");test=new Config();
        Assert(test.Driving&&test.Get("INPUT_VEH_ACCELERATE").Value=="W"&&test.Get("INPUT_VEH_BRAKE").Value=="S"&&test.Get("Y").Value=="E","Frontier driver");
        Core.Write(Core.P("controls.ini"),"profile = modern\ninherit_bindings = 0\nkeyboard_driving = 0\nvehicle_throttle = Mouse1\nvehicle_brake = Mouse2\nsensitivity = 0.86\n");
        test=new Config();
        Assert(!test.Driving&&test.Get("INPUT_VEH_ACCELERATE").Value=="Mouse1"&&test.Get("Sensitivity").Value=="0.86","F10 values override stale bindings");
        test.Get("keyboard_driving").Value="on";test.Get("INPUT_VEH_ACCELERATE").Value="I";test.Get("INPUT_VEH_BRAKE").Value="K";test.Save();
        test=new Config();
        Assert(test.Driving&&test.Get("INPUT_VEH_ACCELERATE").Value=="I"&&test.Get("INPUT_VEH_BRAKE").Value=="K"&&test.Keys.Read("INPUT_VEH_CAR_ACCELERATE")=="I","custom driver overrides saved in both files");
        Assert(!Config.ValidBinding("fakekey")&&!Config.ValidBinding("J,","A")&&!Config.ValidBinding("K,L","RT")&&Config.ValidBinding("LeftShift, Mouse5"),"validate supported key names");
        Config.Profile("Frontier");test=new Config();
        test.Mode="cuda";test.Get("frame_generation").Value="2x";test.Save();test=new Config();
        string opt=Core.Hash(test.Opt.PathName);
        test.Mode="cuda";test.Get("frame_generation").Value="6x";
        try{test.Save();throw new Exception("6x");}catch(IOException){}
        Assert(opt==Core.Hash(test.Opt.PathName),"reject unsupported 6x");
        test.Mode="native";test.Save();
        Assert(!File.Exists(Core.P("bin/version.dll"))&&new Config().Opt.Read("streamline")=="on","native mode");
        foreach(var multi in new[]{"2x","3x","4x"}){
            test=new Config();test.Mode="cuda";test.Get("frame_generation").Value=multi;test.Save();
            var c=new Config();Assert(c.Mode=="cuda"&&c.Opt.Read("streamline")=="off"&&c.Opt.Read("xess_fg")=="off"&&c.Get("frame_generation").Value==multi,"CUDA XeSS "+multi);
        }
        foreach(var f in Directory.GetFiles(Core.P("bin/presets/launcher"),"*.ini")){
            test=new Config();test.Preset(Path.GetFileNameWithoutExtension(f));test.Save(true);
            var c=new Config();Assert(c.Opt.Read("launcher_preset")==Path.GetFileNameWithoutExtension(f)&&c.Get("frame_generator").Value=="dlss","preset "+Path.GetFileName(f));
        }
        test=new Config();
        test.Get("frame_generation").Value="4x";test.Get("hdr_saturation").Value="1";test.Save();
        var keys=Core.Hash(test.Keys.PathName);
        test.ApplyGraphics(gpu,gpu.Suggested,true);test=new Config();
        Assert(test.Get("frame_generation").Value=="4x"&&test.Get("upscaler").Value=="dlss-rr"&&test.Get("hdr_saturation").Value=="1"&&test.Mode=="cuda","PS5 Pro keeps personal CUDA multiplier and HDR");
        gpu.RamMiB=12*1024;
        Assert(test.NeedLow(gpu)&&gpu.Suggested=="Ultra Low","RAM override wins even on a 24 GB card");
        test.ApplyLowOnce(gpu);test=new Config();
        Assert(test.Opt.Read("_console")=="s"&&test.Get("resolution").Value=="1920x1080"&&test.Get("frame_rate").Value=="30"&&test.Get("texture_detail").Value=="2 levels down"&&test.Opt.Read("low_memory")=="on"&&test.Game.Read("frame_generation")=="off","automatic ultra low applies actual settings");
        Assert(keys==Core.Hash(test.Keys.PathName)&&!test.NeedLow(gpu),"ultra low keeps bindings and stores one-time flag");
        test.Get("frame_rate").Value="40";test.Save();test=new Config();test.ApplyLowOnce(gpu);
        Assert(new Config().Game.Read("frame_rate")=="40","subsequent launch preserves manual changes");
        var amd=new Hardware{Gpu="AMD Radeon",Vendor=0x1002,VramMiB=8192,RamMiB=32768};
        test.ApplyGraphics(amd,amd.Suggested,true);test=new Config();
        Assert(amd.HeapMB==0&&test.Opt.Read("launcher_preset")=="Series S"&&test.Game.Read("upscaler")=="fsr"&&test.Get("frame_generation").Value=="off"&&test.Get("low_memory").Value=="off","8 GB Radeon XSS 1080p and no NVIDIA prompt");
        gpu.RamMiB=32768;gpu.VramMiB=12288;test.ApplyGraphics(gpu,gpu.Suggested,true);test=new Config();
        Assert(test.Opt.Read("_console")=="x"&&test.Game.Read("upscaler")=="dlss"&&test.Game.Read("resolution")=="2560x1440","XSX returns to X after low profile");
        test.Prefs.Set("data",Core.P("custom data"));test.Prefs.Set("cache",Core.P("custom cache"));test.Prefs.Set("logs",Core.P("custom logs"));test.Prefs.Set("pipeline",Core.P("管线 缓存"));test.Prefs.Save();
        test=new Config();test.Get("frame_generation").Value="4x";test.Save();
        Assert(Config.Normalize("data",Path.Combine(test.Data,test.Tid,"saves"),test.Tid)==test.Data,"direct saves directory");
        Assert(Config.Normalize("cache",Path.Combine(test.Cache,"shaders"),test.Tid)==test.Cache,"direct shader directory");
        test=new Config();Assert(!test.ProxyMismatch(),"proxy synced");
        var edited=new Ini(test.Game.PathName);
        edited.Set("frame_generation","2x","picture");edited.Save();
        var moved=new Config();Assert(moved.ProxyMismatch(),"detect external multiplier change");
        moved.Save();Assert(!new Config().ProxyMismatch(),"resync proxy");
        test=new Config();test.Get("frame_generation").Value="4x";test.Save();
        var p=test.Launch(gpu);
        Assert(p.EnvironmentVariables["KAJN_XESS_TRACK"]=="1"&&p.EnvironmentVariables["KAJN_XESS_BALANCE"]=="0","XeSS default preserves user's manual cap");
        test.Prefs.Set("xess_pacing","balanced");
        Assert(p.EnvironmentVariables["KAJN_MOIRE"]=="balanced"&&p.EnvironmentVariables["KAJN_TREES"]=="1","balanced and tree protection default");
        test.Prefs.Set("moire","strong");test.Prefs.Save();
        p=test.Launch(gpu);
        Assert(p.EnvironmentVariables["KAJN_INI"]==Core.P(@"custom data\7952987A\settings.ini")&&p.EnvironmentVariables["LARP_CACHE_DIR"]==Core.P("custom cache"),"custom directories");
        var runner=Core.P("bin/KaJn-run.ps1");
        string script=File.ReadAllText(runner);
        int cut=script.IndexOf("# Xbox Game Bar:");
        if(cut<0)throw new Exception("Missing cutoff");
        int earlier=script.LastIndexOf("if ($onLinux)",cut,StringComparison.Ordinal);
        if(earlier<0||earlier< script.IndexOf("Set-EnvIni (Join-Path"))throw new Exception("Missing dry run stop");
        script=script.Substring(0,earlier)+@"
[IO.File]::WriteAllText((Join-Path $here 'graphics-result.txt'),($env:KAJN_MOIRE,$env:KAJN_TREES,$env:LARP_HEAP_PASS_CLAIM,$env:LARP_COPY_BATCH_BARRIERS,$env:LARP_DEEP_BARRIERS,$env:LARP_CULL_FIRST,$env:LARP_SHADOW_WAIT,$env:LARP_PIPELINE_WAIT_MS,$env:VIKING_PIPELINE_DROP_MS,$env:LARP_SHARPENING -join '|'))
[IO.File]::WriteAllText((Join-Path $here 'input-result.txt'),($env:LARP_KEYBOARD_DRIVING,$env:LARP_BINDINGS_INI,$env:LARP_CONTROLS_INI,$env:LARP_MOUSE_CAMERA,$env:LARP_MAP_MOUSE,$env:LARP_MFG_UNLOCKER,$env:LARP_MFG_UNLOCKER_DLL -join '|'))
[IO.File]::WriteAllText((Join-Path $here 'env-result.txt'),($gameIniPath,$env:LARP_DATA_DIR,$env:LARP_CACHE_DIR,$env:LARP_LANGUAGE,$env:LARP_FG_BACKEND,$env:LARP_FRAME_GENERATOR,$logs,$env:LARP_PIPELINE_CACHE_DIR,$env:KAJN_LANG -join '|'))
[IO.File]::WriteAllText((Join-Path $here 'xe-result.txt'),($env:KAJN_XESS_TRACK,$env:KAJN_XESS_BALANCE,$env:LARP_FRAME_CAP,$env:LARP_FG_MIN_FPS,$env:LARP_FG_PACE_MADE,$env:LARP_FRAME_PACING -join '|'))
exit 0
";
        Core.Write(runner,script,true);
        Directory.CreateDirectory(test.Logs);
        string held=Path.Combine(test.Logs,"play.log"),err=held+".err",launch=Path.Combine(test.Logs,"launch.log");
        Core.Write(held,"old stdout");Core.Write(err,"old stderr");Core.Write(launch,"old launch");
        using(var h=File.Open(held,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var e=File.Open(err,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var l=File.Open(launch,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Core.Run(p,launch);string latest=Core.LatestLog(test.Logs,"launch.log");
            Assert(latest!=launch&&Core.Text(latest).Contains("previous game log unavailable")&&Core.Text(latest).Contains("play-run-"),"full runner survives rename lock and busy launch.log");
            Assert(Core.Text(held)=="old stdout"&&Core.Text(err)=="old stderr"&&Core.Text(launch)=="old launch","previous logs and stderr untouched");
            File.Copy(latest,Core.P("dryrun.log"));
        }
        Assert(Core.Text(Core.P("xe-result.txt"))=="1|1|auto|40|1|cap","balanced XeSS policy active at launch");
        Core.Write(held,"KaJn XeSS sample: base=55.0 generated=55.0 submitted=110.0 skipped=0 late=0 failed=0 mode=2x p95ms=10\nKaJn XeSS sample: base=31.2 generated=93.6 submitted=110.4 skipped=57 late=0 failed=0 mode=4x p95ms=18");
        Assert(Core.XeSummary(test.Logs).Contains("基础帧偏低")&&Core.XeSummary(test.Logs).Contains("110.4"),"latest actual frame sample parsed");
        Assert(Core.Text(Core.P("graphics-result.txt"))=="strong|1|0|0|0|1|1|0|0|off","conservative barriers, no pipeline dropping, and sharpening override");
        Assert(Core.Text(Core.P("dryrun.log")).Contains("KaJn shader heap: handled in launcher"),"custom cache bypasses duplicate administrator prompt");
        test.Prefs.Set("moire","off");test.Prefs.Set("trees","off");test.Prefs.Save();
        var disabled=test.Launch(gpu);
        Assert(disabled.EnvironmentVariables["KAJN_MOIRE"]=="off"&&disabled.EnvironmentVariables["KAJN_TREES"]=="0","both switches reversible");
        Assert(Core.Text(Core.P("input-result.txt"))==String.Join("|",new[]{"1",Core.P("bindings.ini"),Core.P("controls.ini"),"direct","1","0",""}),"driver paths + CUDA/MFG exclusion");
        Assert(Core.Text(Core.P("env-result.txt"))==String.Join("|",new[]{test.Game.PathName,test.Data,test.Cache,"zh-CN","native","dlss",test.Logs,test.Pipeline,Core.LanguageFolder}),"actual launch script intercept before game");
        if(File.Exists(Core.P("KaJn/language/engine.ini"))) {
            Assert(Core.Localized()&&File.ReadAllText(Core.P("dryrun.log")).Contains("-cn.exe"),"localized sidecar actually selected");
        }
        test.Prefs.Set("external","off");test.Prefs.Save();
        Assert(new Config().Launch(gpu).EnvironmentVariables["KAJN_LOCALIZED"]=="0","stock Chinese fallback");
        test.Prefs.Set("external","on");test.Prefs.Save();
        var rx=new Hardware{Gpu="AMD Radeon RX 9070",Vendor=0x1002,VramMiB=16191,RamMiB=32768};
        Assert(rx.Amd&&rx.Suggested=="PS5 Pro"&&test.AmdSafe(rx)&&!test.AmdSafe(gpu)&&test.WantsRayOff(rx)&&!test.WantsRayOff(gpu),"RX 9070 safe default and RTX opt out");
        bool blocked=false;
        try{test.Launch(rx);}catch(IOException){blocked=true;}
        Assert(blocked,"Radeon blocks stale CUDA proxy before launch");
        test.RemoveLegacy();test=new Config();
        Assert(!Config.Legacy(test.Mode)&&test.Get("frame_generation").Value=="off"&&!File.Exists(Core.P("bin/version.dll")),"switch to native without stale proxy");
        test.ApplyGraphics(rx,"XSX",false);test=new Config();
        Assert(test.Get("upscaler").Value=="fsr"&&test.Get("frame_generation").Value=="off","manual AMD preset does not install NVIDIA defaults");
        test.Get("upscaler").Value="fsr";test.Get("frame_generator").Value="dlss";test.Get("frame_generation").Value="4x";
        test.Get("frame_rate").Value="60";test.Get("resolution").Value="2560x1440";test.Save();
        test.Prefs.Set("trees","on");test.Prefs.Save();
        string intercepted=script.Insert(script.LastIndexOf("exit 0",StringComparison.Ordinal),@"
[IO.File]::WriteAllText((Join-Path $here 'audio-rt.txt'),($env:KAJN_AUDIO_GUARD,$env:LARP_AUDIO_BUFFER_MS,$env:LARP_AUDIO_DEVICE_MS,$env:KAJN_FSR31,$env:LARP_FRAME_CAP,$env:KAJN_RT_GUARD,$env:LARP_RT_SANITIZE,$env:LARP_OPT_RT_NO_POSITIONS,$env:LARP_RT_LIVE_CACHE,$env:LARP_SMART_SPLIT,$env:LARP_OPT_ACTIVE -join '|'))
[IO.File]::WriteAllText((Join-Path $here 'amd.txt'),($env:KAJN_AMD_SAFE,$env:KAJN_RT_OFF,$env:LARP_D3D12_DRED,$env:LARP_NO_MODS,$env:LARP_RESOLUTION,$env:LARP_UPSCALER,$env:LARP_FRAME_GENERATOR,$env:LARP_FRAME_GENERATION,$env:LARP_MFG_UNLOCKER,$env:LARP_REFLEX,$env:LARP_FRAME_RATE,$env:LARP_RT_PARALLEL_BLAS,$env:LARP_V2_NARROW_RT_BARRIERS,$env:LARP_SHADER_REPLACE -join '|'))
");
        Func<Hardware,string> runProfile=card=>{
            var proc=test.Launch(card);Core.Write(runner,intercepted,true);
            Core.Run(proc,Core.P("profile-"+card.Vendor+"-"+test.AmdMode+"-"+test.RayMode+".log"));
            return Core.Text(Core.P("amd.txt"));
        };
        string originalProfile=Core.Hash(test.Game.PathName);
        string active=runProfile(rx);
        Assert(active=="1|1|1|1|1920x1080|off|fsr|off|0|off|60|0|0|0","Radeon final environment: "+active);
        Assert(originalProfile==Core.Hash(test.Game.PathName),"safe mode keeps the original settings.ini");
        test.Prefs.Set("ray_tracing","on");test.Prefs.Save();
        Assert(runProfile(rx).StartsWith("1|0|1|1|1920x1080|off|fsr|off|0|off|60|0|0|"),"RT override works independently");
        Assert(Core.Text(Core.P("audio-rt.txt")).StartsWith("balanced|120|80|1|60|1|1|0|0|0|"),"audio guard and RT protection on AMD");
        test.Get("frame_generator").Value="fsr";test.Get("frame_generation").Value="2x";test.Save();test=new Config();
        string savedRx=Core.Hash(test.Game.PathName);
        Assert(runProfile(rx)=="1|0|1|1|1920x1080|fsr|fsr|2x|0|off|60|0|0|0","RX 9070 saved FSR 2x and RT on survive AMD safe mode");
        Assert(Core.Text(Core.P("audio-rt.txt")).Contains("balanced|120|80|1|120|1|1|0|0|0|")&&Core.Text(Core.P("audio-rt.txt")).Contains("W7-INDIRECT-NOSPLIT=0"),"AMD safe 60 base / 120 shown limit, bounded dispatch");
        test.Prefs.Set("audio_guard","strong");test.Prefs.Set("amd_fsr_version","runtime");test.Prefs.Set("ray_tracing","off");test.Prefs.Save();
        Assert(runProfile(rx).StartsWith("1|1|1|1|1920x1080|fsr|fsr|2x|")&&Core.Text(Core.P("audio-rt.txt")).StartsWith("strong|180|120|0|120|0|"),"strong buffer protection, driver FSR and RT off");
        test.Prefs.Set("amd_fsr_fg","off");test.Prefs.Set("audio_guard","off");test.Prefs.Save();
        Assert(runProfile(rx).StartsWith("1|1|1|1|1920x1080|off|fsr|off|")&&Core.Text(Core.P("audio-rt.txt")).StartsWith("off|||0|60|0|"),"AMD explicit FG and audio off");
        Assert(savedRx==Core.Hash(test.Game.PathName),"AMD audio and RT profiles do not rewrite game settings");
        test.Prefs.Set("amd_safe","off");test.Prefs.Set("amd_fsr_fg","on");test.Prefs.Set("amd_fsr_version","3.1");test.Prefs.Set("audio_guard","auto");test.Prefs.Set("ray_tracing","on");test.Prefs.Save();
        test.Get("upscaler").Value="dlss";test.Get("frame_generator").Value="dlss";test.Get("frame_generation").Value="4x";test.Save();
        Assert(runProfile(rx).StartsWith("0|0||||fsr|fsr|2x|0|off|")&&Core.Text(Core.P("audio-rt.txt")).StartsWith("balanced|120|80|1||1|"),"AMD regular can override old DLSS 4x with FSR 3.1 2x and RT");
        var nv=test.Launch(gpu);
        Assert(nv.EnvironmentVariables["KAJN_XESS_TRACK"]=="0"&&nv.EnvironmentVariables["KAJN_XESS_BALANCE"]=="0","native mode independent of XeSS pacing");
        Assert(nv.EnvironmentVariables["KAJN_NR"]=="off"&&Neural.Card(gpu)=="50"&&Neural.Card(rx)=="","NR opt-in and vendor filtering");
        test.Prefs.Set("zexpro_nr","diagnose");test.Prefs.Save();
        string nvSaved=Core.Hash(test.Game.PathName);
        Assert(test.Launch(rx).EnvironmentVariables["KAJN_NR"]=="off","AMD ignores previous NVIDIA NR choice");
        string nr=runProfile(gpu);
        Assert(nr.Contains("|dlss|dlss|off|0|")&&Core.Hash(test.Game.PathName)==nvSaved,"NR diagnosis pauses FG without altering saved settings: "+nr);
        test.Prefs.Set("zexpro_nr","auto");test.Prefs.Save();
        Assert(test.Launch(gpu).EnvironmentVariables["KAJN_NR"]=="auto"&&test.Game.Read("frame_generation")=="4x","NR automatic preserves DLSS 4x");
        test.Prefs.Set("zexpro_nr","off");test.Prefs.Save();
        Assert(nv.EnvironmentVariables["KAJN_FSR31"]=="0"&&nv.EnvironmentVariables["KAJN_FSR2X"]=="follow"&&nv.EnvironmentVariables["KAJN_RT_GUARD"]=="0"&&nv.EnvironmentVariables["KAJN_AUDIO_GUARD"]=="off","Radeon settings do not override NVIDIA");
        test.Prefs.Set("amd_rt_guard","off");test.Prefs.Save();
        Assert(test.Launch(rx).EnvironmentVariables["KAJN_RT_GUARD"]=="0","RT stability opt out");
        test.Prefs.Set("amd_rt_guard","on");test.Prefs.Set("amd_fsr_fg","auto");test.Prefs.Set("amd_fsr_version","auto");
        test.Get("upscaler").Value="fsr";test.Save();test.Prefs.Save();
        test.Prefs.Set("amd_safe","off");test.Prefs.Set("ray_tracing","auto");test.Prefs.Save();
        string regular=runProfile(rx);
        Assert(regular.StartsWith("0|0||||")&&test.Game.Read("resolution")=="2560x1440"&&regular.Contains("|fsr|off|0|off|"),"AMD normal filters old DLSS 4x while restoring mods and resolution: "+regular);
        test.Get("frame_generator").Value="fsr";test.Get("frame_generation").Value="2x";test.Save();
        Assert(runProfile(rx).StartsWith("0|0|||||||0|off|")&&test.Game.Read("frame_generator")=="fsr"&&test.Game.Read("frame_generation")=="2x","AMD normal allows FSR 2x");
        test.Prefs.Set("ray_tracing","off");test.Prefs.Save();
        test=new Config();
        string independent=runProfile(rx);
        Assert(!test.AmdSafe(rx)&&test.WantsRayOff(rx)&&independent.StartsWith("0|1|||||||0|off|")&&independent.EndsWith("|0")&&
            test.Get("resolution").Value=="2560x1440"&&test.Get("upscaler").Value=="fsr"&&test.Get("frame_generator").Value=="fsr"&&test.Get("frame_generation").Value=="2x",
            "RX 9070 standalone RT off after restart, no safe preset, mods allowed, 1440p and FSR 2x retained: "+independent);
        Assert(runProfile(gpu).StartsWith("0|1||||")&&test.Game.Read("resolution")=="2560x1440","standalone RT off on RTX without AMD restrictions");
        test.Prefs.Set("external","off");test.Prefs.Save();
        blocked=false;
        try{test.Launch(gpu);}catch(IOException){blocked=true;}
        Assert(blocked,"do not silently pretend RT off on stock engine");
        test.Prefs.Set("external","on");test.Prefs.Set("amd_safe","auto");test.Prefs.Set("ray_tracing","auto");test.Prefs.Save();
        test.Mode="cuda";test.Get("frame_generator").Value="dlss";test.Get("frame_generation").Value="4x";test.Save();
        string sample=Core.P(@"sample\saves\0009000000000001\config\slot~1234567890123456\v1\save");
        Core.Write(sample,"progress");
        string mine=Path.Combine(Path.GetDirectoryName(test.Game.PathName),"saves");
        Core.Write(Path.Combine(mine,"old"),"old save");
        ZipFile.CreateFromDirectory(Core.P("sample"),Core.P("save.zip"));
        Packages.Import(test,Core.P("save.zip"));
        Assert(Directory.GetFiles(mine,"save",SearchOption.AllDirectories).Length==1&&Directory.GetFiles(test.Data,"old",SearchOption.AllDirectories).Length==1,"save ZIP + backup");
        Library.SetTrainer(false);Library.SetTrainer(true);Library.SetTrainer(false);Assert(File.Exists(Core.P("bin/mods/MenyooDX12.dll.off")),"Menyoo both modes");
        for(int i=1;i<=15;i++){Library.Select(i);if(Library.Profile()!=i)throw new Exception("profile "+i);}
        Library.Select(0);Assert(Library.Profile()==0,"15 WorldSmith profiles + off");
        Core.Write(Core.P("fake.asi"),"MZ-test"); Library.Import(Core.P("fake.asi"));
        Assert(Library.List().Contains("fake.asi.off"),"plugin import");Library.Toggle("fake.asi.off");Library.Toggle("fake.asi");
        using(var z=ZipFile.Open(Core.P("bad.zip"),ZipArchiveMode.Create)){z.CreateEntry("../escape.txt");}
        try{Packages.Unpack(Core.P("bad.zip"),Core.P("bad"),200);throw new Exception("traversal");}catch(IOException){}
        Assert(!File.Exists(Core.P("escape.txt")),"traversal rejection");
        Assert(Release.Parse(Core.Text(Core.P("upstream.json"))).assets.Length>=3,"release metadata");
        string before=Core.Hash(Core.P("bin/larp.exe"));
        string local=args[0],first=Core.P("update.zip.001");
        using(var src=File.OpenRead(local)){
            var chunk=new byte[70000000];int len,index=0;
            while((len=src.Read(chunk,0,chunk.Length))>0)using(var part=File.Create(Core.P("update.zip."+(++index).ToString("000"))))part.Write(chunk,0,len);
        }
        Core.Write(Core.P("BUILD.txt"),"version=v0.6.2");
        Update.Install(first,"0.6.3");
        Assert(Core.VersionName(path)=="0.6.3"&&new Config().Mode=="cuda"&&Library.List().Contains("fake.asi.off"),"real split update + preserve paths/mods");
        Update.Rollback();Assert(Core.VersionName(path)=="0.6.2"&&Core.Hash(Core.P("bin/larp.exe"))==before,"update rollback");
        Update.Install(local);Assert(Core.VersionName(path)=="0.6.3","original ZIP");
        Library.ArchiveMod("fake.asi.off");Assert(Library.List().Length==0,"mod removal");
        Console.WriteLine("PASS "+count);
    }
}
}
