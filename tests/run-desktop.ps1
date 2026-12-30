param([string]$CorePath = (Join-Path $PSScriptRoot '..\desktop\source\TriTime'))
$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot '..\desktop\clock-resources.ps1'))
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$outputPath = Join-Path $PSScriptRoot 'CoreTests.exe'
$coreFiles = @('TimeMath.cs','ZoneCatalog.cs','CivilTimeRules.cs','ZoneDefinition.cs','ZoneMoment.cs','ConversionResult.cs','IntervalResult.cs') | ForEach-Object { Join-Path $CorePath $_ }
& $compilerPath $clockAssets /nologo /codepage:65001 /target:exe /optimize+ /r:System.dll /r:System.Core.dll "/out:$outputPath" (Join-Path $PSScriptRoot 'CoreTests.cs') $coreFiles
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $outputPath
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
