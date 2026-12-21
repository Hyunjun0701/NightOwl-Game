# Zip a player build and publish it as a GitHub Release on Hyunjun0701/NightOwl-Unity6
# (screenshot contact sheets and motion clips from a visual pass are attached so the build can be judged before downloading).
# usage: powershell -File Tools/publish_build.ps1 -Tag v1.9.0-r2 -NotesFile notes.md [-Folder NightOwl_Pixel] [-Gallery TestResults/visual/r2/gallery] [-Prerelease]
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [Parameter(Mandatory = $true)][string]$NotesFile,
    [string]$Folder = 'NightOwl_Pixel',
    [string]$Gallery = '',
    [switch]$Prerelease
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$gh = 'C:\Program Files\GitHub CLI\gh.exe'
$repo = 'Hyunjun0701/NightOwl-Unity6'
$build = Join-Path $root "Builds\$Folder"
if (-not (Test-Path (Join-Path $build 'NightOwl.exe'))) { throw "no build at $build" }
$stage = Join-Path $root "Builds\_release\$Tag"
if (Test-Path $stage) { throw "release staging folder already exists: $stage" }
New-Item -ItemType Directory -Path $stage | Out-Null

# the zip opens to a single NightOwl\ folder; Burst debug symbols are not needed to play
$tmp = Join-Path $stage 'NightOwl'
robocopy $build $tmp /E /XD '*DoNotShip*' /NFL /NDL /NJH /NJS /NP | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $stage "NightOwl_$Tag.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($tmp, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Remove-Item -LiteralPath $tmp -Recurse -Force
Write-Output ("zip: {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))

$assets = @($zip)
if ($Gallery) { $assets += Get-ChildItem (Join-Path $root $Gallery) -Include 'contact_*.jpg', 'compare_*.jpg', 'clip_*.gif' -Recurse | ForEach-Object { $_.FullName } }

$env:GH_TOKEN = (& $gh auth token --user Hyunjun0701)
$ghArgs = @('release', 'create', $Tag) + $assets + @('--repo', $repo, '--title', "NightOwl $Tag", '--target', 'main', '--notes-file', $NotesFile)
if ($Prerelease) { $ghArgs += '--prerelease' }
& $gh @ghArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$rel = & $gh release view $Tag --repo $repo --json url,assets | ConvertFrom-Json
Write-Output $rel.url
$rel.assets | ForEach-Object { Write-Output ("  {0} ({1:N1} MB, {2})" -f $_.name, ($_.size / 1MB), $_.state) }
