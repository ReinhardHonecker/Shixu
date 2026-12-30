 $ErrorActionPreference = 'Stop'
 $taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 $taskOutput = Join-Path $PSScriptRoot 'tests\bin\TimelineLayoutChecks.exe'
 New-Item -ItemType Directory -Path (Split-Path -Parent $taskOutput) -Force | Out-Null
 & $taskCompiler /nologo /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll "/out:$taskOutput" (Join-Path $PSScriptRoot 'source\TriTime\DayTimelineLayout.cs') (Join-Path $PSScriptRoot 'tests\TimelineLayoutChecks.cs')
 if ($LASTEXITCODE -ne 0) { throw 'Timeline checks failed to compile.' }
 & $taskOutput
 if ($LASTEXITCODE -ne 0) { throw 'Timeline layout checks failed.' }
