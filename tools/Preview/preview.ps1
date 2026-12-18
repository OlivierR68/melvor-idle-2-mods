# Runs a preview copy of the game with some of my mods, off-screen, and takes screenshots.
#
#   .\tools\Preview\preview.ps1 TodoList -Steps .\tools\Preview\steps\todolist.txt
#
# - The copy is C:\Projets\melvor-idle-2\preview-game: the game and the loader, copied from Steam (refresh it with
#   -Refresh after a game update). Its override.cfg gives it its own user folder ("Melvor Idle 2 Preview"), so the
#   player's saves and settings are never opened. At start the game copies the Steam Cloud saves into that folder;
#   the _Preview mod then unlinks Steam Cloud, so nothing the copy saves can reach it.
# - The game runs on a separate, hidden Windows desktop with no sound: it never shows, never takes the keyboard
#   or the mouse, and the real game can stay open.
# - Each mod named is built into the copy, with the json files of its real install (its saved data; -KeepData keeps
#   the copy's own, to test with made-up data).
# - The steps file drives it (see steps\README.md). Screenshots and preview.txt go to -Out.
param(
    [Parameter(Position = 0)][string[]]$Mods = @(),
    [string]$Steps = '',
    [string]$Character = '',
    [string]$Out = (Join-Path $env:TEMP 'mi2-preview'),
    [int]$TimeoutSec = 300,
    [switch]$Refresh,
    [switch]$KeepData   # keep the copy's mod data (json) as it is, instead of the real install's
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$real = 'C:\Program Files (x86)\Steam\steamapps\common\Melvor Idle 2'
$copy = 'C:\Projets\melvor-idle-2\preview-game'

# --- the copy ---
if ($Refresh -or -not (Test-Path (Join-Path $copy 'Melvor2.exe'))) {
    robocopy $real $copy /E /XD mods MelvorModLoader_src /XF MelvorModLoader.log override.cfg /NFL /NDL /NJH /NJS /NP | Out-Null
}
@'
[application]

config/use_custom_user_dir=true
config/custom_user_dir_name="Games By Malcs/Melvor Idle 2 Preview"

[dotnet]

project/assembly_name="MelvorModLoader"
'@ | Set-Content -Path (Join-Path $copy 'override.cfg') -Encoding ascii
# the user folder must not be the player's
if ((Get-Content (Join-Path $copy 'override.cfg') -Raw) -notmatch 'Melvor Idle 2 Preview') { throw 'override.cfg has no preview user folder' }

# --- the mods ---
$modsDir = Join-Path $copy 'mods'
Get-ChildItem $modsDir -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne '_Preview' -and $Mods -notcontains $_.Name } |
    Remove-Item -Recurse -Force
$build = @(@{ Name = '_Preview'; Proj = Join-Path $PSScriptRoot 'Preview.csproj' })
foreach ($m in $Mods) { $build += @{ Name = $m; Proj = Join-Path $repo "mods\$m\$m.csproj" } }
foreach ($b in $build) {
    $log = dotnet build $b.Proj -c Release -p:GameDir="$copy" -p:OutputPath="$modsDir\$($b.Name)\" --nologo -v q 2>&1
    if ($LASTEXITCODE -ne 0) { $log | Select-String ' error ' | Select-Object -First 10 | ForEach-Object { $_.Line }; throw "build failed: $($b.Name)" }
    $data = Join-Path $real "mods\$($b.Name)"
    if ((Test-Path $data) -and -not $KeepData) { Get-ChildItem $data -Filter *.json | Copy-Item -Destination (Join-Path $modsDir $b.Name) -Force }
}

# --- a plain 1600x900 window for the copy (its own settings folder) ---
$user = Join-Path $env:APPDATA 'Games By Malcs\Melvor Idle 2 Preview'
New-Item -ItemType Directory -Force -Path (Join-Path $user 'device_settings') | Out-Null
@'
{
  "Display": {
    "ScreenMode": 1,
    "DisplaySize": { "Width": 1600, "Height": 900 },
    "Screen": -1,
    "WindowPosition": { "X": 0, "Y": 0, "Width": 1600, "Height": 900 },
    "AlwaysOnTop": false, "KeepDeviceScreenOn": false, "VSync": true,
    "ParticleEffects": false, "Animations": true, "UIScale": 1, "MaxFPS": 60
  },
  "Debug": { "LoadLocalDataPackages": false }
}
'@ | Set-Content -Path (Join-Path $user 'device_settings\deviceSettings.json') -Encoding ascii

# --- run it on a hidden desktop ---
if (Test-Path $Out) { Get-ChildItem $Out -File | Remove-Item -Force }
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$env:MI2_PREVIEW = '1'
$env:MI2_PREVIEW_OUT = $Out
$env:MI2_PREVIEW_STEPS = if ($Steps) { (Resolve-Path $Steps).Path } else { '' }
$env:MI2_PREVIEW_CHARACTER = $Character

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class HiddenDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO { public int cb; public string lpReserved; public string lpDesktop; public string lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr attrs);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    public static int Start(string exe, string args, string dir)
    {
        const string name = "mi2-preview";
        if (CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000u, IntPtr.Zero) == IntPtr.Zero)
            throw new Exception("CreateDesktop failed: " + Marshal.GetLastWin32Error());
        var si = new STARTUPINFO { cb = Marshal.SizeOf(typeof(STARTUPINFO)), lpDesktop = name };
        PROCESS_INFORMATION pi;
        if (!CreateProcess(exe, "\"" + exe + "\" " + args, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, dir, ref si, out pi))
            throw new Exception("CreateProcess failed: " + Marshal.GetLastWin32Error());
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
        return pi.dwProcessId;
    }
}
'@
$exe = Join-Path $copy 'Melvor2.exe'
$id = [HiddenDesktop]::Start($exe, '--audio-driver Dummy', $copy)
"Preview started (process $id), output in $Out"
$proc = Get-Process -Id $id -ErrorAction SilentlyContinue
if ($proc -and -not $proc.WaitForExit($TimeoutSec * 1000)) { Stop-Process -Id $id -Force; 'TIMEOUT: stopped the preview' }
$txt = Join-Path $Out 'preview.txt'
if (Test-Path $txt) { Get-Content $txt }
Get-ChildItem $Out -Filter *.png | ForEach-Object { $_.FullName }
