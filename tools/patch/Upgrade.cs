using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

[assembly:AssemblyTitle("GTA6lmb启动器 v1.2.4.0 启动器升级补丁")]
[assembly:AssemblyCompany("KaJn")]
[assembly:AssemblyProduct("GTA6lmb启动器")]
[assembly:AssemblyVersion("1.2.4.0")]
[assembly:AssemblyFileVersion("1.2.4.0")]

internal static class Upgrade {
    internal const string Mid="GTA6lmb启动器v1.2.2.exe", Old="GTA6lmb启动器v1.2.3.exe", Current="GTA6lmb启动器v1.2.3.exe";
    const string Retired="KaJn/zeXPro/zeXPro-v1.0.7.bin", Previous="KaJn/zeXPro/zeXPro-v1.0.8.bin";
    const string Manifest="KaJn/SHA256SUMS.txt";
    static readonly Encoding Utf=new UTF8Encoding(false,true);
    static string Hash(byte[] data){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
    }
    static string Digest(string file){
        using(var sha=SHA256.Create())using(var f=File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    internal static Stream Resource(string name){return typeof(Upgrade).Assembly.GetManifestResourceStream(name);}
    static void SafePath(string path){
        for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
            try{
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("升级文件位于链接或联接中，请选择实际安装目录。\n"+p);
            }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
    }
    static string FileAt(string root,string name){
        var path=Path.GetFullPath(Path.Combine(root,name));
        if(!path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)||name.Contains(':'))
            throw new InvalidDataException("升级清单中的路径异常。");
        SafePath(path);
        return path;
    }
    static string Normalize(string input){
        string path=input.Trim().Trim('"').Replace('/','\\').TrimEnd('\\');
        if(path.Length<=3||!Regex.IsMatch(path,@"^[a-zA-Z]:\\"))
            throw new IOException("请选择已安装 v1.2.3.4 的本地文件夹。");
        if(File.Exists(path)&&new[]{Old}.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase))
            path=Path.GetDirectoryName(path);
        path=Path.GetFullPath(path).TrimEnd('\\');
        if(!Directory.Exists(path)||path.Length<=3)throw new DirectoryNotFoundException("找不到该安装目录。");
        return path;
    }
    internal static string Validate(string raw){
        string root=Normalize(raw);
        string exe=FileAt(root,Current);
        if(!File.Exists(exe)||!File.Exists(FileAt(root,"bin/launch.ps1"))||!Directory.Exists(FileAt(root,"KaJn")))
            throw new IOException("请选择 v1.2.3.4 的启动器目录。");
        if(!File.ReadAllLines(FileAt(root,"BUILD.txt")).Any(l=>l.Trim()=="version=v0.6.3"))
            throw new IOException("此补丁只适用于 LMB v0.6.3。未更改任何文件。");
        if(File.Exists(FileAt(root,"KaJn/zeXPro/active.txt")))
            throw new IOException("zeXPro 仍在使用。请先通过原启动器恢复组件并正常退出。");
        string hash=Digest(exe);
        if(hash==Build.NewHash)throw new IOException("此目录已安装 v1.2.4.0。");
        if(hash!=Build.BaseHash)throw new IOException("此补丁仅适用于 v1.2.3.4。更早版本请先安装 v1.2.3.4 升级补丁，或使用完整安装包。");
        string alias=FileAt(root,"larp-launcher.exe");
        if(File.Exists(alias)&&Digest(alias)!=Build.AliasHash)
            throw new IOException("入口程序与 v1.2.3.4 不符，已停止更新。");
        string oldAddon=FileAt(root,Retired),previousAddon=FileAt(root,Previous);
        if(File.Exists(oldAddon)&&Digest(oldAddon)!=Build.OldAddon)
            throw new IOException("原插件已被手动修改，未覆盖。请先备份并还原原版插件。");
        if(File.Exists(previousAddon)&&Digest(previousAddon)!=Build.PreviousAddon)
            throw new IOException("检测到其他来源的同名 v1.0.8 文件，已停止更新。");
        string previousProxy=FileAt(root,"KaJn/zeXPro/ReShade64.bin");
        if(File.Exists(previousProxy)&&Digest(previousProxy)!=Build.PreviousProxy)
            throw new IOException("原 ReShade 组件已被手动修改，未移除。请先备份并还原。");
        return root;
    }
    static void CheckClosed(string root){
        foreach(string id in new[]{"GTA6lmb启动器v1.2.3","GTA6lmb启动器v1.2.2","GTA6lmb启动器v1.2.1","GTA6lmb启动器v1.2","GTA6lmb启动器v1.1","GTA6lmb启动器v1.0","kajn-heap","larp-launcher","larp","larp-cn","larp-znver5","larp-znver5-cn"})
            foreach(var p in Process.GetProcessesByName(id))using(p){
                string path=null;
                try{path=p.MainModule.FileName;}catch(InvalidOperationException){continue;}catch(System.ComponentModel.Win32Exception){}
                if(path==null || path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("请先退出游戏和启动器，再重试升级。\n"+id+".exe");
            }
    }
    internal static string Detect(string folder,string desktop,string programs){
        var list=new List<string>{folder};
        foreach(var entry in new[]{Old})try{
            string link=Path.Combine(desktop,Path.GetFileNameWithoutExtension(entry)+".lnk");
            if(File.Exists(link)){
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                string file=shell.CreateShortcut(link).TargetPath;
                if(Path.GetFileName(file).Equals(entry,StringComparison.OrdinalIgnoreCase))list.Add(Path.GetDirectoryName(file));
            }
        }catch{}
        list.Add(Path.Combine(programs,"GTA6lmb"));
        try{list.AddRange(Directory.GetDirectories(programs,"GTA6lmb (*)"));}catch{}
        foreach(var dir in list){
            try{if(File.Exists(Path.Combine(dir,Old)))return Validate(dir);}catch{}
        }
        return "";
    }
    static Dictionary<string,byte[]> Payload(){

        var data=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        using(var payload=Resource("files")){
            using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(payload)).Replace("-","").ToLowerInvariant()!=Build.ZipHash)
                throw new InvalidDataException("升级包校验失败，请重新获取文件。");
            payload.Position=0;
            using(var archive=new ZipArchive(payload,ZipArchiveMode.Read)){
            foreach(var e in archive.Entries){
                using(var stream=e.Open()){
                    var bytes=new byte[checked((int)e.Length)];
                    for(int pos=0;pos<bytes.Length;){
                        int got=stream.Read(bytes,pos,bytes.Length-pos);
                        if(got==0)throw new EndOfStreamException();
                        pos+=got;
                    }
                    data.Add(e.FullName,bytes);
                }
            }
            }
        }
        if(Hash(data[Current])!=Build.NewHash)throw new InvalidDataException("启动器文件不完整。");
        return data;
    }
    static string Decode(byte[] data){
        using(var sr=new StreamReader(new MemoryStream(data),Utf,true))return sr.ReadToEnd();
    }
    static void Personalize(string root,Dictionary<string,byte[]> files){
        // Preserve the hashes of unrelated installed files, including the optional v1.0 forwarding entry.
        string pathSum=FileAt(root,Manifest);
        string existing=File.Exists(pathSum)?File.ReadAllText(pathSum,Utf):Decode(files[Manifest]);
        var sums=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in existing.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            if(line.Length<67||!Regex.IsMatch(line,@"^[0-9a-fA-F]{64}  "))throw new InvalidDataException("本地校验表格式异常。");
            sums[line.Substring(66)]=line.Substring(0,64);
        }
        sums.Remove(Retired);
        sums.Remove(Retired.Replace('/','\\'));
        foreach(string removed in Build.Removed){
            sums.Remove(removed);
            sums.Remove(removed.Replace('/','\\'));
        }
        foreach(var pair in files)if(pair.Key!=Manifest)sums[pair.Key]=Hash(pair.Value);
        files[Manifest]=Utf.GetBytes(String.Join("\r\n",sums.Select(p=>p.Value+"  "+p.Key))+"\r\n");
    }
    sealed class Change{
        internal string Name,Dest,Saved,Temp,HashBefore,HashAfter;
        internal byte[] Data;
    }
    internal static string Apply(string raw,Action<int,string> report){
        string root=Validate(raw);
        using(var mutex=new Mutex(false,@"Local\KaJn-LMB-"+(root+"\\").ToUpperInvariant().GetHashCode())){
            bool locked=false;
            try{
                try{locked=mutex.WaitOne(0);}catch(AbandonedMutexException){locked=true;}
                if(!locked)throw new IOException("请退出此目录的启动器后重试。");
                CheckClosed(root);
                return Write(root,report);
            }finally{if(locked)mutex.ReleaseMutex();}
        }
    }
    static string Write(string root,Action<int,string> report){
        report(6,"正在验证原有版本和升级包");
        var data=Payload();
        Personalize(root,data);
        var id=Guid.NewGuid().ToString("N").Substring(0,10);
        var backup=FileAt(root,"KaJn/backups/upgrade-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id);
        var plan=new List<Change>();
        foreach(var pair in data.OrderBy(p=>(p.Key==Old||p.Key==Mid)?3:p.Key=="larp-launcher.exe"?2:p.Key==Current?1:0)){
            var dest=FileAt(root,pair.Key);
            if(Directory.Exists(dest))throw new IOException("目标文件与目录重名，请检查 "+dest);
            string prev=File.Exists(dest)?Digest(dest):null;
            string after=Hash(pair.Value);
            if(after==prev)continue;
            if(prev!=null&&(File.GetAttributes(dest)&FileAttributes.ReadOnly)!=0)
                throw new IOException("文件为只读，请检查 "+dest);
            plan.Add(new Change{Name=pair.Key,Dest=dest,Saved=FileAt(backup,pair.Key),Temp=dest+".upgrade-"+id,
                HashBefore=prev,HashAfter=after,Data=pair.Value});
        }
        var removes=new List<Change>();
        foreach(string rel in Build.Removed){
            var dest=FileAt(root,rel);
            if(Directory.Exists(dest))throw new IOException("目标文件与目录重名，请检查 "+dest);
            if(plan.Any(c=>c.Name.Equals(rel,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("升级清单同时包含替换和移除："+rel);
            if(!File.Exists(dest))continue;
            if((File.GetAttributes(dest)&FileAttributes.ReadOnly)!=0)
                throw new IOException("文件为只读，请检查 "+dest);
            removes.Add(new Change{Name=rel,Dest=dest,Saved=FileAt(backup,rel),HashBefore=Digest(dest)});
        }
        if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<plan.Sum(c=>(long)c.Data.Length+(c.HashBefore==null?0:new FileInfo(c.Dest).Length))+removes.Sum(c=>new FileInfo(c.Dest).Length)+8*1024*1024)
            throw new IOException("可用磁盘空间不足，请先清理空间。");
        string retired=FileAt(root,Retired),archived=FileAt(backup,Retired);
        bool savedAddon=false;
        var written=new Stack<Change>();
        var deleted=new Stack<Change>();
        var temps=new List<string>();
        var newDirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        report(20,"正在备份原文件");
        Directory.CreateDirectory(backup);
        try{
            foreach(var c in plan){
                if(c.HashBefore!=null){
                    Directory.CreateDirectory(Path.GetDirectoryName(c.Saved));
                    File.Copy(c.Dest,c.Saved,false);
                    if(Digest(c.Saved)!=c.HashBefore)throw new IOException("备份校验失败："+c.Name);
                }
                var dir=Path.GetDirectoryName(c.Dest);
                for(string p=dir;!Directory.Exists(p);p=Path.GetDirectoryName(p))newDirs.Add(p);
                Directory.CreateDirectory(dir);
                using(var f=new FileStream(c.Temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    temps.Add(c.Temp);f.Write(c.Data,0,c.Data.Length);f.Flush(true);
                }
                if(Digest(c.Temp)!=c.HashAfter)throw new IOException("写入校验失败："+c.Name);
            }
            foreach(var c in removes){
                Directory.CreateDirectory(Path.GetDirectoryName(c.Saved));
                File.Copy(c.Dest,c.Saved,false);
                if(Digest(c.Saved)!=c.HashBefore)throw new IOException("备份校验失败："+c.Name);
            }
            string record="GTA6lmb启动器 v1.2.4.0    KaJn\r\n升级前的文件已按原路径备份。"+(File.Exists(retired)?"原有 zeXPro v1.0.7 已归档到本目录。\r\n":"\r\n")+
                "如需恢复，请先退出游戏和启动器，备份当前键位和设置，再把下列替换项从此目录复制回安装目录。新增项请核对后移出，保留升级后自行修改的内容。\r\n\r\n"+
                String.Join("\r\n",plan.Select(c=>(c.HashBefore==null?"新增    ":"替换    ")+c.Name))+
                (removes.Count>0?"\r\n\r\n移除的文件（已备份到本目录）：\r\n"+String.Join("\r\n",removes.Select(c=>"移除    "+c.Name)):"");
            File.WriteAllText(Path.Combine(backup,"升级记录.txt"),record,Encoding.UTF8);
            CheckClosed(root);
            if(File.Exists(retired)){
                SafePath(retired);SafePath(archived);
                if(Digest(retired)!=Build.OldAddon)throw new IOException("插件在升级期间发生变化，已停止安装。");
                Directory.CreateDirectory(Path.GetDirectoryName(archived));
                File.Move(retired,archived);
                savedAddon=true;
                if(Digest(archived)!=Build.OldAddon)throw new IOException("原插件归档校验失败。");
            }
            foreach(var c in plan){
                report(44+written.Count*50/plan.Count,"正在升级启动器和组件");
                SafePath(c.Dest);
                if(c.HashBefore==null)File.Move(c.Temp,c.Dest);
                else{
                    if(Digest(c.Dest)!=c.HashBefore)throw new IOException("升级期间文件发生变化："+c.Name);
                    File.Replace(c.Temp,c.Dest,null);
                }
                written.Push(c);
                if(Digest(c.Dest)!=c.HashAfter)throw new IOException("升级后校验失败："+c.Name);
            }
            foreach(var c in removes){
                SafePath(c.Dest);
                if(Digest(c.Dest)!=c.HashBefore)throw new IOException("升级期间文件发生变化："+c.Name);
                File.Delete(c.Dest);
                deleted.Push(c);
            }
            report(100,"升级完成");
            return backup;
        }catch(Exception ex){
            var errors=new List<string>();
            foreach(var c in written){
                try{
                    SafePath(c.Dest);
                    if(File.Exists(c.Dest)&&Digest(c.Dest)!=c.HashAfter)throw new IOException("changed");
                    if(c.HashBefore==null)File.Delete(c.Dest);
                    else{
                        File.Copy(c.Saved,c.Temp,false);
                        if(File.Exists(c.Dest))File.Replace(c.Temp,c.Dest,null);else File.Move(c.Temp,c.Dest);
                    }
                }catch{errors.Add(c.Name);}
            }
            if(savedAddon){
                try{SafePath(retired);File.Move(archived,retired);}
                catch{errors.Add(Retired);}
            }
            foreach(var c in deleted){
                try{
                    SafePath(c.Dest);
                    if(File.Exists(c.Dest))throw new IOException("exists");
                    Directory.CreateDirectory(Path.GetDirectoryName(c.Dest));
                    File.Copy(c.Saved,c.Dest,false);
                    if(Digest(c.Dest)!=c.HashBefore)throw new IOException("restore");
                }catch{errors.Add(c.Name);}
            }
            string state=errors.Count==0?"已保留升级前的文件。":"以下文件需要从备份恢复："+String.Join("、",errors);
            throw new IOException(ex.Message+"\n"+state+"\n备份位置："+backup);
        }finally{
            foreach(var f in temps)try{File.Delete(f);}catch{}
            foreach(var d in newDirs.OrderByDescending(p=>p.Length))try{Directory.Delete(d,false);}catch{}
        }
    }
}
