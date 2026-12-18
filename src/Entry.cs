using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("GTA6lmb启动器v1.2.4.7")]
[assembly: AssemblyCompany("KaJn")]
[assembly: AssemblyVersion("1.2.4.7")]
class Entry {
    [STAThread] static void Main(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        try{Process.Start(new ProcessStartInfo(Path.Combine(root,"GTA6lmb启动器v1.2.3.exe")){WorkingDirectory=root});}
        catch(Exception e){MessageBox.Show(e.Message,"GTA6lmb启动器v1.2.4.7");}
    }
}
