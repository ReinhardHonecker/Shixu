$ErrorActionPreference = 'Stop'
$focusSource = Join-Path $PSScriptRoot 'source\TriTime\FocusTimerEngine.cs'
$focusChecks = Join-Path $PSScriptRoot 'tests\FocusTimerChecks.cs'
$outputRoot = Join-Path $PSScriptRoot 'tests\bin'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$outputFile = Join-Path $outputRoot 'FocusTimerChecks.exe'
& $compilerPath /nologo /codepage:65001 /target:exe /r:System.dll "/out:$outputFile" $focusSource $focusChecks
if ($LASTEXITCODE -ne 0) { throw 'Focus-timer tests failed to compile.' }
& $outputFile
if ($LASTEXITCODE -ne 0) { throw 'Focus-timer checks failed.' }
