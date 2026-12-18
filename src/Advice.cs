using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KaJn {
internal partial class MainWindow {
    Hardware hardware=new Hardware();
    ShaderHeap heap;
    string prompted="";
    async void StartAdvice(){
        busy=true;shell.IsEnabled=false;Status("正在读取显卡和已安装内存…");
        try{
            hardware=await Task.Run(()=>{
                if(File.Exists(Core.P(@"KaJn\zeXPro\active.txt"))){Mousse.Library.Ready();Neural.Restore();}
                return Hardware.Read();
            });
            if(c.NeedLow(hardware)){
                try{
                    c.ApplyLowOnce(hardware);
                    Reload("已备份并自动应用超低画质");
                    Alert("检测到 "+(hardware.RamMiB/1024.0).ToString("0.#")+" GB 系统内存，低于 16 GB，运行时可能内存不足。\n\n已备份原配置并应用超低画质，使用 XSS、1080p、30 帧、低内存模式并关闭帧生成。可随时更改，后续启动会保留手动选择。");
                }catch(Exception e){
                    Reload("内存可能不足，请检查预设");
                    Alert("系统内存低于 16 GB，可能不足。请检查超低画质是否应用成功。\n"+e.GetBaseException().Message);
                }
            }
            heap=await Task.Run(()=>ShaderHeap.Read(c,hardware));
            Render(0);
            Status(hardware.Suggested==""?"未识别显存，可手动选择预设":hardware.Low?"内存可能不足，建议使用超低画质":"已检测硬件，选择「应用推荐」后才会更改预设");
        }catch(Exception e){Alert("硬件检测未完成，可手动调整画质。\n"+e.GetBaseException().Message);}
        finally{busy=false;shell.IsEnabled=true;}
        Try(()=>ShowHeap(false));
        if(c.Prefs.Read("launcher_auto","on")=="on")CheckCrossVersion(false);
        if(c.Prefs.Read("auto","on")=="on")Check(false);
    }
    void RecommendCard(){
        string name=hardware.Suggested;
        var action=Btn("应用推荐",()=>ChooseGraphics(name,true),true);
        action.IsEnabled=name!="";
        string title=name==""?"画质推荐":(hardware.Low?"内存可能不足    ·    ":"")+"推荐  "+Config.Label(name);
        var block=Box(Pair(Column(Txt(title,16,hardware.Low?"#FFC581":teal,true),Gap(1,4),Txt(hardware.Summary,13,muted)),Row(Link("画面修正",()=>Render(1)),Gap(7),action)),"#132C33",15);
        content.Children.Add(block);
        if(hardware.Amd||c.AmdSafe(hardware)||c.RayMode=="off"){
            string ray=c.WantsRayOff(hardware)?(c.RaySupported?"光追关闭 · 实验":"光追关闭不可用，请检查中文引擎"):"光追按引擎设置";
            string effect=c.AmdSafe(hardware)?c.SafeSummary(hardware):c.FsrRequested(hardware)?"已选 FSR 2×。":"";
            content.Children.Add(Item(c.AmdSafe(hardware)?"AMD 兼容模式生效":"显卡与光追",ray+"。"+effect,Link("调整  ›",()=>Render(5))));
        }
    }
    void ChooseGraphics(string name,bool recommended){
        bool ultra=name=="Ultra Low";
        string note=ultra?"XSS 模式，1080p、30 帧、低内存模式、关闭帧生成，降低纹理和光影质量。":
            recommended||hardware.Amd?(hardware.Rtx?"按当前显卡应用 DLSS 预设。":"使用跨平台超分并关闭帧生成。"):"将使用 LMB 的原始预设参数，包括超分和帧生成设置。";
        if(c.AmdSafe(hardware))note+="\n兼容模式使用 1080p 并暂停模组。可在「超分与帧生成」单独开启 FSR 2×。";
        if(c.Radeon(hardware)&&c.FsrMode=="on")note+="\n你已单独指定 FSR 2×，该选项优先于画质预设。";
        if(recommended&&!ultra&&hardware.GB<=8)note+="\n将使用 1080p。"+(hardware.GB<=6?"6 GB 及以下限制到 30 帧并关闭帧生成。":"");
        if(hardware.Low&&!ultra)note+="\n系统内存低于 16 GB，可能出现内存不足。";
        if(!Yes("应用「"+Config.Label(name)+"」并备份当前设置？\n\n"+note))return;
        Save();
        try{c.ApplyGraphics(hardware,name,recommended);}
        catch{Reload("未能应用画质预设");throw;}
        Reload("已应用 "+Config.Label(name)+"，原配置已备份");
    }
    void SetVisual(string key,string value){
        Try(()=>{
            var prefs=new Ini(c.Prefs.PathName);
            prefs.Set(key,value);
            try{prefs.Save();c.Prefs=prefs;Status("已保存，下次启动游戏生效");}
            finally{Render(tab,true);}
        });
    }
    void SetTrees(bool on){
        Try(()=>{
            c.SetTrees(on);
            Status("已保存，下次启动游戏生效");
            Render(tab,true);
        });
    }
    void FsrOptions(){
        Section("AMD 帧生成",Link("设置光追  ›",()=>Render(5)));
        string[] modes={"auto","on","off"},versions={"auto","3.1","runtime"};
        bool active=c.FsrRequested(hardware),ready=Config.FsrReady(),supportsVersion=c.Feature("kajn_fsr31");
        string state=!ready?"组件不完整":active?"已选 2×":c.FsrMode=="off"?"已停用":"跟随设置";
        content.Children.Add(Item("FSR 帧生成    ·    "+state,
            ready?"开启后使用 FSR 超分与 2× 插帧。兼容模式也可使用。跟随设置时，选择下方 FSR 帧生成器和 2× 即可生效。":"请检查 bin\\fsr 目录下的加载器、超分与插帧组件。缺少组件时请关闭插帧。",
            ListBoxFor(new[]{"跟随设置","开启 2×","关闭插帧"},Array.IndexOf(modes,c.FsrMode),i=>{
                if(i==1&&!ready){Alert("缺少完整的 FidelityFX 运行库。");Render(tab,true);return;}
                SetVisual("amd_fsr_fg",modes[i]);})));
        var choose=ListBoxFor(new[]{"自动","优先 3.1","驱动默认"},Array.IndexOf(versions,c.FsrVersion),i=>SetVisual("amd_fsr_version",versions[i]));
        choose.IsEnabled=supportsVersion;
        content.Children.Add(Item("FSR 版本偏好",supportsVersion?
            "自动在兼容模式优先尝试 3.1，其他情况由运行库选择。超分和帧生成分别协商版本，初始化失败时回退。":"请启用匹配的 v1.2.4 中文引擎。当前版本由 FidelityFX 运行库选择。",choose));
    }
    void AudioOptions(){
        string[] modes={"auto","balanced","strong","off"};
        string value=c.AudioGuard(hardware);
        bool native=c.Feature("kajn_audio_guard");
        string state=value=="off"?"关闭":!native?"仅缓冲":value=="strong"?"加强":"均衡";
        content.Children.Add(Item("爆音防护    ·    "+state,
            "自动在 AMD 显卡上使用均衡档。"+(native?"限制过高峰值，过滤无效采样，断音后短暂渐入。加强档会降低音量并增大缓冲，可能增加延迟。":"当前仅调整音频缓冲。空间音频保护需要 v1.2.4 配套中文引擎。"),
            ListBoxFor(new[]{"自动","均衡","加强","关闭"},Array.IndexOf(modes,c.AudioMode),i=>SetVisual("audio_guard",modes[i]))));
    }
    void RayOptions(){
        bool safe=c.AmdSafe(hardware),supported=c.RaySupported;
        Section("显卡兼容性",Link("查看运行日志  ›",()=>Render(11)));
        string[] keys={"auto","on","off"};
        content.Children.Add(Item("AMD 兼容模式"+(safe?"    ·    生效中":""),
            "自动仅对 AMD 显卡生效。使用 1080p，限制基础帧率并暂停模组，启用 GPU 故障记录。可同时使用光追和 FSR 2×。",
            ListBoxFor(new[]{"自动识别","强制开启","关闭"},Array.IndexOf(keys,c.AmdMode),i=>SetVisual("amd_safe",keys[i]))));
        string state=c.WantsRayOff(hardware)?(supported?"关闭":"无法关闭"):c.RtGuard(hardware)?"AMD 稳定设置":"跟随引擎";
        content.Children.Add(Item("光线追踪    ·    "+state,
            supported?"自动会在 AMD 兼容模式下关闭光追。实验性关闭可能导致反射、阴影缺失或室内偏暗。选「开启」恢复引擎原有光追路径。":
            "关闭光追需要匹配的中文引擎。请到「检查更新」启用或重新适配。自动模式暂时沿用引擎默认值。",
            ListBoxFor(new[]{"自动","开启","关闭（实验）"},Array.IndexOf(keys,c.RayMode),i=>{
                if(i==2&&!supported){Alert("请先启用匹配的外置中文引擎。");Render(tab,true);return;}
                SetVisual("ray_tracing",keys[i]);})));
        if(c.Radeon(hardware)){
            bool protect=c.Prefs.Read("amd_rt_guard","on")!="off";
            content.Children.Add(Item("AMD 光追稳定设置","开启光追时检查几何数据，保留顶点位置，并分批执行大型间接调度。可能降低帧率。若出现设备挂起，请先关闭光追排查。",
                Toggle(protect,()=>SetVisual("amd_rt_guard",protect?"off":"on"))));
            content.Children.Add(Item("FSR 帧生成",c.FsrRequested(hardware)?"已选择 2×。实际倍率以运行日志为准。":"可单独开启 2× 插帧，支持 AMD 兼容模式。",Link("调整  ›",()=>Render(2))));
        }
        Hint("更改自动保存，重启游戏后生效。首次切换光追会重新编译部分着色器。");
    }
    void VisualOptions(){
        Section("画面修正",Link("查看硬件建议  ›",()=>Render(11)));
        bool cn=c.UseChinese;
        var modes=new[]{"off","balanced","strong"};
        var pick=ListBoxFor(new[]{"关闭","均衡","加强"},Array.IndexOf(modes,c.Moire),i=>SetVisual("moire",modes[i]));
        pick.IsEnabled=cn;
        content.Children.Add(Item("抑制摩尔纹",cn?"均衡会减轻栅栏、路面等细密纹理的闪动。加强还会关闭超分锐化，远景可能稍软。仅在纹理偏移为自动或默认时调整采样。":"需要匹配的外置中文引擎。请在「检查更新」中启用或重新适配。",pick));
        content.Children.Add(Item("树木与贴图防闪烁","开启后，将「光追远景灯光」「体积全分辨率」「光追局部阴影」恢复默认、关闭「树木曲面细分」，并锁定这些选项；同时等待剔除和阴影管线，使用保守的资源同步。关闭开关会恢复开启前的取值。首次编译可能短暂停顿。",Toggle(c.Trees,()=>SetTrees(!c.Trees))));
        string bias=c.Get("texture_bias").Value;
        if(cn&&c.Moire!="off"&&bias!="default"&&bias!="auto")
            content.Children.Add(Item("已使用手动纹理偏移", "当前为 "+bias+"，优先使用你的数值。恢复自动后才会启用动态调整。",Btn("恢复自动",()=>{c.Get("texture_bias").Value="auto";AutoSave(true);})));
        if(c.Get("upscaler").Value=="xess"&&!File.Exists(Core.P(@"bin\xess\libxess.dll"))&&!File.Exists(Core.P(@"bin\libxess.dll"))&&
           String.IsNullOrEmpty(Environment.GetEnvironmentVariable("LARP_XESS_PATH"))&&new Ini(Core.P("env.ini")).Read("LARP_XESS_PATH","")=="")
            content.Children.Add(Item("未找到 XeSS 超分运行库","超分可能回退到游戏自带方案。可改用 "+(hardware.Rtx?"DLSS":"FSR")+"。CUDA XeSS 旧代理插帧不依赖此文件。",Link("选择超分  ›",()=>Render(2))));
        Hint("更改后重新启动游戏。仍有闪烁时，可先关闭帧生成，在同一路段对比。");
        Hint("「显示模式」「画面暗角」「影片与过场动画」在每次启动时写入游戏内菜单与引擎开关，不必进游戏再手动设置。窗口模式仍可用 Alt+Enter 临时切换；要让剧情过场动画自动跳过，请在「影片与过场动画」选「跳过所有影片」。");
    }
    void HardwareOptions(){
        Section("硬件与稳定性");
        AudioOptions();
        content.Children.Add(Item("AMD 兼容模式与光追",c.AmdSafe(hardware)?"已启用兼容模式。发生闪退时，请保留本次的 launch.log 和 play.log。":"可手动切换兼容模式，或单独关闭光追。",Link("调整  ›",()=>Render(5))));
        content.Children.Add(Item("画质建议    ·    "+Config.Label(hardware.Suggested),hardware.Summary,
            Row(Link("重新检测",()=>{hardware=Hardware.Read();heap=ShaderHeap.Read(c,hardware);Render(11,true);}),Gap(),Btn("超低画质",()=>ChooseGraphics("Ultra Low",true)))));
        if(hardware.HeapMB>0){
            if(heap==null)heap=ShaderHeap.Read(c,hardware);
            string headline=heap.Have==0?"未读到驱动设置":heap.Needed?"低于建议值":"已达到建议值";
            content.Children.Add(Item("NVIDIA 着色器堆    ·    "+headline,heap.Summary,
                Row(Link("检查设置",()=>CheckHeap(true)),Gap(),Toggle(c.Prefs.Read("heap_skip","")!=heap.Key,()=>SetVisual("heap_skip",c.Prefs.Read("heap_skip","")==heap.Key?"":heap.Key)))));
            Hint("开关控制启动提醒。设置保存在 NVIDIA 的程序配置中，只在确认后申请管理员权限。切换中文引擎或升级驱动后可重新检测。");
        }else Hint(hardware.Nvidia?"未识别独立显存，已跳过着色器堆建议。":"着色器堆的驱动设置仅适用于 NVIDIA 显卡。");
    }
    void CheckHeap(bool manual){
        heap=ShaderHeap.Read(c,hardware);
        ShowHeap(manual);
        if(manual)Render(tab,true);
    }
    void ShowHeap(bool manual){
        if(heap==null||heap.Want==0)return;
        if(!heap.Needed){
            if(manual)Alert(heap.Summary+(heap.Have>0?"\n\n已达到建议值，无需调整。":"\n\n读取失败。请检查驱动和 bin 目录中的 kajn-heap.exe。未更改任何驱动设置。"));
            return;
        }
        if(!manual&&(prompted==heap.Key||c.Prefs.Read("heap_skip","")==heap.Key))return;
        prompted=heap.Key;
        var dialog=new Window{Title="NVIDIA 着色器堆",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=545,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=C(bg),FontFamily=FontFamily,Resources=Resources};
        var skip=SkipCheck();
        dialog.Content=HeapPanel(heap,skip,accept=>{dialog.DialogResult=accept;});
        bool apply=dialog.ShowDialog()==true;
        if(!apply){
            if(skip.IsChecked==true){c.Prefs.Set("heap_skip",heap.Key);c.Prefs.Save();}
            return;
        }
        Mousse.Library.Ready();
        try{
            heap.Raise();heap=ShaderHeap.Read(c,hardware);
            if(heap.Have<heap.Want)throw new IOException("暂时无法验证驱动设置，请重新检测。");
            Status("已确认 "+heap.Engine+" 着色器堆为 "+heap.Have+" MiB");
        }catch(System.ComponentModel.Win32Exception e){
            if(e.NativeErrorCode==1223)Status("已取消管理员授权，仍可启动游戏。");
            else Alert(e.Message);
        }catch(Exception e){Alert(e.GetBaseException().Message);}
    }
    CheckBox SkipCheck(){return new CheckBox{Content="此引擎和建议值不再提醒",Foreground=C(muted),FontSize=13,VerticalAlignment=VerticalAlignment.Center};}
    internal FrameworkElement PreviewHeap(){
        var panel=HeapPanel(heap!=null&&heap.Needed?heap:new ShaderHeap{Engine="larp-cn.exe",Have=512,Want=2048},SkipCheck(),v=>{});
        panel.Resources=Resources;
        System.Windows.Documents.TextElement.SetFontFamily(panel,FontFamily);
        return panel;
    }
    FrameworkElement HeapPanel(ShaderHeap s,CheckBox skip,Action<bool> close){
        var top=Txt("建议调大着色器堆",22,fg,true);
        var details=Column(Txt(s.Engine,14,muted),Gap(1,8),
            Row(Txt(s.Have+" MiB",21,fg,true),Gap(17),Txt("→",21,muted),Gap(17),Txt(s.Want+" MiB",21,teal,true)));
        var detail=Txt("当前容量偏低，可能增加游戏报错或退出的风险。确认后 Windows 会请求管理员权限，写入 NVIDIA 程序配置。不会移动或清空着色器、管线缓存。",14,muted);detail.LineHeight=23;
        var controls=Row(Btn("暂不设置",()=>close(false)),Gap(),Btn("设置为 "+s.Want+" MiB",()=>close(true),true));
        controls.HorizontalAlignment=HorizontalAlignment.Right;
        var stack=Column(top,Gap(1,7),Txt(hardware.Summary,13,muted),Gap(1,18),Box(details),detail,Gap(1,14),skip,Gap(1,19),controls);
        return new Border{Padding=new Thickness(24),Background=C(bg),Child=stack};
    }
}
}
