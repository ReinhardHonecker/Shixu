$ErrorActionPreference = 'Stop'
$samplerPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'measure-widget.ps1'
$testOutput = Join-Path $PSScriptRoot ('bin\sampler-check-' + [Guid]::NewGuid().ToString('N'))
$checks = 0
function Assert-Check {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
    $script:checks++
}

$parseErrors = $null
$parseTokens = $null
[Management.Automation.Language.Parser]::ParseFile($samplerPath, [ref]$parseTokens, [ref]$parseErrors) | Out-Null
Assert-Check ($parseErrors.Count -eq 0) 'The sampler must parse in this PowerShell runtime.'

# Sample this already-running shell, not the application under development.
$selfPath = Join-Path $testOutput 'self.json'
& $samplerPath -ProcessId @($PID, $PID) -DurationSeconds 1 -IntervalSeconds 0.25 -OutputPath $selfPath | Out-Null
$self = Get-Content -LiteralPath $selfPath -Raw | ConvertFrom-Json
$target = @($self.Summary | Where-Object { $_.Role -eq 'target' })
Assert-Check (@($self.RequestedProcessIds).Count -eq 1) 'Duplicate target PIDs must be sampled only once.'
Assert-Check ($target.Count -eq 1) 'The self process must have one lifetime summary.'
Assert-Check ($self.ActualDurationSeconds -ge 1) 'Stopwatch sampling must cover the requested duration.'
Assert-Check ($target[0].SampleCount -ge 2) 'A CPU measurement requires at least two samples.'
Assert-Check ($target[0].CpuCoverageSeconds -gt 0) 'The self process must have valid CPU interval coverage.'
Assert-Check ($null -ne $target[0].AverageTotalCpuPercent) 'An accessible live process must yield a CPU result, including zero.'
Assert-Check ($target[0].WorkingSetMaxMiB -gt 0) 'The self process must have a memory reading in MiB.'
Assert-Check (@($self.GpuSnapshots).Count -eq 0) 'The default sampler must not collect expensive GPU counters.'

# Windows process IDs are aligned; this positive odd ID cannot be a running PID.
$missingPath = Join-Path $testOutput 'missing.json'
& $samplerPath -ProcessId 2147483647 -DurationSeconds 1 -IntervalSeconds 0.5 -OutputPath $missingPath | Out-Null
$missing = Get-Content -LiteralPath $missingPath -Raw | ConvertFrom-Json
$absentTarget = @($missing.Summary | Where-Object { $_.Role -eq 'target' })
Assert-Check ($absentTarget.Count -eq 1) 'A missing target must remain visible in the result.'
Assert-Check ($null -eq $absentTarget[0].AverageTotalCpuPercent) 'A missing target must not be reported as zero CPU.'
Assert-Check ($null -eq $absentTarget[0].WorkingSetMaxMiB) 'A missing target must not be reported as zero memory.'
Assert-Check ($absentTarget[0].Statuses -contains 'exited-or-missing') 'A missing target must be classified explicitly.'
Write-Output ('PASS: {0} sampler checks on PowerShell {1}. Test traces: {2}' -f $checks, $PSVersionTable.PSVersion, $testOutput)
