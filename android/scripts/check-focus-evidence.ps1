param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference='Stop'
# Validate just the captured synthetic emulator snapshots. This script does not
# contact a device or require any local preferences.
function Read-FocusBoundary([string]$Name,[string]$Mode) {
    $data=Get-Content -Raw -LiteralPath (Join-Path $Directory "$Name.txt")
    if($Mode -eq 'off'){
        if($data -notmatch 'Active focus boundaries=0'){throw "unexpected alarm $Name"}
        return
    }
    if ($data -notmatch 'Active focus boundaries=1\b' -or $data -notmatch 'Alarm\{([a-f0-9]+) type (\d+) origWhen (\d+) '){throw "Missing identity $Name"}
    $result=[pscustomobject]@{Id=$Matches[1];Type=[int]$Matches[2];Deadline=[long]$Matches[3]}
    if ($Mode -eq 'exact'){
        if($result.Type -ne 2 -or $data -notmatch 'window=0 exactAllowReason=permission' -or $data -notmatch 'SCHEDULE_EXACT_ALARM: allow'){throw "Missing exact alarm $Name"}
    }elseif($result.Type -ne 3 -or $data -notmatch 'window=\+'){throw "Missing fallback $Name"}
    $result
}
$initial=Read-FocusBoundary 'old-deny' 'normal'
foreach($file in 'old-grant','old-grant-still'){
    if((Read-FocusBoundary $file normal).Id -ne $initial.Id){throw 'Unexpected old baseline'}
}
foreach($file in 'old-resumed','new-grant','new-still','new-return','cold-grant','cold-return'){
    if((Read-FocusBoundary $file exact).Deadline -ne $initial.Deadline){throw "Deadline changed $file"}
}
foreach($file in 'new-start','new-deny','new-reopened','cold-before'){
    if((Read-FocusBoundary $file normal).Deadline -ne $initial.Deadline){throw "Fallback changed $file"}
}
foreach($file in 'old-revoked','new-revoked','new-pause'){Read-FocusBoundary $file off}
foreach($prefix in 'new','cold'){
    if((Read-FocusBoundary "$prefix-grant" exact).Id -ne (Read-FocusBoundary "$prefix-return" exact).Id){throw 'Duplicate registration'}
    if((Get-Content -LiteralPath "$Directory\$prefix-grant.txt" -Raw) -notmatch 'topResumedActivity=.*com.android.settings/'){throw 'App resumed before check'}
}
if((Get-Content -LiteralPath "$Directory\cold-before.txt" -Raw) -notmatch '(?m)^pid=\r?$'){throw 'Expected a stopped process'}
if((Get-Content -LiteralPath "$Directory\cold-grant.txt" -Raw) -notmatch 'pid=\d+'){throw 'Receiver did not start'}
'PASS: RC1 baseline, RC2 grant in settings (warm and cold), no duplicate on resume, revoke, reopen, pause.'
$first=Read-FocusBoundary 'two-screen-off' exact
$rest=Read-FocusBoundary 'two-rest' exact
if(($rest.Deadline-$first.Deadline) -ne 60000){throw 'Second phase drift'}
Read-FocusBoundary 'two-done' off
if((Get-Content -Raw "$Directory\two-screen-off.txt") -notmatch '(?m)^pid=\r?$' -or
    (Get-Content -Raw "$Directory\two-power.txt") -notmatch 'mWakefulness=Asleep'){throw 'Test must start with process absent and screen asleep'}
if(@(Get-Content "$Directory\two-rest-enqueued.txt").Count -ne 1 -or
    @(Get-Content "$Directory\two-done-enqueued.txt").Count -ne 2 -or
    @(Get-Content "$Directory\two-return-enqueued.txt").Count -ne 2){throw 'Expected one notification per transition'}
'PASS: Two consecutive 60-second boundaries, two notification events, no remaining focus alarm.'
$instance=(Get-Content -Raw "$Directory\widget-agenda.txt").Trim()
if(!$instance.Contains('WorkspaceCompactWidgetProvider')){throw 'No bound compact instance'}
foreach($phase in 'widget-focus','widget-restored','widget-again'){
    if((Get-Content -Raw "$Directory\$phase.txt").Trim() -ne $instance){throw "Widget changed $phase"}
}
$active=Read-FocusBoundary 'widget-start' exact
foreach($phase in 'widget-restored-focus','widget-again-focus'){
    $current=Read-FocusBoundary $phase exact
    if($active.Deadline -ne $current.Deadline -or $active.Id -ne $current.Id){throw "Reconfiguration reset the timer $phase"}
}
Read-FocusBoundary 'widget-stopped' off
'PASS: Same pinned 4x2 instance and uninterrupted focus across agenda and timer modes, cleared on pause.'
