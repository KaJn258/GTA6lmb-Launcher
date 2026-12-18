using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KaJn {
internal sealed class GameSession:IDisposable {
    readonly string token=Guid.NewGuid().ToString("N");
    readonly EventWaitHandle stop,force;
    internal bool Stopping,AllowForce;
    internal GameSession(){
        stop=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\KaJnStop-"+token);
        force=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\KaJnForce-"+token);
    }
    internal void Run(ProcessStartInfo info,string log){
        info.EnvironmentVariables["KAJN_SESSION"]=token;
        Neural.Prepare(info.EnvironmentVariables["KAJN_NR"],info.EnvironmentVariables["KAJN_NR_BUILD"],info.EnvironmentVariables["KAJN_NR_BIN"]);
        try{
            if(!stop.WaitOne(0)){
                try{Core.Run(info,log);}
                catch(IOException){if(!stop.WaitOne(0))throw;}
            }
        }finally{
            // Files can remain mapped briefly during DXGI teardown.
            for(int retry=0;;retry++){
                try{Neural.Restore();break;}
                catch(IOException ex){
                    int code=ex.HResult&65535;
                    if(retry>=6||(code!=32&&code!=33))throw;
                    Thread.Sleep(120);
                }
            }
        }
    }
    internal void Request(bool hard){
        Stopping=true;
        stop.Set();if(hard)force.Set();
    }
    public void Dispose(){stop.Dispose();force.Dispose();}
}
internal partial class MainWindow {
    Button play,helpButton;
    GameSession game;
    void NeuralOptions(){
        string card=Neural.Card(hardware),build=Neural.ResolveBuild(c,card);
        bool legacy=Config.Legacy(c.Mode),supported=card!=""&&!c.Radeon(hardware);
        Section("原生 DLSS 5 神经渲染",Link("恢复默认参数",()=>{
            foreach(var f in c.Fields.Where(x=>x.Key.StartsWith("dlss_nr_")))f.Value=f.Items[0];
            AutoSave(true);
        }));
        string label=!supported?"当前显卡或兼容模式不支持神经渲染。":
            "RTX "+card+" 系列  ·  "+(build=="standard"?"标准":"FP16")+"  ·  "+Neural.SelectModelFile(build,card);
        bool found=supported&&Neural.HasModel(build,card);
        content.Children.Add(Item(hardware.Gpu==""?"显卡检测":hardware.Gpu,label,
            Txt(!supported?"已暂停":!found?"未找到模型":legacy?"已暂停":"模型文件就绪",13,found&&!legacy?teal:"#FFC581")));
        if(legacy)content.Children.Add(Item("正在使用旧代理","神经渲染已暂停，保留已保存的参数。",Link("切换帧生成实现  ›",()=>Render(2))));
        else if(supported)Hint("启用后下次启动使用 DLSS 或 DLSS 光线重建。恢复默认参数会保留总开关，模型精度恢复为自动。");
    }
    void GameButton(string label,string color,bool enabled){
        play.Content=label;play.Background=C(color);play.Foreground=Brushes.White;play.IsEnabled=enabled;
    }
    async void ArmStop(GameSession session){
        await Task.Delay(2000);
        if(game!=session||session.Stopping)return;
        GameButton("■    关闭游戏","#B4414C",true);
        play.ToolTip="关闭本次游戏。请先完成存档。";
        Status("正在运行或载入游戏。可在此关闭本次游戏。");
    }
    async void StopGame(){
        var session=game;
        if(session==null||!play.IsEnabled)return;
        if(session.AllowForce){
            session.Request(true);
            GameButton("正在结束…","#596979",false);
            Status("已请求强制结束本次游戏。");
            await Task.Delay(4000);
            if(game==session){
                GameButton("重试关闭","#A33746",true);
                Status("游戏仍未确认退出。可重试关闭，或查看日志目录中的 launch.log。");
            }
            return;
        }
        if(session.Stopping)return;
        session.Request(false);
        GameButton("正在关闭…","#596979",false);
        Status("已请求游戏正常退出，正在等待关闭…");
        await Task.Delay(6500);
        if(game!=session)return;
        session.AllowForce=true;
        GameButton("强制关闭","#A33746",true);
        play.ToolTip="仅当游戏无响应时使用，未保存的进度会丢失。";
        Status("游戏尚未退出。强制关闭会丢失未保存的进度，请勿在存档时使用。");
    }
    async Task RunGame(ProcessStartInfo info,string log){
        var session=new GameSession();
        busy=true;game=session;
        try{
            menu.IsEnabled=false;helpButton.IsEnabled=false;
            foreach(UIElement item in content.Children.Cast<UIElement>().Skip(1))item.IsEnabled=false;
            scroll.ScrollToTop();
            GameButton("正在启动…","#586774",false);
            Status(Neural.Active(c,hardware)?"正在校验并准备原生 DLSS 5 神经渲染模型…":"正在启动，首次编译着色器可能需要几分钟…");
            ArmStop(session);
            await Task.Run(()=>session.Run(info??c.Launch(hardware),log));
        }finally{
            game=null;session.Dispose();menu.IsEnabled=true;busy=false;
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            foreach(UIElement item in content.Children)item.IsEnabled=true;
            helpButton.IsEnabled=true;play.IsEnabled=true;play.Background=C(teal);play.Foreground=C("#072326");
            play.Content="▶    开始游戏";play.ToolTip=null;
        }
    }
}
}
