[CmdletBinding()]
param(
    [switch]$OfficialRelease,
    [switch]$KeepPwaEnv,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = $PSScriptRoot
$pwaDirectory = Join-Path $root 'mobile-pwa'
$packageJsonPath = Join-Path $pwaDirectory 'package.json'
$lockFilePath = Join-Path $pwaDirectory 'pnpm-lock.yaml'
$pwaEnvPath = Join-Path $pwaDirectory '.env.local'
$configPath = Join-Path $env:APPDATA 'MvSticky\BuildConfiguration.json'
$startedAt = Get-Date
$buildVersion = 'unknown'
$generatedPwaEnv = $false
$buildLogDirectory = $null
$script:latestFailureLogPath = $null

function Invoke-Checked {
    param(
        [Parameter(Mandatory)][string]$Command,
        [string[]]$Arguments = @(),
        [Parameter(Mandatory)][string]$StepName,
        [Parameter(Mandatory)][string]$LogFile
    )

    $logDirectory = Split-Path -Parent $LogFile
    if (-not (Test-Path -LiteralPath $logDirectory)) {
        $null = New-Item -ItemType Directory -Path $logDirectory -Force
    }

    $displayCommand = ((@($Command) + $Arguments) -join ' ')
    @("=== MvSticky PWA $StepName ===", "Started: $([DateTime]::Now.ToString('yyyy-MM-dd HH:mm:ss'))", "Command: $displayCommand", '') |
        Set-Content -LiteralPath $LogFile -Encoding utf8NoBOM

    Write-Host ("PWA {0}: full log -> {1}" -f $StepName, $LogFile) -ForegroundColor DarkGray

    & $Command @Arguments 2>&1 | Tee-Object -FilePath $LogFile -Append | ForEach-Object {
        Write-Host $_
    }
    $exitCode = $LASTEXITCODE

    Add-Content -LiteralPath $LogFile -Encoding utf8NoBOM -Value @('', "Exit code: $exitCode", "Finished: $([DateTime]::Now.ToString('yyyy-MM-dd HH:mm:ss'))")

    if ($exitCode -ne 0) {
        if ($script:latestFailureLogPath) {
            Copy-Item -LiteralPath $LogFile -Destination $script:latestFailureLogPath -Force
        }

        Write-Host ''
        Write-Host ("=== PWA {0} failure summary ===" -f $StepName) -ForegroundColor Red
        $summaryPatterns = '(^|\s)(FAIL|FAILED|Error|AssertionError|TypeError|ReferenceError|SyntaxError|TS\d{4}|ERR_PNPM_)|^\s*❯'
        $summaryLines = Select-String -LiteralPath $LogFile -Pattern $summaryPatterns -Encoding UTF8 -ErrorAction SilentlyContinue |
            Select-Object -ExpandProperty Line -Unique
        if ($summaryLines) {
            $summaryLines | ForEach-Object { Write-Host $_ -ForegroundColor Yellow }
        }
        else {
            Write-Host '詳細は全量ログを確認してください。' -ForegroundColor Yellow
        }
        Write-Host ("Full failure log: {0}" -f $LogFile) -ForegroundColor Cyan
        if ($script:latestFailureLogPath) {
            Write-Host ("Latest failure log: {0}" -f $script:latestFailureLogPath) -ForegroundColor Cyan
        }
        throw "$StepName failed with exit code $exitCode. Full log: $LogFile"
    }
}

function Test-GoogleClientId {
    param([AllowNull()][string]$Value)
    return -not [string]::IsNullOrWhiteSpace($Value) -and
        $Value -match '^(?!YOUR_|PLACEHOLDER)[A-Za-z0-9._-]{10,200}\.apps\.googleusercontent\.com$' -and
        $Value -notmatch '\s'
}

function Test-FirebaseProjectId {
    param([AllowNull()][string]$Value)
    return [string]::IsNullOrWhiteSpace($Value) -or $Value -match '^[a-z][a-z0-9-]{4,28}[a-z0-9]$'
}

function Get-PnpmInvocation {
    $pnpm = Get-Command 'pnpm.cmd' -ErrorAction SilentlyContinue
    if (-not $pnpm) { $pnpm = Get-Command 'pnpm' -ErrorAction SilentlyContinue }
    if ($pnpm) {
        return [pscustomobject]@{ Command = $pnpm.Source; Prefix = @() }
    }

    $corepack = Get-Command 'corepack' -ErrorAction SilentlyContinue
    if (-not $corepack) {
        throw 'pnpmまたはcorepackが見つかりません。Node.jsとpnpm 11.17.0をインストールしてください。'
    }
    return [pscustomobject]@{ Command = $corepack.Source; Prefix = @('pnpm') }
}

function Assert-ExpectedPnpmVersion {
    param([Parameter(Mandatory)]$Invocation)
    $versionOutput = (& $Invocation.Command @($Invocation.Prefix + @('--version')) | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'pnpmのバージョン取得に失敗しました。' }
    if ($versionOutput -ne '11.17.0') {
        throw "pnpm 11.17.0が必要です。現在: $versionOutput"
    }
    Write-Host 'pnpm 11.17.0 and pnpm-lock.yaml: verified' -ForegroundColor Green
}

function Convert-JsonFilesToUtf8NoBom {
    param([Parameter(Mandatory)][string]$Root)

    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    $targets = Get-ChildItem -LiteralPath $Root -Recurse -File -ErrorAction Stop |
        Where-Object {
            $_.Extension.ToLowerInvariant() -in @('.json', '.webmanifest') -and
            $_.FullName -notmatch '[\\/]node_modules[\\/]' -and
            $_.FullName -notmatch '[\\/]dist[\\/]'
        }

    foreach ($file in $targets) {
        $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
        $hasUtf8Bom = $bytes.Length -ge 3 -and
            $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF

        if ($hasUtf8Bom) {
            $text = [System.Text.Encoding]::UTF8.GetString($bytes, 3, $bytes.Length - 3)
            [System.IO.File]::WriteAllText($file.FullName, $text, $utf8NoBom)
            Write-Host "Removed UTF-8 BOM: $($file.FullName)" -ForegroundColor Yellow
        }

        try {
            $null = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        }
        catch {
            throw "JSON形式が不正です: $($file.FullName)`n$($_.Exception.Message)"
        }
    }
}

function Assert-RequiredDistFiles {
    foreach ($relativePath in @('dist\index.html', 'dist\sw.js', 'dist\version.json')) {
        $path = Join-Path $pwaDirectory $relativePath
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "PWA成果物がありません: $path"
        }
    }
}

