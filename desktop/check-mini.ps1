param([switch]$MiniOnly, [switch]$LifecycleOnly)
$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
if ($MiniOnly -and $LifecycleOnly) { throw 'Choose either MiniOnly or LifecycleOnly.' }
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $PSScriptRoot 'tests\bin'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -Filter '*.cs' | ForEach-Object FullName)
$sourceFiles += Join-Path $PSScriptRoot 'tests\MiniModeChecks.cs'
$outputFile = Join-Path $outputRoot 'MiniModeChecks.exe'
& $compilerPath $clockAssets /nologo /codepage:65001 /target:exe /main:MiniModeChecks /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$sourceRoot\app.manifest" "/out:$outputFile" $sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Compact mode tests failed to compile.' }
if ($MiniOnly) { & $outputFile --mini-only } elseif ($LifecycleOnly) { & $outputFile --lifecycle-only } else { & $outputFile }
if ($LASTEXITCODE -ne 0) { throw 'Compact mode checks failed.' }
