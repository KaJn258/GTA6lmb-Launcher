using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shell;
using System.Reflection;
using Mousse;
using Forms=System.Windows.Forms;
[assembly: AssemblyTitle("GTA6lmb启动器v1.3.1.0")]
[assembly: AssemblyProduct("GTA6lmb启动器v1.3.1.0")]
[assembly: AssemblyCompany("KaJn")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]
[assembly: AssemblyCopyright("KaJn")]
namespace KaJn {
internal partial class MainWindow:Window {
    const string fg="#EFF6FF",muted="#9EB4CB",teal="#62E6D2",card="#172431",line="#27394C",bg="#0B131E",side="#101D29";
    static Brush C(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static TextBlock Txt(string s,double size=14,string color=fg,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=C(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    }
    static StackPanel Row(params UIElement[] items){
        var r=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var i in items)r.Children.Add(i);return r;
    }
    static StackPanel Column(params UIElement[] items){
        var r=new StackPanel{VerticalAlignment=VerticalAlignment.Center};foreach(var i in items)r.Children.Add(i);return r;
    }
    static Border Box(UIElement child,string color=card,int pad=17,int radius=12){
        return new Border{Child=child,Padding=new Thickness(pad),Background=C(color),CornerRadius=new CornerRadius(radius),
           BorderBrush=C(color==card?line:color),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,11)};
    }
    static DockPanel Pair(UIElement left,UIElement right){
        var d=new DockPanel();DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(left);return d;
    }
    static FrameworkElement Gap(int w=10,int h=5){return new Border{Width=w,Height=h};}
    static TextBlock Glyph(string code,int size=17){
        var i=Txt(code,size);i.FontFamily=new FontFamily("Segoe MDL2 Assets");return i;
    }
    Button Btn(string label,Action act,bool accent=false){
        var b=new Button{Content=label,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        if(accent){b.Background=C(teal);b.Foreground=C("#072326");b.FontWeight=FontWeights.Bold;}
        b.Click+=(s,e)=>Try(act);return b;
    }
    Button Link(string label,Action act){
        var b=Btn(label,act);b.Foreground=C(teal);b.Background=Brushes.Transparent;b.Padding=new Thickness(9,7,9,7);return b;
    }
    void Try(Action a){try{a();}catch(Exception e){Alert(e.GetBaseException().Message);}}
    void Alert(string s){MessageBox.Show(this,s,Core.Name,MessageBoxButton.OK,MessageBoxImage.Information);}
    bool Yes(string s){return MessageBox.Show(this,s,Core.Name,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
    void Status(string s){if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(()=>Status(s)));return;}notice.Text=s;}
    void Open(string f){Process.Start(new ProcessStartInfo(f){UseShellExecute=true});}
    void Folder(string f){Directory.CreateDirectory(f);Open(f);}
    string PickDir(string path=""){
        using(var d=new Forms.FolderBrowserDialog{SelectedPath=path,Description="选择目录",ShowNewFolderButton=true})
            return d.ShowDialog()==Forms.DialogResult.OK?d.SelectedPath:null;
    }
    string PickFile(string filter){
        var d=new Microsoft.Win32.OpenFileDialog{Filter=filter,CheckFileExists=true};return d.ShowDialog(this)==true?d.FileName:null;
    }
    static string Display(string v){
        string raw="borderless 无边框全屏|fullscreen 独占全屏|windowed 窗口化|nis NVIDIA NIS|cas FidelityFX CAS|standard 标准 (RTX 50)|fp16 FP16 (RTX 20–40)|stick_clicks 双摇杆按下 (L3+R3)|steam_grip Steam 右背键|vibration 震动反馈|wall 阻尼墙|compact 精简|full 完整|default 默认|auto 自动|off 关闭|on 开启|realcam RealCam 镜头惯性|dry 等响度干声直通|high 高|ultra 超高|ultra+ 极高|medium 中|low 低|quality 质量|balanced 均衡|performance 性能|native 原生|unlimited 不限|monitor 跟随显示器|display 跟随显示器|quick 快捷侧栏|classic 完整菜单|game 游戏原生|none 无|primary 主显示器|screen edges 屏幕边缘|centered 居中|full 完整|1 level down 降低一级|2 levels down 降低两级|boost 增强|ultra quality 超高质量|ultra performance 超级性能|menu 跟随游戏菜单|cap 限制帧率|smooth 平滑|static 固定|intro 开场动画|once 仅首次|all 全部|dlss-rr DLSS 光线重建|xess XeSS|crisp 清晰|raw 原始|rr 光线重建|bypass 绕过|stripped 精简|pairs 成对|title 游戏默认|fast 高性能核心|no-lpe 禁用低功耗核心|free 自由调度|max 最高|keys 键盘鼠标|playstation PlayStation|xbox Xbox|red 红色|amber 琥珀色|magenta 品红|white 白色|weak 弱|strong 强|split 分区|map 地图|skodar Skodar|renodx RenoDX|renodrt RenoDRT|dittosr DittoSR|ditto Ditto|reinhard Reinhard";
        foreach(var x in raw.Split('|'))if(x.StartsWith(v+" ",StringComparison.Ordinal))return x.Substring(v.Length+1);
        return v.Length==2&&v.EndsWith("x")?v[0]+"×":v.Contains("x")&&Char.IsDigit(v[0])?v.Replace("x"," × "):v.ToUpperInvariant();
    }
    static ComboBox ListBoxFor(string[] labels,int index,Action<int> on,int width=181){
        var c=new ComboBox{ItemsSource=labels,SelectedIndex=index,Width=width,VerticalAlignment=VerticalAlignment.Center};
        c.SelectionChanged+=(s,e)=>{if(c.SelectedIndex>=0)on(c.SelectedIndex);};
        return c;
    }
    static UIElement Description(string title,string about){
        var p=Column(Txt(title,15,fg,true));p.Margin=new Thickness(0,0,18,0);
        if(!String.IsNullOrEmpty(about)){
            var help=Txt(about,13,muted);help.LineHeight=21;help.Margin=new Thickness(0,4,0,0);p.Children.Add(help);
        }
        return p;
    }
    Border Item(string title,string about,UIElement input){
        var b=Box(Pair(Description(title,about),input));b.Padding=new Thickness(18,13,18,13);return b;
    }
    void Section(string s,UIElement tail=null){
        var t=Txt(s,17,fg,true);t.Margin=new Thickness(1,11,0,13);
        content.Children.Add(tail==null?(UIElement)t:Pair(t,tail));
    }
    void Hint(string s){var t=Txt(s,13,muted);t.LineHeight=22;t.Margin=new Thickness(1,1,0,14);content.Children.Add(t);}
    Button Toggle(bool active,Action a){
        var b=Btn("",a);
        b.Background=Brushes.Transparent;b.Padding=new Thickness(5,4,5,4);
        b.Content=new Border{Background=C(active?teal:"#40536A"),CornerRadius=new CornerRadius(13),Width=45,Height=24,
            Child=new Border{Width=17,Height=17,Background=C(active?"#102834":"#D7E2EF"),CornerRadius=new CornerRadius(10),Margin=new Thickness(4,0,4,0),HorizontalAlignment=active?HorizontalAlignment.Right:HorizontalAlignment.Left}};
        b.ToolTip=active?"点击关闭":"点击开启";return b;
    }
    string[] tabs={"开始游戏","显示与画面","超分与帧生成","神经渲染","HDR 调校","光影与反射","纹理与细节","进阶画质","键鼠与手柄","额外内容","存档与目录","性能与诊断","检查更新","使用说明"};
    string[] glyphs={"\uE80F","\uE7F4","\uE81E","\uE950","\uE706","\uE793","\uE8B1","\uE713","\uE765","\uE74C","\uE8B7","\uE9D9","\uE895","\uE897"};
    Config c;
    int tab;
    StackPanel content=new StackPanel(),menu=new StackPanel();
    TextBlock heading=Txt("",24,fg,true),notice=Txt("",13,muted),identity=Txt("",12,muted),version=Txt("",12,teal,true);
    ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    Grid shell=new Grid();
    readonly System.Windows.Threading.DispatcherTimer keyTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
    TextBox editingBox;
    Field editingField;
    bool busy,checking;
    string updateText="尚未检查更新";
    Release available;
    bool preview;
    public MainWindow(bool offline=false){
        preview=offline;
        Title=Core.Name+"   ·   KaJn"; FontFamily=new FontFamily("Microsoft YaHei UI");
        Resources=(ResourceDictionary)XamlReader.Parse(Core.ReadResource("theme"));
        Background=C(bg);WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1190,SystemParameters.WorkArea.Width-22);Height=Math.Min(815,SystemParameters.WorkArea.Height-25);
        MinWidth=890;MinHeight=570;ResizeMode=ResizeMode.CanResize;
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0)});
        shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(215)});
        shell.ColumnDefinitions.Add(new ColumnDefinition());
        Content=new Border{Background=C(bg),Child=shell,BorderBrush=C(line),BorderThickness=new Thickness(1)};
        var left=new DockPanel{Background=C(side)};
        var emblem=Box(Txt(" VI ",22,"#09262D",true),teal,5,10);emblem.Margin=new Thickness(0);
        var brand=Row(emblem,Gap(11),Column(Txt("GTA6lmb",21,fg,true),version));
        brand.Margin=new Thickness(21,22,0,23);DockPanel.SetDock(brand,Dock.Top);left.Children.Add(brand);
        var foot=Column(identity,Gap(1,6),Txt("v1.3.1.0   /   KaJn",12,muted));
        foot.Margin=new Thickness(22,9,6,18);DockPanel.SetDock(foot,Dock.Bottom);left.Children.Add(foot);
        menu.Margin=new Thickness(12,0,7,0);
        left.Children.Add(new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        shell.Children.Add(left);
        var main=new DockPanel();Grid.SetColumn(main,1);shell.Children.Add(main);
        var min=Link("─",()=>WindowState=WindowState.Minimized);
        var max=Link("□",Maximize);var close=Link("✕",Close);
        foreach(var b in new[]{min,max,close}){b.Foreground=C(muted);b.Width=38;b.FontSize=17;}
        var top=Pair(heading,Row(Hotkey("F5","修改器"),Hotkey("F9","性能"),Hotkey("F10","画面"),Gap(19),min,max,close));
        top.Margin=new Thickness(30,17,15,17);top.Background=Brushes.Transparent;
        top.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
        DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
        var bottom=Box(Pair(notice,Row(Gap(12),Txt("●   自动保存",13,teal))),side,13,0);
        bottom.Margin=new Thickness(0);bottom.Padding=new Thickness(29,10,24,10);
        DockPanel.SetDock(bottom,Dock.Bottom);main.Children.Add(bottom);
        scroll.Content=content;scroll.Margin=new Thickness(29,3,9,0);content.Margin=new Thickness(0,0,17,15);main.Children.Add(scroll);
        keyTimer.Tick+=(s,e)=>CommitBinding(false);
        Closing+=(s,e)=>{if(preview)return;if(busy){e.Cancel=true;Alert("正在执行操作，请稍后关闭。");}
            else if(!CommitBinding(true))e.Cancel=true;};
        if(offline)hardware=Hardware.Read();
        Reload("已载入本地配置");
        if(!preview)Loaded+=(s,e)=>StartAdvice();
    }
    FrameworkElement Hotkey(string key,string title){
        var b=Box(Txt(key,11,fg,true),"#213144",4,4);b.Margin=new Thickness(0);b.Padding=new Thickness(8,4,8,4);
        return Row(b,Gap(6),Txt(title,12,muted),Gap(13));
    }
    void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    // Keep controls alive so an autosave does not reset focus, search text or scroll position.
    void Save(){
        if(!c.Changed)return;
        c.Save();
        Status("已自动保存    ·    "+DateTime.Now.ToString("HH:mm:ss"));
    }
    bool AutoSave(bool refresh=false){
        try{
            Save();
            if(refresh)Render(tab,true);
            return true;
        }catch(Exception ex){
            Reload("自动保存失败，已重新读取配置。");
            Alert("自动保存失败。\n"+ex.GetBaseException().Message);
            return false;
        }
    }
    void QueueBinding(TextBox box,Field field){
        if(editingBox!=null&&editingBox!=box&&!CommitBinding(true))return;
        keyTimer.Stop();
        editingBox=box;editingField=field;
        Status("正在编辑「"+field.Label+"」…");
        keyTimer.Start();
    }
    bool CommitBinding(bool leaving){
        keyTimer.Stop();
        if(editingBox==null)return true;
        var field=editingField;
        string text=editingBox.Text.Trim();
        if(!Config.ValidBinding(text,field.Key)){
            Status("「"+field.Label+"」键名无效，请输入英文键名。取消绑定请填 none。");
            if(!leaving)return true;
            var box=editingBox;
            editingBox=null;editingField=null;
            box.Text=field.Original;
            Status("「"+field.Label+"」未保存，已恢复原键位。取消绑定请填 none。");
            return true;
        }
        editingBox=null;editingField=null;
        if(text==field.Original){Status("设置已同步");return true;}
        field.Value=text;
        return AutoSave();
    }
    void Reload(string msg){
        c=new Config();
        bool ok=Config.ValidGame(c.GameFolder);
        identity.Text=ok?"●   游戏目录已就绪":"○   请选择游戏目录";identity.Foreground=C(ok?teal:"#FFC581");
        string lmbVersion=Core.VersionName(Core.Root);
        version.Text="LMB    v"+(lmbVersion.EndsWith("-experimental",StringComparison.OrdinalIgnoreCase)?lmbVersion.Substring(0,lmbVersion.Length-13)+"-exp":lmbVersion);
        version.ToolTip="LMB v"+lmbVersion;
        Render(tab,true);Status(msg);
    }
    public void Render(int index,bool keep=false){
        if(!CommitBinding(true))return;
        double y=keep?scroll.VerticalOffset:0;
        tab=index;heading.Text=tabs[tab];content.Children.Clear();menu.Children.Clear();
        for(int i=0;i<tabs.Length;i++){
            int id=i;
            if(i==1||i==9||i==12)menu.Children.Add(new Border{Background=C(line),Height=1,Margin=new Thickness(11,8,11,8)});
            var b=Btn("",()=>Render(id));var ico=Glyph(glyphs[i]);ico.Foreground=C(i==tab?teal:muted);
            var navTitle=Txt(tabs[i],15,i==tab?teal:fg,i==tab);
            if(i==12){launcherNav=navTitle;if(cvPlan!=null&&cvPlan.Downloads.Any())navTitle.Text+="  •";}
            b.Content=Row(ico,Gap(14),navTitle);b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Background=C(i==tab?"#183F44":side);b.Margin=new Thickness(0,1,0,2);b.Padding=new Thickness(16,8,10,8);menu.Children.Add(b);
        }
        if(tab==0)Home();else if(tab==9)Mods();else if(tab==10)Paths();else if(tab==12)Updates();else if(tab==13)Help();else Settings();
        scroll.ScrollToVerticalOffset(y);
    }
    void Home(){
        Brush artwork=new LinearGradientBrush(Color.FromRgb(18,54,75),Color.FromRgb(23,128,127),12);
        string imagePath=Core.P(@"KaJn\coast.png");
        if(File.Exists(imagePath))artwork=new ImageBrush(new BitmapImage(new Uri(imagePath))){Stretch=Stretch.UniformToFill};
        var hero=new Border{Height=200,CornerRadius=new CornerRadius(16),Background=artwork,Margin=new Thickness(0,1,0,14)};
        var gradient=new LinearGradientBrush(Color.FromArgb(242,8,22,35),Color.FromArgb(15,8,22,35),0);
        var name=Txt(Core.Name,31,fg,true);
        play=Btn(Config.ValidGame(c.GameFolder)?"▶    开始游戏":"选择游戏目录",()=>{
            if(game!=null)StopGame();
            else if(precompile!=null&&precompile.IsRunning)Alert("着色器预编译仍在进行。请等待完成，或到「性能与诊断」取消后再启动游戏。");
            else if(!busy)Play();
        },true);
        play.Padding=new Thickness(32,12,32,12);play.FontSize=16;
        helpButton=Btn("使用说明",()=>Render(13));
        var h=Column(Txt("KaJn     /     LMB   v"+Core.VersionName(Core.Root),14,teal,true),Gap(1,7),name,Gap(1,26),Row(play,Gap(13),helpButton));
        hero.Child=new Border{CornerRadius=hero.CornerRadius,Background=gradient,Padding=new Thickness(31,0,10,0),Child=h};
        content.Children.Add(hero);
        RecommendCard();
        string[] modes={"Series X","Series S"};
        Section("画质预设",Row(Txt("主机模式",13,muted),Gap(),ListBoxFor(modes,c.Opt.Read("_console")=="s"?1:0,i=>Try(()=>{
            Save();Library.Ready();c.Opt.Set("_console",i==1?"s":"x");c.Opt.Save();Reload("主机模式已保存");}),128)));
        string[] keys={"High End PC","PS5 Pro","XSX","Series S","Low-End (6 GB)","Default"};
        string[] names={"高端电脑","PS5 Pro","XSX","XSS","入门显卡","默认画质"};
        string[] hints={"优先画质  ·  高负载","高画质  ·  16 GB 起","标准画质  ·  12 GB 起","优先性能  ·  低负载","低显存  ·  6 GB","按原版预设配置"};
        var cards=new UniformGrid{Columns=3,Margin=new Thickness(0,8,-9,5)};
        for(int i=0;i<keys.Length;i++){
            string key=keys[i]; bool chosen=key==c.Opt.Read("launcher_preset","");
            var b=Btn("",()=>ChooseGraphics(key,key==hardware.Suggested));
            b.Content=Column(Txt(names[i]+(chosen?"   ✓":""),16,chosen?teal:fg,true),Gap(1,5),Txt(hints[i],12,muted));
            b.Margin=new Thickness(0,0,9,9);b.Background=C(chosen?"#164044":card);b.Padding=new Thickness(17,13,9,13);b.HorizontalContentAlignment=HorizontalAlignment.Left;cards.Children.Add(b);
        }
        content.Children.Add(cards);
        var status=Display(c.Get("resolution").Value)+"   ·   "+Display(c.Get("upscaler").Value)+"   ·   "+ModeTitle(c.Mode)+"  "+Display(c.Get("frame_generation").Value);
        content.Children.Add(Item(c.AmdSafe(hardware)||hardware.Amd?"已保存的画面设置":"当前画面",status,Link("调整画面  ›",()=>Render(1))));
        content.Children.Add(Item("游戏目录",c.GameFolder==""?"尚未选择":c.GameFolder,Link("更改目录  ›",ChooseGame)));
    }
    static string[] modeIds={"native","cuda","rtx50","rtx40","sm86"};
    static string[] modeLabels={"LMB 原生","CUDA XeSS · 旧代理","DLSS · RTX 50 旧代理","DLSS · RTX 40 旧代理","DLSS · RTX 20 / 30 旧代理"};
    static string ModeTitle(string key){return modeLabels[Array.IndexOf(modeIds,key)];}
    void InputPreset(string name){
        string extra=name=="VB"?"\n将开启驾驶镜头自动回正，按键图标改为自动。":"";
        if(!CommitBinding(true)||!Yes("应用 "+name+" 键鼠方案？\n当前键位和 F10 覆盖项会先备份，再重置为所选方案。"+extra))return;
        Try(()=>{Config.Profile(name);Reload("已应用 "+name+" 键鼠方案，重新进入游戏后生效。");});
    }
    void Settings(){
        bool safe=c.AmdSafe(hardware),amd=hardware.Amd||safe;
        bool noRt=(tab==5||tab==6||tab==7)&&c.WantsRayOff(hardware)&&c.RaySupported;
        if(tab==5)RayOptions();
        if(safe&&(tab==1||tab==2))Hint("AMD 兼容模式使用 "+c.SafeSummary(hardware)+"可在「光影与反射」关闭兼容模式。");
        if(tab==1)VisualOptions();
        if(tab==8){
            bool itThere=Library.ImpulseTriggersPresent(),itOn=itThere&&Library.ImpulseTriggersOn();
            var itToggle=Toggle(itOn,()=>{
                try{Library.SetImpulseTriggers(!itOn);Render(8,true);Status(!itOn?"Xbox 脉冲扳机震动已启用，重启游戏后生效。":"Xbox 脉冲扳机震动已停用，重启游戏后生效。");}
                catch(Exception ex){Alert(ex.GetBaseException().Message);}
            });
            itToggle.IsEnabled=itThere;
            content.Children.Add(Item("Xbox 脉冲扳机震动",
                itThere?(itOn?"已启用：保留游戏原有握把震动，并用 Xbox 手柄左右扳机马达补上刹车 / ABS、牵引力、漂移、换挡与撞击脉冲；仅支持游戏 1.0.2.1，建议 USB 或官方无线适配器连接（蓝牙通常无扳机马达）。":"已停用：文件保留在 mods\\ImpulseTriggersVI.dll.off，可随时重新启用。"):"未找到内置插件（mods\\ImpulseTriggersVI.dll）。请重新解压完整发布包。",itToggle));
            Hint("Xbox 脉冲扳机震动来自 ImpulseTriggersVI 0.3.0（GPL-3.0-or-later，许可与说明见 KaJn\\licenses\\impulsetriggersvi）：需 GameInputSvc 服务运行，Steam Input / DS4Windows 等虚拟手柄软件可能冲突；配置 mods\\ImpulseTriggersVI.ini 保存后约 1 秒热重载，日志 mods\\ImpulseTriggersVI.log。开关后重启游戏生效。");
            string origin=Config.InputOrigin();
            var vb=Btn("VB",()=>InputPreset("VB"),origin=="VB");
            vb.ToolTip="VIctory Bogdy · 驾驶镜头回正，鼠标灵敏度 0.135，Q / E 偏航，Shift / Ctrl 俯仰。";
            content.Children.Add(Item("键鼠预设"+(origin==""?"":"   ·   基于 "+origin),
                "W 前进，S 刹车或倒车，空格手刹。切换前自动备份。",
                Row(Btn("Frontier",()=>InputPreset("Frontier"),origin=="Frontier"),Gap(),
                    Btn("Vodka",()=>InputPreset("Vodka"),origin=="Vodka"),Gap(),vb)));
            if(origin=="VB")Hint("VB 方案可继续自定义。鼠标侧键 4 触发特殊能力，侧键 5 进入掩体。G 快投、Alt 换肩和 Ctrl 潜水由游戏控制，LMB 未提供独立绑定。");
            Hint("驾驶时按住左 Shift 触发左摇杆点击（LS）：全油门且车辆装有氮气时加速，否则鸣笛；N 也可鸣笛。步行时左 Shift 保持原功能。");
            Hint("鼠标模拟右摇杆：关闭「直连鼠标视角」后鼠标移动驱动右摇杆；直连模式下进入接线、开锁、钓鱼、解密等锁定镜头小游戏时也会自动改为 360° 位置摇杆，移动鼠标转动、停下保持角度，退出自动回中。按住 Alt（可改键）或打开武器轮盘时同样生效。灵敏度在「摇杆视角灵敏度」调整。");
            Hint("驾驶座独立键位适用于游戏 1.0.2.1。电影镜头下鼠标仍可调速。游戏内 F10 改动会在退出游戏后同步。");
        }
        if(tab==2&&amd){
            FsrOptions();
            if(c.FsrMode=="auto"&&!safe&&(c.Get("frame_generator").Value=="dlss"||c.Get("frame_generator").Value=="skodar"||c.Get("frame_generator").Value=="default"||
                c.Get("frame_generator").Value!="mvfg"&&new[]{"3x","4x","5x","6x"}.Contains(c.Get("frame_generation").Value)))
                Hint("当前帧生成组合在 AMD 上会暂停。需要插帧时，请将帧生成器设为 FSR 并选择 2×，或选择 MVFG。");
            content.Children.Add(Item("AMD 显卡    ·    LMB 原生","不加载 MFG 解锁器和 NVIDIA 帧生成。若要使用 MVFG，请关闭兼容模式，并将 FSR 帧生成改为跟随设置。",
                Config.Legacy(c.Mode)?(FrameworkElement)Btn("切回原生",()=>Try(()=>SwitchNative())):Txt("原生模式",13,teal)));
        }
        if(tab==3)NeuralOptions();
        if(tab==2&&!amd){
            var fgIds=new System.Collections.Generic.List<string>{"native","rtx50","rtx40","sm86"};
            var fgLabels=fgIds.Select(x=>ModeTitle(x)).ToList();
            int fgIndex=fgIds.IndexOf(c.Mode);
            if(fgIndex<0){fgIds.Add(c.Mode);fgLabels.Add(ModeTitle(c.Mode)+"（建议改用 OptiScaler）");fgIndex=fgIds.Count-1;}
            string optState=OptiScaler.Installed()?"OptiScaler 已安装（"+ (OptiScaler.Preset()?"内置预设":"自定义配置") +"）":"XeSS 帧生成请到「额外内容」页安装 OptiScaler";
            content.Children.Add(Item("帧生成实现","XeSS 帧生成改用内置 OptiScaler（XeMFG XMX）+ DLSS 帧生成，在「额外内容」页一键安装。下方旧 CUDA XeSS / DLSS 代理仅作历史兼容，需停用旧代理并切回 LMB 原生后才能用 OptiScaler。",
                Row(ListBoxFor(fgLabels.ToArray(),fgIndex,i=>{
                    c.Mode=fgIds[i];if(Config.Legacy(c.Mode)){
                        if(c.Prefs.Read("zexpro_nr","off")!="off"){c.Prefs.Set("zexpro_nr","off");c.Prefs.Save();}
                        c.Get("frame_generator").Value="dlss";c.Get("frame_warp").Value="off";
                        if(!new[]{"2x","3x","4x"}.Contains(c.Get("frame_generation").Value))c.Get("frame_generation").Value="4x";
                    }
                    AutoSave(true);},242),Gap(),Txt(optState,12,muted),Gap(),Link("额外内容  ›",()=>Render(9)))));
        }
        if(tab==2&&!amd){
            if(c.Mode=="cuda"){
                bool balance=c.Prefs.Read("xess_pacing","manual")=="balanced";
                content.Children.Add(Item("XeSS 流畅优先","按屏幕刷新率自动限帧，按至少 40 帧/秒的基础帧预算下调倍率。60 / 75 Hz 可能停用插帧。关闭后沿用手动设置。",
                    Toggle(balance,()=>SetVisual("xess_pacing",balance?"manual":"balanced"))));
                Hint("建议先试 2×。基础帧不足时提高倍率仍有操作延迟。正常退出后可在「性能与诊断」查看提交间隔。");
            }
            bool ok=Config.HasMfg();
            string state=!ok?"文件缺失或校验失败":Config.Legacy(c.Mode)?"旧代理模式下暂停":"已安装并校验";
            content.Children.Add(Item("MFG Unlocker  1.7.3", "RTX 20 / 30 / 40 系列。选择 LMB 原生和 DLSS 倍率后按下方设置加载。",
                Txt(state,13,ok?teal:"#FFC581")));
        }
        if(tab==11){
            HardwareOptions();
            PrecompileOptions();
            content.Children.Add(Item("运行日志",c.Logs,Row(Link("启动日志",()=>OpenLog("launch.log")),Link("游戏日志",()=>OpenLog("play.log")),Link("打开文件夹",()=>Folder(c.Logs)))));
            if(!amd){
                string sample;
                try{sample=Core.XeSummary(c.Logs);}
                catch(IOException){sample="暂时无法读取游戏日志。";}
                catch(UnauthorizedAccessException){sample="无法访问日志目录。";}
                content.Children.Add(Item("CUDA XeSS 帧生成诊断",sample,Link("刷新",()=>Render(tab,true))));
            }
            content.Children.Add(Item("本地备份","修改设置和安装更新时自动创建。",Link("浏览备份  ›",()=>Folder(Core.P(@"KaJn\backups")))));
        }
        if(tab==7||tab==5||tab==6)Hint("部分高级选项由游戏自行控制，可能没有可见效果。建议一次只调整一项，异常时恢复默认。");
        var fields=c.Fields.Where(f=>f.Tab==tabs[tab]).OrderBy(f=>tab==2?(f.Key=="frame_generation"?0:f.Key=="mfg_unlocker"?1:2):tab==8&&f.Section=="bind"?0:1).ToList();
        bool unavailable=fields.Any(f=>!c.Available(f.Key));
        var find=new TextBox{Width=195,VerticalAlignment=VerticalAlignment.Center,ToolTip="输入设置名称、说明或原始配置键"};
        Section("本页设置",Row(Txt("搜索",13,muted),Gap(),find));
        if(unavailable)Hint("本页部分 LarpSandwich QoL 设置需要匹配的新中文引擎（engine.ini 含 kajn_sandwich_qol = 1）。当前引擎未提供这些能力，相关选项已禁用且不会写入游戏设置。");
        var shown=new List<Border>();
        foreach(var f in fields){
            FrameworkElement control;
            if(f.Section=="bind"&&f.Items[0]=="none"){
                var t=new TextBox{Text=f.Value,Width=181,VerticalAlignment=VerticalAlignment.Center};
                t.TextChanged+=(s,e)=>{
                    if(t.Text!=f.Original||editingBox==t)QueueBinding(t,f);
                };
                t.LostKeyboardFocus+=(s,e)=>{if(editingBox==t)CommitBinding(true);};
                t.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&editingBox==t){CommitBinding(true);e.Handled=true;}};
                control=t;
            }else{
                var vals=f.Items.Where(x=>f.Key!="frame_generation"||!Config.Legacy(c.Mode)||(x!="5x"&&x!="6x")).ToList();
                if(amd&&f.Key=="frame_generator")vals.RemoveAll(v=>v!=f.Value&&(v=="dlss"||v=="skodar"));
                if(amd&&f.Key=="frame_generation"&&c.Get("frame_generator").Value=="fsr")vals.RemoveAll(v=>v!=f.Value&&v!="default"&&v!="off"&&v!="2x");
                if(amd&&f.Key=="upscaler")vals.RemoveAll(v=>v!=f.Value&&(v=="dlss"||v=="dlss-rr"));
                string[] labels=vals.Select(Display).ToArray();
                if(f.Key=="movies")labels=vals.Select(v=>v=="off"?"全部播放（游戏默认）":v=="intro"?"仅跳过片头":v=="once"?"跳过标志与片头":"跳过所有影片（含过场）").ToArray();
                if(f.Key=="display_mode")labels=vals.Select(v=>v=="default"?"跟随游戏菜单":v=="fullscreen"?"独占全屏（按无边框全屏）":Display(v)).ToArray();
                var combo=ListBoxFor(labels,vals.IndexOf(f.Value),i=>{
                    if(!CommitBinding(true))return;
                    f.Value=vals[i];AutoSave(f.Key=="dlss_nr_build"||f.Key=="dlss_nr"||(amd&&(f.Key=="frame_generator"||f.Key=="frame_generation")));
                });
                if(Config.Legacy(c.Mode)&&(f.Key=="frame_generator"||f.Key=="frame_warp"||f.Key=="mfg_unlocker"||f.Key=="streamline"))combo.IsEnabled=false;
                if(f.Key.StartsWith("dlss_nr")&&(amd||Config.Legacy(c.Mode)||Neural.Card(hardware)=="")){
                    combo.IsEnabled=false;
                    combo.ToolTip=Config.Legacy(c.Mode)?"请切回 LMB 原生":"需要受支持的 NVIDIA RTX 显卡";
                    ToolTipService.SetShowOnDisabled(combo,true);
                }
                control=combo;
                if(amd&&new[]{"mfg_unlocker","frame_warp","reflex","xess_fg","streamline","nvapi_cvv"}.Contains(f.Key))control=Txt("停用 · AMD",13,muted);
                if(amd&&c.FsrMode=="on"&&(f.Key=="frame_generator"||f.Key=="upscaler"||f.Key=="frame_generation"))control=Txt(f.Key=="frame_generation"?"2× · AMD":"FSR · AMD",13,teal);
                if(amd&&c.FsrMode=="off"&&f.Key=="frame_generation")control=Txt("关闭 · AMD",13,muted);
                if(noRt&&(f.Key.StartsWith("rt_")||f.Key=="bvh_quality"))control=Txt("光追已关闭",13,muted);
                if(c.Trees&&(f.Key=="pipeline_wait"||Config.LockedByTrees(f.Key)))
                    control=Txt(f.Key=="pipeline_wait"?"完整等待 · 防闪烁":(Config.TreeValue(f.Key)=="off"?"关闭":"默认")+" · 防闪烁",13,teal);
                if(c.Moire=="strong"&&f.Key=="upscaler_sharpening"&&c.UseChinese)
                    control=Txt("关闭 · 抑制摩尔纹",13,teal);
                if(!c.Available(f.Key)){
                    control.IsEnabled=false;
                    control.ToolTip="需要支持 LarpSandwich QoL 的新中文引擎（kajn_sandwich_qol = 1）。当前引擎不读取此项，已禁用。";
                    ToolTipService.SetShowOnDisabled(control,true);
                }
            }
            var item=Item(f.Label,f.Help,control);item.ToolTip=f.Key;
            shown.Add(item);content.Children.Add(item);
        }
        find.TextChanged+=(s,e)=>{for(int i=0;i<shown.Count;i++){
            var f=fields[i];shown[i].Visibility=(f.Label+f.Help+f.Key).IndexOf(find.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;
        }};
    }
    void OpenLog(string f){
        string file=Core.LatestLog(c.Logs,f);
        if(!File.Exists(file)){Alert("尚未生成该日志。");return;}
        Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+file+"\"");
    }
}
}
