# Emit the same explicit /resource arguments for both releases and for tests.
$ErrorActionPreference = 'Stop'
$data = Join-Path $PSScriptRoot '..\shared\clock-data'
$files = [ordered]@{
    'cities.tsv' = 'Shixu.Cities'
    'LICENSE-UNICODE.txt' = 'Shixu.UnicodeLicense'
    'transitions.bin' = 'Shixu.Transitions'
}
foreach ($item in $files.GetEnumerator()) {
    $file = Get-Item -LiteralPath (Join-Path $data $item.Key)
    if ($file.Length -eq 0) { throw "Empty clock asset: $($item.Key)" }
    "/resource:$($file.FullName),$($item.Value)"
}
