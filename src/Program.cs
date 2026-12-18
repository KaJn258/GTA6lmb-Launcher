using System;
using System.Threading;
using System.Windows;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace KaJn {
internal static class Program {
    [STAThread] static int Main(string[] args){
        try{
            Directory.SetCurrentDirectory(Core.Root);
            using(var guard=new Mutex(false,@"Local\KaJn-LMB-"+Core.Root.ToUpperInvariant().GetHashCode())){
                try{if(!guard.WaitOne(0)){MessageBox.Show("此目录的启动器已经打开。",Core.Name);return 0;}}
                catch(AbandonedMutexException){}
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.GetBaseException().Message,Core.Name);e.Handled=true;};
                if(args.Length==2&&args[0]=="--health"){
                    // Startup health check: confirm the transaction only after the launcher is alive.
                    try{
                        string id=args[1];
                        if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9a-f]{32}\z"))
                            throw new IOException("健康检查参数无效。");
                        System.IO.File.WriteAllText(Core.P(@"KaJn\update\health-"+id),DateTime.UtcNow.ToString("o"));
                        UpdateTransaction.Confirm(id);
                    }catch(Exception e){System.IO.File.WriteAllText(Core.P(@"KaJn\launcher-error.log"),e.ToString());}
                }else UpdateTransaction.Recover();
                if(args.Length==1&&args[0]=="--preview"){
                    var w=new MainWindow(true);
                    foreach(int tab in new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13}){
                        w.Render(tab);
                        var panel=(FrameworkElement)w.Content;
                        Preview(panel,1140,790,tab.ToString());
                    }
                    var dialog=w.PreviewHeap();
                    dialog.Measure(new Size(529,double.PositiveInfinity));
                    Preview(dialog,529,(int)Math.Ceiling(dialog.DesiredSize.Height),"heap");
                    return 0;
                }
                app.Run(new MainWindow());return 0;
            }
        }catch(Exception e){
            File.WriteAllText(Core.P(@"KaJn\launcher-error.log"),e.ToString());
            if(args.Length==0)MessageBox.Show("启动器无法启动。\n"+e.GetBaseException().Message,Core.Name);
            return 1;
        }
    }
    static void Preview(FrameworkElement panel,int width,int height,string name){
        panel.Measure(new Size(width,height));panel.Arrange(new Rect(0,0,width,height));panel.UpdateLayout();
        var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(panel);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory(Core.P(@"KaJn\preview"));
        using(var fs=File.Create(Core.P(@"KaJn\preview\"+name+".png")))encoder.Save(fs);
    }
}
}