function Assert-NoLargePwaMedia {
    param([Parameter(Mandatory)][string]$Root, [int64]$Limit = 10MB)
    if (-not (Test-Path -LiteralPath $Root)) { return }
    $largeFiles = Get-ChildItem -LiteralPath $Root -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -match '^\.(mp4|webm|mov|m4v|mp3|m4a|wav|flac)$' -and $_.Length -gt $Limit }
    if ($largeFiles) {
        $details = ($largeFiles | ForEach-Object { "$($_.FullName) ($([math]::Round($_.Length / 1MB, 1)) MB)" }) -join "`n"
        throw "Firebase Hosting成果物へ大容量メディアを含めることはできません（上限 $([math]::Round($Limit / 1MB, 1)) MB）。`n$details"
    }
}

function Assert-NoHostedSampleMedia {
    param([Parameter(Mandatory)][string]$Root)
    if (-not (Test-Path -LiteralPath $Root)) { return }
    $mediaFiles = Get-ChildItem -LiteralPath $Root -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -match '^\.(mp4|webm|mov|m4v|mp3|m4a|wav|flac|aac|ogg|zip|mvstickypack)$' }
    if ($mediaFiles) {
        $details = ($mediaFiles.FullName) -join "`n"
        throw "Firebase Hosting対象にサンプル音声・動画・アーカイブが残っています。`n$details"
    }
}

