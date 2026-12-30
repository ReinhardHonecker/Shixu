param([switch]$Offline)
$ErrorActionPreference = 'Stop'
$triRoot = Split-Path $PSScriptRoot -Parent
$triSigning = Join-Path $triRoot '.signing'
$triKey = Join-Path $triSigning 'release.jks'
$triProps = Join-Path $triSigning 'release.properties'
if (-not (Test-Path -LiteralPath $triKey)) {
    if (Test-Path -LiteralPath $triProps) { throw 'Signing properties exist without keystore; restore the original keystore to preserve update compatibility.' }
    New-Item -ItemType Directory -Path $triSigning -Force | Out-Null
    $triAccount = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    & icacls $triSigning /inheritance:r /grant:r ($triAccount + ':(OI)(CI)F') | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not protect the signing folder ACL' }
    $triBytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($triBytes)
    $triPassword = [Convert]::ToBase64String($triBytes)
    $env:TRITIME_SIGNING_PASSWORD = $triPassword
    try {
        & keytool -genkeypair -keystore $triKey -storetype JKS -alias tritime -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=TriTime, OU=Personal Apps, O=TriTime, C=CN' -storepass:env TRITIME_SIGNING_PASSWORD -keypass:env TRITIME_SIGNING_PASSWORD -noprompt
        if ($LASTEXITCODE -ne 0) { throw 'Could not create release signing key' }
        @(('storePassword=' + $triPassword), ('keyPassword=' + $triPassword), 'keyAlias=tritime') | Set-Content -LiteralPath $triProps -Encoding ascii
    } finally { Remove-Item Env:TRITIME_SIGNING_PASSWORD -ErrorAction SilentlyContinue; $triPassword = $null; [Array]::Clear($triBytes,0,$triBytes.Length) }
}
if (-not (Test-Path -LiteralPath $triProps)) { throw 'Missing signing properties; restore .signing/release.properties.' }
Push-Location $triRoot
try {
    & (Join-Path $PSScriptRoot 'test-core.ps1')
    & (Join-Path $PSScriptRoot 'test-workspace.ps1')
    $triGradleArgs = @('--console=plain', ':app:assembleRelease', ':app:lintRelease')
    if ($Offline) { $triGradleArgs = @('--offline') + $triGradleArgs }
    & (Join-Path $triRoot 'gradlew.bat') @triGradleArgs
    if ($LASTEXITCODE -ne 0) { throw 'Android release build failed' }
    $triApk = Join-Path $triRoot 'app/build/outputs/apk/release/app-release.apk'
    # AAPT can silently rename and unpack .gz assets. Check the delivered bytes.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $triArchive = [IO.Compression.ZipFile]::OpenRead($triApk)
    try {
        foreach ($asset in 'cities.tsv', 'transitions.bin', 'LICENSE-UNICODE.txt') {
            $entry = $triArchive.GetEntry("assets/$asset")
            if ($null -eq $entry) { throw "Missing clock asset in APK: $asset" }
            $source = Join-Path $triRoot "../shared/clock-data/$asset"
            $stream = $entry.Open()
            try { $packedHash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($packedHash -ne (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash) {
                throw "Changed clock asset in APK: $asset"
            }
        }
    } finally { $triArchive.Dispose() }
    Write-Output 'Verified all three offline clock assets in signed APK.'
    $triDelivery = Join-Path $triRoot 'dist'
    New-Item -ItemType Directory -Path $triDelivery -Force | Out-Null
    Copy-Item -LiteralPath $triApk -Destination (Join-Path $triDelivery 'TriTime-Android.apk') -Force
    Write-Output ('Release APK: ' + (Join-Path $triDelivery 'TriTime-Android.apk'))
    (Get-FileHash -LiteralPath (Join-Path $triDelivery 'TriTime-Android.apk') -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content -LiteralPath (Join-Path $triDelivery 'TriTime-Android.apk.sha256') -Encoding ascii
} finally { Pop-Location }
