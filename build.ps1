param(
    [ValidateSet('Debug','Release')]
    [string]$Configuration = 'Release',
    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'MvSticky.csproj'

# Remove stale SDK-generated files before every build.
# This also repairs folders where a new source ZIP was extracted over an older tree.
foreach ($dirName in @('obj', 'bin')) {
    $dir = Join-Path $PSScriptRoot $dirName
    if (Test-Path -LiteralPath $dir) {
        Write-Host "Removing stale $dirName directory: $dir" -ForegroundColor DarkGray
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
}

if ($Publish) {
    dotnet publish $project `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishTrimmed=false `
        -p:PublishReadyToRun=false
} else {
    dotnet build $project -c $Configuration
}
