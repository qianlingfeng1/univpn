using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.ServiceProcess;
using System.Linq;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Collections.Generic;
[assembly: System.Reflection.AssemblyTitle("UniVPN 多连接 - 本地修改版")]
partial class Front {
 public static readonly string dir=AppDomain.CurrentDomain.BaseDirectory;
 public static void Log(string msg){ File.AppendAllText(Path.Combine(dir,"startup.log"),DateTime.Now.ToString("s")+" "+msg+Environment.NewLine); }
 public static IntPtr Allocate(int n){
  var v=Marshal.AllocHGlobal(n);Marshal.Copy(new byte[n],0,v,n);return v;
 }
 [DllImport("Qt5Gui.dll",CallingConvention=CallingConvention.Cdecl,EntryPoint="_ZN15QGuiApplication25setQuitOnLastWindowClosedEb")]
 static extern void SetQuit(byte flag);
 [DllImport("Qt5Core.dll",CallingConvention=CallingConvention.Cdecl,EntryPoint="_ZN16QCoreApplication13processEventsE6QFlagsIN10QEventLoop17ProcessEventsFlagEE")]
 public static extern void ProcessEvents(int flags);
 [DllImport("Qt5Widgets.dll",CallingConvention=CallingConvention.ThisCall,EntryPoint="_ZNK7QWidget5winIdEv")]
 public static extern IntPtr WinId(IntPtr widget);
 [DllImport("Qt5Widgets.dll",CallingConvention=CallingConvention.ThisCall,EntryPoint="_ZN7QWidget4showEv")]
 public static extern void Show(IntPtr widget);
 [DllImport("Qt5Widgets.dll",CallingConvention=CallingConvention.ThisCall,EntryPoint="_ZN7QWidget4hideEv")]
 public static extern void Hide(IntPtr widget);
 [DllImport("Qt5Widgets.dll",CallingConvention=CallingConvention.ThisCall,EntryPoint="_ZN7QWidget10showNormalEv")]
 public static extern void Normal(IntPtr widget);
 [DllImport("kernel32.dll")]static extern uint SetErrorMode(uint mode);
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 static IntPtr app,argc,argv;
 public IntPtr panel,ctx;
 public bool b;
 public string label;
 public Front(bool second){b=second;label=second?"B":"A";}
 static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
 public static void StartQt(){
  SetProcessDPIAware();
  Directory.SetCurrentDirectory(dir);
  argc=Allocate(4);Marshal.WriteInt32(argc,1);
  argv=Allocate(8);Marshal.WriteIntPtr(argv,Marshal.StringToHGlobalAnsi(Application.ExecutablePath));
  app=Allocate(256);
  Log("A runtime");
  PanelA.RuntimeImports();Log("A globals");PanelA.InitializeGlobals();
  Log("B runtime");PanelB.RuntimeImports();Log("B globals");PanelB.InitializeGlobals();
  Log("Qt start");
  PanelA.NewApplication(app,argc,argv);SetQuit(0);
  Log("Qt ready");
 }
 public void Init(){
  Log(label+" log init");
  Require((b?PanelB.InitLogging("UDskB2UI"):PanelA.InitLogging("UDskA1UI"))==0,"日志初始化失败");
  Log(label+" language");
  if(b)PanelB.Language();else PanelA.Language();
  Log(label+" connect local engine");
  Require((b?PanelB.ConnectEngine():PanelA.ConnectEngine())!=0,"后台连接失败");
  Log(label+" context");
  ctx=b?PanelB.Context():PanelA.Context();
  if(b)PanelB.Mode(ctx,0);else PanelA.Mode(ctx,0);
  Require((b?PanelB.ClientMode(argv):PanelA.ClientMode(argv))!=-1,"启动模式错误");
  Require((b?PanelB.ClientMutex():PanelA.ClientMutex())==0,"已有原版客户端运行");
  Log(label+" preferences");
  Require((b?PanelB.InitializeContext(ctx):PanelA.InitializeContext(ctx))!=0,"配置加载失败");
  if(b)PanelB.SystemType();else PanelA.SystemType();
  Require((b?PanelB.PluginLanguage():PanelA.PluginLanguage())!=-1,"语言设置失败");
  Log(label+" new panel");
  panel=Allocate(1024);
  if(b)PanelB.NewPanel(panel,IntPtr.Zero);else PanelA.NewPanel(panel,IntPtr.Zero);
  Log(label+" initialize widgets");
  if(b)PanelB.InitPanel(panel);else PanelA.InitPanel(panel);
  PrepareTray();
  Hide(panel);
  // Preserve the native browser mutex check without the standalone success dialog.
  if((b?PanelB.NewBrowser(ctx):PanelA.NewBrowser(ctx))!=0)
   Require((b?PanelB.BrowserMutex():PanelA.BrowserMutex())==0,"浏览器组件已在运行");
  Log(label+" ready");
 }
 public void Shutdown(){if(ctx!=IntPtr.Zero){if(b)PanelB.CloseChannel();else PanelA.CloseChannel();}}
 public bool LoggedIn {get{return ctx!=IntPtr.Zero && (b?PanelB.LoggedIn(ctx):PanelA.LoggedIn(ctx))!=0;}}
 const string Widgets="Qt5Widgets.dll";
 const CallingConvention This=CallingConvention.ThisCall;
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN10QTabWidgetC1EP7QWidget")] static extern void NewTabs(IntPtr self,IntPtr parent);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN10QTabWidget6addTabEP7QWidgetRK7QString")] static extern int Add(IntPtr self,IntPtr w,IntPtr title);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN10QTabWidget10setTabTextEiRK7QString")] static extern void Caption(IntPtr self,int idx,IntPtr title);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZNK10QTabWidget12currentIndexEv")] static extern int Index(IntPtr self);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN7QWidget12setFixedSizeEii")] static extern void Size(IntPtr self,int width,int height);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN7QWidget14setWindowTitleERK7QString")] static extern void Title(IntPtr self,IntPtr text);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN7QWidget13setStyleSheetERK7QString")] static extern void Style(IntPtr self,IntPtr text);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN7QWidget9setParentEPS_6QFlagsIN2Qt10WindowTypeEE")] static extern void Parent(IntPtr self,IntPtr owner,int flags);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZNK7QWidget11isVisibleToEPKS_")] static extern byte Visible(IntPtr self,IntPtr ancestor);
 [DllImport(Widgets,CallingConvention=CallingConvention.Cdecl,EntryPoint="_ZN12QApplication17activeModalWidgetEv")] static extern IntPtr Modal();
 [DllImport(Widgets,CallingConvention=CallingConvention.Cdecl,EntryPoint="_ZN12QApplication4execEv")] static extern int Run();
 [DllImport("Qt5Core.dll",CallingConvention=CallingConvention.Cdecl,EntryPoint="_ZN16QCoreApplication4quitEv")] static extern void Quit();
 [DllImport("Qt5Core.dll",CallingConvention=This,EntryPoint="_ZN7QStringC1EPK5QChari")] static extern void StringInit(IntPtr self,IntPtr text,int n);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 // Only constant UI strings are interned for the lifetime of QApplication.
 static readonly Dictionary<string,IntPtr> strings=new Dictionary<string,IntPtr>();
 static IntPtr Q(string text){
  IntPtr s;
  if(!strings.TryGetValue(text,out s)){
   s=Allocate(16);
   var chars=Marshal.StringToHGlobalUni(text);
   try{StringInit(s,chars,text.Length);}finally{Marshal.FreeHGlobal(chars);}
   strings.Add(text,s);
  }
  return s;
 }
 static IntPtr tabs,hwnd;
 static List<Front> slots=new List<Front>();
 static int selected=-1;
 static DateTime nextSample;
 static Dictionary<string,string> device,binding;
 static void Sample(){
  if(DateTime.UtcNow<nextSample)return;
  nextSample=DateTime.UtcNow.AddSeconds(2);
  try{
   var nics=NetworkInterface.GetAllNetworkInterfaces();
   foreach(var f in slots){
    f.online=false;
    var key=f.b?"Guid":"Original";
    if(device==null||!device.ContainsKey(key))continue;
    var nic=nics.FirstOrDefault(n=>String.Equals(n.Id,device[key],StringComparison.OrdinalIgnoreCase));
    f.online=nic!=null && nic.OperationalStatus==OperationalStatus.Up &&
     nic.GetIPProperties().UnicastAddresses.Any(x=>x.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork
     && !x.Address.ToString().StartsWith("169.254.") && x.Address.ToString()!="0.0.0.0");
   }
  }catch(NetworkInformationException){foreach(var f in slots)f.online=false;}
 }
 bool online;
 static bool busy;
 string status;
 static void Refresh(object sender,EventArgs e){
  if(busy)return;
  busy=true;
  try{
   Sample();
   if(wake.WaitOne(0))Restore();
   bool hidden=Visible(tabs,IntPtr.Zero)==0;
   if(hidden!=inTray){
    inTray=hidden;
    if(!hidden)hwnd=WinId(tabs);
    Log(hidden?"in tray":"window shown");
   }
   int index=Index(tabs);
   if(index<0||index>=slots.Count)return;
   if(index!=selected){Log("selected "+slots[index].label);selected=index;}
   for(int i=0;i<slots.Count;i++){
    Front f=slots[i];
    f.HidePanelIcon();
    string next=f.LoggedIn?(f.online?"已连接":"已登录"):(f.online?"网卡在线":"未登录");
    if(next!=f.status){Caption(tabs,i,Q("连接 "+f.label+"    "+next));Log(f.label+" "+next);f.status=next;}
    if(hidden || Modal()!=IntPtr.Zero || IsIconic(hwnd))continue;
    bool visible=Visible(f.panel,tabs)!=0;
    if(i==index&&!visible){Show(f.panel);Log("restored "+f.label);}
    if(i!=index&&visible)Hide(f.panel);
   }
   UpdateTooltip();
  }finally{busy=false;}
 }
 static bool Running(string name){
  try{using(var s=new ServiceController(name)){return s.Status==ServiceControllerStatus.Running;}}
  catch(InvalidOperationException){return false;}
 }
 void CheckProject(){
  string root=binding["Config"];
  foreach(string sub in new[]{"",label,label+@"\config",label+@"\_",label+@"\_\config"}){
   string path=Path.Combine(root,sub);
   Require(Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"项目配置目录缺失或指向其他位置，请检查 "+path);
   foreach(string entry in Directory.EnumerateFileSystemEntries(path))
    Require((File.GetAttributes(entry)&FileAttributes.ReparsePoint)==0,"项目配置不能包含链接。");
  }
  string tag=b?"UDskB2":"UDskA1";
  string exe=Path.Combine(binding["Backend"],tag,"serviceclient",tag+"CS.exe");
  string expected=binding[label];
  using(var sha=System.Security.Cryptography.SHA256.Create())
  using(var file=File.OpenRead(exe))
   Require(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant()==expected,"项目专用引擎不匹配，已停止加载。");
 }
 [STAThread] static int Main(){
  SetErrorMode(3);
  bool first;
  using(wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\UniDeskNativeShowWindow"))
  using(var guard=new Mutex(true,@"Local\UniDeskNativeOneUI",out first)){
   if(!first){
    wake.Set();
    return 0;
   }
   try{
    Require(!Process.GetProcessesByName("UniVPN").Any(p=>p.Id!=Process.GetCurrentProcess().Id) && Process.GetProcessesByName("UDskB2").Length==0,"请先退出单独运行的 UniVPN 客户端，再启动多连接。");
    string log=Path.Combine(dir,"startup.log");
    if(File.Exists(log)&&new FileInfo(log).Length>262144)File.Delete(log);
    Log("starting pid="+Process.GetCurrentProcess().Id);
    var json=new System.Web.Script.Serialization.JavaScriptSerializer();
    binding=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,"binding.json")));
    string metadata=Path.Combine(binding["Backend"],"device.json");
    if(File.Exists(metadata)){
     device=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(metadata));
     Require(new Guid(device["Guid"])!=new Guid(device["Original"]),"网卡冲突");
    }
    Require(device!=null,"找不到专用网卡。请从便携入口启动。");
    StartQt();
    tabs=Allocate(1024);NewTabs(tabs,IntPtr.Zero);
    Size(tabs,684,429);
    Style(tabs,Q("QTabWidget::pane {border: 1px solid #c5d5e6; background:white;} QTabBar::tab {width: 340px; height: 40px; font: 10pt 'Microsoft YaHei UI'; color:#40546b; background:#edf2f7; border-bottom: 3px solid #d4deea;} QTabBar::tab:selected {background:white; color:#005fae; border-bottom-color:#0075cc;} QTabBar::tab:hover {background:#e0efff;}"));
    string missing="";
    foreach(var f in new Front[]{new Front(false),new Front(true)}){
     string svc=f.b?"UDskB2Service":"UDskA1Service";
     if(!Running(svc)){missing+="   "+f.label+" 不可用，请启动 "+svc+" 并重开";continue;}
     if(device==null||!NetworkInterface.GetAllNetworkInterfaces().Any(n=>String.Equals(n.Id,device[f.b?"Guid":"Original"],StringComparison.OrdinalIgnoreCase))){
      missing+="   "+f.label+" 网卡不可用";continue;
     }
     f.CheckProject();
     f.Init();
     Parent(f.panel,tabs,0);
     Add(tabs,f.panel,Q("连接 "+f.label));
     slots.Add(f);
    }
    Require(slots.Count>0,"请先启动 UDskA1Service 或 UDskB2Service。");
    Title(tabs,Q("UniVPN 多连接"+missing));
    Show(tabs);hwnd=WinId(tabs);
    CreateTray();
    Log("window "+hwnd);
    using(var timer=new System.Windows.Forms.Timer()){
     timer.Interval=350;timer.Tick+=Refresh;timer.Start();
#if TRAY_TEST
     BeginTrayTest();
#endif
     int result=Run();timer.Stop();
     Log("exit "+result);return result;
    }
   }catch(Exception ex){
    Log(ex.GetType().Name+" "+ex.Message);
    MessageBox.Show(ex.Message,"UniVPN 多连接",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;
   }finally{DisposeTray();foreach(var f in slots)f.Shutdown();}
  }
 }
}
