param(
    [switch]$CreateRelease,
    [switch]$ForceUpload,
    [switch]$PruneLegacyAssets,
    [switch]$Clean
)
$ErrorActionPreference='Stop'
$archive=Join-Path $PSScriptRoot 'artifacts\sample-pack\MvSticky-SamplePack-v1.0.0.mvstickypack'
if($Clean -and (Test-Path $archive)){Remove-Item $archive -Force}
& (Join-Path $PSScriptRoot 'SamplePack.ps1') -Pack -Clean:$Clean
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
if(!(Test-Path $archive)){throw "Sample pack archive was not created: $archive"}
if(!(Get-Command gh -ErrorAction SilentlyContinue)){throw 'gh command not found.'}
& gh auth status
if($LASTEXITCODE -ne 0){throw 'gh auth status failed.'}
$remote=$null
try{$remote=& gh api 'repos/cyfomix-ui/MvSticky/releases/tags/sample-pack-v1.0.0'|ConvertFrom-Json}catch{}
$asset=@($remote.assets|Where-Object{$_.name -eq 'MvSticky-SamplePack-v1.0.0.mvstickypack'})|Select-Object -First 1
$local=Get-Item $archive
if($asset){
    $remoteDate=[DateTime]::Parse([string]$asset.updated_at).ToUniversalTime()
    $localDate=$local.LastWriteTimeUtc
    if([int64]$asset.size -eq $local.Length -and $remoteDate -ge $localDate -and !$ForceUpload){
        Write-Host '[SamplePack] remote asset has same size and newer/equal timestamp; upload skipped.' -ForegroundColor Yellow
        exit 0
    }
}
& (Join-Path $PSScriptRoot 'SamplePack.ps1') -Upload -CreateRelease:$CreateRelease -ForceUpload:$ForceUpload -PruneLegacyAssets:$PruneLegacyAssets
exit $LASTEXITCODE
