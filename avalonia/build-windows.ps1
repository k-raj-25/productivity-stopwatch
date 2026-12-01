# Publishes the Windows build of the Avalonia app as one self-contained .exe in dist\windows\.
# (The existing WPF app and its installer live in the parent folder and are not touched.)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish src -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o dist\windows
Remove-Item dist\windows\*.pdb -ErrorAction SilentlyContinue
Get-Item dist\windows\ProductivityStopwatch.exe | Select-Object FullName, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
