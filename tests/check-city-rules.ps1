param(
    [Parameter(Mandatory=$true)][string]$Wheel,
    [string]$Python = 'python'
)
$ErrorActionPreference = 'Stop'
$wheelPath = (Resolve-Path -LiteralPath $Wheel).Path
$root = Split-Path $PSScriptRoot -Parent
$output = Join-Path $PSScriptRoot 'bin\city-rules'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$reference = Join-Path $output 'reference.tsv'
$clockAssets = @(& (Join-Path $root 'desktop\clock-resources.ps1'))
Push-Location $root
try {
    & $Python -X utf8 (Join-Path $PSScriptRoot 'clock-vectors.py') $wheelPath $reference
    if ($LASTEXITCODE -ne 0) { throw 'Could not generate reference cases' }
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $exe = Join-Path $output 'CompareCities.exe'
    $files = @('TimeMath','ZoneCatalog','CivilTimeRules','ZoneDefinition','ZoneMoment','ConversionResult','IntervalResult') |
        ForEach-Object { "desktop\source\TriTime\$_.cs" }
    & $csc $clockAssets /nologo /codepage:65001 /target:exe /optimize+ /r:System.dll /r:System.Core.dll "/out:$exe" 'tests\CompareCities.cs' $files
    if ($LASTEXITCODE -ne 0) { throw 'Desktop comparison failed to compile' }
    & $exe $reference
    if ($LASTEXITCODE -ne 0) { throw 'Desktop clock results differ' }
    $files = @('TimeEngine','ClockCity','CivilRules','ClockDirectory') |
        ForEach-Object { "android\app\src\main\java\com\tritime\app\$_.java" }
    & javac -encoding UTF-8 -d $output 'tests\CompareCities.java' $files
    if ($LASTEXITCODE -ne 0) { throw 'Android comparison failed to compile' }
    & java -cp $output com.tritime.app.CompareCities $reference
    if ($LASTEXITCODE -ne 0) { throw 'Android clock results differ' }
} finally { Pop-Location }
