# NightOwl visual pass: build -> windowed bot playthrough with captures -> before/after gallery.
# usage: powershell -File Tools/visual_pass.ps1 -Tag r2 [-NoBuild] [-City] [-NoGod] [-Seconds 125] [-Before <capture dir>] [-Flags -autotest-vm,...] [-Width 1920 -Height 1080]
# -City regenerates the city scene from the builder scripts before building (needed after Assets/Editor map changes).
# -Config rebuilds the config asset first (models, materials, controllers: needed after NightOwlGameSetup changes).
# -NoGod lets the bot fight without invulnerability.
# Unity Editor must be closed (batchmode build). Output: TestResults/visual/<Tag>/{shots,gallery}
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [switch]$NoBuild,
    [switch]$City,
    [switch]$Config,
    [switch]$NoGod,
    [int]$Seconds = 125,
    [string]$Before = "",
    [string[]]$Flags = @(),
    [int]$Width = 1920,     # window size: the A0 poster key art is shot at 764 x 1080
    [int]$Height = 1080
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.4.3f1\Editor\Unity.exe'
$out = Join-Path $root "TestResults\visual\$Tag"
$shots = Join-Path $out 'shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
if (-not $Before) { $Before = Join-Path $root 'TestResults\20261025_proposal_audit\visible' }

if (-not $NoBuild) {
    $log = Join-Path $out 'build.log'
    $method = if ($City) { 'NightOwlGameSetup.CityAndBuild' } elseif ($Config) { 'NightOwlGameSetup.ConfigAndBuild' } else { 'NightOwlGameSetup.BuildWindows' }
    $p = Start-Process -FilePath $unity -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$root`"", '-executeMethod', $method, '-nightowl-out', 'NightOwl_Pixel', '-logFile', "`"$log`"") -PassThru
    $null = $p.Handle   # keep the handle so ExitCode survives the exit
    # below normal: the build yields the CPU to the user's other programs (its compiler children inherit the class)
    $p.PriorityClass = 'BelowNormal'
    $p.WaitForExit()
    $summary = Select-String -Path $log -Pattern '\[NightOwl\] Build|error CS|Shader error|No valid Unity Editor license' | ForEach-Object { $_.Line }
    $summary | ForEach-Object { Write-Output "build: $_" }
    if ($p.ExitCode -ne 0) { Write-Output "BUILD FAILED exit=$($p.ExitCode)"; exit 1 }
}

$exe = Join-Path $root 'Builds\NightOwl_Pixel\NightOwl.exe'
$runArgs = @('-autotest', '-autotest-out', "`"$shots`"", '-autotest-time', "$Seconds",
    '-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', '0', '-logFile', "`"$(Join-Path $out 'player.log')`"") + $Flags
if (-not $NoGod) { $runArgs += '-autotest-god' }
$p = Start-Process -FilePath $exe -ArgumentList $runArgs -PassThru -Wait
Select-String -Path (Join-Path $shots 'autotest.log') -Pattern 'VERDICT' | ForEach-Object { Write-Output "run: $($_.Line)" }

python (Join-Path $PSScriptRoot 'visual_gallery.py') $shots (Join-Path $out 'gallery') --before $Before --label $Tag
