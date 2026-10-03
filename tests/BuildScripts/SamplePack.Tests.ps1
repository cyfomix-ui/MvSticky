$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$testRoot = Join-Path $temporaryRoot ('MvStickySampleTest_' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $testRoot
try {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'SamplePack.ps1') -Destination $testRoot
    $publicDirectory = Join-Path $testRoot 'mobile-pwa/public/samples/mvsticky-demo-music-pack-001'
    $null = New-Item -ItemType Directory -Path $publicDirectory -Force
    $manifestPath = Join-Path $publicDirectory 'sample-pack.json'
    $manifest = Get-Content -LiteralPath (Join-Path $projectRoot 'mobile-pwa/public/samples/mvsticky-demo-music-pack-001/sample-pack.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $manifest.archive.sizeBytes = 123456
    $manifest.archive.sha256 = 'a' * 64
    $manifest | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $manifestPath -Encoding utf8NoBOM
    Set-Content -LiteralPath (Join-Path $publicDirectory 'obsolete.mp3') -Value 'test payload'
    & pwsh -NoProfile -File (Join-Path $testRoot 'SamplePack.ps1') -Clean
    if ($LASTEXITCODE -ne 0) { throw 'Hosting preparation without private sources failed' }
    $actual = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($actual.archive.sha256 -ne $manifest.archive.sha256 -or $actual.archive.sizeBytes -ne 123456 -or
        $actual.archive.browserDownloadUrl -ne $manifest.archive.browserDownloadUrl) { throw 'Existing download integrity metadata was lost' }
    if (Test-Path -LiteralPath (Join-Path $publicDirectory 'obsolete.mp3')) { throw 'Old hosted payload was not cleaned' }
    Write-Host 'PASS: source-free Hosting preserves download metadata and cleans payloads'

    $actual.archive.browserDownloadUrl = 'https://example.invalid/unapproved.mvstickypack'
    $actual | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $manifestPath -Encoding utf8NoBOM
    $before = Get-Content -LiteralPath $manifestPath -Raw
    & pwsh -NoProfile -File (Join-Path $testRoot 'SamplePack.ps1') -Clean *> $null
    if ($LASTEXITCODE -eq 0) { throw 'Invalid download URL was accepted' }
    if ((Get-Content -LiteralPath $manifestPath -Raw) -cne $before) { throw 'Invalid metadata was changed before validation' }
    Write-Host 'PASS: unapproved URL is rejected before cleanup'

    foreach ($operation in @('-Pack', '-Upload')) {
        & pwsh -NoProfile -File (Join-Path $testRoot 'SamplePack.ps1') $operation *> $null
        if ($LASTEXITCODE -eq 0) { throw "$operation accepted missing private sources" }
    }
    Write-Host 'PASS: Pack and Upload still require private sources'
}
finally {
    $resolvedTarget = [IO.Path]::GetFullPath($testRoot)
    $allowedPrefix = $temporaryRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar + 'MvStickySampleTest_'
    if (!$resolvedTarget.StartsWith($allowedPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe test cleanup target' }
    Remove-Item -LiteralPath $resolvedTarget -Recurse -Force
}
