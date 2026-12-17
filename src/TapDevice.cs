using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class TapDevice {
  const string setup="setupapi.dll";
  [StructLayout(LayoutKind.Sequential)]
  struct Dev { public int size; public Guid cls; public uint devinst; public UIntPtr reserved; }
  [DllImport(setup,SetLastError=true)]
  static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid g,IntPtr hwnd);
  [DllImport(setup,SetLastError=true,CharSet=CharSet.Unicode)]
  static extern bool SetupDiCreateDeviceInfo(IntPtr list,string name,ref Guid g,string description,IntPtr hwnd,int flags,ref Dev d);
  [DllImport(setup,SetLastError=true,CharSet=CharSet.Unicode)]
  static extern bool SetupDiSetDeviceRegistryProperty(IntPtr list,ref Dev d,int property,byte[] data,int len);
  [DllImport(setup,SetLastError=true)]
  static extern bool SetupDiCallClassInstaller(int code,IntPtr list,ref Dev d);
  [DllImport(setup,SetLastError=true,CharSet=CharSet.Unicode)]
  static extern bool SetupDiGetDeviceInstanceId(IntPtr list,ref Dev d,StringBuilder id,int size,out int required);
  [DllImport("newdev.dll",SetLastError=true)]
  static extern bool DiInstallDevice(IntPtr hwnd,IntPtr list,ref Dev d,IntPtr driver,int flags,out bool reboot);
  [DllImport(setup)] static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
  static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
  public static string Add(){
    var cls = new Guid("4d36e972-e325-11ce-bfc1-08002be10318");
    IntPtr list=SetupDiCreateDeviceInfoList(ref cls,IntPtr.Zero);
    Check(list!=new IntPtr(-1));
    var d=new Dev(); d.size=Marshal.SizeOf(d);
    bool registered=false;
    try {
      Check(SetupDiCreateDeviceInfo(list,"Net",ref cls,null,IntPtr.Zero,1,ref d));
      var hw=Encoding.Unicode.GetBytes("tap0901\0\0");
      Check(SetupDiSetDeviceRegistryProperty(list,ref d,1,hw,hw.Length));
      Check(SetupDiCallClassInstaller(0x19,list,ref d));
      registered=true;
      int req; var id=new StringBuilder(512);
      Check(SetupDiGetDeviceInstanceId(list,ref d,id,id.Capacity,out req));
      bool restart;
      Check(DiInstallDevice(IntPtr.Zero,list,ref d,IntPtr.Zero,0,out restart));
      return id.ToString();
    }catch{ if(registered)SetupDiCallClassInstaller(5,list,ref d);throw; }
    finally{ SetupDiDestroyDeviceInfoList(list); }
  }
}
