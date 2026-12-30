$ErrorActionPreference = 'Stop'
$workspaceRoot = Split-Path $PSScriptRoot -Parent
$workspaceOutput = Join-Path $workspaceRoot 'build\workspace-tests'
$workspaceSources = Join-Path $workspaceRoot 'app\src\main\java\com\tritime\app'
New-Item -ItemType Directory -Path $workspaceOutput -Force | Out-Null
$workspaceFiles = @('PlannerData.java','WorkspaceTransfer.java','FocusEngine.java','FocusSchedule.java','TimelineLayout.java') | ForEach-Object { Join-Path $workspaceSources $_ }
$workspaceTests=@('PlannerModelSelfTest','FocusEngineSelfTest','TimelineLayoutSelfTest','AgendaBoundarySelfTest','FocusScheduleSelfTest')
$workspaceFiles += @($workspaceTests | ForEach-Object { Join-Path (Join-Path $workspaceRoot 'tests') ($_.ToString()+'.java') })
& javac -encoding UTF-8 -d $workspaceOutput $workspaceFiles
if ($LASTEXITCODE -ne 0) { throw 'Workspace model tests did not compile.' }
foreach ($workspaceTest in $workspaceTests) {
    & java -cp $workspaceOutput ('com.tritime.app.' + $workspaceTest)
    if ($LASTEXITCODE -ne 0) { throw ($workspaceTest + ' failed.') }
}
