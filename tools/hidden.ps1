# Runs a program on a desktop of its own, which is never shown, and waits for it (15 minutes at most). For tests that need a
# real window: the owner doesn't want them on screen. Godot's output goes where --log-file says.
#
#   powershell -ExecutionPolicy Bypass -File tools\hidden.ps1 -Exe <godot_console.exe> -Folder <repo>\godot -Arguments "--path . --log-file LOG -s tests/shot.gd -- --world COPY ..."
param([string]$Exe, [string]$Arguments, [string]$Folder)
Add-Type @"
using System; using System.Runtime.InteropServices;
public class Hidden {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct SI { public int cb; public string r, desktop, title; public int x,y,xs,ys,xc,yc,fill,flags; public short show, cb2; public IntPtr r2, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string name, IntPtr d, IntPtr m, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
  public static string Run(string exe, string args, string folder) {
    IntPtr desk = CreateDesktop("HexZoomTests", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
    if (desk == IntPtr.Zero) return "no desktop " + Marshal.GetLastWin32Error();
    var si = new SI(); si.cb = Marshal.SizeOf(si); si.desktop = "WinSta0\\HexZoomTests"; PI pi;
    if (!CreateProcess(exe, "\"" + exe + "\" " + args, IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, folder, ref si, out pi)) return "not started " + Marshal.GetLastWin32Error();
    string said = "finished";
    if (WaitForSingleObject(pi.p, 900000) != 0) { TerminateProcess(pi.p, 1); said = "timed out"; }
    CloseDesktop(desk); return said;
  }
}
"@
[Hidden]::Run($Exe, $Arguments, $Folder)
