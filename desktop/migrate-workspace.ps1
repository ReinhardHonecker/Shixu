[CmdletBinding(DefaultParameterSetName = 'Preview')]
param(
    [Parameter(ParameterSetName = 'Preview')][switch]$Preview,
    [Parameter(ParameterSetName = 'Apply')][switch]$Apply,
    [Parameter(ParameterSetName = 'SelfTest')][switch]$SelfTest,
    [Parameter(ParameterSetName = 'Preview')][Parameter(ParameterSetName = 'Apply')]
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'TriTime\workspace'),
    [Parameter(ParameterSetName = 'Preview')][Parameter(ParameterSetName = 'Apply')]
    [string]$SkinsPath = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Rainmeter\Skins')
)
$ErrorActionPreference = 'Stop'
$taskOutputDirectory = Join-Path $PSScriptRoot 'tests\bin'
New-Item -ItemType Directory -Path $taskOutputDirectory -Force | Out-Null
$taskExecutable = Join-Path $taskOutputDirectory 'WorkspaceMigration.exe'
$taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$taskSource = Join-Path $PSScriptRoot 'source\TriTime'
& $taskCompiler /nologo /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:System.Xml.dll "/out:$taskExecutable" (Join-Path $taskSource 'PlannerStore.cs') (Join-Path $taskSource 'PlannerTransfer.cs') (Join-Path $taskSource 'FocusTimerEngine.cs') (Join-Path $PSScriptRoot 'tests\WorkspaceMigration.cs')
if ($LASTEXITCODE -ne 0) { throw 'Workspace migration helper failed to compile.' }
if ($SelfTest) {
    & $taskExecutable --self-test
} else {
    $taskMode = if ($Apply) { '--apply' } else { '--preview' }
    & $taskExecutable $taskMode --data-directory $DataDirectory --skins-path $SkinsPath
}
if ($LASTEXITCODE -ne 0) { throw 'Workspace migration did not complete; existing workspace data was preserved.' }
