# Assembles the Windows player from the files Unity has already produced.
#
# Why: on a PC with Windows Smart App Control, Unity's last build step (AddBootConfigGUID, run through the unsigned
# WinPlayerBuildProgram/Bee.VisualStudioSolution.dll) is blocked, so BuildWindowsBatch ends with "Failed" even though the
# scripts compiled and the player data / stripped assemblies were generated. Nothing blocked is run here: this script only
# copies those generated files over an existing player folder (the allowed, unmodified WeeK VI.exe + UnityPlayer.dll stay)
# and writes the build-guid line the blocked step would have added.
#
# Usage (after a BuildWindowsBatch run):   powershell -ExecutionPolicy Bypass -File Tools\AssembleWindows.ps1
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$work    = Split-Path -Parent $project
$player  = Join-Path $work 'Build\Windows\WeeK VI'
$data    = Join-Path $player 'WeeK VI_Data'
$stripped = Join-Path $project 'Library\Bee\artifacts\WinPlayerBuildProgram\ManagedStripped'
$cache    = Join-Path $project 'Library\PlayerDataCache\Win642\Data'
$radio    = Join-Path $project 'ExternalAssets\Radio'

if (-not (Test-Path (Join-Path $player 'WeeK VI.exe'))) { throw "Existing player folder not found: $player (build once on a PC without the block, or keep the previous build)." }
if (-not (Test-Path $stripped)) { throw "No stripped assemblies: $stripped" }
if (-not (Test-Path $cache))    { throw "No player data cache: $cache" }

Copy-Item -Path (Join-Path $stripped '*') -Destination (Join-Path $data 'Managed') -Recurse -Force
# When a StreamingAssets change makes Unity rebuild the whole player graph, the blocked step runs before stripping and
# ManagedStripped stays stale: fall back to the freshly compiled (unstripped) player script assemblies.
$playerScripts = Join-Path $project 'Library\Bee\PlayerScriptAssemblies'
$strippedCs = Join-Path $stripped 'Assembly-CSharp.dll'
$freshCs = Join-Path $playerScripts 'Assembly-CSharp.dll'
if ((Test-Path $freshCs) -and ((-not (Test-Path $strippedCs)) -or ((Get-Item $freshCs).LastWriteTime -gt (Get-Item $strippedCs).LastWriteTime))) {
    Copy-Item -Path (Join-Path $playerScripts '*.dll') -Destination (Join-Path $data 'Managed') -Force
    Write-Host "Used fresh PlayerScriptAssemblies (stripped set was stale)."
}
Get-ChildItem $cache -File | Where-Object { $_.Name -ne 'boot.config' } | Copy-Item -Destination $data -Force
if (Test-Path (Join-Path $cache 'Resources')) { Copy-Item -Path (Join-Path $cache 'Resources\*') -Destination (Join-Path $data 'Resources') -Recurse -Force }

$guid = [guid]::NewGuid().ToString('N')
$boot = Get-Content (Join-Path $cache 'boot.config') | Where-Object { $_ -notmatch '^build-guid=' }
Set-Content -Path (Join-Path $data 'boot.config') -Value ($boot + "build-guid=$guid") -Encoding ASCII

# 4.12: radio/TV are an in-game download (MediaPack), so they are not shipped. Mirror the intro videos instead
# (the blocked final step would normally copy StreamingAssets).
$oldRadio = Join-Path $data 'StreamingAssets\Radio'
if (Test-Path $oldRadio) { Remove-Item -Recurse -Force $oldRadio }
$vidSrc = Join-Path $project 'Assets\StreamingAssets\Videos'
$vidDst = Join-Path $data 'StreamingAssets\Videos'
if (Test-Path $vidSrc) {
    if (Test-Path $vidDst) { Remove-Item -Recurse -Force $vidDst }
    New-Item -ItemType Directory -Force -Path $vidDst | Out-Null
    Copy-Item -Path (Join-Path $vidSrc '*.mp4') -Destination $vidDst -Force
    # Taha's own loading video lives outside Assets: a change inside StreamingAssets makes Unity rebuild the player graph (blocked here)
    $own = Join-Path $project 'ExternalAssets\Videos'
    if (Test-Path $own) { Copy-Item -Path (Join-Path $own '*.mp4') -Destination $vidDst -Force }
}

# Unity Gaming Services settings (Vivox server, environment...) are written at build time next to the project and normally
# copied into StreamingAssets by the blocked final step: copy them here so online chat / voice / sessions work.
$ugs = Join-Path $project 'Library\com.unity.services.core\UnityServicesProjectConfiguration.json'
if (Test-Path $ugs) {
    $sa = Join-Path $data 'StreamingAssets'
    New-Item -ItemType Directory -Force -Path $sa | Out-Null
    Copy-Item -Path $ugs -Destination $sa -Force
}
Write-Output "Windows player assembled: $player"

# 5.0: NVIDIA DLSS. Both files must sit next to the exe and NOWHERE else (a second copy in Plugins breaks the device).
$nv = 'C:\Program Files\Unity\Hub\Editor\6000.5.3f1\Editor\Data\PlaybackEngines\windowsstandalonesupport\Variations\win64_player_nondevelopment_mono'
foreach ($f in 'NVUnityPlugin.dll', 'nvngx_dlss.dll') {
    Copy-Item -Path (Join-Path $nv $f) -Destination (Split-Path $data -Parent) -Force
    $dup = Join-Path $data "Plugins\x86_64\$f"
    if (Test-Path $dup) { Remove-Item -Force $dup }
}
