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
        string card=Neural.Card(hardware),mode=Neural.Mode(c);
        bool match=card!="";
        var picker=ListBoxFor(new[]{"关闭","自动开启","进游戏后手动开启","白屏排查 · 暂停插帧"},Array.IndexOf(Neural.Modes,mode),i=>{
            if(i>0&&Config.Legacy(c.Mode)){
                Alert("请先把下方「帧生成实现」切换到 LMB 原生，再开启神经渲染。");Render(tab,true);return;
            }
            SetVisual("zexpro_nr",Neural.Modes[i]);
        },215);
        picker.IsEnabled=match||mode!="off";
        string about=!match?"当前未识别到支持的 RTX 20 / 30 / 40 / 50 系列，神经渲染已暂停。":
          mode=="off"?"适配 RTX "+card+" 系列。使用 LMB 原生与 DLSS 超分。按 Home 打开插件，Shift + Home 打开 ReShade。":
          Config.Legacy(c.Mode)?"请切回下方的 LMB 原生，或在右侧关闭神经渲染。":
          mode=="manual"?"启动时只载入插件。进入可操作场景后按 Home，在插件面板开启神经渲染。保留原插帧设置。":
          mode=="diagnose"?"启动时使用 DLSS 超分，临时停用插帧、MFG 和帧变形。切回自动开启即可恢复。":
          "RTX "+card+" 系列 · 跳过 CPU 检测阶段，游戏启动时开启。保留 DLSS 光线重建和插帧选择。按 Home 进行调节。";
        content.Children.Add(Item("DLSS 5 神经渲染    ·    zeXPro 1.0.8",about,picker));
        if(mode!="off"&&match){
            bool offline=c.Prefs.Read("nr_online","off")!="on";
            content.Children.Add(Item("跳过 ReShade 联网检查","减少启动白屏。仅本次加载的副本跳过版本查询，保留插件原件和启动器更新功能。",Toggle(offline,()=>SetVisual("nr_online",offline?"on":"off"))));
            Hint("仅限离线单机。若插件保护机制暂停了神经渲染，可在画面稳定后按 Home 检查状态。已有其他代理时请先还原。");
        }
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
            Status(Neural.Mode(c)!="off"&&!c.Radeon(hardware)?"正在校验并准备 zeXPro 神经渲染组件…":"正在启动，首次编译着色器可能需要几分钟…");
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
