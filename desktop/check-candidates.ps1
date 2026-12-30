param([Parameter(Mandatory=$true)][string]$Folder,[Parameter(Mandatory=$true)][string]$Output,
    [ValidateSet('3.2.0-rc.1','3.2.0-rc.2')][string]$Version='3.2.0-rc.2')
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
[void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'tests\bin'))
$runner=Join-Path $PSScriptRoot 'tests\bin\CandidateSmoke.exe'
& $compiler /nologo /codepage:65001 /target:exe /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$PSScriptRoot\source\app.manifest" "/out:$runner" "$PSScriptRoot\tests\CandidateSmoke.cs"
if ($LASTEXITCODE) { throw 'Entry tests could not be built.' }
foreach($profile in 'Personal','Shareable'){
    $exe=Get-Item -LiteralPath (Join-Path $Folder "Shixu-$profile-v$Version.exe")
    if ($exe.VersionInfo.ProductVersion -ne "$Version-$profile"){throw 'Use a matching candidate supporting --preview.'}
    & $runner $exe.FullName (Join-Path $Output $profile)
    if($LASTEXITCODE){throw 'Candidate launch failure'}
    & $runner $exe.FullName (Join-Path $Output "$profile-card") widget
    if($LASTEXITCODE){throw 'Candidate widget launch failure'}
}
