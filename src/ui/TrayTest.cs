using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;
using System.Drawing;
partial class Front {
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN7QWidget5closeEv")]
 static extern byte CloseWindow(IntPtr self);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN15QAbstractButton5clickEv")]
 static extern void ClickButton(IntPtr self);
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZNK7QWidget7childAtERK6QPoint")]
 static extern IntPtr ChildAt(IntPtr widget,ref Point point);
 [DllImport(Core,CallingConvention=This,EntryPoint="_ZNK11QMetaObject4castEP7QObject")]
 static extern IntPtr Cast(IntPtr type,IntPtr obj);
 static void ClosePanel(Front f){
  var pos=new Point(655,18);
  var button=ChildAt(f.panel,ref pos);
  var buttonType=GetProcAddress(GetModuleHandle(Widgets),"_ZN15QAbstractButton16staticMetaObjectE");
  Check(button!=IntPtr.Zero&&buttonType!=IntPtr.Zero&&Cast(buttonType,button)!=IntPtr.Zero,"close button at title");
  ClickButton(button);
 }
 [DllImport(Widgets,CallingConvention=This,EntryPoint="_ZN10QTabWidget15setCurrentIndexEi")]
 static extern void SelectTab(IntPtr self,int index);
 [StructLayout(LayoutKind.Sequential)] struct IconId{public int size;public IntPtr window;public uint id;public Guid guid;}
 [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref IconId id,out Rectangle rect);
 static Timer probe;
 static int stage=0;
 static void Check(bool ok,string name){
  Log("TRAY TEST "+name+" "+(ok?"PASS":"FAIL"));
  if(!ok)throw new Exception(name);
 }
 static object Field(string key){
  return typeof(NotifyIcon).GetFields(BindingFlags.Instance|BindingFlags.NonPublic).First(f=>f.Name.TrimStart('_').ToLowerInvariant()==key).GetValue(tray);
 }
 static void BeginTrayTest(){
  probe=new Timer{Interval=1250};
  probe.Tick+=delegate{
   if(slots.Any(f=>f.LoggedIn||f.online)||Modal()!=IntPtr.Zero){probe.Stop();Log("Test interrupted");return;}
   try{
    switch(stage++){
     case 0:
      Check(slots.Count==2 && slots.All(f=>{var icon=FindChild(f.panel,anyName,iconType,1);return icon!=IntPtr.Zero && TrayVisible(icon)==0;}),"two native icons hidden");
      var key=new IconId{size=Marshal.SizeOf(typeof(IconId)),window=((NativeWindow)Field("window")).Handle,id=Convert.ToUInt32(Field("id"))};
      Rectangle rect;
      Check(Shell_NotifyIconGetRect(ref key,out rect)>=0,"shared icon registered in Explorer");
      Check(CloseWindow(tabs)!=0,"title close accepted");
      break;
     case 1:
      Check(inTray && Visible(tabs,IntPtr.Zero)==0,"title close kept application running");
      menu.MenuItems[0].PerformClick();break;
     case 2:
      Check(!inTray && Visible(tabs,IntPtr.Zero)!=0,"tray menu restored");
      Check(slots[0].innerClose!=IntPtr.Zero,"A close found");
      ClosePanel(slots[0]);break;
     case 3:
      Check(inTray,"A close hid window");Restore();break;
     case 4:
      Check(Visible(slots[0].panel,tabs)!=0 && !inTray,"A panel restored");
      SelectTab(tabs,1);break;
     case 5:
      Check(Index(tabs)==1 && slots[1].innerClose!=IntPtr.Zero,"B close found");
      ClosePanel(slots[1]);break;
     case 6:
      Check(inTray,"B close hid window");wake.Set();break;
     case 7:
      Check(Visible(slots[1].panel,tabs)!=0 && !inTray && Index(tabs)==1,"shortcut restored same B panel");
      probe.Stop();menu.MenuItems[2].PerformClick();break;
    }
   }catch(Exception ex){Log("TRAY TEST failed "+ex.Message);probe.Stop();Quit();}
  };
  probe.Start();
 }
}
