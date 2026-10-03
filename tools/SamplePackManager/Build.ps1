$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'SamplePackManager.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
