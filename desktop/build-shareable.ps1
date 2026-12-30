$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $PSScriptRoot 'dist\shareable'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$sourceFiles = Get-ChildItem -LiteralPath $sourceRoot -Recurse -Filter '*.cs' | ForEach-Object FullName
$outputFile = Join-Path $outputRoot 'Shixu-Shareable.exe'
& $compilerPath $clockAssets /nologo /codepage:65001 /define:SHIXU_SHAREABLE /target:winexe /optimize+ /platform:anycpu /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32icon:$sourceRoot\app.ico" "/win32manifest:$sourceRoot\app.manifest" "/out:$outputFile" $sourceFiles
if ($LASTEXITCODE -ne 0) { throw "Shareable build failed ($LASTEXITCODE)." }
Get-Item -LiteralPath $outputFile | Select-Object FullName, Length
