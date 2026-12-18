using System;
using System.IO;
using System.Linq;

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
            foreach(string key in new[]{"dlss_nr","dlss_nr_build","dlss_nr_intensity","dlss_nr_structure","dlss_nr_tone","dlss_nr_skin","dlss_nr_model","dlss_nr_network","dlss_nr_automask","sharpen_mode","display_mode","hdr_brightness","pad_first_person","pad_chord","perf_overlay","streamline"})
                Check(cfg.Fields.Count(f=>f.Key==key)==1,"0.7 option "+key);
            Check(cfg.Fields.Count(f=>f.Tab=="神经渲染")==9,"NR page");
            Check(Neural.Card(amd)==""&&Neural.Card(nv)=="50","NR GPU detection");
            cfg.Opt.Set("dlss_nr_build","auto");
            Check(Neural.ResolveBuild(cfg,"50")=="standard"&&new[]{"20","30","40"}.All(g=>Neural.ResolveBuild(cfg,g)=="fp16"),"NR auto selection");
            cfg.Opt.Set("dlss_nr_build","fp16");
            Check(Neural.ResolveBuild(cfg,"50")=="fp16","manual precision");
            TreeLockTest();
            VersionLayoutTest();
            Console.WriteLine("PASS "+count);
            return 0;
        } catch(Exception error) { Console.Error.WriteLine(error);return 1; }
    }
    static void VersionLayoutTest(){
        string root=Path.Combine(Path.GetTempPath(),"kajn-ver-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(Path.Combine(root,"bin"));
            File.WriteAllText(Path.Combine(root,"bin","BUILD.txt"),"version=0.7.0-experimental\r\n");
            Check(Core.VersionName(root)=="0.7.0-experimental","bin/BUILD.txt prerelease version parsed");
        }finally{try{Directory.Delete(root,true);}catch{}}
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
