# Builds the Windows installer locally with Velopack, the same way the GitHub release workflow does.
# Usage:  powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Version 1.1.0
# The result is in Releases\ (ProductivityStopwatch-win-Setup.exe plus the update files).
# To publish a real release, push a version tag instead (see README "Release a new version").
param([Parameter(Mandatory = $true)][string]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

dotnet publish src -c Release -r win-x64 --self-contained true -p:Version=$Version -p:DebugType=none -o dist\publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

# The vpk tool must match the Velopack package the app is built with.
$vpkVersion = ([xml](Get-Content src\ProductivityStopwatch.csproj)).Project.ItemGroup.PackageReference |
  Where-Object Include -eq 'Velopack' | Select-Object -ExpandProperty Version
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) { dotnet tool install -g vpk --version $vpkVersion }
vpk pack --packId ProductivityStopwatch --packVersion $Version --packDir dist\publish `
  --mainExe ProductivityStopwatch.exe --packTitle "Productivity Stopwatch" `
  --packAuthors "Kamal Rajput" --icon src\Assets\app.ico -o Releases
if ($LASTEXITCODE -ne 0) { throw "vpk pack failed" }
Get-ChildItem Releases\*.exe
