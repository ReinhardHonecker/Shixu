$ErrorActionPreference = 'Stop'
$clockAssets = @(& (Join-Path $PSScriptRoot 'clock-resources.ps1'))
$sourceRoot = Join-Path $PSScriptRoot 'source'
$outputRoot = Join-Path $PSScriptRoot 'tests\bin'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -Filter '*.cs' | ForEach-Object FullName)
$sourceFiles += Join-Path $PSScriptRoot 'tests\ShareableProfileChecks.cs'
foreach ($profile in @('personal', 'shareable')) {
    $outputFile = Join-Path $outputRoot ('ShareableProfileChecks-' + $profile + '.exe')
    $arguments = @('/nologo', '/codepage:65001', '/target:exe', '/main:ShareableProfileChecks', '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', "/win32manifest:$sourceRoot\app.manifest", "/out:$outputFile")
    if ($profile -eq 'shareable') { $arguments += '/define:SHIXU_SHAREABLE' }
    & $compilerPath $clockAssets $arguments $sourceFiles
    if ($LASTEXITCODE -ne 0) { throw ('Profile isolation checks failed to compile: ' + $profile) }
    & $outputFile
    if ($LASTEXITCODE -ne 0) { throw ('Profile isolation checks failed: ' + $profile) }
}
