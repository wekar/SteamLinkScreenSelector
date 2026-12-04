using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Steam Link Screen Selector")]
[assembly: AssemblyProduct("Steam Link Screen Selector")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

[StructLayout(LayoutKind.Sequential)] struct RECT{public int L,T,R,B;public RECT(Rectangle r){L=r.Left;T=r.Top;R=r.Right;B=r.Bottom;}}
[StructLayout(LayoutKind.Sequential)] struct PT{public int X,Y;}

static class W
{
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p,IntPtr l);
 public delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,uint c);
 [DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtr(IntPtr h,int i);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref PT p);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr CreateWindowEx(int ex,string cls,string n,int st,int x,int y,int w,int h,IntPtr p,IntPtr m,IntPtr i,IntPtr a);
 [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr h,IntPtr r,bool e);
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int ht,bool r);
 [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string n);

 [StructLayout(LayoutKind.Sequential)] public struct TP{public int f;public RECT d;public RECT s;public byte op;public int vis;public int co;}
 [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dst,IntPtr src,out IntPtr t);
 [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr t);
 [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr t,ref TP p);
 [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr t,out PT s);
 [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int a,out int v,int s);

 public static void Thumb(IntPtr t,Rectangle d,bool client){ var p=new TP(); p.f=0x1D; p.d=new RECT(d); p.op=255; p.vis=1; p.co=client?1:0; DwmUpdateThumbnailProperties(t,ref p); }
 public static void Unthumb(ref IntPtr t){ if(t!=IntPtr.Zero){ DwmUnregisterThumbnail(t); t=IntPtr.Zero; } }
 public static Rectangle Fit(Size s,Rectangle b){ if(s.Width<1||s.Height<1)return b; double k=Math.Min((double)b.Width/s.Width,(double)b.Height/s.Height); int w=(int)(s.Width*k),h=(int)(s.Height*k); return new Rectangle(b.X+(b.Width-w)/2,b.Y+(b.Height-h)/2,w,h); }

 public static void Windows(List<IntPtr> ws,List<string> ts){
  uint me=(uint)Process.GetCurrentProcess().Id;
  EnumWindows((h,l)=>{
   if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero)return true;
   if(((long)GetWindowLongPtr(h,-20)&0x80)!=0)return true;
   int cl; if(DwmGetWindowAttribute(h,14,out cl,4)==0&&cl!=0)return true;
   uint pid; GetWindowThreadProcessId(h,out pid); if(pid==me)return true;
   var sb=new StringBuilder(256); GetClassName(h,sb,256); if(sb.ToString()=="Progman")return true;
   sb.Length=0; GetWindowText(h,sb,256); if(sb.Length==0)return true;
   ws.Add(h); ts.Add(sb.ToString()); return true;
  },IntPtr.Zero);
 }
}

class Canvas:Form
{
 public IntPtr mag,thumb;
 public Canvas(){ FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; BackColor=Color.Black; StartPosition=FormStartPosition.Manual; TopMost=true; }
 protected override bool ShowWithoutActivation{ get{ return true; } }
 protected override CreateParams CreateParams{ get{ var p=base.CreateParams; p.ExStyle|=0x08000080; return p; } }
 public void Clear(){ W.Unthumb(ref thumb); if(mag!=IntPtr.Zero){ W.DestroyWindow(mag); mag=IntPtr.Zero; } }
}

class Preview:Form
{
 public IntPtr mag,t2,t2app; public bool quiet;
 public Preview(Size v){ Text="Virtual screen"; BackColor=Color.Black; StartPosition=FormStartPosition.CenterScreen; ClientSize=new Size(800,800*v.Height/v.Width); try{ Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); }catch{} }
 protected override void OnResize(EventArgs e){ base.OnResize(e); App.UpdPreview(); }
 protected override void OnFormClosed(FormClosedEventArgs e){ W.Unthumb(ref t2); base.OnFormClosed(e); }
}

