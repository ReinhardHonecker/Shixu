$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $PSScriptRoot 'tests\bin'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
# Compile only the editor and its real model/core dependencies. These checks do
# not open the desktop widget or use its live preferences and personal data.
$sourceNames = @(
    'WorkspaceEditorForm.cs', 'AppIdentity.cs', 'PlannerStore.cs', 'PlannerTransfer.cs', 'FocusTimerEngine.cs',
    'DesktopStyle.cs', 'TimeMath.cs', 'ZoneCatalog.cs','CivilTimeRules.cs', 'ZoneDefinition.cs',
    'ZoneMoment.cs', 'ConversionResult.cs', 'IntervalResult.cs'
)
$sourceFiles = @($sourceNames | ForEach-Object { Join-Path (Join-Path $sourceRoot 'TriTime') $_ })
$sourceFiles += Join-Path $PSScriptRoot 'tests\WorkspaceEditorChecks.cs'
$outputFile = Join-Path $outputRoot 'WorkspaceEditorChecks.exe'
& $compilerPath $clockAssets /nologo /codepage:65001 /target:exe /main:WorkspaceEditorChecks /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$sourceRoot\app.manifest" "/out:$outputFile" $sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Workspace editor checks failed to compile.' }
$testStateRoot = Join-Path $outputRoot ('editor-check-' + [Guid]::NewGuid().ToString('N'))
& $outputFile $testStateRoot
if ($LASTEXITCODE -ne 0) { throw 'Workspace editor checks failed.' }
