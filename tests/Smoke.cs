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
            Console.WriteLine("PASS "+count);
            return 0;
        } catch(Exception error) { Console.Error.WriteLine(error);return 1; }
    }
}
}