class Picker:Form
{
 public IntPtr Sel;
 List<IntPtr> ws=new List<IntPtr>(),th=new List<IntPtr>(); List<string> ts=new List<string>();
 int tw=280,tht=210,cols,hov=-1;
 public Picker(){
  Text="Choose the application to stream"; FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
  StartPosition=FormStartPosition.CenterScreen; BackColor=Color.FromArgb(30,30,30); ForeColor=Color.White; KeyPreview=true; TopMost=true; DoubleBuffered=true;
  W.Windows(ws,ts);
  int n=Math.Max(1,ws.Count); cols=Math.Min(n,(int)Math.Ceiling(Math.Sqrt(n*1.5))); int rows=(n+cols-1)/cols;
  var wa=Screen.PrimaryScreen.WorkingArea; double k=Math.Min(1.0,Math.Min((wa.Width-60.0)/(cols*tw),(wa.Height-100.0)/(rows*tht)));
  tw=(int)(tw*k); tht=(int)(tht*k); ClientSize=new Size(cols*tw+12,rows*tht+12);
 }
 Rectangle Tile(int i){ return new Rectangle(6+(i%cols)*tw,6+(i/cols)*tht,tw,tht); }
 int Hit(Point p){ for(int i=0;i<ws.Count;i++) if(Tile(i).Contains(p)) return i; return -1; }
 protected override void OnShown(EventArgs e){
  base.OnShown(e);
  for(int i=0;i<ws.Count;i++){
   IntPtr t; W.DwmRegisterThumbnail(Handle,ws[i],out t); th.Add(t);
   PT s; W.DwmQueryThumbnailSourceSize(t,out s); var r=Tile(i);
   W.Thumb(t,W.Fit(new Size(s.X,s.Y),new Rectangle(r.X+10,r.Y+10,r.Width-20,r.Height-44)),false);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  if(ws.Count==0){ TextRenderer.DrawText(e.Graphics,"No application windows found.",Font,ClientRectangle,ForeColor); return; }
  for(int i=0;i<ws.Count;i++){
   var r=Tile(i); r.Inflate(-3,-3);
   if(i==hov) using(var b=new SolidBrush(Color.FromArgb(0,90,160))) e.Graphics.FillRectangle(b,r);
   TextRenderer.DrawText(e.Graphics,ts[i],Font,new Rectangle(r.X+6,r.Bottom-30,r.Width-12,26),ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
  }
 }
 protected override void OnMouseMove(MouseEventArgs e){ int h=Hit(e.Location); if(h!=hov){ hov=h; Invalidate(); } }
 protected override void OnMouseClick(MouseEventArgs e){ int h=Hit(e.Location); if(h>=0){ Sel=ws[h]; DialogResult=DialogResult.OK; } }
 protected override void OnKeyDown(KeyEventArgs e){ if(e.KeyCode==Keys.Escape) Close(); }
 protected override void OnFormClosed(FormClosedEventArgs e){ for(int i=0;i<th.Count;i++){ var t=th[i]; W.Unthumb(ref t); } base.OnFormClosed(e); }
}

static class Vdd
{
 [StructLayout(LayoutKind.Sequential)] struct DEVINFO{public uint cb;public Guid g;public uint inst;public IntPtr r;}
 [DllImport("setupapi.dll")] static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid g,IntPtr h);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiCreateDeviceInfo(IntPtr s,string n,ref Guid g,string d,IntPtr h,uint f,ref DEVINFO di);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiSetDeviceRegistryProperty(IntPtr s,ref DEVINFO di,uint p,byte[] b,uint n);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceRegistryProperty(IntPtr s,ref DEVINFO di,uint p,out uint t,byte[] b,uint n,out uint r);
 [DllImport("setupapi.dll")] static extern bool SetupDiCallClassInstaller(uint f,IntPtr s,ref DEVINFO di);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g,string e,IntPtr h,uint f);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr s,uint i,ref DEVINFO di);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
 [DllImport("newdev.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool UpdateDriverForPlugAndPlayDevices(IntPtr h,string id,string inf,uint f,out bool rb);
 [DllImport("newdev.dll",CharSet=CharSet.Unicode)] static extern bool DiUninstallDriver(IntPtr h,string inf,uint f,out bool rb);

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DD{public int cb;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string str;public int flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DM{[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string dev;public short spec,drv,size,extra;public int fields,x,y,ori,fixo;public short c1,c2,c3,c4,c5;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string form;public short logpx;public int bpp,w,h,dflags,freq,i1,i2,i3,i4,r1,r2,pw,ph;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string d,uint i,ref DD dd,uint f);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string d,int m,ref DM dm);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string d,ref DM dm,IntPtr h,uint f,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int ApplyDisplay(string d,IntPtr dm,IntPtr h,uint f,IntPtr l);

 const string HW="Root\\MttVDD", KEY=@"SOFTWARE\MikeTheTech\VirtualDisplayDriver";
 static Guid DISPLAY=new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
 public static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"SteamLinkScreenSelector");

 static List<DD> Devices(){ var l=new List<DD>(); var d=new DD(); d.cb=Marshal.SizeOf(d); for(uint i=0;EnumDisplayDevices(null,i,ref d,0);i++){ l.Add(d); d=new DD(); d.cb=Marshal.SizeOf(d); } return l; }

 public static string Find(out bool attached){
  attached=false;
  foreach(var d in Devices()) if((d.str??"").Contains("Virtual Display Driver")||(d.id??"").IndexOf("MttVDD",StringComparison.OrdinalIgnoreCase)>=0){ attached=(d.flags&1)!=0; return d.name; }
  return null;
 }

 public static Rectangle Bounds(string dev){ var m=new DM(); m.size=(short)Marshal.SizeOf(m); if(!EnumDisplaySettings(dev,-1,ref m))return Rectangle.Empty; return new Rectangle(m.x,m.y,m.w,m.h); }

 public static int Set(string dev,int w,int h){
  int x=0;
  if(w>0) foreach(var d in Devices()) if((d.flags&1)!=0&&d.name!=dev) x=Math.Max(x,Bounds(d.name).Right);
  var m=new DM(); m.size=(short)Marshal.SizeOf(m); m.fields=0x180020; m.x=x; m.y=0; m.w=w; m.h=h;
  int r=ChangeDisplaySettingsEx(dev,ref m,IntPtr.Zero,0x10000001,IntPtr.Zero);
  ApplyDisplay(null,IntPtr.Zero,IntPtr.Zero,0,IntPtr.Zero);
  return r;
 }

 static int Each(bool remove){
  int n=0; IntPtr s=SetupDiGetClassDevs(ref DISPLAY,null,IntPtr.Zero,0);
  var di=new DEVINFO(); di.cb=(uint)Marshal.SizeOf(di);
  for(uint i=0;SetupDiEnumDeviceInfo(s,i,ref di);i++){
   var b=new byte[2048]; uint t,r;
   if(SetupDiGetDeviceRegistryProperty(s,ref di,1,out t,b,(uint)b.Length,out r)&&Encoding.Unicode.GetString(b,0,(int)r).IndexOf(HW,StringComparison.OrdinalIgnoreCase)>=0){ n++; if(remove) SetupDiCallClassInstaller(5,s,ref di); }
  }
  SetupDiDestroyDeviceInfoList(s); return n;
 }

 const string XML="<?xml version='1.0' encoding='utf-8'?>\r\n<vdd_settings><monitors><count>1</count></monitors><gpu><friendlyname>default</friendlyname></gpu><global><g_refresh_rate>60</g_refresh_rate></global><resolutions>{0}</resolutions><options><CustomEdid>false</CustomEdid><PreventSpoof>false</PreventSpoof><EdidCeaOverride>false</EdidCeaOverride><HardwareCursor>true</HardwareCursor><SDR10bit>false</SDR10bit><HDRPlus>false</HDRPlus><logging>false</logging><debuglogging>false</debuglogging></options></vdd_settings>\r\n";

 public static int Setup(bool install){
  string inf=Path.Combine(Dir,"MttVDD.inf"); bool rb;
  try{
   if(install){
    Directory.CreateDirectory(Dir);
    foreach(var n in new[]{"MttVDD.inf","MttVDD.cat","MttVDD.dll"})
     using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) using(var f=File.Create(Path.Combine(Dir,n))) s.CopyTo(f);
    var res=new StringBuilder();
    foreach(var r in App.RES) res.AppendFormat("<resolution><width>{0}</width><height>{1}</height><refresh_rate>60</refresh_rate></resolution>",r[0],r[1]);
    File.WriteAllText(Path.Combine(Dir,"vdd_settings.xml"),string.Format(XML,res));
    using(var k=Registry.LocalMachine.CreateSubKey(KEY)) k.SetValue("VDDPATH",Dir);
    if(Each(false)==0){
     IntPtr s=SetupDiCreateDeviceInfoList(ref DISPLAY,IntPtr.Zero);
     var di=new DEVINFO(); di.cb=(uint)Marshal.SizeOf(di);
     var hw=Encoding.Unicode.GetBytes(HW+"\0\0");
     bool ok=SetupDiCreateDeviceInfo(s,"Display",ref DISPLAY,null,IntPtr.Zero,1,ref di)&&SetupDiSetDeviceRegistryProperty(s,ref di,1,hw,(uint)hw.Length)&&SetupDiCallClassInstaller(0x19,s,ref di);
     SetupDiDestroyDeviceInfoList(s);
     if(!ok) return 2;
    }
    if(!UpdateDriverForPlugAndPlayDevices(IntPtr.Zero,HW,inf,1,out rb)) return Marshal.GetLastWin32Error();
   } else {
    Each(true);
    try{ DiUninstallDriver(IntPtr.Zero,inf,0,out rb); }catch{}
    Registry.LocalMachine.DeleteSubKeyTree(KEY,false);
    try{ Directory.Delete(Dir,true); }catch{}
   }
   return 0;
  }catch{ return 1; }
 }
}

