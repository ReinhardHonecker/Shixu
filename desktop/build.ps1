$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $PSScriptRoot 'dist'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$sourceFiles = Get-ChildItem -LiteralPath $sourceRoot -Recurse -Filter '*.cs' | ForEach-Object FullName
$primaryOutput = Join-Path $outputRoot 'Shixu.exe'
& $compilerPath $clockAssets /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32icon:$sourceRoot\app.ico" "/win32manifest:$sourceRoot\app.manifest" "/out:$primaryOutput" $sourceFiles
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)." }
# Internal compatibility alias for existing scripts and local launchers.
Copy-Item -LiteralPath $primaryOutput -Destination (Join-Path $outputRoot 'TriTime.exe') -Force
Get-Item -LiteralPath $primaryOutput | Select-Object FullName, Length
