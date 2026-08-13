[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Publish,
    [switch]$OfficialRelease
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = $PSScriptRoot
$project = Join-Path $root 'MvSticky.csproj'
$configPath = Join-Path $env:APPDATA 'MvSticky\BuildConfiguration.json'
$startedAt = Get-Date
$buildVersion = 'unknown'

function Invoke-Checked {
    param([Parameter(Mandatory)][string]$Command, [string[]]$Arguments = @())
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command exited with code $LASTEXITCODE"
    }
}

function Test-GoogleClientId {
    param([AllowNull()][string]$Value)
    return -not [string]::IsNullOrWhiteSpace($Value) -and
        $Value -match '^(?!YOUR_|PLACEHOLDER)[A-Za-z0-9._-]{10,200}\.apps\.googleusercontent\.com$' -and
        $Value -notmatch '\s'
}

function Test-GoogleClientSecret {
    param([AllowNull()][string]$Value)
    return -not [string]::IsNullOrWhiteSpace($Value) -and
        $Value -match '^(?!YOUR_|PLACEHOLDER)[A-Za-z0-9._~-]{8,300}$' -and
        $Value -notmatch '\s'
}

try {
    if (-not (Test-Path -LiteralPath $project)) {
        throw "MvSticky.csproj が見つかりません: $project"
    }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw 'dotnet が見つかりません。.NET 8 SDKをインストールしてください。'
    }

    try {
        [xml]$projectXml = Get-Content -LiteralPath $project -Raw -Encoding UTF8
        $versionNode = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version')
        if ($null -ne $versionNode -and -not [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
            $buildVersion = $versionNode.InnerText.Trim()
        }
        else {
            throw 'Version element was not found.'
        }
    }
    catch {
        Write-Warning "Build VersionをMvSticky.csprojから取得できませんでした: $($_.Exception.Message)"
    }

    # v0.6.29以前の内部録画ソースが上書き展開先に残ると、削除済みの
    # ScreenRecorderLib参照がDefault Compile Itemsで再コンパイルされるため除去する。
    foreach ($obsoleteSource in @(
        'app\Services\ScreenRegionRecordingService.cs',
        'app\Windows\QuickVideoRecordingWindow.cs'
    )) {
        $obsoletePath = Join-Path $root $obsoleteSource
        if (Test-Path -LiteralPath $obsoletePath) {
            Write-Host "Removing obsolete recorder source: $obsoletePath" -ForegroundColor DarkGray
            Remove-Item -LiteralPath $obsoletePath -Force
        }
    }

    foreach ($directoryName in @('obj', 'bin', 'Generated')) {
        $directory = Join-Path $root $directoryName
        if (Test-Path -LiteralPath $directory) {
            Write-Host "Removing stale PC $directoryName directory: $directory" -ForegroundColor DarkGray
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
    }

    $msbuildProperties = @()
    if ($OfficialRelease) {
        if (-not (Test-Path -LiteralPath $configPath)) {
            throw "PC公式ビルド設定がありません。次の場所へ作成してください。`n$configPath`nBuildConfiguration.example.jsonを参考にGoogleDesktopClientIdとGoogleDesktopClientSecretを設定してください。"
        }

        $buildConfig = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
        $desktopClientId = [string]$buildConfig.GoogleDesktopClientId
        $desktopClientSecret = [string]$buildConfig.GoogleDesktopClientSecret

        if (-not (Test-GoogleClientId $desktopClientId)) {
            throw 'BuildConfiguration.json の GoogleDesktopClientId が空、プレースホルダー、または不正な形式です。'
        }
        if (-not (Test-GoogleClientSecret $desktopClientSecret)) {
            throw 'BuildConfiguration.json の GoogleDesktopClientSecret が空、プレースホルダー、または不正な形式です。'
        }

        $msbuildProperties += '-p:MvStickyOfficialRelease=true'
        $msbuildProperties += "-p:MvStickyGoogleDesktopClientId=$desktopClientId"
        $msbuildProperties += "-p:MvStickyGoogleDesktopClientSecret=$desktopClientSecret"
        Write-Host 'Official PC Cloud release configuration: enabled' -ForegroundColor Green
    }
    else {
        Write-Host 'Official PC Cloud release configuration: not included' -ForegroundColor DarkGray
    }

    # The Windows publish target remains win-x64 for compatibility with existing releases.
    if ($Publish) {
        $arguments = @(
            'publish', $project,
            '-c', $Configuration,
            '-r', 'win-x64',
            '-p:Platform=x64',
            '-p:PlatformTarget=x64',
            '--self-contained', 'true',
            '-p:PublishSingleFile=true',
            '-p:IncludeNativeLibrariesForSelfExtract=true',
            '-p:EnableCompressionInSingleFile=true',
            '-p:PublishTrimmed=false',
            '-p:PublishReadyToRun=false'
        ) + $msbuildProperties
    }
    else {
        $arguments = @(
            'build', $project,
            '-c', $Configuration,
            '-p:Platform=x64',
            '-p:PlatformTarget=x64'
        ) + $msbuildProperties
    }

    Invoke-Checked -Command 'dotnet' -Arguments $arguments
}
finally {
    $elapsed = (Get-Date) - $startedAt
    Write-Host ("Total PC build time: {0:hh\:mm\:ss\.fff}" -f $elapsed) -ForegroundColor Cyan
    Write-Host ("Build Version: v{0}" -f $buildVersion) -ForegroundColor Green
}
