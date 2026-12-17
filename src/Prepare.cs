using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

internal static partial class Portable {
 static void SystemTool(string name,string command){
  string path=Path.Combine(Environment.SystemDirectory,name);
  var options=new ProcessStartInfo(path,command){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory};
  using(var tool=Process.Start(options)){
   tool.WaitForExit();
   if(tool.ExitCode==3010)throw new InvalidOperationException("Windows 要求重启才能完成驱动准备。重启后请重新打开程序。");
   Check(tool.ExitCode==0,name+" 未能完成初始化，Windows 返回 "+tool.ExitCode+"。");
  }
 }
 static string TapGuid(string id){
  if(String.IsNullOrWhiteSpace(id)||!System.Text.RegularExpressions.Regex.IsMatch(id,@"^ROOT\\NET\\\d+$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return null;
  using(var dev=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+id)){
   if(dev==null)return null;
   var path=dev.GetValue("Driver") as string;
   if(String.IsNullOrEmpty(path))return null;
   using(var nic=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\"+path)){
    if(nic==null||!String.Equals(nic.GetValue("ComponentId") as string,"tap0901",StringComparison.OrdinalIgnoreCase))return null;
    Guid g;if(!Guid.TryParse(nic.GetValue("NetCfgInstanceId") as string,out g))return null;
    string key=g.ToString("B").ToUpperInvariant();
    return NetworkInterface.GetAllNetworkInterfaces().Any(n=>String.Equals(n.Id,key,StringComparison.OrdinalIgnoreCase))?key:null;
   }
  }
 }
 static void Provision(){
  if(devices==null)devices=new Dictionary<string,string>();
  bool staged=false;
  for(int i=0;i<2;i++){
   string id,guid=null;
   if(devices.TryGetValue(Ids[i],out id)){
    guid=TapGuid(id);
    Check(guid!=null,"已登记的网卡尚未就绪，请确认 Windows 已启用该网卡，或重启后再试。");
    string known;
    if(devices.TryGetValue(Keys[i],out known)&&!String.IsNullOrEmpty(known))
     Check(String.Equals(known,guid,StringComparison.OrdinalIgnoreCase),"网卡标识已变化，已停止以免误用其他网卡。");
   }else{
    if(!staged){
     string driver=Path.Combine(Home,"tap");
     Extract("tap/",driver);
     SystemTool("pnputil.exe","/add-driver \""+Path.Combine(driver,"OemVista.inf")+"\"");
     staged=true;
    }
    id=TapDevice.Add();
    devices[Ids[i]]=id; WriteJson(State,devices);
    for(int n=0;n<60 && guid==null;n++){Thread.Sleep(500);guid=TapGuid(id);}
    Check(guid!=null,"Windows 尚未启用新网卡。请重启后再次打开。");
   }
   devices[Keys[i]]=guid;
   WriteJson(State,devices);
  }
  Check(SlotId(0)!=SlotId(1),"专用网卡不能重复。");
 }
 static bool ExistingService(int i){
  using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+Tags[i]+"Service")){
   if(k==null)return false;
   Check(String.Equals((Convert.ToString(k.GetValue("ImagePath"))).Trim('"'),ServiceFile(i),StringComparison.OrdinalIgnoreCase),"同名服务已被其他程序使用。");
   Check(File.Exists(ServiceFile(i))&&HashFile(ServiceFile(i))==Hash(Payload("slots/"+Tags[i]+"PromoteService.exe")),"服务版本不一致，已保留现有组件。");
   return true;
  }
 }
 static readonly string[] HostTools={"UniVPNUserConsole.exe","UniVPNUserShell.exe"};
 static bool HostComponents(bool repair){
  if(repair)Check(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),"补齐终端检查组件需要管理员权限。");
  Plain(Home);Plain(State);
  Check(File.Exists(State),"缺少多连接设备信息。");
  var missing=new Dictionary<string,byte[]>();
  for(int i=0;i<2;i++){
   string dir=Path.Combine(NativeDir(i),"serviceclient");
   Plain(NativeDir(i));Plain(Path.Combine(NativeDir(i),"promote"));Plain(dir);
   Check(ExistingService(i)&&Directory.Exists(dir),"专用后台服务未就绪。");
   foreach(string file in HostTools){
    string path=Path.Combine(dir,file);
    Plain(path);
    byte[] bytes=Payload("backend/serviceclient/"+file);
    if(!File.Exists(path))missing.Add(path,bytes);
    else Check(HashFile(path)==Hash(bytes),"终端检查组件版本不匹配，已保留原文件 "+file);
   }
  }
  if(!repair)return missing.Count==0;
  // This maintenance operation only adds absent files. No service, adapter or profile changes.
  foreach(var pair in missing){
   string temp=pair.Key+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     stream.Write(pair.Value,0,pair.Value.Length);
    Check(HashFile(temp)==Hash(pair.Value),"终端检查组件校验失败。");
    File.Move(temp,pair.Key);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  return true;
 }
 static void Install(){
  Check(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),"首次准备需要 Windows 管理员权限。");
  Plain(Home);Plain(State);
  if(File.Exists(State))devices=Json.Deserialize<Dictionary<string,string>>(File.ReadAllText(State));
  else Check(!Directory.Exists(Home)||!Directory.EnumerateFileSystemEntries(Home).Any(),"发现未知的同名组件目录，已停止。");
  bool[] exists=new bool[2];
  for(int i=0;i<2;i++){
   Plain(NativeDir(i));Plain(Path.Combine(NativeDir(i),"promote"));Plain(Path.Combine(NativeDir(i),"serviceclient"));
   exists[i]=ExistingService(i);
   if(exists[i])Check(devices!=null,"现有服务缺少设备信息，已停止。");
  }
  var listeners=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
  for(int i=0;i<2;i++){
   Check(!listeners.Any(p=>p.Port==19261+i||(!Running(Tags[i]+"Service")&&p.Port==29291+i)),"VPN 本地端口被占用。");
  }
  EnsureDirectory(Home);
  Provision();
  var records=new Dictionary<string,string>();
  for(int i=0;i<2;i++){
   string tag=Tags[i],dir=NativeDir(i),service=tag+"Service";
   EnsureDirectory(dir);
   EnsureDirectory(Path.Combine(dir,"serviceclient"));EnsureDirectory(Path.Combine(dir,"promote"));EnsureDirectory(Path.Combine(dir,"log"));
   if(!exists[i]){
    Extract("backend/",dir);
    Write(ServiceFile(i),Payload("slots/"+tag+"PromoteService.exe"));
   }
   Check(!Busy(),"请先退出正在运行的客户端。");
   Write(Engine(i),Component(i,true));
   records[tag+"CS.exe"]=HashFile(Engine(i));
   records[tag+"PromoteService.exe"]=HashFile(ServiceFile(i));
   if(!exists[i]){
    // SCM command contains only fixed program paths and service names.
    SystemTool("sc.exe","create "+service+" binPath= \"\\\""+ServiceFile(i)+"\\\"\" start= auto DisplayName= \"UniDesk Native - "+Names[i]+"\"");
   }else{
    SystemTool("sc.exe","config "+service+" start= auto");
   }
   using(var control=new ServiceController(service)){
    if(control.Status==ServiceControllerStatus.Stopped)control.Start();
    control.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(20));
   }
  }
  WriteJson(Path.Combine(Home,"hashes.json"),records);
  HostComponents(true);
 }
}
