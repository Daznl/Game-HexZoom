# Builds the game's C# (and Core), then opens Hex Zoom in the .NET Godot on the visible desktop. A window started from an
# agent's shell can otherwise open on a hidden desktop.
#
#   powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World C:\path\world.json [-Source old] [-Wait] [-Script tests/drive.gd] [-Extra '...']
#
# -Source old runs the game on the GDScript copy of the planet, for comparing. -Wait returns only when the window closes.
# -Script runs a test script instead of the game (drive.gd, shot.gd); -Extra adds arguments after the world's.
param(
    [string]$World = "",
    [ValidateSet("new", "old")][string]$Source = "new",
    [string]$Script = "",
    [string]$Extra = "",
    [switch]$Wait,
    [string]$Godot = "C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64.exe"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo "godot"
if ($Script -ne "") { $Godot = $Godot -replace "\.exe$", "_console.exe" } # so a test's output can be read

Write-Host "Building..."
& dotnet build (Join-Path $project "HexZoomGame.sln") --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Write-Host "The build failed."; exit 1 }
if (-not (Test-Path (Join-Path $project ".godot\imported"))) { & $Godot --headless --path $project --import | Out-Null }

$arguments = "--path `"$project`""
if ($Script -ne "") { $arguments += " -s $Script" }
$arguments += " --"
if ($World -ne "") { $arguments += " --world `"$((Resolve-Path $World).Path)`"" }
$arguments += " --source $Source $Extra"

$typeSource = @"
using System;
using System.Runtime.InteropServices;

public class HexZoomDesktopRunner {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO {
        public int cb;
        public string lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcess(string app, string commandLine, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr environment, string folder, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    // Starts a program on the desktop the user sees. Returns its exit code if it waits, -1 if it couldn't start.
    public static int Run(string app, string commandLine, string folder, bool wait) {
        var si = new STARTUPINFO();
        si.cb = Marshal.SizeOf(si);
        si.lpDesktop = @"WinSta0\Default";
        PROCESS_INFORMATION pi;
        if (!CreateProcess(app, commandLine, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, folder, ref si, out pi)) {
            Console.WriteLine("Couldn't start Godot: error " + Marshal.GetLastWin32Error());
            return -1;
        }
        CloseHandle(pi.hThread);
        uint code = 0;
        if (wait) {
            WaitForSingleObject(pi.hProcess, 0xFFFFFFFF);
            GetExitCodeProcess(pi.hProcess, out code);
        }
        CloseHandle(pi.hProcess);
        return (int)code;
    }
}
"@
if (-not ([System.Management.Automation.PSTypeName]'HexZoomDesktopRunner').Type) { Add-Type -TypeDefinition $typeSource }

Write-Host "Opening Hex Zoom ($Source source)..."
$code = [HexZoomDesktopRunner]::Run($Godot, "`"$Godot`" $arguments", $project, $Wait.IsPresent)
exit $code
