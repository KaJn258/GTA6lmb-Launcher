using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

internal sealed class Wizard {
    public readonly Window Window;
    readonly TextBox folder;
    readonly TextBlock details;
    readonly Button go,browse;
    readonly TextBlock heading,size,note,complete;
    readonly Border track,bar;
    string installed,backup;
    bool working,automatic;
    T Find<T>(string key)where T:class{return (T)Window.FindName(key);}
    public Wizard(){
        using(var s=Upgrade.Resource("ui"))Window=(Window)XamlReader.Load(s);
        using(var s=Upgrade.Resource("coast"))if(s!=null){
            var img=new BitmapImage();
            img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=s;img.EndInit();
            Find<Image>("Coast").Source=img;
        }
        folder=Find<TextBox>("Folder");go=Find<Button>("Go");browse=Find<Button>("Browse");
        details=Find<TextBlock>("Details");heading=Find<TextBlock>("Heading");size=Find<TextBlock>("Size");
        note=Find<TextBlock>("Note");complete=Find<TextBlock>("Complete");
        track=Find<Border>("Track");bar=Find<Border>("Bar");
        folder.Text=Upgrade.Detect(AppDomain.CurrentDomain.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"));
        folder.ToolTip="可粘贴 v1.2.3.3 安装路径，也可将原启动器或安装文件夹拖到这里。";
        folder.AllowDrop=true;
        folder.PreviewDragOver+=(s,e)=>{
            e.Effects=!working&&installed==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
        };
        folder.PreviewDrop+=(s,e)=>{
            var names=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(!working&&installed==null&&names!=null&&names.Length==1)
                folder.Text=File.Exists(names[0])?Path.GetDirectoryName(names[0]):names[0];
            e.Handled=true;
        };
        folder.TextChanged+=(s,e)=>{if(!working&&installed==null)Status();};
        Status();
        browse.Click+=(s,e)=>Browse();
        go.Click+=(s,e)=>Begin();
        Window.Closing+=(s,e)=>{if(working)e.Cancel=true;};
    }
    void Status(){
        if(String.IsNullOrWhiteSpace(folder.Text)){size.Text="请选择原安装文件夹";return;}
        try{Upgrade.Validate(folder.Text);size.Text="已识别 v1.2.3.3";}
        catch{size.Text="请检查安装目录";}
    }
    void Warn(string s){MessageBox.Show(Window,s,"GTA6lmb  ·  安装更新",MessageBoxButton.OK,MessageBoxImage.Information);}
    void Browse(){
        try{
            if(installed!=null){Process.Start(new ProcessStartInfo(backup){UseShellExecute=true});return;}
            using(var dialog=new Forms.FolderBrowserDialog()){
                dialog.Description="请选择 v1.2.3.3 的安装目录。";
                dialog.ShowNewFolderButton=false;
                if(Directory.Exists(folder.Text))dialog.SelectedPath=folder.Text;
                if(dialog.ShowDialog()==Forms.DialogResult.OK)folder.Text=dialog.SelectedPath;
            }
        }catch(Exception e){Warn(e.Message);}
    }
    void Progress(int value,string action){
        heading.Text=action;size.Text=value+"%";bar.Width=track.ActualWidth*value/100;
    }
    async void Begin(){
        if(working)return;
        if(installed!=null){
            try{
                Process.Start(new ProcessStartInfo(Path.Combine(installed,Upgrade.Current)){WorkingDirectory=installed,UseShellExecute=true});
                Window.Close();
            }catch(Exception ex){Warn(ex.Message);}
            return;
        }
        string path;
        try{path=Upgrade.Validate(folder.Text);}
        catch(Exception ex){Warn(ex.Message);return;}

        working=true;folder.IsReadOnly=true;folder.Text=path;
        string initial=note.Text;
        go.IsEnabled=browse.IsEnabled=false;go.Content="正在升级";
        details.Visibility=Visibility.Collapsed;track.Visibility=Visibility.Visible;bar.Width=0;
        note.Text="正在备份和校验文件，请保持安装目录可用。";
        string error=null;
        try{
            backup=await Task.Run(()=>Upgrade.Apply(path,(n,m)=>Window.Dispatcher.Invoke(()=>Progress(n,m))));
            installed=path;
        }catch(Exception ex){error=ex.Message;}
        finally{
            working=false;go.IsEnabled=browse.IsEnabled=true;track.Visibility=Visibility.Collapsed;
        }
        if(error!=null){
            heading.Text="v1.2.3.3 安装目录";go.Content="安装更新";folder.IsReadOnly=false;note.Text=initial;
            details.Visibility=Visibility.Visible;Status();
            Warn("未完成升级。\n"+error);return;
        }
        heading.Text="升级完成";size.Text="GTA6lmb  v1.2.3.4";browse.Content="查看备份";
        folder.ToolTip=path;go.Content="打开启动器";complete.Visibility=Visibility.Visible;
        complete.Text="已保留现有键位、存档、缓存、路径和画质配置。";
        note.Text="原桌面快捷方式仍可使用，会打开 v1.2.3.4。\n左下角会显示「v1.2.3.4」。";
        if(automatic)Begin();
    }
    async void FromLauncher(string path,int pid){
        working=true;folder.Text=path;folder.IsReadOnly=true;go.IsEnabled=browse.IsEnabled=false;
        heading.Text="等待启动器退出";
        try{
            await Task.Run(()=>{
                Process parent;
                try{parent=Process.GetProcessById(pid);}catch(ArgumentException){return;}
                using(parent){
                    if(!parent.WaitForExit(20000))throw new IOException("旧启动器尚未退出。请关闭后再点击安装更新。");
                }
            });
            automatic=true;
        }catch(Exception ex){Warn(ex.Message);}
        finally{
            working=false;folder.IsReadOnly=false;go.IsEnabled=browse.IsEnabled=true;
            heading.Text="v1.2.3.3 安装目录";
        }
        if(automatic)Begin();
    }
    [STAThread] static int Main(string[] args){
        try{
            var app=new Application();var wizard=new Wizard();
            int pid;
            if(args.Length==3&&args[0]=="--launcher-update"&&Int32.TryParse(args[1],out pid)&&pid>0)
                wizard.Window.ContentRendered+=(s,e)=>{
                    if(!wizard.working&&!wizard.automatic)wizard.FromLauncher(args[2],pid);
                };
            return app.Run(wizard.Window);
        }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"GTA6lmb");return 1;}
    }
}
