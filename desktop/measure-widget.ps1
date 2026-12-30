<#
.SYNOPSIS
Read-only CPU and memory sampling for an explicitly selected widget process.
.DESCRIPTION
CPU percentages use cumulative process CPU deltas and Stopwatch wall time.
Total-machine CPU = single-core CPU / Environment.ProcessorCount. GPU samples
are optional, per-engine snapshots; they are not whole-device utilization or
power measurements. This script never starts, stops, or changes an application.
.EXAMPLE
.\measure-widget.ps1 -ProcessId 1234 -DurationSeconds 60 -OutputPath .\sample.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [ValidateRange(1, 2147483647)]
    [int[]]$ProcessId,
    [ValidateRange(1, 3600)]
    [double]$DurationSeconds = 60,
    [ValidateRange(0.1, 60)]
    [double]$IntervalSeconds = 5,
    [string]$OutputPath,
    [switch]$IncludeGpu,
    [ValidateRange(15, 3600)]
    [double]$GpuIntervalSeconds = 15
)

$ErrorActionPreference = 'Stop'
$logicalProcessors = [Environment]::ProcessorCount
$targetPins = @{}
$previous = @{}
$samples = New-Object 'System.Collections.Generic.List[object]'
$gpuSamples = New-Object 'System.Collections.Generic.List[object]'

function Read-ProcessValue {
    param([scriptblock]$Read, [string]$Field, $ReadErrors)
    try { & $Read }
    catch { $ReadErrors.Add($Field + ': ' + $_.Exception.GetType().Name) }
}

function Get-ProcessObservation {
    param([int]$ObservedId, [string]$Role, [double]$Elapsed, [string]$Utc)
    $record = [ordered]@{
        Role = $Role; ProcessId = $ObservedId; Name = $null
        StartTimeUtc = $null; Identity = $null; Status = 'ok'
        ElapsedSeconds = $Elapsed; Utc = $Utc
        CpuSeconds = $null; CpuDeltaSeconds = $null; CpuIntervalSeconds = $null
        SingleCoreCpuPercent = $null; TotalCpuPercent = $null
        WorkingSetMiB = $null; PrivateMiB = $null; Handles = $null; ThreadCount = $null
        ReadErrors = @()
    }
    $readErrors = New-Object 'System.Collections.Generic.List[string]'
    $observedProcess = $null
    try {
        try { $observedProcess = Get-Process -Id $ObservedId -ErrorAction Stop }
        catch {
            $record.Status = if ($_.FullyQualifiedErrorId -match 'NoProcessFound') { 'exited-or-missing' } else { 'unavailable' }
            $record.ReadErrors = @('Get-Process: ' + $_.Exception.GetType().Name)
            if ($Role -eq 'target' -and -not $targetPins.ContainsKey($ObservedId)) {
                $targetPins[$ObservedId] = @{ Name = $null; StartTimeUtc = $null; MissingAtStart = $true }
            }
            return [pscustomobject]$record
        }
        $record.Name = Read-ProcessValue { $observedProcess.ProcessName } 'Name' $readErrors
        $record.StartTimeUtc = Read-ProcessValue { $observedProcess.StartTime.ToUniversalTime().ToString('o') } 'StartTime' $readErrors
        if ($null -ne $record.StartTimeUtc) {
            $record.Identity = '{0}:{1}:{2}' -f $Role, $ObservedId, $record.StartTimeUtc
        }
        if ($Role -eq 'target') {
            if (-not $targetPins.ContainsKey($ObservedId)) {
                $targetPins[$ObservedId] = @{ Name = $record.Name; StartTimeUtc = $record.StartTimeUtc; MissingAtStart = $false }
            }
            $pin = $targetPins[$ObservedId]
            if ($pin.MissingAtStart -or ($null -ne $pin.StartTimeUtc -and $null -ne $record.StartTimeUtc -and $pin.StartTimeUtc -ne $record.StartTimeUtc)) {
                $record.Status = 'pid-reused-or-not-original-target'
                $record.ReadErrors = @('The requested PID no longer identifies the process present at the start; replacement process counters were excluded.')
                return [pscustomobject]$record
            }
            if ($null -eq $pin.StartTimeUtc -or $null -eq $record.StartTimeUtc) {
                $record.Status = 'identity-unavailable'
                $record.ReadErrors = @('Start time is unavailable; target identity cannot be verified, so counters were excluded.')
                return [pscustomobject]$record
            }
        }
        $record.CpuSeconds = Read-ProcessValue { $observedProcess.TotalProcessorTime.TotalSeconds } 'CpuSeconds' $readErrors
        $record.WorkingSetMiB = Read-ProcessValue { $observedProcess.WorkingSet64 / 1MB } 'WorkingSetMiB' $readErrors
        $record.PrivateMiB = Read-ProcessValue { $observedProcess.PrivateMemorySize64 / 1MB } 'PrivateMiB' $readErrors
        $record.Handles = Read-ProcessValue { $observedProcess.HandleCount } 'Handles' $readErrors
        $record.ThreadCount = Read-ProcessValue { $observedProcess.Threads.Count } 'ThreadCount' $readErrors
        $record.ReadErrors = @($readErrors.ToArray())
        if ($readErrors.Count -gt 0) { $record.Status = 'partial' }
        return [pscustomobject]$record
    }
    finally {
        if ($null -ne $observedProcess) { $observedProcess.Dispose() }
    }
}

