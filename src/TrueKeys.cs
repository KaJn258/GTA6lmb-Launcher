using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace KaJn {
// TrueKeys 0.6.2 汉化版组件：随包放在 KaJn\truekeys，启用时按官方安装方式接管游戏目录的
// FidelityFX 加载器；原加载器保留为 amd_fidelityfx_loader_xbox_original.dll，可随时卸载恢复。
internal static class TrueKeys {
    public const string Dir=@"KaJn\truekeys";
    public static string Folder{get{return Core.P(Dir);}}
    public static string Store(string name){return Path.Combine(Folder,name);}
    public static bool StoreReady(){
        foreach(string n in new[]{"truekeys.exe","truekeys.dll","truekeys.ini","input_icons_truekeys.gfx"})
            if(!File.Exists(Store(n)))return false;
        return true;
    }
    static string Loader(Config c){return Path.Combine(c.GameFolder,"amd_fidelityfx_loader_xbox.dll");}
    static string Original(Config c){return Path.Combine(c.GameFolder,"amd_fidelityfx_loader_xbox_original.dll");}
    public static bool Installed(Config c){
        try{
            if(String.IsNullOrEmpty(c.GameFolder)||!StoreReady())return false;
            return File.Exists(Loader(c))&&Core.Hash(Loader(c))==Core.Hash(Store("truekeys.dll"));
        }catch(Exception){return false;}
    }
    static void Require(Config c){
        if(!StoreReady())throw new IOException("TrueKeys 组件不完整（KaJn\\truekeys）。请重新解压完整发布包。");
        if(String.IsNullOrEmpty(c.GameFolder)||!Config.ValidGame(c.GameFolder))throw new IOException("请先选择包含 MicrosoftGame.config 的游戏目录。");
    }
    public static void Install(Config c){
        Require(c);
        string loader=Loader(c),original=Original(c),dll=Store("truekeys.dll");
        if(File.Exists(loader)&&Core.Hash(loader)!=Core.Hash(dll)&&!File.Exists(original))
            File.Copy(loader,original,true);
        File.Copy(dll,loader,true);
        string ini=Path.Combine(c.GameFolder,"truekeys.ini");
        if(!File.Exists(ini))File.Copy(Store("truekeys.ini"),ini,true);
        File.Copy(Store("input_icons_truekeys.gfx"),Path.Combine(c.GameFolder,"input_icons_truekeys.gfx"),true);
    }
    public static void Uninstall(Config c){
        if(String.IsNullOrEmpty(c.GameFolder)||!Directory.Exists(c.GameFolder))throw new IOException("请先选择游戏目录。");
        string loader=Loader(c),original=Original(c);
        if(StoreReady()&&File.Exists(loader)&&File.Exists(original)&&Core.Hash(loader)==Core.Hash(Store("truekeys.dll")))
            File.Copy(original,loader,true);
        string ini=Path.Combine(c.GameFolder,"truekeys.ini");
        if(File.Exists(ini)){
            File.Copy(ini,Path.Combine(c.GameFolder,"truekeys.ini.disabled"),true);
            File.Delete(ini);
        }
        string gfx=Path.Combine(c.GameFolder,"input_icons_truekeys.gfx");
        if(File.Exists(gfx))File.Delete(gfx);
    }
    // 以只开按键页的方式启动汉化版原生界面；game_folder 指向 truekeys.ini 所在目录（已安装时是游戏目录）。
    public static void OpenEditor(Config c){
        if(!StoreReady())throw new IOException("TrueKeys 组件不完整（KaJn\\truekeys）。请重新解压完整发布包。");
        string data=Store("truekeys-data");
        Directory.CreateDirectory(data);
        string folder=Installed(c)?c.GameFolder:Folder;
        string settings=Path.Combine(data,"settings.ini");
        var lines=new List<string>();bool wrote=false;
        if(File.Exists(settings)){
            foreach(string line in File.ReadAllLines(settings)){
                if(Regex.IsMatch(line,@"^\s*game_folder\s*=")){
                    if(!wrote){lines.Add("game_folder = "+folder);wrote=true;}
                }else lines.Add(line);
            }
        }
        if(!wrote)lines.Add("game_folder = "+folder);
        Core.Write(settings,String.Join("\r\n",lines)+"\r\n");
        var psi=new ProcessStartInfo(Store("truekeys.exe")){
            WorkingDirectory=Folder,UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
        };
        psi.EnvironmentVariables["TRUEKEYS_BINDINGS_ONLY"]="1";
        var p=Process.Start(psi);
        if(p==null)throw new IOException("无法启动 TrueKeys。");
        try{p.StandardInput.Close();}catch(Exception){}
        p.OutputDataReceived+=(s,e)=>{};
        p.ErrorDataReceived+=(s,e)=>{};
        p.BeginOutputReadLine();p.BeginErrorReadLine();
    }
}
}
