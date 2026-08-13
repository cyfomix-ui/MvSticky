[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Publish,
    [switch]$OfficialRelease,
    [Alias('DeployPwa')]
    [switch]$DeployHosting,
    [switch]$KeepPwaEnv,
    [switch]$SkipTests,
    [switch]$PCOnly,
    [switch]$PWAOnly,
    [switch]$Yes
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($PCOnly -and $PWAOnly) { throw '-PCOnlyと-PWAOnlyは同時に指定できません。' }
if ($DeployHosting -and -not $OfficialRelease) { throw '-DeployPwaには-OfficialReleaseが必要です。' }
if ($DeployHosting -and $PCOnly) { throw '-DeployPwaは-PCOnlyと併用できません。' }
if ($PWAOnly -and $Publish) { Write-Warning '-PWAOnlyでは-Publishは使用されません。' }

$buildPc = Join-Path $PSScriptRoot 'BuildPC.ps1'
$buildPwa = Join-Path $PSScriptRoot 'BuildPWA.ps1'
$deployPwaScript = Join-Path $PSScriptRoot 'mobile-pwa\Deploy-PWA.ps1'

# Legacy behavior:
# - normal invocation: PC only
# - OfficialRelease: official PC + official PWA
# Explicit PCOnly/PWAOnly override the legacy selection.
$runPc = -not $PWAOnly
$runPwa = $PWAOnly -or ($OfficialRelease -and -not $PCOnly)

if ($runPc) {
    # Hashtable splatting is required for PowerShell script parameters.
    # Array splatting passes strings positionally, so '-OfficialRelease' was
    # incorrectly treated as a positional value by BuildPC.ps1/BuildPWA.ps1.
    $pcParameters = @{
        Configuration = $Configuration
    }
    if ($Publish) { $pcParameters.Publish = $true }
    if ($OfficialRelease) { $pcParameters.OfficialRelease = $true }

    & $buildPc @pcParameters
    if ($LASTEXITCODE -ne 0) { throw "BuildPC.ps1 exited with code $LASTEXITCODE" }
}

if ($runPwa) {
    $pwaParameters = @{}
    if ($OfficialRelease) { $pwaParameters.OfficialRelease = $true }
    if ($KeepPwaEnv) { $pwaParameters.KeepPwaEnv = $true }
    if ($SkipTests) { $pwaParameters.SkipTests = $true }

    & $buildPwa @pwaParameters
    if ($LASTEXITCODE -ne 0) { throw "BuildPWA.ps1 exited with code $LASTEXITCODE" }
}

if ($DeployHosting) {
    # Run the deploy script in a child PowerShell process with Process-scoped
    # ExecutionPolicy Bypass. This keeps the user's machine policy unchanged while
    # allowing the repository's unsigned Deploy-PWA.ps1 to run after an explicit
    # -DeployPwa request. Reuse the current PowerShell edition to avoid 5.1/7 syntax
    # differences inside Deploy-PWA.ps1.
    $powerShellHost = if ($PSVersionTable.PSEdition -eq 'Core') {
        Join-Path $PSHOME 'pwsh.exe'
    }
    else {
        Join-Path $PSHOME 'powershell.exe'
    }
    if (-not (Test-Path -LiteralPath $powerShellHost -PathType Leaf)) {
        throw "Deploy用PowerShellホストが見つかりません: $powerShellHost"
    }

    $deployArguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $deployPwaScript)
    if ($Yes) { $deployArguments += '-Yes' }

    Write-Host "Deploy-PWA.ps1: ExecutionPolicy Bypass (process only)" -ForegroundColor DarkGray
    & $powerShellHost @deployArguments
    $deployExitCode = $LASTEXITCODE
    if ($deployExitCode -ne 0) { throw "Deploy-PWA.ps1 exited with code $deployExitCode" }
}