function Get-GpuSnapshot {
    param([int[]]$ObservedIds, [double]$Elapsed)
    $started = [Diagnostics.Stopwatch]::StartNew()
    try {
        if ($ObservedIds.Count -eq 0) { return }
        $filter = ($ObservedIds | Sort-Object -Unique | ForEach-Object { "Name LIKE 'pid_$($_)_%'" }) -join ' OR '
        $engines = @(Get-CimInstance -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine -Filter $filter -ErrorAction Stop | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; UtilizationPercent = [double]$_.UtilizationPercentage }
        })
        [pscustomobject]@{ ElapsedSeconds = $Elapsed; Utc = [DateTime]::UtcNow.ToString('o'); Status = 'ok'; Engines = $engines; QuerySeconds = $started.Elapsed.TotalSeconds }
    }
    catch {
        [pscustomobject]@{ ElapsedSeconds = $Elapsed; Utc = [DateTime]::UtcNow.ToString('o'); Status = 'unavailable'; Engines = @(); Error = $_.Exception.GetType().Name; QuerySeconds = $started.Elapsed.TotalSeconds }
    }
}

$watch = [Diagnostics.Stopwatch]::StartNew()
$startedUtc = [DateTime]::UtcNow.ToString('o')
$nextSample = 0.0
$nextGpuSample = 0.0
while ($true) {
    $remaining = $nextSample - $watch.Elapsed.TotalSeconds
    if ($remaining -gt 0) { Start-Sleep -Milliseconds ([int][Math]::Ceiling($remaining * 1000)) }
    $elapsed = $watch.Elapsed.TotalSeconds
    $utc = [DateTime]::UtcNow.ToString('o')
    $records = New-Object 'System.Collections.Generic.List[object]'
    foreach ($observedId in ($ProcessId | Sort-Object -Unique)) {
        $records.Add((Get-ProcessObservation $observedId 'target' $elapsed $utc))
    }
    foreach ($processName in @('Rainmeter', 'dwm')) {
        $related = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
        if ($related.Count -eq 0) {
            $records.Add([pscustomobject]@{ Role = $processName; ProcessId = $null; Name = $processName; Status = 'not-running-or-unavailable'; ElapsedSeconds = $elapsed; Utc = $utc; ReadErrors = @() })
        }
        else {
            foreach ($relatedProcess in $related) {
                $relatedId = $relatedProcess.Id
                $relatedProcess.Dispose()
                $records.Add((Get-ProcessObservation $relatedId $processName $elapsed $utc))
            }
        }
    }
    foreach ($record in $records) {
        if ($null -ne $record.Identity) {
            if ($null -ne $record.CpuSeconds -and $previous.ContainsKey($record.Identity)) {
                $prior = $previous[$record.Identity]
                $interval = $record.ElapsedSeconds - $prior.ElapsedSeconds
                $cpuDelta = $record.CpuSeconds - $prior.CpuSeconds
                if ($interval -gt 0 -and $cpuDelta -ge 0) {
                    $record.CpuDeltaSeconds = $cpuDelta
                    $record.CpuIntervalSeconds = $interval
                    $record.SingleCoreCpuPercent = $cpuDelta / $interval * 100
                    $record.TotalCpuPercent = $record.SingleCoreCpuPercent / $logicalProcessors
                }
            }
            # Never bridge unavailable readings or different process lifetimes.
            if ($null -ne $record.CpuSeconds) { $previous[$record.Identity] = $record }
            else { $previous.Remove($record.Identity) }
        }
        $samples.Add($record)
    }
    if ($IncludeGpu -and ($elapsed -ge $nextGpuSample -or $elapsed -ge $DurationSeconds)) {
        $gpuIds = @($records | Where-Object { $null -ne $_.ProcessId -and $_.Status -ne 'pid-reused-or-not-original-target' } | ForEach-Object { [int]$_.ProcessId })
        $gpu = Get-GpuSnapshot $gpuIds $elapsed
        if ($null -ne $gpu) { $gpuSamples.Add($gpu) }
        $nextGpuSample = $watch.Elapsed.TotalSeconds + $GpuIntervalSeconds
    }
    if ($elapsed -ge $DurationSeconds) { break }
    # Skip missed intervals instead of issuing a burst of catch-up samples.
    $nextSample = [Math]::Min($DurationSeconds, [Math]::Max($nextSample + $IntervalSeconds, $watch.Elapsed.TotalSeconds))
}
$watch.Stop()

