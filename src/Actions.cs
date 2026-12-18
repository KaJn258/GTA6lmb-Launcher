using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Threading.Tasks;
using Mousse;
namespace KaJn {
internal partial class MainWindow {
    async void Work(string msg,Action action,string done,bool update=false){
        if(busy)return;
        busy=true; shell.IsEnabled=false;Status(msg);
        try{
            await Task.Run(action);
            if(update)available=null;
            Reload(done);
            if(update){updateText=done;Render(tab);Alert(done+(Core.Localized()?"":"\n外置词典已保留。当前使用原版完整菜单，可在「检查更新」中选择「重新适配」。"));}
        } catch(Exception ex){
            Try(()=>Reload("操作未完成"));
            if(update)Manual(ex.GetBaseException().Message);else Alert(ex.GetBaseException().Message);
        }finally{shell.IsEnabled=true;busy=false;}
    }
    void ChooseGame(){
        var path=PickDir(c.GameFolder);if(path==null)return;
        if(!Config.ValidGame(path))throw new IOException("此处未找到 MicrosoftGame.config 或 GTA6.exe。");
        Save();Library.Ready();Core.Write(Core.P("game-dir.txt"),path,true);Reload("游戏目录已更改");
    }
    bool SwitchNative(){
        if(!Yes("检测到 NVIDIA 旧代理。兼容模式需要先备份并停用此代理，切换到 LMB 原生并关闭帧生成。是否继续？"))return false;
        try{c.RemoveLegacy();}
        catch{Reload("切换失败，请检查文件");throw;}
        Reload("已备份旧代理并切回原生模式");
        return true;
    }
    async void Play(){
        try{
        if(!Config.ValidGame(c.GameFolder)){ChooseGame();return;}
        Library.Ready();Save();
        if((hardware.Amd||c.AmdSafe(hardware))&&Config.Legacy(c.Mode)&&!SwitchNative())return;
        if(c.ProxyMismatch()){
            if(!Yes("当前存档目录的帧生成配置与旧代理不一致。是否备份配置并同步倍率？取消后可到「超分与帧生成」手动调整。"))return;
            c.Save();Reload("旧代理已同步");
        }
        // The hardware check has already read the per-engine driver setting at startup.
        ShowHeap(false);
        string log=Path.Combine(c.Logs,"launch.log");
        try{await RunGame(null,log);Reload("游戏已退出，已同步最新设置。");}
        catch(Exception ex){
            WindowState=WindowState.Normal;Status("启动未完成，可在性能与诊断页查看日志。");
            string msg=ex.GetBaseException().Message;
            if(msg.Contains("-2005270523")||msg.Contains("-2005270522"))
                msg+="\n\n显卡设备丢失或挂起。"+(c.AmdSafe(hardware)?"兼容模式已请求记录 GPU 故障信息。":"可在「光影与反射」开启 AMD 兼容模式或尝试关闭光追。")+
                    "再次启动前，请保留「性能与诊断」里的 launch.log 和 play.log。";
            Alert(msg);
        }
        }catch(Exception ex){Alert(ex.GetBaseException().Message);}
    }
    void ChangePath(string id,string current,bool clear=false){
        string path=clear?"":PickDir(current);if(path==null)return;
        if(path!="")path=Config.Normalize(id,path,c.Tid);
        if(id=="data"&&path!=""){
            if(Path.GetFileName(path).Equals(c.Tid,StringComparison.OrdinalIgnoreCase))path=Directory.GetParent(path).FullName;
            if(Path.GetFileName(path).Equals("saves",StringComparison.OrdinalIgnoreCase)||Directory.GetDirectories(path).Any(x=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(x),@"^[0-9a-fA-F]{16}$"))) {
                path=DirectRoot(path,true);
            }else if(Directory.Exists(Path.Combine(path,"saves")))path=DirectRoot(Path.Combine(path,"saves"),true);
        }
        if(id=="cache"&&path!=""&&(File.Exists(Path.Combine(path,"shaders.data"))||File.Exists(Path.Combine(path,"shaders.index"))))path=DirectRoot(path,false);
        if(path!="")path=Path.GetFullPath(path);
        Save();Library.Ready();
        if(id=="data"){
            string target=Path.Combine(path==""?Core.P("data"):path,c.Tid,"settings.ini");
            if(!File.Exists(target)&&File.Exists(c.Game.PathName)){
                Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(c.Game.PathName,target);
            }
        }
        if(clear)c.Prefs.Remove(id);else c.Prefs.Set(id,path);
        c.Prefs.Save();
        Reload("已切换路径，原目录和内容已保留。");
    }
    string DirectRoot(string folder,bool save){
        Library.Ready();
        string home=Core.P(@"KaJn\locations\"+Guid.NewGuid().ToString("N"));
        string link=save?Path.Combine(home,c.Tid,"saves"):Path.Combine(home,"shaders");
        Directory.CreateDirectory(Path.GetDirectoryName(link));
        var p=Core.Script(@"KaJn\source\link.ps1","");
        p.EnvironmentVariables["KAJN_SOURCE"]=folder;p.EnvironmentVariables["KAJN_LINK"]=link;
        Core.Run(p,Core.P(@"KaJn\directory.log"));
        if(!Directory.Exists(link))throw new IOException("无法建立目录联接。请选择标准目录结构。");
        Core.Write(Path.Combine(home,"location.txt"),folder);
        return home;
    }
    string Real(string dir){
        if(!dir.StartsWith(Core.P(@"KaJn\locations\"),StringComparison.OrdinalIgnoreCase))return dir;
        string s=Core.Text(Path.Combine(dir,"location.txt"));
        return dir.StartsWith(Core.P(@"KaJn\locations\"),StringComparison.OrdinalIgnoreCase)&&s!=""?s:dir;
    }
    void PathItem(string key,string label,string path){
        content.Children.Add(Item(label,path==""?(key=="pipeline"?"跟随缓存根目录下的 pipelines 或 settings.ini 自定义位置":"自动选择共享缓存或本地 cache-v06"):Real(path),
            Row(Link("选择",()=>ChangePath(key,path)),Link("默认",()=>ChangePath(key,path,true)),Link("打开",()=>{
                string d=Real(path);
                if(d==""){
                    d=key=="pipeline"?Path.Combine(c.AutoCache(),"pipelines"):c.AutoCache();
                }
                Folder(d);
            }))));
    }
    void Paths(){
        Section("安装与数据");
        content.Children.Add(Item("游戏目录",c.GameFolder,Link("更改  ›",ChooseGame)));
        PathItem("data","存档与设置根目录",c.Data);
        PathItem("cache","着色器缓存",c.Cache);
        PathItem("pipeline","管线缓存（PSO）",c.Pipeline);
        PathItem("logs","日志目录",c.Logs);
        Hint("可直接选已有的 data、游戏编号目录或 saves。缓存可选 cache-v06 根目录、shaders 或 pipelines。只切换路径，不迁移存档和缓存。空数据目录沿用当前设置。");
        Section("存档管理");
        string home=Path.GetDirectoryName(c.Game.PathName);
        content.Children.Add(Item("当前存档",Real(c.Data)!=c.Data?Real(c.Data):Path.Combine(home,"saves"),Link("打开目录  ›",()=>Folder(Path.Combine(home,"saves")))));
        content.Children.Add(Item("导入存档","选择 saves 目录、包含它的文件夹或 ZIP。整组替换当前存档，原存档移入同级 save-backups。",
            Row(Btn("文件夹",()=>ImportSave(PickDir())),Gap(),Btn("选择 ZIP",()=>ImportSave(PickFile("存档包|*.zip"))))));
        content.Children.Add(Item("历史存档","要恢复旧存档，选择历史备份中的 saves 目录导入。",Link("查看备份  ›",()=>Folder(Path.Combine(home,"save-backups")))));
    }
    void ImportSave(string f){
        if(Real(c.Data)!=c.Data)throw new IOException("此存档是直接引用的外部目录。要导入请先选择标准数据根目录，以保护外部进度。");
        if(f==null||!Yes("将备份并替换当前整组存档。是否导入以下来源？\n"+f))return;
        Save();Work("正在导入存档…",()=>Packages.Import(c,f),"存档已导入");
    }
    void ImportMod(string f){
        if(f==null)return;
        var msg=Library.Import(f);Render(8,true);Status(msg);
    }
    void Mods(){
        if(c.AmdSafe(hardware))content.Children.Add(Item("已暂停加载模组","保留已选的 Menyoo、WorldSmith 和外部模组。关闭 AMD 兼容模式后会重新加载。",Link("调整  ›",()=>Render(4))));
        bool trainer=File.Exists(Core.P(@"bin\mods\MenyooDX12.dll"));
        int mask=Library.Profile();
        var cols=new UniformGrid{Columns=2,Margin=new Thickness(0,0,-12,0)};
        var a=Column();var b=Column();
        a.VerticalAlignment=b.VerticalAlignment=VerticalAlignment.Top;
        a.Margin=b.Margin=new Thickness(0,0,12,0);
        a.Children.Add(Item("Menyoo DX12  4.3.1","中文修改器与联机工具   ·   F5",Toggle(trainer,()=>{
            Library.SetTrainer(!trainer);Render(8,true);Status(trainer?"Menyoo 已关闭":c.AmdSafe(hardware)?"已保存，关闭兼容模式后加载 Menyoo。":"Menyoo 已启用，游戏内按 F5。");
        })));
        a.Children.Add(Item("载具与武器","Menyoo 离线图鉴",Link("查看图鉴  ›",()=>Open(Core.P(@"bin\Menyoo 离线图鉴.html")))));
        a.Children.Add(Item("故事模式联机","F5 进入联机合作菜单，手动创建或加入房间。",Link("联机说明  ›",()=>Render(12))));
        a.Children.Add(Item("外部模组","支持插件和配套资源。",Link("模组目录  ›",()=>Folder(Core.P("mods")))));
        int bit=1;
        foreach(var name in new[]{"终极版","罪恶城内容包","GTA+ 单机权益","WorldSmith 中文菜单"}){
            int value=bit;bit*=2;
            var button=Toggle(mask>0&&(mask&value)!=0,()=>{Library.Select(mask^value);Render(8,true);Status("额外内容已保存，重新启动游戏后生效。");});
            button.IsEnabled=mask>=0;
            b.Children.Add(Item(name,value==8?"完整菜单   ·   F8":"仅供本地单机使用",button));
        }
        cols.Children.Add(a);cols.Children.Add(b);content.Children.Add(cols);
        if(mask<0)Hint("已检测到手动安装的 WorldSmith。为避免覆盖，内置开关暂不可用。");
        Hint("附加内容依赖已有游戏资源。开关控制本地 WorldSmith，不会修改账号。单机插件请在联机前关闭。");
        Section("已安装模组",Row(Link("导入文件夹",()=>ImportMod(PickDir())),Gap(),Btn("＋  从文件导入",()=>ImportMod(PickFile("模组文件|*.dll;*.asi;*.zip;*.7z;*.rar")),true)));
        Hint("支持 DLL、ASI、ZIP、7Z 和 RAR。新导入的模组默认关闭，同包插件一起切换。仅启用可信来源的插件。");
        var entries=Library.List();
        if(entries.Length==0)content.Children.Add(Box(Txt("暂无外部模组。导入后可在这里启用或停用。",14,muted)));
        foreach(var n in entries){
            bool enabled=!n.EndsWith(".off",StringComparison.OrdinalIgnoreCase);
            content.Children.Add(Item(enabled?n:n.Substring(0,n.Length-4),enabled?"已启用":"已停用",Row(Link("移出",()=>{if(Yes("将同组插件移入 Mousse 下的独立备份目录，保留配套资源。继续吗？")){Library.ArchiveMod(n);Render(8,true);}}),Gap(),Toggle(enabled,()=>{Library.Toggle(n);Render(8,true);}))));
        }
    }
    void Adapt(){
        if(!Yes("将从本地或原项目获取与当前版本对应的 Rust 源码，并运行其构建脚本。仅在信任来源时继续。需要 Python 3.10+、Rust 和 MSVC，构建期间启动器暂不可操作。现在适配吗？"))return;
        Save();
        Work("正在适配两个中文引擎，可能需要数分钟。进度见 KaJn\\build.log。",()=>{
            Library.Ready();
            var baseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Python");
            string python=Directory.Exists(baseDir)?Directory.GetDirectories(baseDir,"Python3*").OrderByDescending(s=>s).Select(s=>Path.Combine(s,"python.exe")).FirstOrDefault(File.Exists):null;
            if(python==null)python="py.exe";
            var start=new System.Diagnostics.ProcessStartInfo(python,(python=="py.exe"?"-3 ":"")+"-I -X utf8 \""+Core.P(@"KaJn\language\rebuild.py")+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8,WorkingDirectory=Core.Root};
            Core.Run(start,Core.P(@"KaJn\build.log"));
            if(!Core.Localized())throw new IOException("汉化适配未通过校验。");
        },"外置汉化已适配当前版本");
    }
    TextBlock launcherNav;
    bool checkingLauncher;
    string launcherText="点击检查，获取适合本机版本的更新。";
    LauncherUpdate.Plan launcherPlan;
    LauncherUpdate.Package launcherPackage;
    async void CheckLauncher(bool manual){
        if(checkingLauncher||busy)return;
        checkingLauncher=true;
        launcherText="正在检查启动器版本…";
        launcherPlan=null;launcherPackage=null;
        if(tab==11)Render(11,true);
        try{
            var plan=await Task.Run(()=>LauncherUpdate.Check());
            if(!IsLoaded)return;
            if(Version.Parse(plan.version)<=LauncherUpdate.Current){
                launcherText="已是最新版本。";
            }else{
                launcherPlan=plan;
                launcherPackage=plan.Select(Core.Hash(typeof(LauncherUpdate).Assembly.Location));
                launcherText="可更新至 v"+plan.version+(launcherPackage==null?"。此版本没有匹配的升级包，请查看发布页。":"。");
                if(!busy)Status(launcherText+"  在「检查更新」查看详情。");
            }
        }catch(Exception ex){
            launcherText="未能验证更新清单。可重试或查看发布页。";
            if(manual&&!busy&&IsLoaded)Status(launcherText+" "+ex.GetBaseException().Message);
        }finally{
            checkingLauncher=false;
            if(tab==11&&!busy&&IsLoaded)Render(11,true);
            if(launcherNav!=null)launcherNav.Text=tabs[11]+(launcherPlan==null?"":"  •");
        }
    }
    async void UpgradeLauncher(){
        var plan=launcherPlan;var pack=launcherPackage;
        if(busy||plan==null||pack==null||!CommitBinding(true))return;
        if(!Yes("将下载并安装启动器 v"+plan.version+"，随后自动重启。\n\n"+plan.notes+
            "\n\n安装目录\n"+Core.Root+"\n请先退出游戏。是否继续？"))return;
        busy=true;shell.IsEnabled=false;
        bool started=false;
        try{
            Save();Library.Ready();
            Status("正在连接启动器发布页…");
            string file=await Task.Run(()=>LauncherUpdate.Fetch(plan,pack,Status));
            Status("校验通过，正在启动升级程序…");
            Library.Ready();
            LauncherUpdate.Start(file,pack);
            started=true;
        }catch(Exception e){
            Status("更新未安装，当前版本仍可用。");
            Alert("启动器更新未完成。\n"+e.GetBaseException().Message+"\n可重试或从启动器发布页下载。");
        }finally{busy=false;shell.IsEnabled=true;}
        if(started)Close();
    }
    void Updates(){
        Section("启动器更新");
        content.Children.Add(Item("GTA6lmb  v"+LauncherUpdate.Current,launcherText,Row(
            Link("发布页  ↗",()=>Open(LauncherUpdate.Home+"/releases")),
            Btn(checkingLauncher?"检查中…":"检查启动器",()=>CheckLauncher(true),launcherPackage==null))));
        if(launcherPackage!=null)content.Children.Add(Item("v"+launcherPlan.version+"    ·    "+
            (launcherPackage.type=="patch"?"升级补丁":"完整升级包")+"    "+(launcherPackage.size/1048576.0).ToString("0.#")+" MB",
            launcherPlan.notes,Btn("更新并重启",UpgradeLauncher,true)));
        content.Children.Add(Item("自动检查启动器","启动时在后台查询，确认后才会下载、校验并安装。更新前将备份原文件。",
            Toggle(c.Prefs.Read("launcher_auto","on")=="on",()=>SetVisual("launcher_auto",c.Prefs.Read("launcher_auto","on")=="on"?"off":"on"))));
        Section("兼容层更新");
        content.Children.Add(Item("LMB  v"+Core.VersionName(Core.Root),updateText,Btn(checking?"正在检查…":"立即检查",()=>Check(true),true)));
        if(available!=null)content.Children.Add(Item("新版本  "+available.tag_name,"将备份当前引擎并替换为上游官方版本。",Btn("下载安装",()=>Install(available),true)));
        content.Children.Add(Item("启动时自动检查","优先 GitHub，连接失败后重试上游备用站。仅在你确认后下载。",
            Toggle(c.Prefs.Read("auto","on")=="on",()=>{c.Prefs.Set("auto",c.Prefs.Read("auto","on")=="on"?"off":"on");c.Prefs.Save();Render(11);})));
        Section("外置汉化");
        bool ready=Core.Localized();
        content.Children.Add(Item("使用外部中文包",ready?"已匹配当前引擎。关闭后使用上游内置中文完整菜单。":"当前版本尚无匹配的中文程序，将使用上游内置中文完整菜单。",Toggle(c.Prefs.Read("external","on")=="on",()=>{
            c.Prefs.Set("external",c.Prefs.Read("external","on")=="on"?"off":"on");c.Prefs.Save();heap=null;Render(11,true);
        })));
        content.Children.Add(Item("按当前版本重新适配","保留原版程序并复用外置词典。新版接口有变化时可能需要人工适配。",
            Row(Link("词典目录",()=>Folder(Core.LanguageFolder)),Gap(),Btn("重新适配",Adapt))));
        Section("手动安装");
        content.Children.Add(Item("导入本地安装包","支持通用版 ZIP 或同目录的全部分卷。分卷请选择 .zip.001。",Btn("选择安装包",ManualFile)));
        content.Children.Add(Item("项目地址",Core.Site,Row(Link("复制",()=>{Clipboard.SetText(Core.Site);Status("已复制项目地址");}),Link("发布页  ↗",()=>Open(Core.Site+"/releases")))));
        if(File.Exists(Core.P(@"KaJn\last-update.txt")))content.Children.Add(Item("恢复上一版本","使用最近一次安装前的本地备份。",Btn("回退版本",()=>{if(Yes("确认恢复上一版本的引擎和脚本吗？")){Save();Work("正在恢复…",Update.Rollback,"已恢复上一版本",true);}})));
        Hint("更新时将保留中文启动器、外置词典、存档、路径与模组。版本不匹配时可重新适配或回退。");
    }
    async void Check(bool manual){
        if(checking||busy)return;
        checking=true;updateText="正在检查更新…";if(tab==11)Render(11,true);
        try{
            var r=await Task.Run(()=>Update.Check());
            if(!IsLoaded)return;
            available=Version.Parse(r.VersionText)>Version.Parse(Core.VersionName(Core.Root))?r:null;
            updateText=available==null?"已是最新稳定版":"发现新版本 "+r.tag_name;
            if(available!=null&&!busy)Install(r);else if(manual)Status(updateText);
        }catch(Exception ex){
            updateText="连接失败，可从项目发布页手动下载。";
            if(!IsLoaded)return;
            if(manual)Manual(ex.GetBaseException().Message);
            else if(!busy&&launcherPlan==null)Status("连接失败，可到「检查更新」导入安装包。项目地址 "+Core.Site);
        }finally{checking=false;if(IsLoaded&&tab==11)Render(11,true);}
    }
    const string warning="更新将备份当前引擎，保留启动器、词典、存档和模组。若新版尚未适配，将优先使用原版中文完整菜单。";
    void Install(Release r){
        if(!Yes("发现 LMB "+r.tag_name+"。\n"+warning+"\n现在下载并安装吗？"))return;
        Save();Work("准备下载…",()=>Update.Fetch(r,Status),"已安装 LMB "+r.tag_name,true);
    }
    void Manual(string reason){
        Render(11);
        if(Yes(reason+"\n\n项目地址\n"+Core.Site+"/releases\n\n手动下载通用版 ZIP 或全部分卷。现在选择本地安装包吗？"))Try(ManualFile);
    }
    void ManualFile(){
        string f=PickFile("LMB 通用安装包|*.zip;*.zip.001");
        if(f==null||!Yes(warning+"\n请确认包来自原项目。是否安装？\n"+f))return;
        Save();Work("正在校验并安装…",()=>Update.Install(f),"本地安装完成",true);
    }
    void Help(){
        var raw=Core.Text(Core.P("readme.md"));
        if(raw.Length==0)throw new IOException("未找到 readme.md。");
        var tools=Row(Link("复制全文",()=>Clipboard.SetText(raw)),Link("原项目  ↗",()=>Open(Core.Site)));
        content.Children.Add(Pair(Txt("readme.md",13,muted),tools));
        var body=new StackPanel();
        foreach(var l in raw.Split('\n')){
            var t=l.Trim();if(t=="")continue;
            bool h=t.StartsWith("#");var block=Txt(t.TrimStart('#',' ').Replace("**","").Replace("\u0060",""),h?(t.StartsWith("##")?18:22):14,h?teal:fg,h);
            block.Margin=new Thickness(0,h?14:3,0,h?7:3);block.LineHeight=h?31:24;body.Children.Add(block);
        }
        content.Children.Add(Box(body));
    }
}
}
