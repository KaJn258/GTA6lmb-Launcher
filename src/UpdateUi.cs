using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KaJn {
// Cross-version incremental update UI. The remote COMPLETE manifest is the
// target state; every version can update directly to the latest one.
internal partial class MainWindow {
    bool cvChecking,cvApplying;
    string cvText="点击「检查更新」，获取已签名的最新版完整文件清单。";
    string cvStage="尚未开始下载。",cvNotes="";
    VersionManifest cvManifest;
    UpdatePlan cvPlan;
    InstalledState cvState;
    byte[] cvSigned;
    CancellationTokenSource cvCancel;
    TextBlock cvProgressBlock;

    InstalledState CrossVersionState() {
        var s=LocalState.Load();
        if(s!=null)return s;
        MigrationReport report;
        return LocalState.Migrate(LauncherUpdate.Current.ToString(),out report);
    }
    string CurrentVersion(){return cvState!=null?cvState.version:LauncherUpdate.Current.ToString();}
    void NavDot() {
        if(launcherNav!=null)launcherNav.Text=tabs[12]+(cvPlan!=null&&cvPlan.Downloads.Any()?"  •":"");
    }
    async void CheckCrossVersion(bool manual) {
        if(cvChecking||cvApplying||busy)return;
        cvChecking=true;
        cvText="正在获取并验证已签名的完整文件清单…";
        if(tab==12)Render(12,true);
        try{
            byte[] signed=await Task.Run(()=>ManifestReader.CheckBytes());
            if(!IsLoaded)return;
            var m=ManifestReader.Parse(signed);
            var state=await Task.Run(()=>CrossVersionState());
            var plan=await Task.Run(()=>UpdatePlan.Build(m,state,Core.Root,false));
            cvSigned=signed;cvManifest=m;cvState=state;cvPlan=plan;cvNotes=m.notes??"";
            bool up=Core.CompareVersion(m.version,state.version)>0;
            cvText=!up?"当前已是最新版 v"+m.version+"。存档、模组、路径与用户配置均保持不变。":
                "可跨版本直接更新至 v"+m.version+"（无需依次安装历史补丁，也不会重新下载完整整合包）。"+
                "\n"+plan.Summary();
            if(plan.Warnings.Count>0)cvText+="\n"+String.Join("\n",plan.Warnings.Take(4));
            if(!up)cvText="当前已是最新版 v"+m.version+"。";
            if(manual)Status(up?"发现新版本 v"+m.version+"，在「检查更新」查看详情。":"已是最新版本。");
        }catch(Exception e){
            cvText="未能验证在线完整文件清单，当前版本仍可正常使用。";
            if(manual)Status(cvText+" "+e.GetBaseException().Message);
        }finally{
            cvChecking=false;
            if(tab==12&&!busy&&IsLoaded)Render(12,true);
            NavDot();
        }
    }
    async void ApplyCrossVersion(bool repair) {
        if(cvApplying||busy)return;
        var active=UpdateTransaction.Active();
        if(active!=null&&!UpdateTransaction.Finished(active)){
            Alert("检测到上次未完成的事务，将先由独立更新程序恢复或回滚，本次操作已取消。");
            UpdateTransaction.Recover();return;
        }
        busy=true;shell.IsEnabled=false;
        try{
            byte[] signed=cvSigned;
            VersionManifest m=cvManifest;
            if(m==null||signed==null){
                cvStage="正在获取并验证完整文件清单…";Status(cvStage);
                signed=await Task.Run(()=>ManifestReader.CheckBytes());
                m=ManifestReader.Parse(signed);
                cvSigned=signed;cvManifest=m;cvNotes=m.notes??"";
            }
            var state=await Task.Run(()=>CrossVersionState());
            cvState=state;
            var plan=await Task.Run(()=>UpdatePlan.Build(m,state,Core.Root,repair));
            cvPlan=plan;
            if(!plan.Downloads.Any()){
                cvStage=repair?"检查完成：未发现缺失或损坏的受管理文件。":"已是最新版本，无需下载。";
                Status(cvStage);return;
            }
            string title=repair?"检查与修复":"跨版本增量更新";
            if(!Yes(title+"\n\n当前  v"+state.version+"    →    目标  v"+m.version+
                "\n"+plan.Summary()+"\n\n更新日志\n"+m.notes+
                "\n\n用户配置按字段保留，存档、模组、路径与画面设置不会改动；安装前会备份，失败自动回滚。\n请先退出游戏。是否继续？")){
                cvStage="已取消，未更改任何文件。";Status(cvStage);return;
            }
            string temp=Core.P(@"KaJn\update\tmp-"+Guid.NewGuid().ToString("N"));
            cvCancel=new CancellationTokenSource();
            cvApplying=true;
            var source=new HttpRangeSource(m);
            await Task.Run(()=>ResourceFetcher.Fetch(plan,temp,source,p=>{
                string line=p.Stage+"    "+(p.Done/1048576.0).ToString("0.0")+" / "+
                    (p.Total/1048576.0).ToString("0.0")+" MB    "+
                    (p.Speed/1048576.0).ToString("0.00")+" MB/s    文件 "+p.Files+"/"+p.TotalFiles+
                    (String.IsNullOrEmpty(p.Current)?"":"\n当前文件："+p.Current);
                Dispatcher.BeginInvoke(new Action(()=>{
                    cvStage=line;if(cvProgressBlock!=null)cvProgressBlock.Text=line;
                }));
            },cvCancel.Token,ResourceFetcher.Concurrency));
            cvStage="全部资源已通过 SHA-256 校验，正在写入更新事务…";Status(cvStage);
            var tx=UpdateTransaction.Begin(m,plan,state,signed,temp);
            UpdateTransaction.Stage(tx,Stages.Verified);
            UpdateTransaction.Launch(tx);
            Status("已启动独立更新程序，启动器即将重启并完成安装。");
            Close();return;
        }catch(Exception e){
            cvStage="更新未完成，安装目录未被修改："+e.GetBaseException().Message;
            Status(cvStage);
            Alert("更新未完成，当前版本仍可使用。\n"+e.GetBaseException().Message+
                "\n\n已校验的资源保留在缓存中，可在重试时复用。");
        }finally{
            cvApplying=false;cvCancel=null;busy=false;shell.IsEnabled=true;
            if(tab==12&&IsLoaded)Render(12,true);
        }
    }
    void CancelCrossVersion() {
        var cts=cvCancel;
        if(cts!=null){cts.Cancel();cvStage="正在取消下载…";Status(cvStage);}
    }
    void CrossVersionNotes() {
        if(cvManifest==null){Alert("请先检查更新。");return;}
        Alert("v"+cvManifest.version+" 更新日志\n\n"+cvNotes+"\n\n"+
            (cvPlan==null?"":cvPlan.Summary()));
    }
    void CrossVersionSection() {
        Section("跨版本增量更新");
        var check=Btn(cvChecking?"检查中…":"检查更新",()=>CheckCrossVersion(true),true);
        check.IsEnabled=!cvChecking&&!cvApplying;
        content.Children.Add(Item("GTA6lmb    v"+CurrentVersion(),cvText,
            Row(Link("发布页  ↗",()=>Open(LauncherUpdate.Home+"/releases")),Gap(),check)));
        if(cvManifest!=null){
            var details=Column(
                Txt("最新版    v"+cvManifest.version,17,teal,true),
                Gap(1,7),
                Txt(cvPlan==null?"":cvPlan.Summary(),13,muted),
                Gap(1,5),
                Txt(cvNotes,13,muted),
                Gap(1,13),
                Row(Btn(cvApplying?"正在更新…":"更新到最新版",()=>ApplyCrossVersion(false),true),Gap(),
                    Btn("检查与修复",()=>ApplyCrossVersion(true)),Gap(),
                    Link("查看更新日志  ›",CrossVersionNotes)));
            content.Children.Add(Box(details,"#132C33",17));
            if(cvPlan!=null&&cvPlan.Warnings.Count>0)
                foreach(string w in cvPlan.Warnings.Take(6))content.Children.Add(Box(Txt(w,13,"#FFC581"),"#132C33",13));
        }
        cvProgressBlock=Txt(cvStage,13,muted);
        cvProgressBlock.LineHeight=22;
        var cancel=Btn("取消下载",CancelCrossVersion);
        cancel.IsEnabled=cvApplying;
        var repair=Btn("检查与修复",()=>ApplyCrossVersion(true));
        repair.IsEnabled=!cvApplying;
        content.Children.Add(Box(Column(
            Row(Txt("下载与安装进度",15,fg,true),Gap(20),cancel),
            Gap(1,9),cvProgressBlock,Gap(1,11),
            Row(Link("查看更新日志  ›",CrossVersionNotes),Gap(),repair,
                Gap(),Link("更新事务目录  ↗",()=>Folder(Core.P(@"KaJn\update"))))),card,17));
        content.Children.Add(Item("启动时自动检查","只在后台比对完整文件清单，下载与安装始终需要你确认。",
            Toggle(c.Prefs.Read("launcher_auto","on")=="on",()=>SetVisual("launcher_auto",c.Prefs.Read("launcher_auto","on")=="on"?"off":"on"))));
        Hint("任意受支持的历史版本都可直接升到最新版。仅下载发生变化的文件，逐个校验 SHA-256；独立更新程序负责备份、替换、清理废弃文件与失败回滚，配置文件按字段迁移以保留你的设置。");
    }
}
}