$summary = @($samples | Group-Object -Property Role, ProcessId, StartTimeUtc | ForEach-Object {
    $rows = @($_.Group)
    $first = $rows[0]
    $cpuRows = @($rows | Where-Object { $null -ne $_.CpuIntervalSeconds })
    $cpuCoverage = ($cpuRows | Measure-Object -Property CpuIntervalSeconds -Sum).Sum
    $cpuTotal = ($cpuRows | Measure-Object -Property CpuDeltaSeconds -Sum).Sum
    $singleCoreAverage = $null
    $totalAverage = $null
    if ($cpuCoverage -gt 0) {
        $singleCoreAverage = $cpuTotal / $cpuCoverage * 100
        $totalAverage = $singleCoreAverage / $logicalProcessors
    }
    $memoryRows = @($rows | Where-Object { $null -ne $_.WorkingSetMiB })
    $privateRows = @($rows | Where-Object { $null -ne $_.PrivateMiB })
    $handleRows = @($rows | Where-Object { $null -ne $_.Handles })
    [pscustomobject]@{
        Role = $first.Role; ProcessId = $first.ProcessId; Name = $first.Name; StartTimeUtc = $first.StartTimeUtc
        Statuses = @($rows.Status | Sort-Object -Unique); SampleCount = $rows.Count
        CpuCoverageSeconds = $cpuCoverage; CpuDeltaSeconds = $cpuTotal
        AverageSingleCoreCpuPercent = $singleCoreAverage; AverageTotalCpuPercent = $totalAverage
        WorkingSetMinMiB = ($memoryRows | Measure-Object WorkingSetMiB -Minimum).Minimum
        WorkingSetMaxMiB = ($memoryRows | Measure-Object WorkingSetMiB -Maximum).Maximum
        WorkingSetAverageMiB = ($memoryRows | Measure-Object WorkingSetMiB -Average).Average
        PrivateMinMiB = ($privateRows | Measure-Object PrivateMiB -Minimum).Minimum
        PrivateMaxMiB = ($privateRows | Measure-Object PrivateMiB -Maximum).Maximum
        HandlesMin = ($handleRows | Measure-Object Handles -Minimum).Minimum
        HandlesMax = ($handleRows | Measure-Object Handles -Maximum).Maximum
    }
})
$report = [pscustomobject]@{
    SchemaVersion = 1; StartedUtc = $startedUtc; FinishedUtc = [DateTime]::UtcNow.ToString('o')
    RequestedDurationSeconds = $DurationSeconds; ActualDurationSeconds = $watch.Elapsed.TotalSeconds
    RequestedIntervalSeconds = $IntervalSeconds; LogicalProcessors = $logicalProcessors
    RequestedProcessIds = @($ProcessId | Sort-Object -Unique)
    CpuFormula = 'SingleCoreCpuPercent = delta(process CPU seconds) / delta(Stopwatch seconds) * 100; TotalCpuPercent = SingleCoreCpuPercent / LogicalProcessors. Summary averages are weighted by valid CPU interval coverage.'
    Notes = @(
        'All memory values are MiB (bytes / 1048576). Missing or denied counters are null/unavailable, never zero.',
        'Requested target PIDs are pinned to their initial start time; replacement processes are excluded. Related Rainmeter/DWM process lifetimes are summarized separately.',
        'GPU engines are optional low-frequency snapshots. Their percentages must not be summed as whole-device utilization; their collection can add measurement overhead.',
        'This sampling does not measure battery energy, establish causation for DWM load, or prove absence of brief CPU/GPU spikes.'
    )
    Summary = $summary; Samples = @($samples.ToArray()); GpuSnapshots = @($gpuSamples.ToArray())
}
$json = $report | ConvertTo-Json -Depth 8
Write-Host ('Sampled {0:N2}s; {1} logical processors; {2} observations.' -f $watch.Elapsed.TotalSeconds, $logicalProcessors, $samples.Count)
$summary | Select-Object Role, ProcessId, Statuses, @{Name='CPU total %';Expression={ if ($null -ne $_.AverageTotalCpuPercent) { [Math]::Round($_.AverageTotalCpuPercent, 3) } }}, @{Name='WS max MiB';Expression={ if ($null -ne $_.WorkingSetMaxMiB) { [Math]::Round($_.WorkingSetMaxMiB, 2) } }} | Format-Table -AutoSize | Out-String | Write-Host
if ($OutputPath) {
    $absoluteOutput = [IO.Path]::GetFullPath($OutputPath)
    $parent = [IO.Path]::GetDirectoryName($absoluteOutput)
    if (-not [IO.Directory]::Exists($parent)) { [IO.Directory]::CreateDirectory($parent) | Out-Null }
    [IO.File]::WriteAllText($absoluteOutput, $json, (New-Object Text.UTF8Encoding($false)))
    [pscustomobject]@{ OutputPath = $absoluteOutput; DurationSeconds = $watch.Elapsed.TotalSeconds; Summary = $summary }
}
else { $json }