class App
{
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
 [DllImport("kernel32.dll")] static extern IntPtr GetProcAddress(IntPtr m,string n);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a,bool i,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr h,IntPtr a,UIntPtr s,uint t,uint p);
 [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr h,IntPtr a,UIntPtr s,uint t);
 [DllImport("kernel32.dll")] static extern bool VirtualProtectEx(IntPtr h,IntPtr a,UIntPtr s,uint np,out uint op);
 [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr h,IntPtr a,byte[] b,UIntPtr s,out UIntPtr w);
 [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h,IntPtr a,byte[] b,UIntPtr s,out UIntPtr r);
 [DllImport("kernel32.dll")] static extern bool FlushInstructionCache(IntPtr h,IntPtr a,UIntPtr s);
 [DllImport("kernel32.dll")] static extern bool IsWow64Process(IntPtr h,out bool w);

 [StructLayout(LayoutKind.Sequential)] struct LUID{public uint Lo;public int Hi;}
 [StructLayout(LayoutKind.Sequential)] struct SRC{public LUID ad;public uint id;public uint mi;}
 [StructLayout(LayoutKind.Sequential)] struct TGT{public LUID ad;public uint id;public uint mi;public uint ot;public uint rot;public uint scl;public uint rn;public uint rd;public uint slo;public uint av;public uint fl;}
 [StructLayout(LayoutKind.Sequential)] struct PATH{public SRC src;public uint pad;public TGT tgt;public uint fl;}
 [StructLayout(LayoutKind.Sequential,Size=64)] struct MODE{}
 [StructLayout(LayoutKind.Sequential)] struct HDR{public uint type;public uint size;public LUID ad;public uint id;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SRCNAME{public HDR h;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct TGTNAME{public HDR h;public uint fl;public uint ot;public ushort man;public ushort prod;public uint conn;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string friendly;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string path;}
 [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f,out uint np,out uint nm);
 [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f,ref uint np,[Out]PATH[] pa,ref uint nm,[Out]MODE[] ma,IntPtr c);
 [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SRCNAME r);
 [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TGTNAME r);

 [StructLayout(LayoutKind.Sequential)] struct MAGT{[MarshalAs(UnmanagedType.ByValArray,SizeConst=9)]public float[] v;}
 [DllImport("magnification.dll")] static extern bool MagInitialize();
 [DllImport("magnification.dll")] static extern bool MagSetWindowSource(IntPtr h,RECT r);
 [DllImport("magnification.dll")] static extern bool MagSetWindowTransform(IntPtr h,ref MAGT t);
 [DllImport("magnification.dll")] static extern bool MagSetWindowFilterList(IntPtr h,int mode,int n,IntPtr[] l);

 [StructLayout(LayoutKind.Sequential)] struct MLL{public int x,y;public uint data,flags,time;public IntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] struct INPUT{public int type,pad;public int dx,dy;public uint data,flags,time;public IntPtr extra;}
 delegate IntPtr HookProc(int c,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id,HookProc p,IntPtr m,uint t);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int c,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern uint SendInput(uint n,INPUT[] i,int s);

 static Dictionary<string,string> Friendly(){
  var map=new Dictionary<string,string>();uint np,nm;
  if(GetDisplayConfigBufferSizes(2,out np,out nm)!=0)return map;
  var pa=new PATH[np];var ma=new MODE[nm];
  if(QueryDisplayConfig(2,ref np,pa,ref nm,ma,IntPtr.Zero)!=0)return map;
  for(int i=0;i<np;i++){
   var s=new SRCNAME();s.h.type=1;s.h.size=(uint)Marshal.SizeOf(typeof(SRCNAME));s.h.ad=pa[i].src.ad;s.h.id=pa[i].src.id;
   if(DisplayConfigGetDeviceInfo(ref s)!=0||string.IsNullOrEmpty(s.name))continue;
   var t=new TGTNAME();t.h.type=2;t.h.size=(uint)Marshal.SizeOf(typeof(TGTNAME));t.h.ad=pa[i].tgt.ad;t.h.id=pa[i].tgt.id;
   if(DisplayConfigGetDeviceInfo(ref t)==0&&!string.IsNullOrEmpty(t.friendly)&&!map.ContainsKey(s.name))map[s.name]=t.friendly;
  }
  return map;
 }

 const uint PROC=0x438,MEM=0x3000,RWX=0x40,RELEASE=0x8000;
 static IntPtr hProc=IntPtr.Zero,cave=IntPtr.Zero,gcp=IntPtr.Zero;
 static byte[] orig;
 static bool hooked=false;
 static int targetPid=0;
 static NotifyIcon Ni;
 static int[] curRect=null;
 static readonly int[] ID={0,0,0,0,1,1};

 static void Add(List<byte> l,params byte[] b){ l.AddRange(b); }

 static string Install(int[] r,int[] m){
  var ps=Process.GetProcessesByName("steam");
  if(ps.Length==0)return "Steam is not running (no 'steam' process). Start Steam first.";
  targetPid=ps[0].Id;
  hProc=OpenProcess(PROC,false,targetPid);
  if(hProc==IntPtr.Zero){ int e=Marshal.GetLastWin32Error(); return "Cannot open Steam process (OpenProcess err "+e+"). "+(e==5?"Access denied - run this app as the SAME user as Steam, or as admin if Steam is elevated.":"Try running as admin."); }
  bool wow=false; try{ IsWow64Process(hProc,out wow); }catch{}
  if(wow){ CloseHandle(hProc); hProc=IntPtr.Zero; return "This Steam is 32-bit (WOW64). This tool only hooks the 64-bit Steam client. Update Steam to the current (64-bit) client."; }
  gcp=GetProcAddress(GetModuleHandle("user32.dll"),"GetCursorPos");
  var pre=new byte[24]; UIntPtr u; Marshal.Copy(gcp,pre,0,24);
  var chk=new byte[1];
  if(!ReadProcessMemory(hProc,gcp,chk,(UIntPtr)1,out u)){ int e=Marshal.GetLastWin32Error(); CloseHandle(hProc); hProc=IntPtr.Zero; return "ReadProcessMemory failed (err "+e+") at GetCursorPos. Likely a bitness/ASLR mismatch."; }
  int j=-1; for(int i=0;i<=16;i++){ if(pre[i]==0x48&&pre[i+1]==0xFF&&pre[i+2]==0x25){ j=i; break; } }
  if(j<0){ string hex=BitConverter.ToString(pre); CloseHandle(hProc); hProc=IntPtr.Zero; return "GetCursorPos prologue not recognized on this Windows build. Bytes: "+hex; }
  byte[] setup=new byte[j]; Array.Copy(pre,0,setup,0,j);
  int disp=BitConverter.ToInt32(pre,j+3);
  IntPtr wptr=(IntPtr)(gcp.ToInt64()+j+7+disp);
  var wb=new byte[8]; ReadProcessMemory(hProc,wptr,wb,(UIntPtr)8,out u);
  long worker=BitConverter.ToInt64(wb,0);
  cave=VirtualAllocEx(hProc,IntPtr.Zero,(UIntPtr)512,MEM,RWX);
  if(cave==IntPtr.Zero){ int e=Marshal.GetLastWin32Error(); CloseHandle(hProc); hProc=IntPtr.Zero; return "VirtualAllocEx failed (err "+e+") - cannot allocate code cave in Steam."; }
  WriteParams(r,m);
  long ds=cave.ToInt64();
  var c=new List<byte>();
  Add(c,0x48,0x83,0xEC,0x28); Add(c,0x48,0x89,0x4C,0x24,0x20); c.AddRange(setup);
  c.Add(0x48); c.Add(0xB8); c.AddRange(BitConverter.GetBytes(worker)); Add(c,0xFF,0xD0);
  Add(c,0x48,0x8B,0x4C,0x24,0x20); c.Add(0x49); c.Add(0xBA); c.AddRange(BitConverter.GetBytes(ds));
  Add(c,0x8B,0x01,0x41,0x2B,0x42,0x10,0x41,0x0F,0xAF,0x42,0x20,0x99,0x41,0xF7,0x7A,0x24,0x41,0x03,0x42,0x18,0x45,0x8B,0x02,0x44,0x39,0xC0,0x41,0x0F,0x4C,0xC0,0x45,0x8B,0x4A,0x08,0x41,0xFF,0xC9,0x44,0x39,0xC8,0x41,0x0F,0x4F,0xC1,0x89,0x01);
  Add(c,0x8B,0x41,0x04,0x41,0x2B,0x42,0x14,0x41,0x0F,0xAF,0x42,0x20,0x99,0x41,0xF7,0x7A,0x24,0x41,0x03,0x42,0x1C,0x45,0x8B,0x42,0x04,0x44,0x39,0xC0,0x41,0x0F,0x4C,0xC0,0x45,0x8B,0x4A,0x0C,0x41,0xFF,0xC9,0x44,0x39,0xC8,0x41,0x0F,0x4F,0xC1,0x89,0x41,0x04);
  Add(c,0xB8,0x01,0x00,0x00,0x00,0x48,0x83,0xC4,0x28,0xC3);
  IntPtr codeAddr=(IntPtr)(ds+64);
  WriteProcessMemory(hProc,codeAddr,c.ToArray(),(UIntPtr)c.Count,out u);
  FlushInstructionCache(hProc,codeAddr,(UIntPtr)448);
  orig=new byte[14]; Array.Copy(pre,orig,14);
  var patch=new List<byte>(); Add(patch,0xFF,0x25,0,0,0,0); patch.AddRange(BitConverter.GetBytes(codeAddr.ToInt64()));
  uint old; VirtualProtectEx(hProc,gcp,(UIntPtr)16,RWX,out old);
  WriteProcessMemory(hProc,gcp,patch.ToArray(),(UIntPtr)patch.Count,out u);
  VirtualProtectEx(hProc,gcp,(UIntPtr)16,old,out old);
  FlushInstructionCache(hProc,gcp,(UIntPtr)16);
  hooked=true; curRect=r;
  return null;
 }

 static void WriteParams(int[] r,int[] m){ var b=new byte[40]; for(int i=0;i<4;i++) BitConverter.GetBytes(r[i]).CopyTo(b,i*4); for(int i=0;i<6;i++) BitConverter.GetBytes(m[i]).CopyTo(b,16+i*4); UIntPtr u; WriteProcessMemory(hProc,cave,b,(UIntPtr)40,out u); }

 static void Uninstall(){
  if(!hooked)return;
  try{ uint old; VirtualProtectEx(hProc,gcp,(UIntPtr)16,RWX,out old); UIntPtr u; WriteProcessMemory(hProc,gcp,orig,(UIntPtr)14,out u); VirtualProtectEx(hProc,gcp,(UIntPtr)16,old,out old); FlushInstructionCache(hProc,gcp,(UIntPtr)16); }catch{}
  try{ VirtualFreeEx(hProc,cave,UIntPtr.Zero,RELEASE); }catch{}
  try{ CloseHandle(hProc); }catch{}
  hProc=IntPtr.Zero; cave=IntPtr.Zero; hooked=false; curRect=null;
 }

 static void Unstale(){
  var ps=Process.GetProcessesByName("steam"); if(ps.Length==0)return;
  IntPtr h=OpenProcess(PROC,false,ps[0].Id); if(h==IntPtr.Zero)return;
  IntPtr g=GetProcAddress(GetModuleHandle("user32.dll"),"GetCursorPos");
  var mine=new byte[14]; Marshal.Copy(g,mine,0,14); var cur=new byte[14]; UIntPtr u;
  if(ReadProcessMemory(h,g,cur,(UIntPtr)14,out u)&&cur[0]==0xFF&&cur[1]==0x25&&mine[0]!=0xFF){
   uint old; VirtualProtectEx(h,g,(UIntPtr)16,RWX,out old); WriteProcessMemory(h,g,mine,(UIntPtr)14,out u); VirtualProtectEx(h,g,(UIntPtr)16,old,out old); FlushInstructionCache(h,g,(UIntPtr)16);
  }
  CloseHandle(h);
 }

 static bool Alive(){ try{ var p=Process.GetProcessById(targetPid); return p!=null && !p.HasExited && p.ProcessName.ToLower()=="steam"; }catch{ return false; } }

 static void SetMon(int[] r,int[] m){
  if(hooked && !Alive()){ hProc=IntPtr.Zero; cave=IntPtr.Zero; hooked=false; curRect=null; }
  if(r==null){ Uninstall(); return; }
  if(!hooked){ string err=Install(r,m); if(err!=null) Msg(err); }
  else { WriteParams(r,m); curRect=r; }
 }

 static void Msg(string s){ Ni.ShowBalloonTip(6000,"Steam Link Screen Selector",s,ToolTipIcon.Warning); }

 public static readonly int[][] RES={new[]{1280,720},new[]{1920,1080},new[]{2560,1440},new[]{3840,2160}};
 static readonly string[] RESN={"720p","1080p","1440p (2K)","2160p (4K)"};
 static int mode=0, vRes=1;
 static bool showPv;
 static string vDev,vSrc;
 static IntPtr vApp,llHook;
 static Rectangle V,srcR,lastA;
 static int[] map=ID;
 static Canvas cv;
 static Preview pv;
 static bool magInit;
 static System.Windows.Forms.Timer timer;
 static HookProc llProc=MouseLL;
 static readonly IntPtr MARK=(IntPtr)0x5115C7;

 static void Save(){ try{ using(var k=Registry.CurrentUser.CreateSubKey(@"Software\SteamLinkScreenSelector")){ k.SetValue("Res",vRes); k.SetValue("Preview",showPv?1:0); } }catch{} }
 static void Load(){ try{ using(var k=Registry.CurrentUser.OpenSubKey(@"Software\SteamLinkScreenSelector")){ if(k!=null){ vRes=Math.Max(0,Math.Min(3,(int)k.GetValue("Res",1))); showPv=(int)k.GetValue("Preview",0)!=0; } } }catch{} }

 static string EnsureVdd(){
  bool att; string d=Vdd.Find(out att); if(d!=null)return d;
  if(MessageBox.Show("The virtual screen needs a virtual display driver (Virtual Display Driver, open source, signed).\n\nInstall it now? Windows will ask for administrator permission once.","Steam Link Screen Selector",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return null;
  int code;
  try{ var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/install"){Verb="runas",UseShellExecute=true}); p.WaitForExit(); code=p.ExitCode; }catch{ return null; }
  if(code!=0){ Msg("Virtual display driver install failed (code "+code+")."); return null; }
  for(int i=0;i<50&&d==null;i++){ Thread.Sleep(200); d=Vdd.Find(out att); }
  if(d==null) Msg("Driver installed, but the virtual screen did not appear. Try again in a few seconds.");
  return d;
 }

 static void Virt(string src,IntPtr app){
  string dev=EnsureVdd(); if(dev==null)return;
  int w=RES[vRes][0],h=RES[vRes][1]; bool att;
  Vdd.Find(out att); var b=Vdd.Bounds(dev);
  if(!att||b.Width!=w||b.Height!=h){
   int r=Vdd.Set(dev,w,h);
   for(int i=0;i<20;i++){ b=Vdd.Bounds(dev); if(b.Width==w&&b.Height==h)break; Thread.Sleep(100); }
   if(b.Width!=w||b.Height!=h){ Msg("Cannot switch the virtual screen to "+w+"x"+h+" (code "+r+")."); return; }
  }
  if(mode==1) curRect=null;
  V=b; vDev=dev; vSrc=src; vApp=app; lastA=Rectangle.Empty; mode=2;
  if(cv==null) cv=new Canvas();
  cv.Bounds=V; cv.Show(); cv.Clear();
  if(app!=IntPtr.Zero){
   IntPtr th; W.DwmRegisterThumbnail(cv.Handle,app,out th); cv.thumb=th;
   Tick();
  } else {
   Rectangle S=Rectangle.Empty; foreach(var sc in Screen.AllScreens) if(sc.DeviceName==src) S=sc.Bounds;
   if(S.IsEmpty){ Stop(); return; }
   int num,den; if((long)V.Width*S.Height>=(long)V.Height*S.Width){ num=V.Width; den=S.Width; } else { num=V.Height; den=S.Height; }
   int cw=V.Width*den/num, ch=V.Height*den/num;
   srcR=new Rectangle(S.X+(S.Width-cw)/2,S.Y+(S.Height-ch)/2,cw,ch);
   map=new[]{srcR.X,srcR.Y,V.X,V.Y,num,den};
   if(!magInit) magInit=MagInitialize();
   cv.mag=W.CreateWindowEx(0,"Magnifier","",0x50000000,0,0,V.Width,V.Height,cv.Handle,IntPtr.Zero,GetModuleHandle(null),IntPtr.Zero);
   float s=(float)num/den; var t=new MAGT(); t.v=new float[]{s,0,0,0,s,0,0,0,1}; MagSetWindowTransform(cv.mag,ref t);
   Filter();
  }
  SetMon(new[]{V.Left,V.Top,V.Right,V.Bottom},map);
  if(llHook==IntPtr.Zero) llHook=SetWindowsHookEx(14,llProc,GetModuleHandle(null),0);
  timer.Start();
  if(showPv&&pv==null) ShowPv(); else UpdPreview();
 }

 static void Stop(){
  if(mode!=2)return;
  mode=0; timer.Stop(); map=ID;
  if(llHook!=IntPtr.Zero){ UnhookWindowsHookEx(llHook); llHook=IntPtr.Zero; }
  ClosePv();
  if(cv!=null){ cv.Clear(); cv.Close(); cv.Dispose(); cv=null; }
  if(vDev!=null) Vdd.Set(vDev,0,0);
 }

 static void Pick(int[] r){ Stop(); SetMon(r,ID); mode=r==null?0:1; }

 static void Tick(){
  if(mode!=2||cv==null)return;
  if(vApp==IntPtr.Zero){ MagSetWindowSource(cv.mag,new RECT(srcR)); W.InvalidateRect(cv.mag,IntPtr.Zero,false); if(pv!=null&&pv.mag!=IntPtr.Zero){ MagSetWindowSource(pv.mag,new RECT(srcR)); W.InvalidateRect(pv.mag,IntPtr.Zero,false); } return; }
  if(!W.IsWindow(vApp)){ Pick(null); Msg("The streamed application was closed."); return; }
  if(W.IsIconic(vApp))return;
  RECT c; W.GetClientRect(vApp,out c); var p=new PT(); W.ClientToScreen(vApp,ref p);
  var A=new Rectangle(p.X,p.Y,c.R,c.B);
  if(A==lastA||A.Width<1||A.Height<1)return;
  lastA=A; srcR=A;
  int num,den; if((long)V.Width*A.Height<=(long)V.Height*A.Width){ num=V.Width; den=A.Width; } else { num=V.Height; den=A.Height; }
  int w=A.Width*num/den,h=A.Height*num/den;
  var D=new Rectangle((V.Width-w)/2,(V.Height-h)/2,w,h);
  W.Thumb(cv.thumb,D,true);
  map=new[]{A.X,A.Y,V.X+D.X,V.Y+D.Y,num,den};
  if(hooked) WriteParams(new[]{V.Left,V.Top,V.Right,V.Bottom},map);
  UpdPreview();
 }

 static IntPtr MouseLL(int code,IntPtr wp,IntPtr lp){
  if(code>=0&&mode==2){
   var m=(MLL)Marshal.PtrToStructure(lp,typeof(MLL));
   if(m.extra!=MARK&&V.Contains(m.x,m.y)){
    var q=map;
    int x=q[0]+(int)((long)(m.x-q[2])*q[5]/q[4]), y=q[1]+(int)((long)(m.y-q[3])*q[5]/q[4]);
    x=Math.Max(srcR.Left,Math.Min(srcR.Right-1,x)); y=Math.Max(srcR.Top,Math.Min(srcR.Bottom-1,y));
    uint f=0xC001,d=0;
    switch((int)wp){
     case 0x201:f|=2;break; case 0x202:f|=4;break; case 0x204:f|=8;break; case 0x205:f|=0x10;break;
     case 0x207:f|=0x20;break; case 0x208:f|=0x40;break; case 0x20B:f|=0x80;d=m.data>>16;break; case 0x20C:f|=0x100;d=m.data>>16;break;
     case 0x20A:f|=0x800;d=m.data>>16;if(d>0x7FFF)d|=0xFFFF0000;break; case 0x20E:f|=0x1000;d=m.data>>16;if(d>0x7FFF)d|=0xFFFF0000;break;
    }
    var vs=SystemInformation.VirtualScreen;
    var i=new INPUT(); i.type=0; i.dx=(int)((long)(x-vs.Left)*65535/(vs.Width-1)); i.dy=(int)((long)(y-vs.Top)*65535/(vs.Height-1)); i.data=d; i.flags=f; i.extra=MARK;
    SendInput(1,new[]{i},Marshal.SizeOf(i));
    return (IntPtr)1;
   }
  }
  return CallNextHookEx(llHook,code,wp,lp);
 }

 static void Filter(){ if(cv!=null&&cv.mag!=IntPtr.Zero&&pv!=null) MagSetWindowFilterList(cv.mag,0,1,new[]{pv.Handle}); }

 static void ShowPv(){
  if(pv!=null||mode!=2)return;
  pv=new Preview(V.Size);
  pv.FormClosed+=(s,e)=>{ if(!pv.quiet){ showPv=false; Save(); } pv=null; };
  pv.Show();
  Filter(); UpdPreview();
 }

 static void ClosePv(){ if(pv!=null){ pv.quiet=true; pv.Close(); } }

 public static void UpdPreview(){
  if(pv==null||cv==null)return;
  var R=W.Fit(V.Size,pv.ClientRectangle);
  if(vApp==IntPtr.Zero){
   if(pv.mag==IntPtr.Zero){ pv.mag=W.CreateWindowEx(0,"Magnifier","",0x50000000,0,0,1,1,pv.Handle,IntPtr.Zero,GetModuleHandle(null),IntPtr.Zero); MagSetWindowFilterList(pv.mag,0,1,new[]{pv.Handle}); }
   W.MoveWindow(pv.mag,R.X,R.Y,R.Width,R.Height,true);
   float s=(float)R.Width/srcR.Width; var t=new MAGT(); t.v=new float[]{s,0,0,0,s,0,0,0,1}; MagSetWindowTransform(pv.mag,ref t);
  } else if(pv.mag!=IntPtr.Zero){ W.DestroyWindow(pv.mag); pv.mag=IntPtr.Zero; }
  if(vApp!=pv.t2app){ IntPtr t2=pv.t2; W.Unthumb(ref t2); pv.t2app=vApp; if(vApp!=IntPtr.Zero) W.DwmRegisterThumbnail(pv.Handle,vApp,out t2); pv.t2=t2; }
  if(pv.t2!=IntPtr.Zero&&!lastA.IsEmpty){
   double k=(double)R.Width/V.Width; var q=map;
   int w=(int)(lastA.Width*(double)q[4]/q[5]*k), h=(int)(lastA.Height*(double)q[4]/q[5]*k);
   W.Thumb(pv.t2,new Rectangle(R.X+(int)((q[2]-V.X)*k),R.Y+(int)((q[3]-V.Y)*k),w,h),true);
  }
 }

 static void PickApp(){
  using(var p=new Picker()){
   if(p.ShowDialog()!=DialogResult.OK||p.Sel==IntPtr.Zero)return;
   if(W.IsIconic(p.Sel)) W.ShowWindow(p.Sel,9);
   W.SetForegroundWindow(p.Sel);
   Virt(null,p.Sel);
  }
 }

 static void Build(ContextMenuStrip menu){
  menu.Items.Clear();
  var fn=Friendly(); bool att; string vd=Vdd.Find(out att);
  if(mode==1&&!(hooked&&Alive())){ mode=0; hooked=false; curRect=null; }
  var def=(ToolStripMenuItem)menu.Items.Add("Default (follow cursor)");
  def.Checked=mode==0;
  def.Click+=(s,e)=>Pick(null);
  var vm=new ToolStripMenuItem("Virtual screen ("+RESN[vRes]+")");
  int k=1;
  foreach(var sc in Screen.AllScreens){
   string dev=sc.DeviceName; if(dev==vd)continue;
   string nm=fn.ContainsKey(dev)?fn[dev]:dev;
   var b=sc.Bounds;
   var it=(ToolStripMenuItem)menu.Items.Add(string.Format("{0}: {1}  {2}x{3}{4}",k,nm,b.Width,b.Height,sc.Primary?" (primary)":""));
   it.Checked=mode==1&&curRect!=null&&curRect[0]==b.Left&&curRect[1]==b.Top&&curRect[2]==b.Right&&curRect[3]==b.Bottom;
   int[] r=new int[]{b.Left,b.Top,b.Right,b.Bottom};
   it.Click+=(s,e)=>Pick(r);
   var vi=(ToolStripMenuItem)vm.DropDownItems.Add(string.Format("{0}: {1} scaled to {2}",k,nm,RESN[vRes]));
   vi.Checked=mode==2&&vApp==IntPtr.Zero&&vSrc==dev;
   vi.Click+=(s,e)=>Virt(dev,IntPtr.Zero);
   k++;
  }
  string an="Application...";
  if(mode==2&&vApp!=IntPtr.Zero){ var sb=new StringBuilder(256); W.GetWindowText(vApp,sb,256); an="Application: "+sb+" (change...)"; }
  var ai=(ToolStripMenuItem)vm.DropDownItems.Add(an); ai.Checked=mode==2&&vApp!=IntPtr.Zero; ai.Click+=(s,e)=>PickApp();
  vm.DropDownItems.Add(new ToolStripSeparator());
  for(int i=0;i<RES.Length;i++){
   int ri=i; var it=(ToolStripMenuItem)vm.DropDownItems.Add(RESN[i]+"  "+RES[i][0]+"x"+RES[i][1]); it.Checked=vRes==i;
   it.Click+=(s,e)=>{ vRes=ri; Save(); if(mode==2) Virt(vSrc,vApp); };
  }
  vm.DropDownItems.Add(new ToolStripSeparator());
  var pi=(ToolStripMenuItem)vm.DropDownItems.Add("Show virtual screen on my monitor"); pi.Checked=showPv;
  pi.Click+=(s,e)=>{ showPv=!showPv; Save(); if(showPv) ShowPv(); else ClosePv(); };
  if(Directory.Exists(Vdd.Dir)){
   vm.DropDownItems.Add(new ToolStripSeparator());
   vm.DropDownItems.Add("Remove virtual display driver").Click+=(s,e)=>{
    if(MessageBox.Show("Remove the virtual display driver?","Steam Link Screen Selector",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    Pick(null);
    try{ var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/remove"){Verb="runas",UseShellExecute=true}); p.WaitForExit(); }catch{}
   };
  }
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add(vm);
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Exit").Click+=(s,e)=>{ Pick(null); Ni.Visible=false; Application.Exit(); };
 }

 [STAThread]
 static void Main(string[] args){
  if(args.Length>0&&args[0]=="/install"){ Environment.Exit(Vdd.Setup(true)); }
  if(args.Length>0&&args[0]=="/remove"){ Environment.Exit(Vdd.Setup(false)); }
  W.SetProcessDPIAware();
  bool created; var mx=new Mutex(true,"SteamLinkScreenSelectorSingleton",out created); if(!created)return;
  Load();
  Unstale();
  bool att; string vd=Vdd.Find(out att); if(vd!=null&&att&&Directory.Exists(Vdd.Dir)) Vdd.Set(vd,0,0);
  timer=new System.Windows.Forms.Timer(); timer.Interval=15; timer.Tick+=(s,e)=>Tick();
  var menu=new ContextMenuStrip();
  menu.Opening+=(s,e)=>Build(menu);
  Ni=new NotifyIcon();
  try{ Ni.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); }catch{ Ni.Icon=SystemIcons.Application; }
  Ni.Text="Steam Link Screen Selector";
  Ni.Visible=true;
  Ni.ContextMenuStrip=menu;
  Application.ApplicationExit+=(s,e)=>{ try{ Stop(); Uninstall(); }catch{} };
  Application.Run();
  GC.KeepAlive(mx);
 }
}
