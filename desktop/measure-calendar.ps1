$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'tests\bin'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $out 'CalendarBenchmark.exe'
& $compiler /nologo /codepage:65001 /target:exe /optimize+ "/out:$exe" "$PSScriptRoot\source\TriTime\PlannerStore.cs" "$PSScriptRoot\source\TriTime\PlannerTransfer.cs" "$PSScriptRoot\tests\CalendarBenchmark.cs"
if ($LASTEXITCODE) { throw 'Calendar benchmark compilation failed.' }
& $exe
if ($LASTEXITCODE) { throw 'Calendar benchmark failed.' }
