$ErrorActionPreference = 'Stop'
$calendarSource = Join-Path $PSScriptRoot 'source\TriTime\WidgetCalendar.cs'
$calendarChecks = Join-Path $PSScriptRoot 'tests\CalendarChecks.cs'
$outputRoot = Join-Path $PSScriptRoot 'tests\bin'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$outputFile = Join-Path $outputRoot 'CalendarChecks.exe'
& $compilerPath /nologo /codepage:65001 /target:exe /r:System.dll "/out:$outputFile" $calendarSource $calendarChecks
if ($LASTEXITCODE -ne 0) { throw 'Calendar tests failed to compile.' }
& $outputFile
if ($LASTEXITCODE -ne 0) { throw 'Calendar checks failed.' }
