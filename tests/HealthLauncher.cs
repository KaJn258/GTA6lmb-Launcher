// Minimal stand-in launcher for the standalone updater integration tests.
// Writes the startup health marker the real launcher writes from Program.Main.
// KAJN_SKIP_HEALTH=1 simulates a launcher that fails to start; --hold keeps
// the process alive so the affected-process guard can be exercised.
using System;
using System.IO;
using System.Threading;
internal static class HealthLauncher {
    static int Main(string[] args) {
        try{
            string root=AppDomain.CurrentDomain.BaseDirectory;
            if(args.Length>0&&args[0]=="--hold"){
                for(int i=0;i<600;i++)Thread.Sleep(100);
                return 0;
            }
            if(args.Length==2&&args[0]=="--health"&&
               Environment.GetEnvironmentVariable("KAJN_SKIP_HEALTH")!="1"){
                Directory.CreateDirectory(Path.Combine(root,"KaJn","update"));
                File.WriteAllText(Path.Combine(root,"KaJn","update","health-"+args[1]),DateTime.UtcNow.ToString("o"));
            }
            return 0;
        }catch{return 1;}
    }
}
