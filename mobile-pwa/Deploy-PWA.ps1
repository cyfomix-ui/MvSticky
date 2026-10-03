[CmdletBinding()]
param(
    [switch]$Yes
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$pwaDirectory = $PSScriptRoot
$root = Split-Path -Parent $pwaDirectory
$distDirectory = Join-Path $pwaDirectory 'dist'
$configPath = Join-Path $env:APPDATA 'MvSticky\BuildConfiguration.json'
$samplePackScript = Join-Path $root 'SamplePack.ps1'

function Invoke-Checked {
    param([Parameter(Mandatory)][string]$Command, [string[]]$Arguments = @())

    # $LASTEXITCODE is created by native executables, but a PowerShell script/cmdlet
    # can complete successfully without ever setting it. Initialize it so StrictMode
    # never treats the variable as undefined, while native commands still overwrite it.
    $global:LASTEXITCODE = 0
    & $Command @Arguments
    $exitCode = $global:LASTEXITCODE
    if ($exitCode -ne 0) { throw "$Command exited with code $exitCode" }
}

function Test-FirebaseProjectId {
    param([AllowNull()][string]$Value)
    return -not [string]::IsNullOrWhiteSpace($Value) -and $Value -match '^[a-z][a-z0-9-]{4,28}[a-z0-9]$'
}

function Assert-RequiredDistFiles {
    foreach ($relativePath in @('index.html', 'sw.js', 'version.json')) {
        $path = Join-Path $distDirectory $relativePath
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "デプロイ対象がありません: $path" }
    }
}

function Assert-NoHostedSampleMedia {
    param([Parameter(Mandatory)][string]$Root)
    if (-not (Test-Path -LiteralPath $Root)) { return }
    $badFiles = Get-ChildItem -LiteralPath $Root -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -match '^\.(mp3|mp4|m4a|wav|flac|webm|mov|m4v|aac|ogg|zip|mvstickypack)$' }
    if ($badFiles) { throw "Firebase Hosting対象に禁止されたサンプル成果物があります。`n$(($badFiles.FullName) -join "`n")" }
}

function Assert-NoClientSecret {
    $textExtensions = @('.html', '.js', '.mjs', '.cjs', '.css', '.json', '.xml', '.txt', '.map', '.webmanifest')
    foreach ($file in Get-ChildItem -LiteralPath $distDirectory -Recurse -File -ErrorAction SilentlyContinue) {
        if ($file.Extension.ToLowerInvariant() -notin $textExtensions) { continue }
        $content = Get-Content -LiteralPath $file.FullName -Raw
        if ($content -match '(?i)googledesktopclientsecret|mvsticky_google_desktop_client_secret|client_secret') {
            throw "PWA成果物にClient Secretを示す文字列があります: $($file.FullName)"
        }
    }
}

if (-not (Get-Command firebase -ErrorAction SilentlyContinue)) { throw 'firebase が見つかりません。Firebase CLIをインストールしてください。' }
if (-not (Test-Path -LiteralPath $configPath)) { throw "BuildConfiguration.json がありません: $configPath" }

$configuration = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$firebaseProjectId = [string]$configuration.FirebaseProjectId
if (-not (Test-FirebaseProjectId $firebaseProjectId)) { throw 'BuildConfiguration.json の FirebaseProjectId が空または不正です。' }

if (Test-Path -LiteralPath (Join-Path $pwaDirectory '.firebaserc')) {
    $firebaseRc = Get-Content -LiteralPath (Join-Path $pwaDirectory '.firebaserc') -Raw | ConvertFrom-Json
    $configuredProject = [string]$firebaseRc.projects.default
    if (-not [string]::IsNullOrWhiteSpace($configuredProject) -and $configuredProject -ne $firebaseProjectId) {
        throw '.firebasercのdefault projectとBuildConfiguration.jsonのFirebaseProjectIdが一致しません。'
    }
}

Assert-RequiredDistFiles

# Deployment preparation only: remove stale hosted sample payload and regenerate
# the small GitHub Release download manifest. Audio/video/archive bodies stay out of Hosting.
if (-not (Test-Path -LiteralPath $samplePackScript)) { throw "SamplePack.ps1 が見つかりません: $samplePackScript" }
# SamplePack.ps1 is a PowerShell script. On success it may not set $LASTEXITCODE at all;
# with StrictMode enabled, reading the undefined automatic variable would itself fail.
# Script errors already propagate because ErrorActionPreference is Stop, so no native
# exit-code check is needed here.
& $samplePackScript -Clean

# SamplePack.ps1 generates only the small GitHub Release download manifest in public.
# Copy that JSON manifest into the already-built dist without copying media payloads.
$publicSamples = Join-Path $pwaDirectory 'public\samples'
$distSamples = Join-Path $distDirectory 'samples'
if (Test-Path -LiteralPath $publicSamples) {
    if (Test-Path -LiteralPath $distSamples) { Remove-Item -LiteralPath $distSamples -Recurse -Force }
    New-Item -ItemType Directory -Path $distSamples -Force | Out-Null
    Copy-Item -Path (Join-Path $publicSamples '*') -Destination $distSamples -Recurse -Force
}

Assert-NoHostedSampleMedia -Root $publicSamples
Assert-NoHostedSampleMedia -Root $distSamples
Assert-NoClientSecret

Invoke-Checked -Command 'firebase' -Arguments @('login:list')

if (-not $Yes) {
    $answer = Read-Host "Firebase Hosting project '$firebaseProjectId' へ公開しますか？（サンプル音声・動画・アーカイブは含みません） [y/N]"
    if ($answer -notin @('y', 'Y')) {
        Write-Host 'Firebase deployを中止しました。'
        exit 0
    }
}

Push-Location $pwaDirectory
try {
    Invoke-Checked -Command 'firebase' -Arguments @('deploy', '--only', 'hosting', '--project', $firebaseProjectId)
}
finally {
    Pop-Location
}
