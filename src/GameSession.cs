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
        Neural.Prepare(info.EnvironmentVariables["KAJN_NR"],info.EnvironmentVariables["KAJN_NR_CARD"]);
        try{
            if(!stop.WaitOne(0)){
                try{NgxUpdater.Clean();}catch(Exception){}
                try{Core.Run(info,log);}
                catch(IOException){if(!stop.WaitOne(0))throw;}
            }
        }finally{
            // 游戏退出（含强杀/崩溃）后 nvngx_update.exe 可能残留并持有驱动句柄，阻塞下一次启动。
            try{NgxUpdater.Clean();}catch(Exception){}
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
        string card=Neural.Card(hardware);
        bool gpu=card!=""&&!c.Radeon(hardware);
        bool model=File.Exists(Core.P(@"bin\dlss\nvngx_dlssnr.dll"));
        bool on=c.Get("dlss_nr")!=null&&c.Get("dlss_nr").Value=="on";
        string about=!gpu?"当前未识别到受支持的 NVIDIA RTX 20 / 30 / 40 / 50 系列显卡，或正在使用 AMD 兼容模式。":
            !model?"缺少 bin\\dlss\\nvngx_dlssnr.dll。请重新解压完整发布包后再开启。":
            on?"已开启：由 LMB 0.8.1 原生 NGX 接口加载 nvngx_dlssnr.dll，对 DLSS 画面做神经重光照。需要 DLSS 超分，重启游戏生效。":
            "默认关闭。开启后使用 LMB 0.8.1 原生 NGX 接口与随包 nvngx_dlssnr.dll 做神经重光照；强度、结构、色调、肤色、模型与遮罩可在下方调整，重启生效。";
        content.Children.Add(Item("DLSS 5 神经渲染    ·    LMB 0.8.1 原生",about,
            Txt(!gpu?"不可用":!model?"缺少模型":on?"已开启":"未开启",13,!gpu||!model?"#FFC581":teal)));
        Hint("0.8.1 上游已内置 DLSS 5 神经渲染（dlss_nr / LARP_DLSS_NR），本包优先使用原生路径并内置 nvngx_dlssnr.dll，无需 ReShade 代理；旧 zeXPro 1.0.8 组件仅作回退保留。");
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
            Status(c.Get("dlss_nr")!=null&&c.Get("dlss_nr").Value=="on"&&File.Exists(Core.P(@"bin\dlss\nvngx_dlssnr.dll"))?"正在启动，DLSS 5 神经渲染由 LMB 0.8.1 原生接口加载…":"正在启动，首次编译着色器可能需要几分钟…");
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
