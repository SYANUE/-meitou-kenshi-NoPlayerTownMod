<#
.SYNOPSIS
    Builds NoPlayerTown and installs it into the Kenshi mods folder.

.DESCRIPTION
    Finds the installed Meitou version folder from the launcher's launcher.json (or -InstallFolder/-Version),
    builds against its assemblies, stages the mod, and copies it to <Kenshi>\mods\NoPlayerTown.
    The mod's line is added to data\mods.cfg once (a .bak of the file is kept the first time).
    Close MeitouClient before running: a running game locks the DLL.

.EXAMPLE
    .\build.ps1
    .\build.ps1 -Version 0.27.1-nightly.20261211.2 -NoInstall
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$InstallFolder,
    [string]$KenshiPath,
    [switch]$NoInstall,
    [switch]$NoEnable
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Find-Setting {
    param([string]$Name)
    $file = Join-Path $env:LOCALAPPDATA 'Meitou\launcher.json'
    if (-not (Test-Path $file)) { return $null }
    $config = Get-Content $file -Raw | ConvertFrom-Json
    return $config.$Name
}

if (-not $InstallFolder) { $InstallFolder = Find-Setting 'InstallFolder' }
if (-not $KenshiPath) { $KenshiPath = Find-Setting 'KenshiPath' }
if (-not $InstallFolder) { throw 'Meitou install folder unknown: pass -InstallFolder.' }
if (-not $KenshiPath) { throw 'Kenshi folder unknown: pass -KenshiPath.' }

$versionsRoot = Join-Path $InstallFolder 'versions'
$versions = Get-ChildItem $versionsRoot -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName 'MeitouClient.dll') }
if ($Version) {
    $versions = $versions | Where-Object { $_.Name -like "*$Version*" }
}
$meitou = $versions | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $meitou) { throw "No Meitou version folder with MeitouClient.dll under $versionsRoot." }

Write-Host "Meitou: $($meitou.Name)"
Write-Host "Kenshi: $KenshiPath"

$project = Join-Path $root 'NoPlayerTown.csproj'
& dotnet build $project -c Release -p:MeitouDir="$($meitou.FullName)"
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

$dll = Join-Path $root 'bin\Release\net11.0\NoPlayerTown.dll'
if (-not (Test-Path $dll)) { throw "build output missing: $dll" }

$stage = Join-Path $root 'out\NoPlayerTown'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item $dll $stage
Copy-Item (Join-Path $root 'meitou.json') $stage
Copy-Item (Join-Path $root 'NoPlayerTown.mod') $stage
Copy-Item (Join-Path $root 'locale') $stage -Recurse
foreach ($extra in 'README.md') {
    $path = Join-Path $root $extra
    if (Test-Path $path) { Copy-Item $path $stage }
}

Write-Host "staged: $stage"

if ($NoInstall) { return }

if (Get-Process -Name 'MeitouClient' -ErrorAction SilentlyContinue) {
    Write-Warning 'MeitouClient is running: close the game and run this script again to install.'
    return
}

$target = Join-Path $KenshiPath 'mods\NoPlayerTown'
New-Item -ItemType Directory -Force -Path $target | Out-Null
Get-ChildItem $target -Force | Remove-Item -Recurse -Force
Copy-Item (Join-Path $stage '*') $target -Recurse -Force
Write-Host "installed: $target"

if ($NoEnable) { return }

$cfg = Join-Path $KenshiPath 'data\mods.cfg'
if (-not (Test-Path $cfg)) { Write-Warning "mods.cfg not found: $cfg"; return }
$lines = Get-Content $cfg
if ($lines -contains 'NoPlayerTown.mod') {
    Write-Host 'mods.cfg: already enabled'
    return
}

$backup = "$cfg.noplayertown.bak"
if (-not (Test-Path $backup)) { Copy-Item $cfg $backup }
Add-Content $cfg 'NoPlayerTown.mod'
Write-Host 'mods.cfg: NoPlayerTown.mod appended (backup: mods.cfg.noplayertown.bak)'
