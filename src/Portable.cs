using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("UniVPN 多连接 · 便携启动器")]
[assembly: AssemblyDescription("独立配置与双隧道组件初始化")]
internal static partial class Portable {
 static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string Config=Path.Combine(Root,"config");
 static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"UniDeskNative");
 static readonly string State=Path.Combine(Home,"device.json");
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
 static readonly string[] Tags={"UDskA1","UDskB2"};
 static readonly string[] Names={"A","B"};
 static readonly string[] Keys={"Original","Guid"};
 static readonly string[] Ids={"OriginalId","Device"};
 static Dictionary<string,string> devices;
 static ZipArchive package;
 static readonly Encoding Ansi=Encoding.GetEncoding(Encoding.Default.CodePage,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
 static string dataRoot;
 static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
 static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
 static string HashFile(string p){using(var f=File.OpenRead(p))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 static byte[] Payload(string name){
  var e=package.GetEntry(name);Check(e!=null,"安装资源缺失 "+name);
  using(var f=e.Open())using(var m=new MemoryStream()){f.CopyTo(m);return m.ToArray();}
 }
 static void Plain(string path){
  if(Directory.Exists(path)||File.Exists(path))Check((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"请勿使用链接目录或文件 "+path);
 }
 static void EnsureDirectory(string path){Plain(path);Directory.CreateDirectory(path);Plain(path);}
 static void Write(string path,byte[] data){
  Plain(path);
  if(File.Exists(path)&&HashFile(path)==Hash(data))return;
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))s.Write(data,0,data.Length);
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void WriteJson(string path,object value){Write(path,Encoding.UTF8.GetBytes(Json.Serialize(value)));}
 static void Extract(string prefix,string dest){
  EnsureDirectory(dest);
  foreach(var entry in package.Entries.Where(e=>e.FullName.StartsWith(prefix,StringComparison.Ordinal))){
   var parts=entry.FullName.Substring(prefix.Length).Split('/');
   string parent=dest;
   for(int i=0;i<parts.Length;i++){
    Check(parts[i].Length>0&&parts[i]!="."&&parts[i]!=".."&&parts[i].IndexOfAny(Path.GetInvalidFileNameChars())<0,"组件名称无效");
    if(i+1<parts.Length){parent=Path.Combine(parent,parts[i]);EnsureDirectory(parent);}
    else Write(Path.Combine(parent,parts[i]),Payload(entry.FullName));
   }
  }
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern uint GetShortPathName(string path,StringBuilder result,int capacity);
 static bool Fits(string root){
  try{return root.IndexOf('%')<0 && Ansi.GetByteCount(root+@"\A")<=110 && Ansi.GetString(Ansi.GetBytes(root))==root;}
  catch(EncoderFallbackException){return false;}
 }
 static void PrepareFolders(bool setup){
  Check(Environment.Is64BitOperatingSystem,"需要 Windows x64。");
  Check(Path.IsPathRooted(Config)&&!Config.StartsWith(@"\\")&&new DriveInfo(Path.GetPathRoot(Config)).DriveType==DriveType.Fixed,"请复制到本机磁盘的可写文件夹再启动。");
  Check(Config.Length<190,"路径过长，请移动到较短的目录。");
  Plain(Config);
  if(!Directory.Exists(Config)&&!setup){
   var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
   foreach(var id in new[]{WindowsIdentity.GetCurrent().User,new SecurityIdentifier("S-1-5-18"),new SecurityIdentifier("S-1-5-32-544")})
    acl.AddAccessRule(new FileSystemAccessRule(id,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
   Directory.CreateDirectory(Config,acl);
  }
  Check(Directory.Exists(Config),"缺少 config 目录。");
  dataRoot=Config;
  if(!Fits(dataRoot)){
   var name=new StringBuilder(512);
   uint n=GetShortPathName(Config,name,name.Capacity);
   Check(n>0 && n<name.Capacity && Fits(name.ToString()),"旧版 VPN 引擎不支持此路径。请将程序移至较短的英文路径。");
   dataRoot=name.ToString();
  }
  foreach(string label in Names)foreach(string sub in new[]{"","config","_",@"_\config","log"}){
   string path=Path.Combine(Config,label,sub);Plain(path);
   if(!setup)EnsureDirectory(path);
   Check(Directory.Exists(path),"配置目录缺失。");
   foreach(var item in Directory.EnumerateFileSystemEntries(path))Plain(item);
  }
 }
 static string NativeDir(int i){return Path.Combine(Home,Tags[i]);}
 static string Engine(int i){return Path.Combine(NativeDir(i),"serviceclient",Tags[i]+"CS.exe");}
 static string ServiceFile(int i){return Path.Combine(NativeDir(i),"promote",Tags[i]+"PromoteService.exe");}
 static string SlotId(int i){return Guid.Parse(devices[Keys[i]]).ToString("B").ToUpperInvariant();}
 static string Profile(int i){return Path.Combine(dataRoot,Names[i]);}
 static void Put(byte[] b,int offset,int size,string marker,string value){
  Check(Encoding.ASCII.GetString(b,offset,marker.Length)==marker,"组件版本不匹配。");
  byte[] s=Ansi.GetBytes(value);
  Check(s.Length<size,"配置路径过长。");
  Array.Clear(b,offset,size);Buffer.BlockCopy(s,0,b,offset,s.Length);
 }
 static void Checksum(byte[] b){
  int field=BitConverter.ToInt32(b,60)+88;
  Array.Clear(b,field,4);
  uint sum=0;
  for(int i=0;i<b.Length;i+=2){sum+=BitConverter.ToUInt16(b,i);sum=(sum&65535)+(sum>>16);}
  sum=(sum&65535)+(sum>>16);
  Buffer.BlockCopy(BitConverter.GetBytes(sum+(uint)b.Length),0,b,field,4);
 }
 static byte[] Component(int i,bool engine){
  string zero=Guid.Empty.ToString("B"),g=SlotId(i),p=Profile(i);
  byte[] b=Payload("slots/"+(engine?Tags[i]+"CS.exe":"Panel"+Names[i]+".dll"));
  if(engine){
   Put(b,EngineGuid,39,zero,g.ToLowerInvariant());Put(b,EngineGuid+39,39,zero,g);
   Put(b,EngineFolder,120,"@PROFILE@",p);
   Put(b,Template,128,"@PROFILE@",p+@"\_\sysconfig.ini");
   Put(b,Integrity,128,"@PROFILE@",p+@"\_\config\key.ini");
  }else{
   Put(b,UiGuid,39,zero,g);
   Put(b,UiFolder,120,"@PROFILE@",p+@"\config");
  }
  Checksum(b);return b;
 }
 static bool LegacyMatch(int i,string digest){
  if(digest!=Previous[i])return false;
  var b=File.ReadAllBytes(Engine(i));
  return Encoding.ASCII.GetString(b,EngineGuid+39,38)==SlotId(i) &&
   String.Equals(Encoding.ASCII.GetString(b,EngineFolder,27),Profile(i),StringComparison.OrdinalIgnoreCase);
 }
 static bool Running(string name){
  using(var svc=new ServiceController(name)){
   try{return svc.Status==ServiceControllerStatus.Running;}catch(InvalidOperationException){return false;}
  }
 }
 static Dictionary<string,string> Bind(){
  Plain(Home);Plain(State);
  if(!File.Exists(State))return null;
  devices=Json.Deserialize<Dictionary<string,string>>(File.ReadAllText(State));
  var binding=new Dictionary<string,string>{{"Config",Config},{"Backend",Home}};
  var interfaces=NetworkInterface.GetAllNetworkInterfaces();
  for(int i=0;i<2;i++){
   if(!devices.ContainsKey(Keys[i])||String.IsNullOrEmpty(devices[Keys[i]]))return null;
   string id=SlotId(i);
   if(!interfaces.Any(x=>String.Equals(x.Id,id,StringComparison.OrdinalIgnoreCase)))return null;
   if(!File.Exists(Engine(i))||!File.Exists(ServiceFile(i))||!Running(Tags[i]+"Service"))return null;
   if(HashFile(ServiceFile(i))!=Hash(Payload("slots/"+Tags[i]+"PromoteService.exe")))return null;
   string digest=HashFile(Engine(i));
   if(!LegacyMatch(i,digest)&&Hash(Component(i,true))!=digest)return null;
   binding[Names[i]]=digest;
  }
  Check(SlotId(0)!=SlotId(1),"两块网卡不能相同。");
  return binding;
 }
 static void Launch(Dictionary<string,string> binding){
  string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UniDeskPortable");
  EnsureDirectory(cache);string ui=Path.Combine(cache,"ui");
  Extract("ui/",ui);
  for(int i=0;i<2;i++)Write(Path.Combine(ui,"Panel"+Names[i]+".dll"),Component(i,false));
  WriteJson(Path.Combine(ui,"binding.json"),binding);
  using(var p=Process.Start(new ProcessStartInfo(Path.Combine(ui,"UniVPN.exe")){WorkingDirectory=ui,UseShellExecute=false})){
   for(int n=0;n<40&&!p.HasExited;n++){
    try{using(var signal=EventWaitHandle.OpenExisting(@"Local\UniDeskNativeShowWindow"))return;}
    catch(WaitHandleCannotBeOpenedException){Thread.Sleep(50);}
   }
  }
 }
 static bool Busy(){
  return new[]{"UniVPN","UDskB2","UDskA1","UniVPNCS","UDskA1CS","UDskB2CS"}.Any(n=>Process.GetProcessesByName(n).Length!=0);
 }
 [STAThread] static int Main(string[] args){
  try{
   bool setup=args.Length==1&&args[0]=="--prepare";
   bool repair=args.Length==1&&args[0]=="--repair-host-components";
   if(!setup&&!repair){
    try{using(var signal=EventWaitHandle.OpenExisting(@"Local\UniDeskNativeShowWindow")){signal.Set();return 0;}}
    catch(WaitHandleCannotBeOpenedException){}
   }
   bool first;
   using(var mutex=new Mutex(true,(setup||repair)?@"Local\UniDeskPrepare":@"Local\UniDeskLaunch",out first)){
    if(!first)return 0;
    if(!repair){
     Check(!Busy(),"请先从托盘退出其他 UniVPN 客户端。");
     PrepareFolders(setup);
    }
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("package.zip")){
    using(var sha=SHA256.Create())
     Check(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()==PackageHash,"便携包资源不完整。");
    stream.Position=0;
    using(package=new ZipArchive(stream,ZipArchiveMode.Read)){
     if(repair){HostComponents(true);return 0;}
     if(setup){Install();return 0;}
     var binding=Bind();
     if(binding==null||!HostComponents(false)){
      var info=new ProcessStartInfo(Application.ExecutablePath,binding==null?"--prepare":"--repair-host-components"){WorkingDirectory=Root,UseShellExecute=true,Verb="runas"};
      using(var helper=Process.Start(info)){helper.WaitForExit();if(helper.ExitCode!=0)return 1;}
      binding=Bind();
     }
     Check(binding!=null,"服务或网卡还未就绪，请稍后再启动。");
     Check(HostComponents(false),"缺少终端检查程序。");
     Launch(binding);
    }
    }
   }
   return 0;
  }catch(Exception e){
   if(!(e is Win32Exception && ((Win32Exception)e).NativeErrorCode==1223))
    MessageBox.Show(e.Message,"UniVPN 多连接",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   return 1;
  }
 }
}
