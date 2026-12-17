using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Front {
 const string Core="Qt5Core.dll";
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
 [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module,string name);
 [DllImport(Core,CallingConvention=CallingConvention.Cdecl,EntryPoint="_Z20qt_qFindChild_helperPK7QObjectRK7QStringRK11QMetaObject6QFlagsIN2Qt15FindChildOptionEE")]
 static extern IntPtr FindChild(IntPtr root,IntPtr name,IntPtr type,int options);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN15QSystemTrayIcon10setVisibleEb")]
 static extern void SetTrayVisible(IntPtr icon,byte show);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZNK15QSystemTrayIcon9isVisibleEv")]
 static extern byte TrayVisible(IntPtr icon);
 [DllImport(Core,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Ansi,ExactSpelling=true,EntryPoint="_ZN7QObject7connectEPKS_PKcS1_S3_N2Qt14ConnectionTypeE")]
 static extern IntPtr Connect(IntPtr result,IntPtr sender,string signal,IntPtr receiver,string slot,int mode);
 [DllImport(Core,CallingConvention=This,EntryPoint="_ZN11QMetaObject10ConnectionD1Ev")]
 static extern void ReleaseConnectionHandle(IntPtr result);

 static EventWaitHandle wake;
 static bool inTray;
 static NotifyIcon tray;
 static ContextMenu menu;
 static Icon logo;
 static IntPtr anyName,iconType;
 IntPtr innerClose;

 void PrepareTray(){
  if(anyName==IntPtr.Zero){
   anyName=Allocate(16);StringInit(anyName,IntPtr.Zero,0);
   iconType=GetProcAddress(GetModuleHandle(Widgets),"_ZN15QSystemTrayIcon16staticMetaObjectE");
   Require(iconType!=IntPtr.Zero,"未找到 Qt 托盘组件");
  }
  HidePanelIcon();
  // VpnTitle::staticMetaObject for the pinned 10781.3.564.0729 panel libraries.
  // Listen to explicit close clicks, leaving automatic panel hiding independent.
  var titleType=IntPtr.Add(GetModuleHandle(b?"PanelB.dll":"PanelA.dll"),0x1640f0);
  var title=FindChild(panel,anyName,titleType,1);
  if(title==IntPtr.Zero){Log(label+" no inner title");return;}
  var result=Allocate(16);
  try{
   Connect(result,title,"2signalClose()",tabs,"1hide()",0);
   if(Marshal.ReadIntPtr(result)!=IntPtr.Zero)innerClose=title;
   ReleaseConnectionHandle(result);
  }finally{Marshal.FreeHGlobal(result);}
  Log(label+" close bound="+(innerClose!=IntPtr.Zero));
 }
 void HidePanelIcon(){
  // Re-query the Qt-owned child in case the panel recreated it on a state change.
  IntPtr icon=FindChild(panel,anyName,iconType,1);
  if(icon==IntPtr.Zero)return;
  if(TrayVisible(icon)!=0){
   SetTrayVisible(icon,0);
   Log(label+" native tray hidden="+(TrayVisible(icon)==0));
  }
 }
 static void Restore(){
  if(Visible(tabs,IntPtr.Zero)==0||IsIconic(hwnd))Normal(tabs);
  // Qt destroys the top-level HWND on close and recreates it when shown.
  hwnd=WinId(tabs);
  var modal=Modal();
  SetForegroundWindow(modal==IntPtr.Zero?hwnd:WinId(modal));
 }
 static void ExitFromTray(object sender,EventArgs e){
  if(Modal()!=IntPtr.Zero){Restore();return;}
  nextSample=DateTime.MinValue;Sample();
  if(slots.Any(f=>f.LoggedIn||f.online) && MessageBox.Show("退出可能会断开正在使用的 VPN。确定退出？","UniVPN 多连接",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  Log("quit via tray");
  Quit();
 }
 static void UpdateTooltip(){
  if(tray==null)return;
  string title="UniVPN 多连接  "+String.Join("   ",slots.Select(f=>f.label+" "+f.status));
  if(tray.Text!=title)tray.Text=title;
 }
 static void CreateTray(){
  logo=new Icon(Path.Combine(dir,@"image\ICON.ico"),SystemInformation.SmallIconSize);
  menu=new ContextMenu();
  menu.MenuItems.Add("打开主窗口",delegate{Restore();}).DefaultItem=true;
  menu.MenuItems.Add("-");
  menu.MenuItems.Add("退出 UniVPN 多连接",ExitFromTray);
  tray=new NotifyIcon{Icon=logo,Text="UniVPN 多连接",ContextMenu=menu};
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Restore();};
  tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Restore();};
  tray.Visible=true;
  Log("shared tray ready");
 }
 static void DisposeTray(){
  if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
  if(menu!=null)menu.Dispose();
  if(logo!=null)logo.Dispose();
 }
}
