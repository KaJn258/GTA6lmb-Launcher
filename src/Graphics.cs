using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KaJn {
internal sealed class Hardware {
    public string Gpu="";
    public long RamMiB,VramMiB;
    public uint Vendor;
    public bool Nvidia { get { return Vendor==0x10de || Gpu.IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)>=0; } }
    public bool Amd { get { return Vendor==0x1002 || (Vendor==0 && Regex.IsMatch(Gpu,@"\b(AMD|Radeon)\b",RegexOptions.IgnoreCase)); } }
    public bool Rtx { get { return Nvidia && Regex.IsMatch(Gpu,@"\bRTX",RegexOptions.IgnoreCase); } }
    // DXGI and the registry can report a little less than the nominal capacity.
    public long GB { get { return VramMiB<=0?0:Math.Max(1,(VramMiB+512)/1024); } }
    public bool Low { get { return RamMiB>0 && RamMiB<16384; } }
    public string Suggested { get { return Low?"Ultra Low":GB>=16?"PS5 Pro":GB>=12?"XSX":GB>0?"Series S":""; } }
    public int HeapMB { get { return !Nvidia||GB==0?0:GB<=8?1024:2048; } }
    public string Summary {
        get { return (Gpu==""?"未识别显卡":Gpu)+"   ·   "+(GB==0?"显存未知":GB+" GB 显存")+"   ·   "+
            (RamMiB==0?"内存未知":(RamMiB/1024.0).ToString("0.#")+" GB 内存"); }
    }
    [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Desc {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,Subsys,Revision;
        public UIntPtr Dedicated,Reserved,Shared;
        public long Luid;
        public uint Flags;
    }
    [DllImport("dxgi.dll",ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enumerate(IntPtr factory,uint i,out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr adapter,out Desc d);
    static Delegate Method(IntPtr ptr,int slot,Type type) {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(ptr),slot*IntPtr.Size),type);
    }
    internal void Consider(string name,uint vendor,long bytes,uint flags){
        if((flags&3)!=0||String.IsNullOrWhiteSpace(name)||Regex.IsMatch(name,"Basic|Virtual|Remote|Indirect Display",RegexOptions.IgnoreCase))return;
        long size=bytes/1048576;
        if(size<=0||size>1024*1024||size<=VramMiB)return;
        VramMiB=size;Gpu=name.Trim();Vendor=vendor;
    }
    void DetectAdapters(){
        Guid id=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        IntPtr factory;
        if(CreateDXGIFactory1(ref id,out factory)<0||factory==IntPtr.Zero)return;
        try{
            // IDXGIFactory1::EnumAdapters1, IDXGIAdapter1::GetDesc1.
            var next=(Enumerate)Method(factory,12,typeof(Enumerate));
            for(uint i=0;i<64;i++){
                IntPtr a;
                if(next(factory,i,out a)<0||a==IntPtr.Zero)break;
                try{
                    Desc d;
                    if(((Describe)Method(a,10,typeof(Describe)))(a,out d)>=0)
                        Consider(d.Name,d.Vendor,(long)d.Dedicated.ToUInt64(),d.Flags);
                }finally{Marshal.Release(a);}
            }
        }finally{Marshal.Release(factory);}
    }
    void RegistryFallback(){
        using(var group=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
            if(group==null)return;
            foreach(var name in group.GetSubKeyNames().Where(n=>Regex.IsMatch(n,@"^\d{4}$"))){
                try{
                    using(var k=group.OpenSubKey(name)){
                        if(k!=null)Consider(k.GetValue("DriverDesc") as string,0,Convert.ToInt64(k.GetValue("HardwareInformation.qwMemorySize",0L)),0);
                    }
                }catch(Exception){}
            }
        }
    }
    public static Hardware Read(){
        var h=new Hardware();
        try{
            ulong kb;
            if(GetPhysicallyInstalledSystemMemory(out kb)&&kb>=1048576)h.RamMiB=(long)(kb/1024);
        }catch(Exception){}
        if(h.RamMiB==0)try{
            using(var query=new System.Management.ManagementObjectSearcher("SELECT Capacity FROM Win32_PhysicalMemory")){
                query.Options.Timeout=TimeSpan.FromSeconds(3);
                using(var rows=query.Get()){
                    long total=0;
                    foreach(System.Management.ManagementObject row in rows)using(row){long n=Convert.ToInt64(row["Capacity"]);if(n<=0){total=0;break;}total+=n;}
                    if(total>0)h.RamMiB=total/1048576;
                }
            }
        }catch(Exception){}
        try{h.DetectAdapters();}catch(Exception){}
        if(h.VramMiB==0)try{h.RegistryFallback();}catch(Exception){}
        return h;
    }
}

internal partial class Config {
    public bool UseChinese {get{return Prefs.Read("external","on")=="on" && Core.Localized() &&
        File.ReadAllText(Core.P(@"bin\launch.ps1")).Contains("$exe = $pickedCpu.Exe");}}
    public bool Trees {get{return Prefs.Read("trees","on")=="on";}}
    string Policy(string key){
        string v=Prefs.Read(key,"auto");
        return v=="on"||v=="off"?v:"auto";
    }
    public string AmdMode {get{return Policy("amd_safe");}}
    public string FsrMode {get{return Policy("amd_fsr_fg");}}
    public string FsrVersion {get{
        var value=Prefs.Read("amd_fsr_version","auto");
        return value=="3.1"||value=="runtime"?value:"auto";
    }}
    public static bool FsrReady(){
        return new[]{"loader","upscaler","framegeneration"}.All(s=>File.Exists(Core.P("bin/fsr/amd_fidelityfx_"+s+"_dx12.dll")));
    }
    public bool Radeon(Hardware h){return h.Amd||AmdSafe(h);}
    public bool FsrRequested(Hardware h){
        return Radeon(h)&&(FsrMode=="on"||(FsrMode=="auto"&&Get("frame_generator").Value=="fsr"&&Get("frame_generation").Value=="2x"));
    }
    public bool Prefer31(Hardware h){
        return Radeon(h)&&(FsrVersion=="3.1"||FsrVersion=="auto"&&AmdSafe(h));
    }
    public bool RtGuard(Hardware h){
        return Radeon(h)&&!WantsRayOff(h)&&Prefs.Read("amd_rt_guard","on")!="off";
    }
    public string AudioMode {get{
        string value=Prefs.Read("audio_guard","auto");
        return new[]{"balanced","strong","off"}.Contains(value)?value:"auto";
    }}
    public string AudioGuard(Hardware h){
        return AudioMode=="auto"?(Radeon(h)?"balanced":"off"):AudioMode;
    }
    public bool Feature(string key){
        return new Ini(Core.P(@"KaJn\language\engine.ini")).Read(key,"")=="1"&&UseChinese;
    }
    // LarpSandwich QoL capabilities are advertised by the matching Chinese engine. The root
    // marker `kajn_sandwich_qol = 1` enables every new feature; a per-feature key can override
    // it (1/0), and always requires the Chinese engine so the stock fallback stays untouched.
    public bool Sandwich(string key){
        try{
            string file=Core.P(@"KaJn\language\engine.ini");
            // Source-only fixtures and stock installs may lack the engine manifest or BUILD.txt.
            // Treat them as "no capability" instead of throwing during Config construction.
            if(!File.Exists(file)||!File.Exists(Core.BuildFile(Core.Root))||!UseChinese)return false;
            var manifest=new Ini(file);
            string own=manifest.Read(key,"");
            if(own=="1")return true;
            if(own=="0")return false;
            return manifest.Read("kajn_sandwich_qol","")=="1";
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    public static string Capability(string key){
        switch(key){
            case "fov_third_on_foot":case "fov_third_vehicle":case "fov_first_on_foot":case "fov_first_vehicle":return "kajn_fov";
            case "crowd_density":case "traffic_density":return "kajn_density";
            case "scroll_scope_zoom":return "kajn_scroll_scope_zoom";
            case "mouse_smooth":return "kajn_mouse_smooth";
            case "rr_raw":return "kajn_rr_raw";
            case "dsp_reverb":return "kajn_dsp_reverb";
            case "wc_no_back":return "kajn_wc_no_back";
            default:return null;
        }
    }
    public bool Available(string key){
        string capability=Capability(key);
        return capability==null||Sandwich(capability);
    }
    public string SafeSummary(Hardware h){
        bool fg=FsrRequested(h)&&FsrReady();
        return "1080p，基础帧率上限 "+SafeRate(h)+"，"+(fg?"FSR 2×":"游戏自带缩放，帧生成关闭")+"，暂停模组。";
    }
    public string RayMode {get{return Policy("ray_tracing");}}
    public bool AmdSafe(Hardware h){return AmdMode=="on"||(AmdMode=="auto"&&h.Amd);}
    public bool WantsRayOff(Hardware h){return RayMode=="off"||(RayMode=="auto"&&AmdSafe(h));}
    public bool RaySupported {get{return UseChinese&&new Ini(Core.P(@"KaJn\language\engine.ini")).Read("kajn_rt_off","")=="1";}}
    public string SafeRate(Hardware h){return h.Low||Get("frame_rate").Value=="30"||(h.GB>0&&h.GB<=6)?"30":"60";}
    public void RemoveLegacy(){
        if(!Legacy(Mode))return;
        Mode="native";
        Get("frame_generation").Value="off";Get("frame_generator").Value="fsr";
        Get("frame_warp").Value="off";Get("reflex").Value="off";
        Save();
    }
    public string Moire {get{string s=Prefs.Read("moire","balanced");return s=="off"||s=="strong"?s:"balanced";}}
    public bool NeedLow(Hardware h){
        return h.Low && Prefs.Read("low_applied","")!=Environment.MachineName+"-"+h.RamMiB;
    }
    public void ApplyLowOnce(Hardware h){
        if(!NeedLow(h))return;
        ApplyGraphics(h,"Ultra Low",true);
        Prefs.Set("low_applied",Environment.MachineName+"-"+h.RamMiB);
        Prefs.Save();
    }
    public static string Label(string name){
        switch(name){
            case "Series S":return "XSS";
            case "Low-End (6 GB)":return "入门显卡";
            case "Ultra Low":return "超低画质";
            case "High End PC":return "高端电脑";
            case "Default":return "默认画质";
            case "":return "暂无法推荐";
            default:return name;
        }
    }
    public void ApplyGraphics(Hardware h,string name,bool recommended){
        if(String.IsNullOrEmpty(name))throw new IOException("未检测到独立显存，请手动选择预设。");
        Mousse.Library.Ready();
        bool lowest=name=="Ultra Low", small=name=="Series S"&&h.GB<=8;
        bool wasLow=Opt.Read("launcher_preset","")=="Ultra Low";
        Preset(lowest?"Low-End (6 GB)":name);
        Opt.Set("launcher_preset",name);
        // Keep non-graphics preferences including F10 style, HDR calibration and camera.
        foreach(var f in Fields.Where(x=>x.Key.StartsWith("hdr_")||new[]{"overlay_style","hud_placement","hud_scale","exposure","first_person","gamma","nvapi_cvv"}.Contains(x.Key)))f.Value=f.Original;
        if(wasLow&&!lowest){
            Get("low_memory").Value=h.Low?"on":"off";Get("compile_threads").Value="default";
            Get("view_distance").Value="1.00";Get("stream_budget").Value="default";
        }
        if(recommended||lowest||h.Amd){
            Get("upscaler_sharpening").Value="off";
            Get("tree_tessellation_enabled").Value="off";
            Get("frame_warp").Value="off";
            Get("stream_budget").Value="default";Get("card_budget").Value="default";
            Get("view_distance").Value="1.00";
            Opt.Set("kept_textures","default");
            if(small)Get("resolution").Value="1920x1080";
            if(h.GB<=6&&small){
                Get("upscaler_mode").Value="performance";
                Get("texture_detail").Value="1 level down";
                Get("frame_rate").Value="30";Get("frame_generation").Value="off";
            }else if(!lowest){
                // Do not change the user's insertion method or multiplier just to select quality.
                foreach(string key in new[]{"frame_generation","frame_generator","frame_warp"})Get(key).Value=Get(key).Original;
            }
            if(!h.Rtx){
                Get("upscaler").Value=File.Exists(Core.P("bin/fsr/amd_fidelityfx_upscaler_dx12.dll"))?"fsr":"off";
                Get("upscaler_mode").Value=lowest||small?"performance":name=="Series S"?"balanced":"quality";
                Get("reflex").Value="off";Get("frame_generation").Value="off";
                Get("frame_warp").Value="off";Get("frame_generator").Value=Legacy(Mode)?"dlss":"fsr";
                Opt.Set("xess_fg","off");
            }
        }
        if(lowest){
            Get("resolution").Value="1920x1080";Get("frame_rate").Value="30";Get("frame_generation").Value="off";
            Get("texture_detail").Value="2 levels down";
            Get("stream_pool_12g").Value="off"; Get("low_memory").Value="on";Get("memory_saver").Value="on";
            Get("compile_threads").Value="2";Get("precompile").Value="off";
            Get("view_distance").Value="0.75";Get("grass_lod").Value="0.5";
            Get("keep_graphics_pipelines").Value="off";
            if(Sandwich("kajn_dsp_reverb"))Get("dsp_reverb").Value="dry";
            if(Sandwich("kajn_density")){Get("crowd_density").Value="50%";Get("traffic_density").Value="50%";}
            Opt.Set("xess_fg","off");
            foreach(string key in new[]{"bvh_quality","texture_streaming_quality","tree_quality","volumetrics_quality","lighting_quality","reflection_quality",
                "particle_quality","decal_quality","hair_gpu_memory_budget","vehicle_max_texture_quality","ped_max_texture_quality","water_quality","shadow_grass_shadows"})Get(key).Value="low";
        }
        Save(true);
    }
}

internal sealed class ShaderHeap {
    public string Engine="";
    public int Have,Want;
    public bool Needed {get{return Have>0&&Have<Want;}}
    public string Summary {get{return (Engine==""?"":Engine+"   ·   ")+(Have<=0?"读取失败":Have+" MiB")+"   →   建议 "+Want+" MiB";}}
    public string Key {get{return Engine+"-"+Want;}}
    static int Invoke(string args,bool elevate){
        string path=Core.P(@"bin\kajn-heap.exe");
        const string pinned="F69FE98C9EC53725940E3D36391CB8747AA6AA1D0A216267639B07529A10BDB9";
        if(!File.Exists(path)||!String.Equals(Core.Hash(path),pinned,StringComparison.OrdinalIgnoreCase))throw new IOException("着色器堆工具不匹配，请检查安装文件。");
        var info=new ProcessStartInfo(path,args){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=elevate,CreateNoWindow=!elevate};
        if(elevate)info.Verb="runas";
        using(var p=Process.Start(info)){
            if(p==null||!p.WaitForExit(elevate?60000:6000))throw new IOException("驱动工具响应超时，请稍后重新检测。");
            return p.ExitCode;
        }
    }
    internal static string Select(int cpu,string forced,bool cn){
        string pick=forced=="znver5"||forced=="alderlake"||forced=="x86-64-v3"?forced:cpu==15?"znver5":cpu==14?"alderlake":"x86-64-v3";
        string stem="larp";
        if(pick!="x86-64-v3"&&File.Exists(Core.P("bin/larp-"+pick+".exe")))stem+="-"+pick;
        return stem+(cn&&File.Exists(Core.P("bin/"+stem+"-cn.exe"))?"-cn":"")+".exe";
    }
    public static ShaderHeap Read(Config c,Hardware h){
        var s=new ShaderHeap{Want=h.HeapMB};
        if(s.Want==0)return s;
        try{
            string variant=Environment.GetEnvironmentVariable("LARP_CPU_VARIANT")??"";
            string path=Core.P("env.ini");
            if(File.Exists(path))foreach(string line in File.ReadAllLines(path)){
                var m=Regex.Match(line.Split('#')[0],@"^\s*LARP_CPU_VARIANT\s*=\s*(.*?)\s*$");
                if(m.Success)variant=m.Groups[1].Value;
            }
            int cpu=Invoke("cpu",false);
            if(cpu<13||cpu>15)return s;
            s.Engine=Select(cpu,variant.Trim().ToLowerInvariant(),c.UseChinese);
            int mb=Invoke("read "+s.Engine,false);
            if(mb>=128&&mb<=4095)s.Have=mb;
        }catch(Exception){}
        return s;
    }
    public void Raise(){
        if(!Needed||!(Want==1024||Want==2048))throw new IOException("当前无需更改。");
        if(Invoke(Want+" "+Engine,true)!=0||Invoke("read "+Engine,false)<Want)
            throw new IOException("驱动未确认设置成功。请检查 NVIDIA 驱动及已有的程序配置文件。仍可继续启动游戏。");
    }
}
}
