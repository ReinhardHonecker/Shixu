param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
[void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'tests\bin'))
$runner=Join-Path $PSScriptRoot 'tests\bin\WidgetSample.exe'
& $compiler /nologo /codepage:65001 /target:exe /optimize+ /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$PSScriptRoot\source\app.manifest" "/out:$runner" "$PSScriptRoot\tests\WidgetSample.cs"
if ($LASTEXITCODE) { throw 'Widget sample could not be built.' }
& $runner (Resolve-Path -LiteralPath $Executable).Path
if ($LASTEXITCODE) { throw 'Widget sample failed.' }
