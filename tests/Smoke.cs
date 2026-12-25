using System;
using System.IO;
using System.Linq;
using Mousse;

namespace KaJn {
internal static class Smoke {
    static int count;
    static void Check(bool ok,string name) {
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
        count++;
    }
    static int Main() {
        try {
            var cfg=new Config();
            Check(cfg.Fields.Count>=200,"embedded settings");
            Check(cfg.Get("frame_generator").Items.Contains("fsr"),"FSR generator");
            Check(Config.ValidBinding("LeftShift, Mouse5")&&!Config.ValidBinding("fakekey"),"keyboard binding parser");
            var amd=new Hardware{Gpu="AMD Radeon RX 9070",Vendor=0x1002,VramMiB=16191,RamMiB=32768};
            var nv=new Hardware{Gpu="NVIDIA GeForce RTX 5070 Ti",Vendor=0x10de,VramMiB=16384,RamMiB=32768};
            Check(amd.Suggested=="PS5 Pro"&&amd.HeapMB==0,"Radeon 16 GB");
            Check(nv.Suggested=="PS5 Pro"&&nv.HeapMB==2048,"RTX 16 GB");
            cfg.Prefs.Set("amd_safe","auto");
            cfg.Prefs.Set("ray_tracing","auto");
            Check(cfg.AmdSafe(amd)&&cfg.WantsRayOff(amd)&&!cfg.AmdSafe(nv)&&!cfg.WantsRayOff(nv),"AMD automatic policy");
            cfg.Prefs.Set("amd_safe","off");
            cfg.Prefs.Set("ray_tracing","off");
            Check(!cfg.AmdSafe(amd)&&cfg.WantsRayOff(amd)&&cfg.WantsRayOff(nv),"independent RT setting");
            amd.VramMiB=12288;
            Check(amd.Suggested=="XSX","12 GB");
            amd.VramMiB=8192;
            Check(amd.Suggested=="Series S","8 GB");
            amd.RamMiB=8192;
            Check(amd.Suggested=="Ultra Low"&&cfg.SafeRate(amd)=="30","low RAM");
            Check(ShaderHeap.Select(15,"",true)=="larp.exe","fallback when the Zen 5 sidecar is absent");
            try{Core.Runner("unrecognized launcher");throw new Exception("unexpected script accepted");}
            catch(IOException){Check(true,"unknown launch script rejected");}
            Check(cfg.Get("rt_gi_ultra")!=null&&cfg.Get("launcher_heatwave")!=null&&cfg.Get("rr_rt_blend")!=null,"0.7.0 options registered");
            Check(cfg.Get("resolution").Items.Contains("3840x1600")&&cfg.Get("resolution").Items.Contains("2560x1080"),"0.7.0 ultrawide resolutions registered");
            Check(Core.CompareVersion("0.7.0","0.7.0-experimental")>0&&Core.CompareVersion("0.7.0-experimental","0.6.3")>0&&Core.CompareVersion("0.7.0-experimental","0.7.0-experimental")==0,"semver prerelease comparison");
            foreach(string key in new[]{"sharpen_mode","display_mode","hdr_brightness","pad_first_person","pad_chord","perf_overlay","streamline"})
                Check(cfg.Fields.Count(f=>f.Key==key)==1,"0.7 option "+key);
            Check(cfg.Fields.Count(f=>f.Key=="dlss_nr")==1&&cfg.Get("dlss_nr").Value=="off"&&cfg.Get("dlss_nr").Items.SequenceEqual(new[]{"off","on"})&&cfg.Fields.Count(f=>f.Tab=="神经渲染")>=9,"native 0.8.1 NR options registered");
            Check(Neural.Card(amd)==""&&Neural.Card(nv)=="50","NR GPU detection");
            Check(Neural.Modes.SequenceEqual(new[]{"off","auto","manual","diagnose"}),"zeXPro modes available");
            VBProfileTest();
            TreeLockTest();
            VersionLayoutTest();
            SandwichCatalogTest();
            SandwichGatingTest();
            ScopeZoomTest();
            LaunchRunnerTest();
            UltraLowTest();
            PrecompileTest();
            BundledModsTest();
            Console.WriteLine("PASS "+count);
            return 0;
        } catch(Exception error) { Console.Error.WriteLine(error);return 1; }
    }
    static string HexSha(byte[] b){using(var s=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(s.ComputeHash(b)).Replace("-","");}
    static void BundledModsTest(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string store=Path.Combine(root,"KaJn","mods-store");
        string state=Path.Combine(root,"Mousse","preinstalled");
        bool hadStore=Directory.Exists(store);
        string id="smoketest";
        string payload=Path.Combine(store,id,"payload");
        Directory.CreateDirectory(Path.Combine(payload,"mods"));
        Directory.CreateDirectory(Path.Combine(payload,"scripts"));
        byte[] dll=System.Text.Encoding.ASCII.GetBytes("MZ smoke plugin");
        byte[] script=System.Text.Encoding.ASCII.GetBytes("print('hi')");
        File.WriteAllBytes(Path.Combine(payload,"mods","SmokeMod.dll"),dll);
        File.WriteAllBytes(Path.Combine(payload,"scripts","smoke.luau"),script);
        File.WriteAllText(Path.Combine(store,"catalog.tsv"),"id\ttitle\tversion\tsource\tkind\tnote\n"+id+"\tSmoke Mod\t1.0\thttps://example.invalid\tnative\ttest note\n",new System.Text.UTF8Encoding(false));
        File.WriteAllText(Path.Combine(store,id,"files.tsv"),"mods/SmokeMod.dll\t"+HexSha(dll)+"\t"+dll.Length+"\nscripts/smoke.luau\t"+HexSha(script)+"\t"+script.Length+"\n",new System.Text.UTF8Encoding(false));
        try{
            var list=Library.Bundled();
            Check(list.Length==1&&list[0].Id==id&&list[0].Files==2&&list[0].Title=="Smoke Mod","bundled catalog parsed");
            Check(!Library.BundledOn(id),"bundled mods default off");
            Library.SetBundled(id,true);
            Check(Library.BundledOn(id)&&File.Exists(Path.Combine(root,"mods","SmokeMod.dll"))&&File.Exists(Path.Combine(root,"scripts","smoke.luau")),"bundled enable deploys files");
            Check(!Library.List().Select(x=>x.ToLowerInvariant()).Contains("smokemod.dll"),"bundled enabled hidden from imported list");
            Library.SetBundled(id,false);
            Check(!Library.BundledOn(id)&&!File.Exists(Path.Combine(root,"mods","SmokeMod.dll"))&&!Directory.Exists(Path.Combine(root,"scripts")),"bundled disable removes files and empty dirs");
            Directory.CreateDirectory(Path.Combine(root,"mods"));
            File.WriteAllText(Path.Combine(root,"mods","SmokeMod.dll"),"user file");
            bool blocked=false;try{Library.SetBundled(id,true);}catch(IOException){blocked=true;}
            Check(blocked&&!Library.BundledOn(id)&&File.ReadAllText(Path.Combine(root,"mods","SmokeMod.dll"))=="user file","bundled enable refuses conflicting file");
            File.Delete(Path.Combine(root,"mods","SmokeMod.dll"));
            Library.SetBundled(id,true);
            File.AppendAllText(Path.Combine(root,"mods","SmokeMod.dll"),"edited");
            bool kept=false;try{Library.SetBundled(id,false);}catch(IOException){kept=true;}
            Check(kept&&!Library.BundledOn(id)&&File.Exists(Path.Combine(root,"mods","SmokeMod.dll")),"bundled disable keeps modified file and reports");
            File.Delete(Path.Combine(root,"mods","SmokeMod.dll"));
            if(Directory.Exists(Path.Combine(root,"scripts"))&&Directory.GetFileSystemEntries(Path.Combine(root,"scripts")).Length==0)Directory.Delete(Path.Combine(root,"scripts"));
        }finally{
            try{Directory.Delete(store,true);}catch{}
            try{if(Directory.Exists(state)&&Directory.GetFileSystemEntries(state).Length==0)Directory.Delete(state);}catch{}
            try{if(Directory.Exists(Path.Combine(root,"Mousse"))&&Directory.GetFileSystemEntries(Path.Combine(root,"Mousse")).Length==0)Directory.Delete(Path.Combine(root,"Mousse"));}catch{}
        }
    }
    static string RepoPath(params string[] parts){
        string path=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Smoke).Assembly.Location),".."));
        foreach(string part in parts)path=Path.Combine(path,part);
        return path;
    }
    sealed class SandwichFixture : IDisposable {
        public readonly string Root;
        readonly string oldRoot;
        public SandwichFixture(string name,bool localized=true,bool capability=true,string extra=null){
            oldRoot=Core.Root;
            Root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"kajn-sandwich-"+name+"-"+Guid.NewGuid().ToString("N")));
            Core.Root=Root;
            Directory.CreateDirectory(Path.Combine(Root,"bin","presets","launcher"));
            Directory.CreateDirectory(Path.Combine(Root,"KaJn","language"));
            Directory.CreateDirectory(Path.Combine(Root,"data","7952987A"));
            Directory.CreateDirectory(Path.Combine(Root,"logs"));
            File.WriteAllText(Path.Combine(Root,"bin","BUILD.txt"),"version=0.7.0-hotfix1\r\n");
            File.WriteAllText(Path.Combine(Root,"bin","larp.exe"),"larp");
            File.WriteAllText(Path.Combine(Root,"bin","larp-cn.exe"),"larp-cn");
            File.WriteAllText(Path.Combine(Root,"bin","larp-znver5.exe"),"larp-znver5");
            File.WriteAllText(Path.Combine(Root,"bin","larp-znver5-cn.exe"),"larp-znver5-cn");
            File.WriteAllText(Path.Combine(Root,"bin","launch.ps1"),File.ReadAllText(RepoPath("tests","fixtures","launch-skeleton.ps1")));
            File.WriteAllText(Path.Combine(Root,"bin","presets","launcher","Low-End (6 GB).ini"),"");
            File.WriteAllText(Path.Combine(Root,"GTA6.exe"),"");
            File.WriteAllText(Path.Combine(Root,"game-dir.txt"),Root);
            WriteEngine(localized,capability,extra);
        }
        public void WriteEngine(bool localized,bool capability,string extra=null){
            string text=File.ReadAllText(RepoPath("tests","fixtures","engine.ini.template"));
            text=text.Replace("@VERSION@","0.7.0-hotfix1")
                .Replace("@LARP@",Core.Hash(Core.P("bin/larp.exe")))
                .Replace("@LARP_CN@",Core.Hash(Core.P("bin/larp-cn.exe")))
                .Replace("@LARP_ZNVER5@",Core.Hash(Core.P("bin/larp-znver5.exe")))
                .Replace("@LARP_ZNVER5_CN@",Core.Hash(Core.P("bin/larp-znver5-cn.exe")));
            var lines=text.Replace("\r\n","\n").Split('\n').Where(line=>{
                if(!capability&&line.StartsWith("kajn_sandwich_qol",StringComparison.Ordinal))return false;
                if(!localized&&(line.StartsWith("larp-cn ",StringComparison.Ordinal)||line.StartsWith("larp-znver5-cn ",StringComparison.Ordinal)))return false;
                return true;
            }).ToList();
            if(!String.IsNullOrEmpty(extra))lines.AddRange(extra.Replace("\r\n","\n").Split('\n'));
            Core.Write(Core.P(@"KaJn\language\engine.ini"),String.Join("\r\n",lines.ToArray())+"\r\n");
        }
        public void Options(string text){Core.Write(Core.P("options.ini"),text);}
        public void Controls(string text){Core.Write(Core.P("controls.ini"),text);}
        public void Settings(string text){Core.Write(Core.P(@"data\7952987A\settings.ini"),text);}
        public void Paths(string text){Core.Write(Core.P(@"KaJn\paths.ini"),text);}
        public void Lmb(string text){Core.Write(Core.P("lmb.toml"),text);}
        public void Dispose(){
            Core.Root=oldRoot;
            try{Directory.Delete(Root,true);}catch{}
        }
    }
    static void SandwichCatalogTest(){
        using(var f=new SandwichFixture("catalog")){
            var c=new Config();
            string[] fov={"default","80","85","90","95","100","105","110","115","120"};
            foreach(string key in new[]{"fov_third_on_foot","fov_third_vehicle","fov_first_on_foot","fov_first_vehicle"}){
                var field=c.Get(key);
                Check(c.Fields.Count(x=>x.Key==key)==1&&field.Tab=="显示与画面"&&field.Section=="picture"&&field.Value=="default"&&field.Items.SequenceEqual(fov),"FOV catalog row "+key);
            }
            string[] density={"default","0%","10%","25%","40%","50%","65%","75%","85%","100%","125%","150%"};
            foreach(string key in new[]{"crowd_density","traffic_density"}){
                var field=c.Get(key);
                Check(c.Fields.Count(x=>x.Key==key)==1&&field.Tab=="显示与画面"&&field.Section=="picture"&&field.Value=="default"&&field.Items.SequenceEqual(density),"density catalog row "+key);
            }
            Check(c.Fields.Count(x=>x.Key=="scroll_scope_zoom")==1&&c.Get("scroll_scope_zoom").Tab=="键鼠与手柄"&&c.Get("scroll_scope_zoom").Value=="on"&&c.Get("scroll_scope_zoom").Items.SequenceEqual(new[]{"on","off"}),"scroll_scope_zoom option");
            Check(c.Fields.Count(x=>x.Key=="mouse_smooth")==1&&c.Get("mouse_smooth").Tab=="键鼠与手柄"&&c.Get("mouse_smooth").Value=="auto"&&c.Get("mouse_smooth").Items.SequenceEqual(new[]{"auto","off","realcam"}),"mouse_smooth option");
            Check(c.Fields.Count(x=>x.Key=="rr_raw")==1&&c.Get("rr_raw").Tab=="光影与反射"&&c.Get("rr_raw").Value=="off"&&c.Get("rr_raw").Items.SequenceEqual(new[]{"off","on"}),"rr_raw option (native 0.8.1)");
            Check(c.Fields.Count(x=>x.Key=="dsp_reverb")==1&&c.Get("dsp_reverb").Tab=="性能与诊断"&&c.Get("dsp_reverb").Value=="on"&&c.Get("dsp_reverb").Items.SequenceEqual(new[]{"on","dry","off"}),"dsp_reverb option");
            Check(c.Fields.Count(x=>x.Key=="wc_no_back")==1&&c.Get("wc_no_back").Tab=="性能与诊断"&&c.Get("wc_no_back").Value=="off"&&c.Get("wc_no_back").Items.SequenceEqual(new[]{"off","on"}),"wc_no_back option");
            Check(c.Fields.All(x=>x.Key!="neural_rendering_scale")&&Core.ReadResource("options").IndexOf("neural_rendering_scale",StringComparison.Ordinal)<0&&Core.ReadResource("catalog").IndexOf("neural_rendering_scale",StringComparison.Ordinal)<0,"no fake neural_rendering_scale");
            Check(c.Get("resolution").Items.Contains("3840x1600")&&c.Fields.Count(x=>x.Key=="dlss_nr")==1,"existing catalog rows keep their place; native NR rows restored");
        }
    }
    static void SandwichGatingTest(){
        Check(Config.Capability("fov_third_on_foot")=="kajn_fov"&&Config.Capability("crowd_density")=="kajn_density"&&Config.Capability("scroll_scope_zoom")=="kajn_scroll_scope_zoom"&&Config.Capability("mouse_smooth")=="kajn_mouse_smooth"&&Config.Capability("rr_raw")==null&&Config.Capability("dsp_reverb")=="kajn_dsp_reverb"&&Config.Capability("wc_no_back")=="kajn_wc_no_back"&&Config.Capability("resolution")==null,"capability mapping");
        string[] managed={"fov_third_on_foot","fov_third_vehicle","fov_first_on_foot","fov_first_vehicle","crowd_density","traffic_density","scroll_scope_zoom","mouse_smooth","dsp_reverb","wc_no_back"};
        using(var f=new SandwichFixture("gate")){
            var c=new Config();
            Check(c.UseChinese&&c.Feature("kajn_sandwich_qol")&&c.Sandwich("kajn_sandwich_qol"),"root capability detected");
            Check(new[]{"kajn_fov","kajn_density","kajn_scroll_scope_zoom","kajn_mouse_smooth","kajn_rr_raw","kajn_dsp_reverb","kajn_wc_no_back","kajn_nr_live"}.All(c.Sandwich),"granular capabilities inherit root");
            Check(managed.All(c.Available)&&c.Available("resolution")&&c.Available("rr_raw")&&c.Fields.Count(x=>x.Key=="dlss_nr")==1,"new options enabled; rr_raw native; native NR rows present");
        }
        using(var f=new SandwichFixture("granular-override",true,true,"kajn_rr_raw = 0\nkajn_fov = 0\nkajn_dsp_reverb = 1\n")){
            var c=new Config();
            Check(c.UseChinese&&c.Sandwich("kajn_mouse_smooth")&&!c.Sandwich("kajn_rr_raw")&&!c.Sandwich("kajn_fov")&&c.Sandwich("kajn_dsp_reverb"),"granular switches override root");
            Check(!c.Available("fov_third_on_foot")&&c.Available("rr_raw")&&c.Available("dsp_reverb")&&c.Available("crowd_density"),"granular availability");
        }
        using(var f=new SandwichFixture("granular-only",true,false,"kajn_mouse_smooth = 1\n")){
            var c=new Config();
            Check(c.UseChinese&&!c.Feature("kajn_sandwich_qol")&&!c.Sandwich("kajn_sandwich_qol")&&c.Sandwich("kajn_mouse_smooth")&&!c.Sandwich("kajn_rr_raw"),"granular key without root");
            Check(c.Available("mouse_smooth")&&c.Available("rr_raw"),"granular-only availability");
        }
        using(var f=new SandwichFixture("old-cn",true,false)){
            var c=new Config();
            Check(c.UseChinese&&!c.Feature("kajn_sandwich_qol")&&!c.Sandwich("kajn_fov")&&managed.All(key=>!c.Available(key)),"old Chinese engine hides new options");
        }
        using(var f=new SandwichFixture("official",false,false)){
            var c=new Config();
            Check(!c.UseChinese&&!c.Feature("kajn_sandwich_qol")&&!c.Sandwich("kajn_nr_live")&&managed.All(key=>!c.Available(key)),"official fallback hides new options");
        }
        using(var f=new SandwichFixture("external-off")){
            f.Paths("external = off\r\n");
            var c=new Config();
            Check(!c.UseChinese&&!c.Feature("kajn_sandwich_qol")&&!c.Sandwich("kajn_scroll_scope_zoom")&&managed.All(key=>!c.Available(key)),"external package off disables new options");
        }
    }
    static void ScopeZoomTest(){
        using(var f=new SandwichFixture("scope")){
            f.Options("scroll_scope_zoom = on\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\nscroll_scope_zoom = 0\r\n");
            var c=new Config();
            Check(c.Get("scroll_scope_zoom").Value=="off"&&c.Get("scroll_scope_zoom").Original=="on"&&c.Changed,"F10 controls.ini scroll_scope_zoom read back");
            c.Get("scroll_scope_zoom").Value="on";
            c.Save();
            Check(new Ini(Core.P("controls.ini")).Read("scroll_scope_zoom")=="1"&&new Ini(Core.P("options.ini")).Read("scroll_scope_zoom")=="on"&&Config.LocalScopeZoom()=="on","scroll_scope_zoom saved to options and controls.ini");
            f.Lmb("[meta]\r\ngame_dir = \"C:/games\"\r\n\r\n[controls]\r\nscroll_scope_zoom = false\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\n");
            c=new Config();
            Check(c.Get("scroll_scope_zoom").Value=="off","lmb.toml scroll_scope_zoom read back");
            c.Get("scroll_scope_zoom").Value="on";
            c.Save();
            string lmb=File.ReadAllText(Core.P("lmb.toml"));
            Check(lmb.Contains("scroll_scope_zoom = true")&&lmb.Contains("[meta]")&&lmb.Contains("game_dir"),"lmb.toml synced and preserves other sections");
            f.Lmb("[meta]\r\ngame_dir = \"C:/games\"\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\nscroll_scope_zoom = 1\r\n");
            c=new Config();
            c.Get("scroll_scope_zoom").Value="off";
            c.Save();
            lmb=File.ReadAllText(Core.P("lmb.toml"));
            Check(lmb.Contains("[controls]")&&lmb.Contains("scroll_scope_zoom = false")&&lmb.Contains("[meta]"),"lmb.toml controls section appended");
            Check(new Ini(Core.P("controls.ini")).Read("scroll_scope_zoom")=="0","controls.ini synced off");
        }
        using(var f=new SandwichFixture("scope-official",false,false)){
            f.Options("scroll_scope_zoom = off\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\nscroll_scope_zoom = 1\r\n");
            var c=new Config();
            Check(c.Get("scroll_scope_zoom").Value=="off","official engine ignores controls.ini scroll_scope_zoom");
            c.Get("scroll_scope_zoom").Value="on";
            c.Save();
            Check(new Ini(Core.P("controls.ini")).Read("scroll_scope_zoom")=="1"&&new Ini(Core.P("options.ini")).Read("scroll_scope_zoom")=="on"&&!File.Exists(Core.P("lmb.toml")),"official fallback keeps controls.ini/lmb.toml untouched");
        }
    }
    static void LaunchRunnerTest(){
        using(var f=new SandwichFixture("runner")){
            f.Options("mouse_smooth = realcam\r\nrr_raw = off\r\ndsp_reverb = dry\r\nwc_no_back = on\r\nscroll_scope_zoom = off\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\nscroll_scope_zoom = 0\r\n");
            f.Paths("zexpro_nr = auto\r\n");
            var hw=new Hardware{Gpu="NVIDIA GeForce RTX 5070 Ti",Vendor=0x10de,VramMiB=16384,RamMiB=32768};
            var info=new Config().Launch(hw);
            var v=info.EnvironmentVariables;
            Check(v["KAJN_MOUSE_SMOOTH"]=="realcam"&&v["KAJN_RR_RAW"]=="off"&&v["KAJN_DSP"]=="dry"&&v["KAJN_WC_NO_BACK"]=="on"&&v["KAJN_SCOPE_ZOOM"]=="off","QoL switches passed via KAJN env");
            Check(v["KAJN_NR"]=="auto"&&v["KAJN_NR_CARD"]=="50"&&v["KAJN_NR_ONLINE"]=="0","zeXPro mode passed via KAJN env");
            string runner=File.ReadAllText(Core.P(@"bin\KaJn-run.ps1"));
            Check(runner.Contains("LARP_MOUSE_SMOOTH = $env:KAJN_MOUSE_SMOOTH"),"runner maps LARP_MOUSE_SMOOTH");
            Check(runner.Contains("LARP_RR_RAW = if ($env:KAJN_RR_RAW -eq 'on') { '1' } else { '0' }"),"runner maps LARP_RR_RAW");
            Check(runner.Contains("LARP_DSP_CONVOLVE = switch ($env:KAJN_DSP) { 'dry' { 'dry' } 'off' { '0' } default { '1' } }"),"runner maps LARP_DSP_CONVOLVE");
            Check(runner.Contains("LARP_WC_NO_BACK = if ($env:KAJN_WC_NO_BACK -eq 'on') { '1' } else { '0' }"),"runner maps LARP_WC_NO_BACK");
            Check(runner.Contains("ReShade64.bin")&&runner.Contains("zeXPro 1.0.8 / DX12 proxy staged")&&runner.Contains("ReShade offline version check disabled for this session"),"runner stages zeXPro offline proxy");
            Check(runner.Contains("LARP_DLSS_NR = '0'")&&!runner.Contains("LARP_DLSS_NR_BUILD = $env:KAJN_NR_BUILD"),"runner keeps native NGX NR disabled");
            Check(runner.Contains("LARP_MENU_FG_PAUSE = '0'")&&runner.Contains("LARP_VIGNETTE")&&runner.Contains("LARP_SKIP_BINK")&&runner.Contains("KAJN_LOCALIZED")&&runner.Contains("$env:KAJN_SHARPEN_MODE"),"runner keeps existing KaJn behavior");
            Check(runner.Contains("KaJn QoL: mouse_smooth="),"runner logs QoL switches");
            Check(new Ini(Core.P("controls.ini")).Read("scroll_scope_zoom")=="0","Launch keeps controls.ini in sync");
        }
        using(var f=new SandwichFixture("runner-old-cn",true,false)){
            f.Options("mouse_smooth = realcam\r\nrr_raw = off\r\ndsp_reverb = dry\r\nwc_no_back = on\r\nscroll_scope_zoom = off\r\n");
            f.Controls("profile = custom\r\ninherit_bindings = 1\r\nscroll_scope_zoom = 1\r\n");
            var hw=new Hardware{Gpu="NVIDIA GeForce RTX 5070 Ti",Vendor=0x10de,VramMiB=16384,RamMiB=32768};
            var info=new Config().Launch(hw);
            var v=info.EnvironmentVariables;
            Check(v["KAJN_MOUSE_SMOOTH"]==""&&v["KAJN_RR_RAW"]==""&&v["KAJN_DSP"]==""&&v["KAJN_WC_NO_BACK"]==""&&v["KAJN_SCOPE_ZOOM"]=="","old Chinese engine receives no QoL env");
            Check(new Ini(Core.P("controls.ini")).Read("scroll_scope_zoom")=="1","old Chinese engine controls.ini untouched");
            string runner=File.ReadAllText(Core.P(@"bin\KaJn-run.ps1"));
            Check(runner.Contains("LARP_MOUSE_SMOOTH")&&runner.Contains("LARP_RR_RAW")&&runner.Contains("LARP_DSP_CONVOLVE")&&runner.Contains("LARP_WC_NO_BACK"),"runner keeps guarded mappings for future engines");
        }
    }
    static void UltraLowTest(){
        using(var f=new SandwichFixture("ultra")){
            var hw=new Hardware{Gpu="NVIDIA GeForce RTX 5070 Ti",Vendor=0x10de,VramMiB=16384,RamMiB=32768};
            var c=new Config();
            c.ApplyGraphics(hw,"Ultra Low",true);
            Check(c.Get("dsp_reverb").Value=="dry"&&c.Get("crowd_density").Value=="50%"&&c.Get("traffic_density").Value=="50%","Ultra Low recommends dry DSP and half density");
            var o=new Ini(Core.P("options.ini"));var g=new Ini(Core.P(@"data\7952987A\settings.ini"));
            Check(o.Read("dsp_reverb")=="dry"&&g.Read("crowd_density")=="50%"&&g.Read("traffic_density")=="50%","Ultra Low writes options.ini and settings.ini");
            Check(g.Read("fov_third_on_foot")=="default","Ultra Low leaves FOV at default");
        }
        using(var f=new SandwichFixture("ultra-official",false,false)){
            var hw=new Hardware{Gpu="NVIDIA GeForce RTX 5070 Ti",Vendor=0x10de,VramMiB=16384,RamMiB=32768};
            var c=new Config();
            c.ApplyGraphics(hw,"Ultra Low",true);
            Check(c.Get("dsp_reverb").Value=="on"&&c.Get("crowd_density").Value=="default"&&c.Get("traffic_density").Value=="default","official fallback leaves new Ultra Low items alone");
            var g=new Ini(Core.P(@"data\7952987A\settings.ini"));
            Check(!g.Has("crowd_density")&&!g.Has("traffic_density")&&!g.Has("fov_third_on_foot"),"official fallback does not write new settings keys");
        }
    }
    static void PrecompileTest(){
        string old=Core.Root,root=Path.Combine(Path.GetTempPath(),"kajn-precompile-"+Guid.NewGuid().ToString("N"));
        try{
            Core.Root=root;
            Check(!Precompile.ValidCache(root),"precompile rejects cache without catalog");
            Directory.CreateDirectory(Path.Combine(root,"pipelines"));
            File.WriteAllText(Path.Combine(root,"pipelines","created-pipelines.bin"),"x");
            Check(!Precompile.ValidCache(root),"precompile rejects cache without shaders");
            Directory.CreateDirectory(Path.Combine(root,"shaders"));
            Check(Precompile.ValidCache(root)&&!Precompile.ValidCache(Path.Combine(root,"missing")),"precompile validates cache layout");
            Check(Precompile.BuildArgs(@"G:\cache dir\")==@"precompile --cache-dir ""G:\cache dir""","precompile command line");
            string listed="precompile: 120 recipes listed, 120 chosen, 20 already compiled, 100 to compile, 2 without shaders\n";
            string progress="precompile: 50/100 compiled, 40 made, 0 faulty, 12.5/s\n";
            string final="precompile: compiled=100 made=90 skipped_warm=20 faulty_skipped=0 wall_s=8.00 rate_per_s=12.5\n";
            var p=Precompile.ParseProgress(listed+progress);
            Check(p.Total==100&&p.Done==50&&p.Percent==50&&Math.Abs(p.Rate-12.5)<0.001&&p.Phase=="编译管线","precompile progress parsed");
            p=Precompile.ParseProgress(listed+progress+final);
            Check(p.HasFinal&&p.Compiled==100&&p.SkippedWarm==20&&p.Done==120&&p.Total==120&&p.Percent==100&&Math.Abs(p.WallSeconds-8.0)<0.001,"precompile summary parsed");
            p=Precompile.ParseProgress("");
            Check(p.Percent==0&&p.Phase==""&&p.Done==0,"empty precompile log parsed");
            p=Precompile.ParseProgress("precompile: 10 recipes listed, 10 chosen, 10 already compiled, 0 to compile, 0 without shaders\nprecompile: compiled=0 made=0 skipped_warm=10 faulty_skipped=0 wall_s=0.10 rate_per_s=0.0\n");
            Check(p.HasFinal&&p.Percent==100&&p.Compiled==0&&p.SkippedWarm==10,"precompile nothing-to-do parsed");
        }finally{
            Core.Root=old;
            try{Directory.Delete(root,true);}catch{}
        }
        using(var f=new SandwichFixture("precompile")){
            string cache=Path.Combine(f.Root,"cache-custom");
            Directory.CreateDirectory(Path.Combine(cache,"pipelines"));
            File.WriteAllText(Path.Combine(cache,"pipelines","created-pipelines.bin"),"x");
            Directory.CreateDirectory(Path.Combine(cache,"shaders"));
            f.Paths("cache = "+cache+"\r\n");
            var c=new Config();
            Check(Precompile.FindCache(c)==cache&&Precompile.Engine(c)==Core.P(@"bin\larp-cn.exe"),"precompile uses configured cache and localized engine");
            Check(Precompile.MatchesGame(c,cache),"precompile cache matches default pipeline layout");
            Check(Precompile.BuildArgs(cache)==@"precompile --cache-dir """+cache+@"""","precompile args keep spaced paths quoted");
            var job=new PrecompileJob(c,Path.Combine(f.Root,"bin","missing-engine.exe"),cache);
            Check(job.LogPath==Precompile.LogPath(c)&&job.LogPath.EndsWith("precompile.log",StringComparison.OrdinalIgnoreCase),"precompile log path");
            job.Start();
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(!job.Finished&&watch.ElapsedMilliseconds<8000)System.Threading.Thread.Sleep(50);
            Check(job.Finished&&!job.Success&&!job.Cancelled&&job.ExitCode==-1&&job.Error.Length>0,"precompile job reports launch failure");
            Check(File.Exists(job.LogPath)&&File.ReadAllText(job.LogPath).Contains("KaJn: precompile failed"),"precompile job writes log");
            job.Dispose();
            f.Paths("cache = "+cache+"\r\npipeline = "+cache+"\r\n");
            c=new Config();
            Check(!Precompile.MatchesGame(c,cache),"precompile warns when custom pipeline cache differs");
            f.Paths("cache = "+cache+"\r\npipeline = "+Path.Combine(cache,"pipelines")+"\r\n");
            c=new Config();
            Check(Precompile.MatchesGame(c,cache),"precompile accepts matching custom pipelines dir");
        }
        using(var f=new SandwichFixture("precompile-official",false,false)){
            var c=new Config();
            Check(Precompile.Engine(c)==Core.P(@"bin\larp.exe"),"precompile falls back to official engine");
        }
    }
    static void VersionLayoutTest(){
        string root=Path.Combine(Path.GetTempPath(),"kajn-ver-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(Path.Combine(root,"bin"));
            File.WriteAllText(Path.Combine(root,"bin","BUILD.txt"),"version=0.7.0-hotfix1\r\n");
            Check(Core.VersionName(root)=="0.7.0-hotfix1","bin/BUILD.txt hotfix version parsed");
        }finally{try{Directory.Delete(root,true);}catch{}}
    }
    static void VBProfileTest(){
        string old=Core.Root,root=Path.Combine(Path.GetTempPath(),"kajn-vb-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(root);
            Core.Root=root;
            string bind=Core.P("bindings.ini"),ctl=Core.P("controls.ini"),opt=Core.P("options.ini");
            File.WriteAllText(bind,"Y = K\r\n");
            File.WriteAllText(ctl,"profile = vodka\r\ninherit_bindings = 0\r\nvehicle_throttle = Mouse1\r\n");
            File.WriteAllText(opt,"prompts = xbox\r\nresolution = 2560x1440\r\n");
            var before=new[]{bind,ctl,opt}.Select(Core.Hash).ToArray();
            Config.Profile("VB");
            var backup=Directory.GetDirectories(Core.P(@"KaJn\backups"),"input-*").Single();
            Check(new[]{bind,ctl,opt}.Select(f=>Core.Hash(Path.Combine(backup,Path.GetFileName(f)))).SequenceEqual(before),"VB backs up bindings, F10 and prompts");
            var c=new Config();
            Check(Config.InputOrigin()=="VB"&&c.Driving&&c.Get("INPUT_VEH_ACCELERATE").Value=="W"&&c.Get("INPUT_VEH_BRAKE").Value=="S","VB replaces stale F10 pedals");
            Check(c.Get("Y").Value=="F"&&c.Get("X").Value=="Space"&&c.Get("A").Value=="Shift"&&c.Get("B").Value=="R","VB face buttons");
            Check(c.Get("focus").Value=="CapsLock, Mouse4"&&c.Get("RB").Value=="Q, Mouse5"&&c.Get("right_stick_mouse").Value=="X","VB side buttons");
            Check(c.Get("Sensitivity").Value=="0.135"&&c.Get("vehicle_auto_center").Value=="on"&&c.Get("prompts").Value=="auto"&&c.Opt.Read("resolution")=="2560x1440","VB camera and prompts preserve graphics");
            Check(c.Get("flight_pitch_down").Value=="Shift"&&c.Get("flight_pitch_up").Value=="Ctrl"&&c.Get("flight_yaw_left").Value=="Q"&&c.Get("flight_yaw_right").Value=="E"&&c.Get("flight_gear").Value=="G","VB aircraft");
            File.AppendAllText(ctl,"vehicle_throttle = Up\r\n");
            c=new Config();
            Check(c.Get("INPUT_VEH_ACCELERATE").Value=="Up","VB reads F10 changes");
            c.Get("INPUT_VEH_ACCELERATE").Value="T";c.Save();
            c=new Config();
            Check(c.Get("INPUT_VEH_ACCELERATE").Value=="T"&&c.Keys.Read("INPUT_VEH_CAR_ACCELERATE")=="T"&&new Ini(ctl).Read("vehicle_throttle")=="T","VB edits survive reload");
        }finally{
            Core.Root=old;
            if(Path.GetDirectoryName(root)==Path.GetTempPath().TrimEnd('\\')&&Directory.Exists(root))Directory.Delete(root,true);
        }
    }
    static void TreeLockTest(){
        string old=Core.Root,root=Path.Combine(Path.GetTempPath(),"kajn-tree-"+Guid.NewGuid().ToString("N"));
        try{
            Core.Root=root;
            string data=Path.Combine(root,"data","7952987A"),kaJn=Path.Combine(root,"KaJn");
            Directory.CreateDirectory(data);Directory.CreateDirectory(kaJn);
            string settings=Path.Combine(data,"settings.ini"),prefs=Path.Combine(kaJn,"paths.ini");
            File.WriteAllText(settings,"[untested]\r\nrt_lod_light_shadows = on\r\nvolumetrics_raymarch_resolution_unclamped = on\r\nrt_local_shadows = high\r\ntree_tessellation_enabled = on\r\n");
            File.WriteAllText(prefs,"trees = off\r\n");
            var c=new Config();
            Check(c.Get("rt_lod_light_shadows").Value=="on"&&c.Get("rt_local_shadows").Value=="high"&&c.Get("tree_tessellation_enabled").Value=="on","tree protection loads configured values while off");
            c.SetTrees(true);
            Check(c.Trees&&c.Get("rt_lod_light_shadows").Value=="default"&&c.Get("volumetrics_raymarch_resolution_unclamped").Value=="default"&&c.Get("rt_local_shadows").Value=="default"&&c.Get("tree_tessellation_enabled").Value=="off","tree protection displays defaults and disables tessellation");
            var g=new Ini(settings);
            Check(g.Read("rt_lod_light_shadows")=="default"&&g.Read("volumetrics_raymarch_resolution_unclamped")=="default"&&g.Read("rt_local_shadows")=="default"&&g.Read("tree_tessellation_enabled")=="off","tree protection writes the forced values");
            var p=new Ini(prefs);
            Check(p.Read("trees")=="on"&&p.Read("trees_saved_rt_local_shadows")=="high"&&p.Read("trees_saved_tree_tessellation_enabled")=="on","tree protection stores the previous values");
            c.Get("rt_local_shadows").Value="low";c.Get("tree_tessellation_enabled").Value="on";c.Save();
            g=new Ini(settings);
            Check(g.Read("rt_local_shadows")=="default"&&g.Read("tree_tessellation_enabled")=="off","tree protection rejects later edits");
            g.Set("rt_lod_light_shadows","off","untested");g.Set("volumetrics_raymarch_resolution_unclamped","on","untested");g.Set("rt_local_shadows","ultra","untested");g.Set("tree_tessellation_enabled","on","untested");g.Save();
            var reloaded=new Config();
            Check(reloaded.Get("rt_lod_light_shadows").Value=="default"&&reloaded.Get("volumetrics_raymarch_resolution_unclamped").Value=="default"&&reloaded.Get("rt_local_shadows").Value=="default"&&reloaded.Get("tree_tessellation_enabled").Value=="off","tree protection re-locks external edits");
            reloaded.Save();
            g=new Ini(settings);
            Check(g.Read("rt_lod_light_shadows")=="default"&&g.Read("volumetrics_raymarch_resolution_unclamped")=="default"&&g.Read("rt_local_shadows")=="default"&&g.Read("tree_tessellation_enabled")=="off","re-locked values are written back");
            reloaded.SetTrees(false);
            Check(!reloaded.Trees&&reloaded.Get("rt_lod_light_shadows").Value=="on"&&reloaded.Get("volumetrics_raymarch_resolution_unclamped").Value=="on"&&reloaded.Get("rt_local_shadows").Value=="high"&&reloaded.Get("tree_tessellation_enabled").Value=="on","tree protection restores the previous values");
            g=new Ini(settings);
            Check(g.Read("rt_lod_light_shadows")=="on"&&g.Read("volumetrics_raymarch_resolution_unclamped")=="on"&&g.Read("rt_local_shadows")=="high"&&g.Read("tree_tessellation_enabled")=="on","restored values are written to the game settings");
            p=new Ini(prefs);
            Check(p.Read("trees")=="off"&&!p.Has("trees_saved_rt_local_shadows"),"tree protection clears the saved values");
        }finally{
            Core.Root=old;
            try{Directory.Delete(root,true);}catch{}
        }
    }
}
}
