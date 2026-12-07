# Builds every mod (or the ones named) and zips it into releases\, ready to upload to Nexus Mods:
#   releases\<Mod>-<version>.zip, holding mods\<Mod>\<Mod>.dll, to extract into the game folder.
# A mod's tests run first; a failing test stops the release. The game can stay open: the build goes to a temporary
# folder, not into the game.
#
#   .\release.ps1                         every mod
#   .\release.ps1 NtfyMe                  only these
#   .\release.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Melvor Idle 2"
param(
    [string[]]$Mods,
    [string]$GameDir
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$root = $PSScriptRoot
$releases = Join-Path $root 'releases'
New-Item -ItemType Directory -Force $releases | Out-Null
$extra = @()
if ($GameDir) { $extra += "-p:GameDir=$GameDir" }

$folders = Get-ChildItem (Join-Path $root 'mods') -Directory | Where-Object { -not $Mods -or $Mods -contains $_.Name }
if (-not $folders) { throw "No mod found for: $Mods" }

foreach ($folder in $folders) {
    # The mod's project: the one that builds into the game (tests are projects too).
    $project = Get-ChildItem $folder.FullName -Recurse -Filter *.csproj |
        Where-Object { (Get-Content $_.FullName -Raw) -match '<GameDir' -and $_.FullName -notmatch '\\tests\\' } |
        Select-Object -First 1
    if (-not $project) { Write-Warning "$($folder.Name): no project, skipped"; continue }
    [xml]$xml = Get-Content $project.FullName
    $name = @($xml.Project.PropertyGroup.AssemblyName | Where-Object { $_ })[0]
    $version = @($xml.Project.PropertyGroup.Version | Where-Object { $_ })[0]
    if (-not $name) { $name = $project.BaseName }
    if (-not $version) { $version = '0.0.0' }

    $tests = Join-Path $folder.FullName 'tests'
    if (Test-Path $tests) {
        foreach ($testProject in Get-ChildItem $tests -Recurse -Filter *.csproj) {
            Write-Host "$name ${version}: tests"
            dotnet test $testProject.FullName --nologo -v quiet @extra
            if ($LASTEXITCODE -ne 0) { throw "$name tests failed: no release" }
        }
    }

    Write-Host "$name ${version}: build"
    $stage = Join-Path ([System.IO.Path]::GetTempPath()) "melvor-release-$name"
    if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
    dotnet build $project.FullName -c Release --nologo -v quiet "-p:OutputPath=$stage\" @extra
    if ($LASTEXITCODE -ne 0) { throw "$name build failed" }
    $dll = Join-Path $stage "$name.dll"
    if (-not (Test-Path $dll)) { throw "$name build made no $name.dll" }

    # One zip per mod: the older versions' zips are in the git history.
    Get-ChildItem $releases -Filter "$name-*.zip" | Remove-Item -Force
    $zip = Join-Path $releases "$name-$version.zip"
    $archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        # Forward slashes, so every unzip tool keeps the folders.
        foreach ($file in Get-ChildItem $stage -File) {
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "mods/$name/$($file.Name)") | Out-Null
        }
    } finally { $archive.Dispose() }
    Remove-Item -Recurse -Force $stage
    Write-Host "$name ${version}: $zip"
}
