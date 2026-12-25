using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Text.RegularExpressions;

namespace KaJn {
// NVIDIA 的 nvngx_update.exe 由游戏进程（NGX / Streamline / DLSS）启动；游戏异常退出或被强杀后
// 它们可能残留在后台并持有驱动/NGX 句柄，让下一次启动卡在初始化（VODKA 同样遇到过）。
// 启动前与退出后只清理“孤儿” updater（父进程已不存在或 PID 被复用），不影响正在运行的游戏。
internal static class NgxUpdater {
    static readonly Regex EngineName=new Regex(@"^larp(-znver5)?(-cn)?$",RegexOptions.IgnoreCase);
    public static int Clean(){
        int killed=0;
        try{
            var items=new List<Tuple<int,int,DateTime>>();
            using(var searcher=new ManagementObjectSearcher("SELECT ProcessId,ParentProcessId,CreationDate FROM Win32_Process WHERE Name='nvngx_update.exe'")){
                foreach(ManagementObject mo in searcher.Get())using(mo){
                    try{
                        int pid=Convert.ToInt32(mo["ProcessId"]),ppid=Convert.ToInt32(mo["ParentProcessId"]);
                        DateTime created=DateTime.MinValue;
                        try{if(mo["CreationDate"]!=null)created=ManagementDateTimeConverter.ToDateTime(mo["CreationDate"].ToString());}catch{}
                        items.Add(Tuple.Create(pid,ppid,created));
                    }catch{}
                }
            }
            foreach(var it in items){
                bool orphan=false;
                Process parent=null;
                try{parent=Process.GetProcessById(it.Item2);}
                catch(ArgumentException){orphan=true;}
                catch(Exception){}
                if(parent!=null)using(parent){
                    try{
                        DateTime ps=parent.StartTime;
                        if(ps>DateTime.MinValue&&it.Item3>DateTime.MinValue&&ps>it.Item3.AddSeconds(1))orphan=true;
                        if(!orphan&&EngineName.IsMatch(parent.ProcessName))orphan=false;
                    }catch{/* 取不到父进程启动时间时保守不杀 */}
                }
                // 父进程就是我们刚结束的引擎但进程号可能仍短暂存在：引擎已退出则由 Core.Run 返回，父进程必然不可用。
                if(!orphan)continue;
                try{
                    using(var victim=Process.GetProcessById(it.Item1)){
                        victim.Kill();
                        killed++;
                    }
                }catch{}
            }
        }catch{}
        return killed;
    }
}
}
