param(
    [string]$Source = (Join-Path $PSScriptRoot '_SampleSource\sample-source.json'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts\sample-pack'),
    [string]$Owner = 'cyfomix-ui',
    [string]$Repository = 'MvSticky',
    [string]$ReleaseTag = 'sample-pack-v1.0.0',
    [string]$ArchiveFileName = 'MvSticky-SamplePack-v1.0.0.mvstickypack',
    [switch]$Pack,
    [switch]$Upload,
    [switch]$CreateRelease,
    [switch]$ForceUpload,
    [switch]$PruneLegacyAssets,
    [switch]$AllowMissing,
    [switch]$Clean,
    [switch]$HostingCopy
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$ExpectedOwner='cyfomix-ui';$ExpectedRepository='MvSticky';$ExpectedTag='sample-pack-v1.0.0';$ExpectedArchive='MvSticky-SamplePack-v1.0.0.mvstickypack'
function Step([string]$m){Write-Host "[SamplePack] $m" -ForegroundColor Cyan}
function Fail([string]$m){throw $m}
function Resolve-Source([string]$p){if([IO.Path]::IsPathRooted($p)){$p}else{Join-Path $PSScriptRoot $p}}
function Safe-Name([string]$n){if([string]::IsNullOrWhiteSpace($n)){Fail 'fileName is required.'};if($n -match '[\\/:*?"<>|\x00-\x1f]'){Fail "unsafe fileName: $n"};$n}
function Write-Json([object]$Value,[string]$Path){$json=$Value|ConvertTo-Json -Depth 40;[IO.File]::WriteAllText($Path,$json,[Text.UTF8Encoding]::new($false))}
function Assert-FirebaseClean([string]$Root){if(!(Test-Path $Root)){return};$bad=Get-ChildItem $Root -Recurse -File|Where-Object{$_.Extension -match '^\.(mp3|mp4|m4a|wav|flac|webm|zip|mvstickypack)$'};if($bad){Fail("Firebase Hosting target contains sample payload:`n"+(($bad.FullName)-join "`n"))}}
function Read-ArchiveManifest([string]$Path){
  Add-Type -AssemblyName System.IO.Compression
  $fs=[IO.File]::OpenRead($Path);try{$zip=[IO.Compression.ZipArchive]::new($fs,[IO.Compression.ZipArchiveMode]::Read,$false);try{$manifestEntries=@($zip.Entries|Where-Object{$_.FullName -ceq 'sample-pack.json'});if($manifestEntries.Count-ne 1){Fail 'archive must contain one root sample-pack.json'};$sr=[IO.StreamReader]::new($manifestEntries[0].Open(),[Text.Encoding]::UTF8);try{$manifest=$sr.ReadToEnd()|ConvertFrom-Json}finally{$sr.Dispose()};if($manifest.schemaVersion-ne 3-or $manifest.packageType-ne 'mvsticky-sample-pack'){Fail 'archive manifest is invalid'};foreach($note in @($manifest.notes)){foreach($media in @($note.media)){if(-not($zip.GetEntry([string]$media.archivePath))){Fail "archive entry missing: $($media.archivePath)"}}};return $manifest}finally{$zip.Dispose()}}finally{$fs.Dispose()}
}
if($HostingCopy){Fail '-HostingCopy is retired. Sample payload must stay on GitHub Releases.'}
if($Owner-ne$ExpectedOwner-or$Repository-ne$ExpectedRepository-or$ReleaseTag-ne$ExpectedTag-or$ArchiveFileName-ne$ExpectedArchive){Fail 'Owner/Repository/ReleaseTag/ArchiveFileName are fixed for safety.'}
$existingPublic = $null
if (Test-Path -LiteralPath $Source) {
  $sourceJson=Get-Content -LiteralPath $Source -Raw -Encoding UTF8|ConvertFrom-Json
}
else {
  # Hosting only needs the already published download metadata. Private production
  # sources are required for pack/upload operations, not for a normal PWA deployment.
  if ($Pack -or $Upload) { Fail "sample source json not found: $Source" }
  $publicManifestPath=Join-Path $PSScriptRoot 'mobile-pwa\public\samples\mvsticky-demo-music-pack-001\sample-pack.json'
  if (!(Test-Path -LiteralPath $publicManifestPath -PathType Leaf)) { Fail "sample source and public download manifest are both missing: $Source" }
  $existingPublic=Get-Content -LiteralPath $publicManifestPath -Raw -Encoding UTF8|ConvertFrom-Json
  $expectedUrl="https://github.com/$Owner/$Repository/releases/download/$ReleaseTag/$ArchiveFileName"
  if ($existingPublic.schemaVersion -ne 3 -or $existingPublic.packageType -ne 'mvsticky-sample-pack-download' -or
      $existingPublic.releaseTag -ne $ReleaseTag -or $existingPublic.archive.fileName -ne $ArchiveFileName -or
      $existingPublic.archive.browserDownloadUrl -cne $expectedUrl -or
      [string]$existingPublic.version -notmatch '^\d+\.\d+\.\d+$' -or
      [string]$existingPublic.archive.sha256 -notmatch '^[0-9a-f]{64}$' -or [int64]$existingPublic.archive.sizeBytes -lt 0) {
    Fail 'existing public sample download manifest is invalid'
  }
  $sourceJson=$existingPublic
  Step 'Using existing public download metadata; private sample sources are not required for Hosting.'
}
if($sourceJson.samplePackId-ne'mvsticky-demo-music-pack-001'){Fail 'unexpected samplePackId'}
$publicDir=Join-Path $PSScriptRoot 'mobile-pwa\public\samples\mvsticky-demo-music-pack-001';$distDir=Join-Path $PSScriptRoot 'mobile-pwa\dist\samples\mvsticky-demo-music-pack-001'
if($Clean){foreach($d in @($publicDir,$distDir)){
  $resolvedTarget=[IO.Path]::GetFullPath($d)
  $allowedRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'mobile-pwa'))+[IO.Path]::DirectorySeparatorChar
  if (!$resolvedTarget.StartsWith($allowedRoot,[StringComparison]::OrdinalIgnoreCase)) { Fail 'sample cleanup target is outside the PWA directory' }
  if(Test-Path -LiteralPath $resolvedTarget){Remove-Item -LiteralPath $resolvedTarget -Recurse -Force}
}}
New-Item -ItemType Directory -Force $publicDir,$OutputDirectory|Out-Null
$archivePath=Join-Path $OutputDirectory $ArchiveFileName
if($Pack){
  $work=Join-Path ([IO.Path]::GetTempPath()) ("MvStickySamplePack_"+[guid]::NewGuid().ToString('N'));$stage=Join-Path $work 'stage';$tempArchive=Join-Path $work ($ArchiveFileName+'.tmp');New-Item -ItemType Directory -Force (Join-Path $stage 'media')|Out-Null
  try{$notes=@();foreach($note in @($sourceJson.notes)){$mediaOut=@();foreach($media in @($note.media)){$name=Safe-Name([string]$media.fileName);$src=Resolve-Source([string]$media.sourcePath);if(!(Test-Path $src)){if($AllowMissing){Write-Warning "missing: $src";continue}else{Fail "source media not found: $src"}};$item=Get-Item $src;if($item.Length-le 0){Fail "empty media: $src"};$dest=Join-Path (Join-Path $stage 'media') $name;Copy-Item $item.FullName $dest -Force;$hash=(Get-FileHash $dest -Algorithm SHA256).Hash.ToLowerInvariant();$mediaOut+=[ordered]@{title=[string]$media.title;type=[string]$media.type;fileName=$name;archivePath="media/$name";mimeType=[string]$media.mimeType;sizeBytes=[int64]$item.Length;sha256=$hash}};$notes+=[ordered]@{sampleItemId=[string]$note.sampleItemId;title=[string]$note.title;text=[string]$note.text;color=if($note.color){[string]$note.color}else{'#d8f5e8'};media=$mediaOut}}
    $manifest=[ordered]@{schemaVersion=3;packageType='mvsticky-sample-pack';samplePackId=[string]$sourceJson.samplePackId;version=[string]$sourceJson.version;releaseTag=$ReleaseTag;title=[string]$sourceJson.title;description=[string]$sourceJson.description;archiveFileName=$ArchiveFileName;notes=$notes};Write-Json $manifest (Join-Path $stage 'sample-pack.json')
    Add-Type -AssemblyName System.IO.Compression;$fs=[IO.File]::Open($tempArchive,[IO.FileMode]::CreateNew);try{$zip=[IO.Compression.ZipArchive]::new($fs,[IO.Compression.ZipArchiveMode]::Create,$false);try{$m=$zip.CreateEntry('sample-pack.json',[IO.Compression.CompressionLevel]::Optimal);$input=[IO.File]::OpenRead((Join-Path $stage 'sample-pack.json'));$out=$m.Open();try{$input.CopyTo($out)}finally{$out.Dispose();$input.Dispose()};foreach($f in Get-ChildItem (Join-Path $stage 'media') -File){$entry=$zip.CreateEntry("media/$($f.Name)",[IO.Compression.CompressionLevel]::NoCompression);$input=[IO.File]::OpenRead($f.FullName);$out=$entry.Open();try{$input.CopyTo($out)}finally{$out.Dispose();$input.Dispose()}}}finally{$zip.Dispose()}}finally{$fs.Dispose()}
    [void](Read-ArchiveManifest $tempArchive);Move-Item $tempArchive $archivePath -Force;Step "archive: $archivePath";Step("size: {0:N0} bytes"-f(Get-Item $archivePath).Length);Step("sha256: "+(Get-FileHash $archivePath -Algorithm SHA256).Hash.ToLowerInvariant())
  }finally{if(Test-Path $work){Remove-Item $work -Recurse -Force}}
}
$size=0;$sha=('0'*64)
if ($existingPublic) { $size=[int64]$existingPublic.archive.sizeBytes; $sha=[string]$existingPublic.archive.sha256 }
if(Test-Path $archivePath){[void](Read-ArchiveManifest $archivePath);$size=(Get-Item $archivePath).Length;$sha=(Get-FileHash $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()}
$url="https://github.com/$Owner/$Repository/releases/download/$ReleaseTag/$ArchiveFileName"
$public=[ordered]@{schemaVersion=3;packageType='mvsticky-sample-pack-download';samplePackId=[string]$sourceJson.samplePackId;version=[string]$sourceJson.version;releaseTag=$ReleaseTag;title=[string]$sourceJson.title;description=[string]$sourceJson.description;notes=@();archive=[ordered]@{fileName=$ArchiveFileName;sizeBytes=[int64]$size;sha256=$sha;browserDownloadUrl=$url}}
Write-Json $public (Join-Path $publicDir 'sample-pack.json');Assert-FirebaseClean (Join-Path $PSScriptRoot 'mobile-pwa\public');Assert-FirebaseClean (Join-Path $PSScriptRoot 'mobile-pwa\dist');Step 'No sample media or archive was copied to Firebase Hosting.'
if($Upload){if(!(Test-Path $archivePath)){Fail 'archive not found. Run -Pack first.'};if(!(Get-Command gh -ErrorAction SilentlyContinue)){Fail 'gh command not found.'};& gh auth status;if($LASTEXITCODE-ne 0){Fail 'gh auth status failed.'};& gh release view $ReleaseTag --repo "$Owner/$Repository" *> $null;$exists=$LASTEXITCODE-eq 0;if(!$exists){if(!$CreateRelease){Fail 'Release does not exist. Add -CreateRelease explicitly.'};& gh release create $ReleaseTag --repo "$Owner/$Repository" --title "MvSticky Sample Pack v$($sourceJson.version)" --notes 'MvSticky sample media package.';if($LASTEXITCODE-ne 0){Fail 'release create failed.'}};$args=@('release','upload',$ReleaseTag,$archivePath,'--repo',"$Owner/$Repository");if($ForceUpload){$args+='--clobber'};& gh @args;if($LASTEXITCODE-ne 0){Fail 'release upload failed.'};$remote=& gh api "repos/$Owner/$Repository/releases/tags/$ReleaseTag"|ConvertFrom-Json;$asset=@($remote.assets|Where-Object{$_.name-eq$ArchiveFileName})|Select-Object -First 1;if(!$asset){Fail 'uploaded asset not found.'};if([int64]$asset.size-ne(Get-Item $archivePath).Length){Fail 'remote asset size mismatch.'};Step("browser_download_url: "+$asset.browser_download_url);if($PruneLegacyAssets){Step 'PruneLegacyAssets was requested, but automatic legacy deletion is intentionally not implemented; remove assets explicitly in GitHub UI.'}}
