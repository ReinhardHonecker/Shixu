$ErrorActionPreference = 'Stop'
$taskOutput = Join-Path $PSScriptRoot 'tests\bin'
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null
$taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$taskExecutable = Join-Path $taskOutput 'PlannerChecks.exe'
& $taskCompiler /nologo /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:System.Xml.dll "/out:$taskExecutable" (Join-Path $PSScriptRoot 'source\TriTime\PlannerStore.cs') (Join-Path $PSScriptRoot 'source\TriTime\PlannerTransfer.cs') (Join-Path $PSScriptRoot 'tests\PlannerChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Planner checks failed to compile.' }
& $taskExecutable @args
if ($LASTEXITCODE -ne 0) { throw 'Planner checks failed.' }
