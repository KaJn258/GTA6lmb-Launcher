using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Diagnostics;
namespace Mousse {
 public static class Library {
  static string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
  static string Home=Path.Combine(Root,"mods"), Store=Path.Combine(Root,"Mousse");
  static string[] pins = new string[]{"16F014AEE4942B3032B4794E4080F7DED33DF7F70B5212EE9CEA11CC991C2E8A","7F12264E45A85F9456FDE5ADC84A33981CB792D4686F2D64FA7A78980734F195","10938A641F3D0FC2F31B5264E45A86F1A1DA974C168857B0B24D5EE7A6A479F9","862437363DA2D1AEA65FEB9B558C19A93F89AB0B5F401A2199238222637C37E6","BD3CBB03784ACA75032C7C208D63DB0A8E8B36D29F5A90A953E86D4300C5A6FD","DFDA0E50018FFBE64A8C97233E68313943BFF79AE10447C034FD318DBF8A31C6","3FBB41F5F5FDC04B6D60634C2FE285AE40E9584C83C3590794D706C687BFE788","11CFF15210FE9807FEA90E165113BC9CEDBA245991A7B52241D4C88C429F6F5F","8279441B584B01FABF3AB6903F358033585F39BB6C2152236893682931A44B7C","5CBCB0161119DD274133A9E3DC3E83E038D2894EB4C3D53391E3B969D964751F","2D18CF5346CCB2754BBD19F0F23A91F8D0B184C2B08AE8E7F1A1274892D38F3A","D93C9116F93F94DA440FB22FBC4777415A1A2AA1B6A893BEDB6CAC750644779A","3FADBAEFE0609E6C2C24364C285CC44BF8717B6F2ADBD73D0802B8A09B437437","BCC904B5B3673F787EBD821A29FD955E1C8339DDC3FBB956898C9E8B6DDBEAB1","F5821879D8449A71A0A1BE7D0909CB5D9B5D61CCF1ACB559F829A5CB029F2E90","C1712412787AEAAEA812E428CF7EE1E6211FEA46577B17B23D2317C0759F74EA"};
  const string trainer="01F2DDBAA677C048B7412E42AB86BE23CDDE111D6D088C0B5A028FF8E86C0676", Smith="WorldSmith.asi", Trainer="MenyooDX12.dll";
  static bool Match(string s,string pattern){return Regex.IsMatch(s,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
  static void Need(bool ok,string msg){if(!ok)throw new IOException(msg);}
  static string Digest(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
  static string Full(string dir,string rel) {
    Need(!String.IsNullOrWhiteSpace(rel)&&rel.Length<220,"文件名过长或为空。");
    string p=dir;
    foreach(var name in rel.Replace('/','\\').Split('\\')){
     Need(name.Length>0 && name.TrimEnd(' ','.')==name && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !Match(name,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)"),"不支持的文件名 "+name);
     p=Path.Combine(p,name);
     if(File.Exists(p)||Directory.Exists(p))Need((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"请选择普通目录，跳过链接 "+p);
    }
    return p;
  }
  public static void Ready(){
    Full(Root,"mods");Full(Root,"Mousse");
    foreach(string n in new[]{"larp","larp-znver5","larp-cn","larp-znver5-cn"}){
     foreach(var p in Process.GetProcessesByName(n))using(p){
      string f=null;try{f=p.MainModule.FileName;}catch{}
      Need(f==null||!String.Equals(Path.GetDirectoryName(f),Path.Combine(Root,"bin"),StringComparison.OrdinalIgnoreCase),"请先退出正在运行的 LMB，再管理模组或存档。");
     }
    }
  }
  static void Write(string path,byte[] data) {
    string temp=path+"."+Guid.NewGuid().ToString("N");
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    try{File.WriteAllBytes(temp,data); if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
    finally{if(File.Exists(temp)) File.Delete(temp);}
  }
  static bool Other(string name){
    return new[]{Path.Combine(Root,"bin","mods"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","mods")}.Any(d=>File.Exists(Path.Combine(d,name)));
  }
  public static int Profile(){
   var target=Full(Home,Smith);
   if(!File.Exists(target))return 0;
   int slot=Array.IndexOf(pins,Digest(File.ReadAllBytes(target)));
   return slot>0?slot:-1;
  }
  public static void Select(int mask){
   Ready();Need(mask>=0&&mask<=15,"附加内容组合无效。");
   int cur=Profile();Need(cur>=0,"已有手动安装的 WorldSmith，请先移到其他目录，避免覆盖。");
   string target=Full(Home,Smith);
   if(mask==0){if(cur>0)File.Delete(target);return;}
   foreach(string name in new[]{Smith,"WorldSmith.dll","WorldSmith_core.dll","GtaPlusToggle.dll","GtaPlusToggle.asi"}){
    Need((name==Smith||!File.Exists(Full(Home,name)))&&!Other(name),"存在重复插件，请先停用 "+name);
   }
   if(cur==mask)return;
   byte[] pack=File.ReadAllBytes(Full(Store,"profiles.pack"));
   Need(Digest(pack)==pins[0],"WorldSmith 资源未通过校验。");
   const int size=15422464,page=4096,n=(size+page-1)/page;
   byte[] output=new byte[size];
   for(int i=0;i<n;i++){
    int index=BitConverter.ToUInt16(pack,2*((mask-1)*n+i));
    Buffer.BlockCopy(pack,30*n+index*page,output,i*page,Math.Min(page,size-i*page));
   }
   Need(Digest(output)==pins[mask],"WorldSmith 配置未通过校验。");
   string cfg=Full(Store,@"WorldSmith\settings.txt");
   if(!File.Exists(cfg))Write(cfg,Encoding.UTF8.GetBytes("lang=zh-CN\nlang_chosen=1\nkeys=2\nkey_open=77\nkey_act=7a\nkey_fp=7b\n"));
   Write(target,output);
  }
  public static void SetTrainer(bool on){
   Ready(); string path=Full(Root,@"bin\mods\"+Trainer);
   string source=path+".off";
   string p=File.Exists(path)?path:source;
   Need(File.Exists(p),"未找到修改器，请检查安全软件的隔离记录。");
   Need(Digest(File.ReadAllBytes(p))==trainer,"修改器文件与原版校验不符。");
   if(on==File.Exists(path))return;
   if(on)Need(!Other(Trainer)&&!File.Exists(Full(Home,Trainer)),"其他模组目录已有 Menyoo，请先移走重复文件。");
   File.Move(p,on?path:source);
  }
  static bool Plugin(string name){return Match(name,@"\.(dll|asi)$");}
  static bool Proxy(string name){return Match(Path.GetFileName(name),@"^(xinput[^.]*|dxgi|winmm|d3d1[12]|dinput8|version|dsound|vcruntime.*|msvcp.*|SDL3|nvngx.*|sl\..*)\.dll$");}
  static bool Builtin(string n){return Match(n,@"^(MenyooDX12\.dll|worldsmith(_core)?\.(asi|dll)|gtaplustoggle\.(asi|dll)|vicewave\.dll|impulsetriggersvi\.dll)$");}
  const string ViceWaveDll="ViceWave.dll", ViceWavePin="6AB550557BE24CFEF2970D87A24EC9C68224D0D8AB3AE82F444ADEC83FB935B5";
  public static bool ViceWavePresent(){var a=Full(Home,ViceWaveDll);return File.Exists(a)||File.Exists(a+".off");}
  public static bool ViceWaveOn(){return File.Exists(Full(Home,ViceWaveDll));}
  public static void SetViceWave(bool on){
   Ready();string a=Full(Home,ViceWaveDll),b=a+".off";string src=on?b:a,dst=on?a:b;
   Need(File.Exists(src),"未找到内置 ViceWave 字幕插件，请检查安全软件隔离记录或重新解压完整发布包。");
   Need(Digest(File.ReadAllBytes(src))==ViceWavePin,"ViceWave 插件文件校验不符，已停止切换。");
   Need(File.Exists(Full(Root,@"plugins\ViceWave\program.json")),"缺少 plugins\\ViceWave 字幕资源，请重新解压完整发布包。");
   if(on)Need(!Other(ViceWaveDll),"其他模组目录中已有 ViceWave.dll，请先移走重复文件。");
   File.Move(src,dst);
  }
  const string ImpulseDll="ImpulseTriggersVI.dll", ImpulsePin="28BA1069A10FF04E616456BDC8A97B00D193E5B91FF1F768436F72FC35403D4F";
  public static bool ImpulseTriggersPresent(){var a=Full(Home,ImpulseDll);return File.Exists(a)||File.Exists(a+".off");}
  public static bool ImpulseTriggersOn(){return File.Exists(Full(Home,ImpulseDll));}
  public static void SetImpulseTriggers(bool on){
   Ready();string a=Full(Home,ImpulseDll),b=a+".off";string src=on?b:a,dst=on?a:b;
   Need(File.Exists(src),"未找到内置 Xbox 脉冲扳机震动插件，请检查安全软件隔离记录或重新解压完整发布包。");
   Need(Digest(File.ReadAllBytes(src))==ImpulsePin,"Xbox 脉冲扳机震动插件文件校验不符，已停止切换。");
   if(on)Need(!Other(ImpulseDll),"其他模组目录中已有 ImpulseTriggersVI.dll，请先移走重复文件。");
   File.Move(src,dst);
  }
  static string[] Group(string key){
    string dir=Full(Store,"packages");
    if(Directory.Exists(dir))foreach(string index in Directory.GetFiles(dir,"*.txt")){
     string[] names=File.ReadAllLines(index);
     if(names.Contains(key,StringComparer.OrdinalIgnoreCase))return names;
    }
    return new[]{key};
  }
  public static string[] List(){
    Full(Root,"mods");
    if(!Directory.Exists(Home))return new string[0];
    var owned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(string dest in StateDestinations())owned.Add(dest);
    return Directory.GetFiles(Home).Select(p=>Path.GetFileName(p)).Where(n=>Match(n,@"\.(dll|asi)(\.off)?$")&&!Builtin(Regex.Replace(n,@"(?i)\.off$",""))&&!Proxy(n)&&!owned.Contains("mods/"+Regex.Replace(n,@"(?i)\.off$",""))).OrderBy(n=>n).ToArray();
  }
  public class BundledInfo{
   public string Id,Title,Version,Source,Kind,Note; public int Files;
  }
  static string BundledDir(){return Path.Combine(Root,"KaJn","mods-store");}
  static string StateDir(){return Path.Combine(Store,"preinstalled");}
  static string StateFile(string id){return Path.Combine(StateDir(),id+".txt");}
  static string ValidId(string id){
    Need(!String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"^[a-z0-9]+$"),"无效的内置模组标识。");return id;
  }
  public static BundledInfo[] Bundled(){
    string cat=Path.Combine(BundledDir(),"catalog.tsv");
    if(!File.Exists(cat))return new BundledInfo[0];
    var list=new List<BundledInfo>();
    foreach(string line in File.ReadAllLines(cat,Encoding.UTF8)){
      if(String.IsNullOrWhiteSpace(line)||line.StartsWith("id\t"))continue;
      string[] c=line.Split('\t');
      if(c.Length<6)continue;
      var b=new BundledInfo{Id=c[0],Title=c[1],Version=c[2],Source=c[3],Kind=c[4],Note=c[5]};
      string fl=Path.Combine(BundledDir(),b.Id,"files.tsv");
      b.Files=File.Exists(fl)?File.ReadAllLines(fl).Count(x=>x.Length>0):0;
      list.Add(b);
    }
    return list.ToArray();
  }
  static string[][] BundledRows(string id){
    ValidId(id);string fl=Path.Combine(BundledDir(),id,"files.tsv");
    Need(File.Exists(fl),"未找到内置模组清单："+id);
    var rows=new List<string[]>();
    foreach(string line in File.ReadAllLines(fl,Encoding.UTF8)){
      if(String.IsNullOrWhiteSpace(line))continue;
      string[] c=line.Split('\t');Need(c.Length>=3&&c[0].Length>0,"内置模组清单损坏："+id);
      rows.Add(c);
    }
    Need(rows.Count>0,"内置模组清单为空："+id);return rows.ToArray();
  }
  public static bool BundledOn(string id){ValidId(id);return File.Exists(StateFile(id));}
  static string[][] StateRows(string id){
    string fl=StateFile(id);if(!File.Exists(fl))return new string[0][];
    var rows=new List<string[]>();
    foreach(string line in File.ReadAllLines(fl,Encoding.UTF8)){
      if(String.IsNullOrWhiteSpace(line))continue;string[] c=line.Split('\t');if(c.Length>=2)rows.Add(c);
    }
    return rows.ToArray();
  }
  static IEnumerable<string> StateDestinations(){
    var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(Directory.Exists(StateDir()))foreach(string f in Directory.GetFiles(StateDir(),"*.txt"))
      foreach(var r in StateRows(Path.GetFileNameWithoutExtension(f)))set.Add(r[0]);
    return set;
  }
  public static void SetBundled(string id,bool on){
    Ready();ValidId(id);
    if(on==BundledOn(id))return;
    if(on){
      var rows=BundledRows(id);
      foreach(var r in rows){
        string dest=r[0],src=Path.Combine(BundledDir(),id,"payload",dest.Replace('/',Path.DirectorySeparatorChar));
        Need(File.Exists(src),"内置模组文件缺失："+dest+"，请重新解压完整发布包。");
        string target=Full(Root,dest);
        if(File.Exists(target))Need(Digest(File.ReadAllBytes(target))==r[1],"目标位置已有同名且内容不同的文件："+dest+"。请先移走它再启用。");
      }
      var created=new List<string>();
      try{
        foreach(var r in rows){
          string dest=r[0],src=Path.Combine(BundledDir(),id,"payload",dest.Replace('/',Path.DirectorySeparatorChar));
          string target=Full(Root,dest);
          if(File.Exists(target))continue;
          Directory.CreateDirectory(Path.GetDirectoryName(target));
          byte[] data=File.ReadAllBytes(src);
          Need(Digest(data)==r[1],"内置模组文件校验失败："+dest);
          Write(target,data);created.Add(dest);
        }
        var lines=new List<string>();foreach(var r in rows)lines.Add(r[0]+"\t"+r[1]);
        Write(StateFile(id),Encoding.UTF8.GetBytes(string.Join("\n",lines.ToArray())+"\n"));
      }catch{
        foreach(string dest in created){try{string p=Full(Root,dest);if(File.Exists(p))File.Delete(p);}catch{}}
        throw;
      }
    }else{
      var rows=StateRows(id);
      var other=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      if(Directory.Exists(StateDir()))foreach(string f in Directory.GetFiles(StateDir(),"*.txt")){
        if(Path.GetFileNameWithoutExtension(f).Equals(id,StringComparison.OrdinalIgnoreCase))continue;
        foreach(var r in StateRows(Path.GetFileNameWithoutExtension(f)))other.Add(r[0]);
      }
      var left=new List<string>();
      foreach(var r in rows){
        if(other.Contains(r[0]))continue;
        string target=Full(Root,r[0]);if(!File.Exists(target))continue;
        if(Digest(File.ReadAllBytes(target))!=r[1]){left.Add(r[0]);continue;}
        File.Delete(target);
        string d=Path.GetDirectoryName(target);
        while(d!=null&&d.Length>Root.Length&&d.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(d)&&Directory.GetFileSystemEntries(d).Length==0){
          try{Directory.Delete(d);}catch{break;}d=Path.GetDirectoryName(d);
        }
      }
      if(File.Exists(StateFile(id)))File.Delete(StateFile(id));
      if(left.Count>0)throw new IOException("已停用，但以下文件已被修改，未自动删除："+String.Join("、",left.ToArray()));
    }
  }
  public static void Toggle(string name){
    Ready();bool on=name.EndsWith(".off",StringComparison.OrdinalIgnoreCase);
    var group=Group(on?name.Substring(0,name.Length-4):name);
    var done=new Stack<Tuple<string,string>>();
    try{foreach(string n in group){
      Need(Path.GetFileName(n)==n&&Plugin(n)&&!Builtin(n)&&!Proxy(n),"无效的模组清单。");
      string a=Full(Home,on?n+".off":n),b=Full(Home,on?n:n+".off");
      Need(File.Exists(a)&&!File.Exists(b),"文件缺失或冲突，请检查 "+n);
      if(on)Need(!Other(n),"其他插件目录中已有同名文件 "+n);
      File.Move(a,b);done.Push(Tuple.Create(b,a));
    }}catch{foreach(var pair in done)File.Move(pair.Item1,pair.Item2);throw;}
  }
  public static void ArchiveMod(string name){
    Ready();
    var members=Group(Regex.Replace(name,@"(?i)\.off$",""));
    var trash=Full(Store,"removed-"+Guid.NewGuid().ToString("N"));
    var done=new Stack<Tuple<string,string>>();
    try{
      Directory.CreateDirectory(trash);
      foreach(var n in members){
        Need(Path.GetFileName(n)==n&&Plugin(n)&&!Builtin(n)&&!Proxy(n),"无效的模组清单。");
        string path=Full(Home,n+(name.EndsWith(".off",StringComparison.OrdinalIgnoreCase)?".off":""));
        string to=Full(trash,n+".off");
        File.Move(path,to);done.Push(Tuple.Create(to,path));
      }
      string dir=Full(Store,"packages");
      if(Directory.Exists(dir))foreach(string f in Directory.GetFiles(dir,"*.txt")){
        if(File.ReadAllLines(f).Contains(members[0],StringComparer.OrdinalIgnoreCase)){
          var to=Full(trash,Path.GetFileName(f));File.Move(f,to);done.Push(Tuple.Create(to,f));
        }
      }
    }catch{foreach(var pair in done)File.Move(pair.Item1,pair.Item2);throw;}
  }
  static void Walk(string dir,string prefix,Dictionary<string,Func<Stream>> items){
    Need(prefix.Length<210&&items.Count<8192,"模组目录太大。");
    foreach(var file in Directory.GetFileSystemEntries(dir)){
     Need((File.GetAttributes(file)&FileAttributes.ReparsePoint)==0,"模组包含链接，请另选目录。");
     string key=prefix+Path.GetFileName(file);
     if(Directory.Exists(file))Walk(file,key+"/",items);else items.Add(key,()=>File.OpenRead(file));
    }
  }
  static void Copy(Stream input,Stream output,long limit){
    byte[] buffer=new byte[65536];int n;
    while((n=input.Read(buffer,0,buffer.Length))>0){limit-=n;Need(limit>=0,"模组过大，请解压后选择需要的版本。");output.Write(buffer,0,n);}
  }
  static Stream Archive(string f){
   if(Match(f,@"\.zip$"))return File.OpenRead(f);
   if(!Match(f,@"\.(rar|7z)$"))return null;
   var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"tar.exe"),"-cf - --format=zip --options=zip:compression=store \"@"+f+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
   using(var p=Process.Start(start)){
    p.StandardInput.Close();var data=new MemoryStream();
    using(var stream=p.StandardOutput.BaseStream)Copy(stream,data,536870912);
    p.WaitForExit();Need(p.ExitCode==0,"当前系统无法解压，请解压后点「导入文件夹」。");data.Position=0;return data;
   }
  }
  public static string Import(string file) {
   Ready();file=Path.GetFullPath(file);
   var items=new Dictionary<string,Func<Stream>>(StringComparer.OrdinalIgnoreCase);
   using(var archive=File.Exists(file)?Archive(file):null)
   using(var z=archive!=null?new ZipArchive(archive,ZipArchiveMode.Read):null){
    if(z!=null){foreach(var item in z.Entries)if(item.Name.Length>0)items.Add(item.FullName.Replace('\\','/'),()=>item.Open());}
    else if(Directory.Exists(file))Walk(file,"",items);
    else if(Plugin(file))items.Add(Path.GetFileName(file),()=>File.OpenRead(file));
    else throw new IOException("请选择 DLL、ASI、ZIP、7Z、RAR 或文件夹。");
    Need(items.Count<8192,"压缩包内文件过多。");
    foreach(string k in items.Keys)Full(Home,k);
    string[] dirs=items.Keys.Where(k=>Plugin(k)&&!Proxy(k)).Select(k=>k.Substring(0,k.LastIndexOf('/')+1)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k=>k.Length).ToArray();
    Need(dirs.Length>0,"未找到独立的 DLL 或 ASI，无法单靠代理文件加载。");
    var mods=dirs.Where(d=>Match(d,@"(^|/)mods/$")).ToArray();
    string baseDir=mods.Length==1?mods[0]:dirs[0];
    Need(mods.Length<2 && (mods.Length==1||dirs.All(d=>d.StartsWith(baseDir,StringComparison.OrdinalIgnoreCase))),"包内有多个版本，请解压后选择其中一个。");
    string stage=Full(Store,"import-"+Guid.NewGuid().ToString("N"));
    var done=new List<string>();var index=new List<string>();bool skipped=items.Keys.Any(Proxy);long left=536870912;
    Directory.CreateDirectory(stage);
    try{
     foreach(var pair in items){
      string key=pair.Key;
      if(!Match(key,@"\.(dll|asi|ini|cfg|json|txt|xml|dat|png|dds|lua|toml|yml|yaml|tsv|bin|csv|rpf|pak)$")||Proxy(key))continue;
      bool outside=!key.StartsWith(baseDir,StringComparison.OrdinalIgnoreCase);
      string rel=!outside?key.Substring(baseDir.Length):
       (skipped&&Path.GetFileName(key).Equals("ViceHook.dll",StringComparison.OrdinalIgnoreCase)&&!items.ContainsKey(baseDir+"ViceHook.dll")?"ViceHook.dll":null);
      if(rel==null)continue;
      string path=Full(stage,rel);
      bool active=Plugin(rel)&&!rel.Contains("/");
      if(active){
       Need(!Builtin(rel),"请用内置开关管理 "+rel);
       Need(!File.Exists(Full(Home,rel))&&!File.Exists(Full(Home,rel+".off"))&&!Other(rel),"已有同名模组，已保留 "+rel);
       index.Add(rel);path+=".off";
      }
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      using(var input=pair.Value())using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite)){
        Copy(input,output,left);left-=output.Length;
        if(Plugin(rel)){output.Position=0;Need(output.ReadByte()==77&&output.ReadByte()==90,"无效的插件 "+rel);}
      }
      if(outside)Need(Digest(File.ReadAllBytes(path))=="895899F745180FC138B4AB8BCC58932351713369DE11974540F043591551E9B8","备用 ViceHook 版本不匹配。");
     }
     Need(index.Count>0,"请导入直接含有 DLL 或 ASI 的模组目录。");
     foreach(string path in Directory.GetFiles(stage,"*",SearchOption.AllDirectories)){
       string target=Full(Home,path.Substring(stage.Length+1));
       if(File.Exists(target)){Need(Digest(File.ReadAllBytes(path))==Digest(File.ReadAllBytes(target)),"配置已存在，未覆盖 "+Path.GetFileName(target));continue;}
       Directory.CreateDirectory(Path.GetDirectoryName(target));File.Move(path,target);done.Add(target);
     }
     if(index.Count>1)Write(Full(Store,@"packages\"+Guid.NewGuid().ToString("N")+".txt"),Encoding.UTF8.GetBytes(string.Join("\n",index)));
     return "已导入 "+index.Count+" 个插件，默认关闭。"+(skipped?"已跳过 XInput 等代理文件，原文件不变。":"");
    }catch{foreach(string path in done)if(File.Exists(path))File.Delete(path);throw;}
    finally{if(Path.GetDirectoryName(stage)==Store && Path.GetFileName(stage).StartsWith("import-"))Directory.Delete(stage,true);}
   }
  }
 }
}