function Assert-NoSecretInPwaArtifacts {
    $roots = @(
        (Join-Path $pwaDirectory 'public'),
        (Join-Path $pwaDirectory 'dist')
    ) | Where-Object { Test-Path -LiteralPath $_ }

    $textExtensions = @('.html', '.js', '.mjs', '.cjs', '.css', '.json', '.xml', '.txt', '.map', '.webmanifest')
    foreach ($rootPath in $roots) {
        foreach ($file in Get-ChildItem -LiteralPath $rootPath -Recurse -File -ErrorAction SilentlyContinue) {
            if ($file.Extension.ToLowerInvariant() -notin $textExtensions) { continue }
            $content = Get-Content -LiteralPath $file.FullName -Raw -ErrorAction Stop
            if ($content -match '(?i)googledesktopclientsecret|mvsticky_google_desktop_client_secret|client_secret') {
                throw "PWA成果物にClient Secretを示す文字列を検出しました: $($file.FullName)"
            }
        }
    }
}

try {
    if (-not (Test-Path -LiteralPath $packageJsonPath)) { throw "package.json が見つかりません: $packageJsonPath" }
    if (-not (Test-Path -LiteralPath $lockFilePath)) { throw "pnpm-lock.yaml が見つかりません: $lockFilePath" }
    if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw 'node が見つかりません。Node.jsをインストールしてください。' }

    Convert-JsonFilesToUtf8NoBom -Root $pwaDirectory

    $packageJson = Get-Content -LiteralPath $packageJsonPath -Raw | ConvertFrom-Json
    $buildVersion = [string]$packageJson.version
    $buildLogDirectory = Join-Path $root (Join-Path '_BuildLogs\PWA' ([DateTime]::Now.ToString('yyyyMMdd_HHmmss')))
    $null = New-Item -ItemType Directory -Path $buildLogDirectory -Force
    $script:latestFailureLogPath = Join-Path (Split-Path -Parent $buildLogDirectory) 'latest-failure.log'
    Write-Host ("PWA full logs: {0}" -f $buildLogDirectory) -ForegroundColor Cyan
    if ([string]$packageJson.packageManager -ne 'pnpm@11.17.0') {
        throw 'mobile-pwa/package.json の packageManager は pnpm@11.17.0 である必要があります。'
    }

    if ($OfficialRelease) {
        if (-not (Test-Path -LiteralPath $configPath)) {
            throw "PWA公式ビルド設定がありません。次の場所へ作成してください。`n$configPath`nBuildConfiguration.example.jsonを参考にGoogleWebClientIdを設定してください。"
        }
        $configuration = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
        $webClientId = [string]$configuration.GoogleWebClientId
        $firebaseProjectId = [string]$configuration.FirebaseProjectId

        if (-not (Test-GoogleClientId $webClientId)) {
            throw 'BuildConfiguration.json の GoogleWebClientId が空、プレースホルダー、または不正な形式です。'
        }
        if (-not (Test-FirebaseProjectId $firebaseProjectId)) {
            throw 'BuildConfiguration.json の FirebaseProjectId の形式が正しくありません。'
        }

        if (Test-Path -LiteralPath $pwaEnvPath) {
            $existingEnv = Get-Content -LiteralPath $pwaEnvPath -Raw
            $match = [regex]::Match($existingEnv, '(?m)^\s*VITE_GOOGLE_WEB_CLIENT_ID\s*=\s*([^\r\n#]+)\s*$')
            if (-not $match.Success -or $match.Groups[1].Value.Trim() -ne $webClientId) {
                throw '既存のmobile-pwa/.env.localは上書きしません。VITE_GOOGLE_WEB_CLIENT_IDを公式Web Client IDへ合わせるか、一時的に退避して再実行してください。'
            }
            if ($existingEnv -match '(?i)client_secret|googledesktopclientsecret|mvsticky_google_desktop_client_secret') {
                throw '既存のmobile-pwa/.env.localにClient Secretを含めないでください。'
            }
            Write-Host 'Existing mobile-pwa/.env.local preserved and validated.' -ForegroundColor DarkGray
        }
        else {
            Set-Content -LiteralPath $pwaEnvPath -Value "VITE_GOOGLE_WEB_CLIENT_ID=$webClientId" -Encoding utf8NoBOM
            $generatedPwaEnv = $true
            Write-Host 'Temporary mobile-pwa/.env.local generated for official PWA build.' -ForegroundColor DarkGray
        }
        Write-Host 'Official PWA Web OAuth configuration: enabled' -ForegroundColor Green
    }
    else {
        Write-Host 'Official PWA Web OAuth configuration: using existing environment only' -ForegroundColor DarkGray
    }

    $pnpmInvocation = Get-PnpmInvocation
    Assert-ExpectedPnpmVersion -Invocation $pnpmInvocation

    Push-Location $pwaDirectory
    try {
        Invoke-Checked -Command $pnpmInvocation.Command -Arguments ($pnpmInvocation.Prefix + @('install', '--frozen-lockfile')) -StepName 'install' -LogFile (Join-Path $buildLogDirectory 'install.log')
        if ($SkipTests) {
            Write-Warning 'PWA test/lintを省略します。-SkipTestsは開発確認専用です。'
        }
        else {
            Invoke-Checked -Command $pnpmInvocation.Command -Arguments ($pnpmInvocation.Prefix + @('test')) -StepName 'test' -LogFile (Join-Path $buildLogDirectory 'test.log')
            Invoke-Checked -Command $pnpmInvocation.Command -Arguments ($pnpmInvocation.Prefix + @('lint')) -StepName 'lint' -LogFile (Join-Path $buildLogDirectory 'lint.log')
        }
        Invoke-Checked -Command $pnpmInvocation.Command -Arguments ($pnpmInvocation.Prefix + @('build')) -StepName 'build' -LogFile (Join-Path $buildLogDirectory 'build.log')
    }
    finally {
        Pop-Location
    }

    Assert-RequiredDistFiles
    Assert-NoLargePwaMedia -Root (Join-Path $pwaDirectory 'public')
    Assert-NoLargePwaMedia -Root (Join-Path $pwaDirectory 'dist')
    Assert-NoHostedSampleMedia -Root (Join-Path $pwaDirectory 'public\samples')
    Assert-NoHostedSampleMedia -Root (Join-Path $pwaDirectory 'dist\samples')
    Assert-NoSecretInPwaArtifacts
}
finally {
    if ($generatedPwaEnv -and -not $KeepPwaEnv -and (Test-Path -LiteralPath $pwaEnvPath)) {
        Remove-Item -LiteralPath $pwaEnvPath -Force
        Write-Host 'Temporary mobile-pwa/.env.local removed.' -ForegroundColor DarkGray
    }
    elseif ($generatedPwaEnv -and $KeepPwaEnv) {
        Write-Warning 'BuildPWA.ps1が生成した.env.localを-KeepPwaEnvにより保持しました。秘密情報は含まれませんが、公開物へ同梱しないでください。'
    }

    $elapsed = (Get-Date) - $startedAt
    Write-Host ("Total PWA build time: {0:hh\:mm\:ss\.fff}" -f $elapsed) -ForegroundColor Cyan
    Write-Host ("PWA Build Version: v{0}" -f $buildVersion) -ForegroundColor Green
    if ($buildLogDirectory) {
        Write-Host ("PWA full logs: {0}" -f $buildLogDirectory) -ForegroundColor Cyan
    }
}
