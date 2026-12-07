# Installs the mods from releases\ into the game, only the ones whose version changed: a mod whose installed DLL
# has the zip's version is left alone. The game must be closed (it locks the mods' DLLs). A mod's settings files are
# kept: only what the zip holds is written.
#
#   .\install.ps1                         every mod that changed
#   .\install.ps1 NtfyMe                  only these
#   .\install.ps1 -Release                make the zips first (release.ps1), then install
#   .\install.ps1 -Force                  reinstall even when the version is the same
#   .\install.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Melvor Idle 2"
param(
    [string[]]$Mods,
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Melvor Idle 2',
    [switch]$Release,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$root = $PSScriptRoot
if (-not (Test-Path (Join-Path $GameDir 'Melvor2.exe'))) { throw "Melvor Idle 2 is not in $GameDir (use -GameDir)" }
if (Get-Process Melvor2 -ErrorAction SilentlyContinue) { throw 'Melvor Idle 2 is running: close it first, it locks the mods.' }

if ($Release) {
    & (Join-Path $root 'release.ps1') -Mods $Mods -GameDir $GameDir
}

# The version a DLL was built with: the project's <Version> ("0.2.0+<commit>" in its product version).
function InstalledVersion([string]$dll) {
    if (-not (Test-Path $dll)) { return $null }
    $text = ((Get-Item $dll).VersionInfo.ProductVersion -split '\+')[0]
    try { return [version]$text } catch { return $null }
}

$zips = Get-ChildItem (Join-Path $root 'releases') -Filter *.zip |
    Where-Object { $_.BaseName -match '^(?<name>.+)-(?<version>\d+(\.\d+){1,3})$' } |
    ForEach-Object { [pscustomobject]@{ Name = $Matches.name; Version = [version]$Matches.version; Zip = $_.FullName } } |
    Where-Object { -not $Mods -or $Mods -contains $_.Name }
if (-not $zips) { throw "No zip in releases\ for: $Mods (run release.ps1)" }

$installed = 0
foreach ($mod in $zips) {
    $dll = Join-Path $GameDir "mods\$($mod.Name)\$($mod.Name).dll"
    $current = InstalledVersion $dll
    if ($current -eq $mod.Version -and -not $Force) {
        Write-Host "$($mod.Name) $($mod.Version): up to date"
        continue
    }
    $archive = [System.IO.Compression.ZipFile]::OpenRead($mod.Zip)
    try {
        foreach ($entry in $archive.Entries) {
            if (-not $entry.Name) { continue }   # a folder
            $target = Join-Path $GameDir ($entry.FullName -replace '/', '\')
            New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        }
    } finally { $archive.Dispose() }
    $was = if ($current) { "$current -> " } else { 'new: ' }
    Write-Host "$($mod.Name): $was$($mod.Version)"
    $installed++
}

# Ntfy Me used to be Drop Notify: both installed send every notification twice.
if ((Test-Path (Join-Path $GameDir 'mods\NtfyMe')) -and (Test-Path (Join-Path $GameDir 'mods\DropNotify'))) {
    Write-Warning "mods\DropNotify is still installed next to Ntfy Me: delete it, or every notification is sent twice."
}
Write-Host "$installed mod(s) installed."
