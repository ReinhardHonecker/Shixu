$ErrorActionPreference = 'Stop'
$assets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
$source = Join-Path $PSScriptRoot 'source'
$out = Join-Path $PSScriptRoot 'tests\bin\rc2-widget'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$files = @(Get-ChildItem -LiteralPath $source -Recurse -Filter '*.cs' | ForEach-Object FullName)
$files += Join-Path $PSScriptRoot 'tests\WidgetDisplayChecks.cs'
$exe = Join-Path $out 'WidgetDisplayChecks.exe'
& $compiler $assets /nologo /codepage:65001 /target:exe /main:WidgetDisplayChecks /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$source\app.manifest" "/out:$exe" $files
if ($LASTEXITCODE) { throw 'Widget display tests could not be compiled.' }
& $exe | Tee-Object -FilePath (Join-Path $out 'display-checks.txt')
if ($LASTEXITCODE) { throw 'Widget display checks failed.' }
