<#
.SYNOPSIS
  Lilith bartender sidecar installer (Windows). Linux: install.sh. Details in README.md.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\bartender\install.ps1
  powershell -ExecutionPolicy Bypass -File tools\bartender\install.ps1 -Tier compact -Dedicated
  powershell -ExecutionPolicy Bypass -File tools\bartender\install.ps1 -Probe
.NOTES
  Downloads pinned binaries and models (manifest.tsv, sha256-checked) into %LOCALAPPDATA%\SmuckoDome\bartender.
  qwentts.cpp has no prebuilt releases: it is built from source at the pinned commit (needs git, CMake and the
  Visual Studio 2022 C++ build tools; Vulkan SDK for -Backend vulkan, CUDA toolkit for cuda), or pass -QwenttsDir
  with an existing build. Nothing is written outside the cache dir.
#>
param(
    [ValidateSet('auto', 'full', 'compact', 'prerender', 'off', 'all')] [string]$Tier = 'auto',
    [ValidateSet('auto', 'cpu', 'vulkan', 'cuda')] [string]$Backend = 'auto',
    [switch]$Dedicated,
    [switch]$Probe,
    [switch]$Uninstall,
    [string]$Cache = (Join-Path $env:LOCALAPPDATA 'SmuckoDome\bartender'),
    [string]$VoiceRef = (Join-Path $env:APPDATA 'SmuckoDome\bartender\voice_ref.wav'),
    [string]$Seed = $env:BARTENDER_SEED,
    [string]$QwenttsDir = '',
    [ValidateSet('base', 'small')] [string]$Stt = 'base'
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$Os = 'windows'
function Say($m) { Write-Host "[bartender] $m" }
function Die($m) { Write-Host "[bartender] ERROR: $m" -ForegroundColor Red; exit 1 }

if ($Uninstall) {
    if ((Split-Path -Leaf $Cache) -ne 'bartender') { Die "refusing to delete $Cache" }
    if (Test-Path $Cache) { Remove-Item -Recurse -Force $Cache }
    Say "removed $Cache"; exit 0
}

# ---------- manifest ----------
$Rows = @(); $Limits = @{}
foreach ($line in Get-Content (Join-Path $Here 'manifest.tsv')) {
    if ($line -eq '' -or $line.StartsWith('#')) { continue }
    $c = $line.Split("`t")
    if ($c[0] -eq 'limit') { $Limits[$c[1]] = [long]$c[2]; continue }
    $Rows += [pscustomobject]@{ Kind = $c[0]; Id = $c[1]; Os = $c[2]; Backend = $c[3]; Tiers = $c[4]; File = $c[5]; Sha = $c[6]; Bytes = [long]$c[7]; Url = $c[8] }
}
function Row($kind, $id, $os, $be) {
    $Rows | Where-Object { $_.Kind -eq $kind -and $_.Id -eq $id -and ($_.Os -eq $os -or $_.Os -eq 'any') -and ($_.Backend -eq $be -or $_.Backend -eq 'any') } | Select-Object -First 1
}
function ModelsFor($t) { $Rows | Where-Object { $_.Kind -eq 'model' -and ($_.Tiers.Split(',') -contains $t) } }

# ---------- probe ----------
$Cores = [Environment]::ProcessorCount
$RamMb = [long]((Get-CimInstance Win32_OperatingSystem).TotalVisibleMemorySize / 1024)
$GpuName = ''; $GpuFree = -1; $GpuVendor = ''
$smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if ($smi) {
    $best = & nvidia-smi --query-gpu=name,memory.free --format=csv,noheader,nounits 2>$null |
        ForEach-Object { $p = $_.Split(','); [pscustomobject]@{ Name = $p[0].Trim(); Free = [long]$p[1].Trim() } } |
        Sort-Object Free -Descending | Select-Object -First 1
    if ($best) { $GpuName = $best.Name; $GpuFree = $best.Free; $GpuVendor = 'nvidia' }
}
if (-not $GpuName) {
    $vc = Get-CimInstance Win32_VideoController | Where-Object { $_.Name -match 'Radeon RX|Radeon Pro|Arc|GeForce|Quadro|RTX' } | Select-Object -First 1
    if ($vc) { $GpuName = $vc.Name; $GpuVendor = 'other' }
}
if ($Backend -eq 'auto') { $Backend = if ($GpuVendor -eq 'nvidia') { 'cuda' } elseif ($GpuName) { 'vulkan' } else { 'cpu' } }
Say "probe: $Cores cores, $RamMb MiB RAM, GPU: $(if ($GpuName) { "$GpuName (free $GpuFree MiB)" } else { 'none' }); backend $Backend"
foreach ($d in 'dl', 'bin', 'models', 'voice', 'logs') { New-Item -ItemType Directory -Force -Path (Join-Path $Cache $d) | Out-Null }

# ---------- downloads ----------
function ShaOf($p) { (Get-FileHash -Algorithm SHA256 -Path $p).Hash.ToLowerInvariant() }
function Fetch($file, $sha, $url, $dest) {
    if ((Test-Path $dest) -and (ShaOf $dest) -eq $sha) { return }
    if ($Seed) {
        foreach ($d in $Seed.Split(';')) {
            if (-not (Test-Path $d)) { continue }
            foreach ($cand in Get-ChildItem -Path $d -Recurse -File -Filter $file -ErrorAction SilentlyContinue) {
                if ((ShaOf $cand.FullName) -eq $sha) { Copy-Item $cand.FullName $dest; Say "seeded $file from $($cand.FullName)"; return }
            }
        }
    }
    Say "downloading $file"
    $part = "$dest.part"
    & curl.exe -fsSL --retry 3 -C - -o $part $url
    if ($LASTEXITCODE -ne 0) { Die "download failed: $url" }
    $got = ShaOf $part
    if ($got -ne $sha) { Remove-Item $part; Die "sha256 mismatch for $file (got $got, want $sha)" }
    Move-Item -Force $part $dest
}
function InstallBin($id, $be) {
    $r = Row 'bin' $id $Os $be
    if (-not $r) { Die "no $id build for $Os/$be in the manifest" }
    $dir = Join-Path $Cache "bin\$id-$($r.Sha.Substring(0, 12))"
    if (-not (Test-Path (Join-Path $dir '.ok'))) {
        $zip = Join-Path $Cache "dl\$($r.File)"
        Fetch $r.File $r.Sha $r.Url $zip
        if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
        Expand-Archive -Path $zip -DestinationPath $dir
        New-Item -ItemType File -Path (Join-Path $dir '.ok') | Out-Null
        Remove-Item $zip
    }
    return $dir
}
function FindExe($dir, $name) {
    if (-not $dir -or -not (Test-Path $dir)) { return $null }
    (Get-ChildItem -Path $dir -Recurse -File -Filter $name | Select-Object -First 1).FullName
}

$llamaDir = InstallBin 'llama' $Backend
if ($Backend -eq 'cuda') {
    # the CUDA runtime DLLs go next to llama-server.exe
    $rt = InstallBin 'llama-cudart' 'cuda'
    $ls = FindExe $llamaDir 'llama-server.exe'
    Get-ChildItem -Path $rt -Recurse -Filter *.dll | Copy-Item -Destination (Split-Path $ls) -Force
}
$LlamaServer = FindExe $llamaDir 'llama-server.exe'
if (-not $LlamaServer) { Die "llama-server.exe not found in $llamaDir" }
if ($Backend -ne 'cpu') {
    $dev = & $LlamaServer --list-devices 2>&1 | ForEach-Object {
        if ("$_" -match '^\s*((CUDA|Vulkan|ROCm)\d+): (.+) \((\d+) MiB, (\d+) MiB free\)\s*$') {
            [pscustomobject]@{ Dev = $Matches[1]; Name = $Matches[3]; Free = [long]$Matches[5] }
        } } | Sort-Object Free -Descending | Select-Object -First 1
    if ($dev) { $GpuFree = $dev.Free; $GpuName = $dev.Name; Say "llama.cpp sees $($dev.Dev): $($dev.Name), $($dev.Free) MiB free" }
    else { Say "llama.cpp ($Backend) sees no GPU"; $GpuFree = -1 }
}

# ---------- tier (same limit rows and order as port/core/Bartender/TierPlanner.cs) ----------
$Head = if ($Dedicated) { $Limits['headroom_dedicated'] } else { $Limits['headroom_playing'] }
$Budget = if ($GpuFree -ge 0) { [Math]::Max(0, $GpuFree - $Head) } else { 0 }
if ($Tier -eq 'auto') {
    $llm = $Limits['vram_llm']
    if ($Budget -ge $llm + $Limits['vram_tts_full']) { $Tier = 'full' }
    elseif ($Budget -ge $llm + $Limits['vram_tts_compact'] -or ($Budget -ge $Limits['vram_llm_min'] -and $Cores -ge $Limits['cpu_tts_min_cores'])) { $Tier = 'compact' }
    elseif ($RamMb -ge $Limits['ram_min']) { $Tier = 'prerender' }
    else { $Tier = 'off' }
}
Say "VRAM budget $Budget MiB (headroom $Head MiB$(if ($Dedicated) { ', dedicated' })); tier: $Tier"
if ($Probe) { exit 0 }
$Tiers = switch ($Tier) { 'all' { 'full', 'compact', 'prerender' } 'full' { 'full', 'compact', 'prerender' } 'compact' { 'compact', 'prerender' } 'prerender' { , 'prerender' } default { @() } }
$info = [ordered]@{ version = 1; os = $Os; backend = $Backend; cache = $Cache; tiers = @($Tiers); bin = [ordered]@{}; models = [ordered]@{}; voices = [ordered]@{} }
if ($Tiers.Count -eq 0) { $info | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 (Join-Path $Cache 'install.json'); Say 'tier off: nothing to install'; exit 0 }
$Live = $Tiers -contains 'compact'

# ---------- binaries ----------
$Rhubarb = FindExe (InstallBin 'rhubarb' 'any') 'rhubarb.exe'
$WhisperServer = if ($Live) { FindExe (InstallBin 'whisper' 'any') 'whisper-server.exe' } else { '' }
if (-not $QwenttsDir) {
    $src = Row 'src' 'qwentts' 'any' 'any'
    $QwenttsDir = Join-Path $Cache "bin\qwentts-$($src.Sha.Substring(0, 12))-$Backend"
    if (-not (FindExe $QwenttsDir 'tts-server.exe')) {
        foreach ($t in 'git', 'cmake') { if (-not (Get-Command $t -ErrorAction SilentlyContinue)) { Die "building qwentts.cpp needs $t and the VS 2022 C++ build tools (or pass -QwenttsDir)" } }
        Say "building qwentts.cpp $($src.Sha.Substring(0, 12)) ($Backend); this takes a few minutes"
        if (Test-Path $QwenttsDir) { Remove-Item -Recurse -Force $QwenttsDir }
        & git clone -q $src.Url $QwenttsDir; & git -C $QwenttsDir -c advice.detachedHead=false checkout -q $src.Sha; & git -C $QwenttsDir submodule update -q --init --recursive
        $flags = @()
        if ($Backend -eq 'vulkan') { $flags += '-DGGML_VULKAN=ON' }
        if ($Backend -eq 'cuda') { $flags += '-DGGML_CUDA=ON' }
        $log = Join-Path $Cache 'logs\qwentts-build.log'
        & cmake -S $QwenttsDir -B (Join-Path $QwenttsDir 'build') @flags *> $log
        & cmake --build (Join-Path $QwenttsDir 'build') --config Release --target tts-server qwen-codec *>> $log
        if ($LASTEXITCODE -ne 0) { Die "qwentts.cpp build failed (log: $log). Try -Backend cpu" }
    }
}
$TtsServer = FindExe $QwenttsDir 'tts-server.exe'; $QwenCodec = FindExe $QwenttsDir 'qwen-codec.exe'
if (-not $TtsServer -or -not $QwenCodec) { Die "no tts-server.exe / qwen-codec.exe under $QwenttsDir" }

# ---------- models ----------
$Model = [ordered]@{}
foreach ($t in $Tiers) {
    foreach ($m in ModelsFor $t) {
        if ($Model.Contains($m.Id)) { continue }
        $dest = Join-Path $Cache "models\$($m.File)"; Fetch $m.File $m.Sha $m.Url $dest; $Model[$m.Id] = $dest
    }
}
if ($Live -and $Stt -eq 'small') {
    $m = Row 'model' 'stt-small' 'any' 'any'; $dest = Join-Path $Cache "models\$($m.File)"; Fetch $m.File $m.Sha $m.Url $dest; $Model['stt-base'] = $dest
}

# ---------- voice clone: speaker embedding from the reference, NO ref_text ----------
if (Test-Path $VoiceRef) {
    $refSha = ShaOf $VoiceRef
    foreach ($id in @($Model.Keys)) {
        if (-not $id.StartsWith('tts-')) { continue }
        $vd = Join-Path $Cache "voice\$id"
        $shaFile = Join-Path $vd 'ref.sha256'
        if (-not (Test-Path (Join-Path $vd 'ref.spk')) -or -not (Test-Path $shaFile) -or (Get-Content $shaFile) -ne $refSha) {
            Say "building the clone voice for $id"
            New-Item -ItemType Directory -Force -Path $vd | Out-Null
            Copy-Item $VoiceRef (Join-Path $vd 'ref.wav') -Force
            & $QwenCodec --model $Model['codec'] --talker $Model[$id] --device CPU -i (Join-Path $vd 'ref.wav') *> (Join-Path $Cache "logs\voice-$id.log")
            if ($LASTEXITCODE -ne 0) { Die "voice build failed (log: $Cache\logs\voice-$id.log)" }
            Set-Content -Path $shaFile -Value $refSha
        }
        $info.voices[$id] = [ordered]@{ spk = (Join-Path $vd 'ref.spk'); rvq = (Join-Path $vd 'ref.rvq') }
    }
} else { Say "no voice reference at ${VoiceRef}: she will use the TTS model's default voice (see README 'Voice')" }

# ---------- install.json (read by port/core/Bartender InstallInfo) ----------
$info.bin = [ordered]@{ llama_server = $LlamaServer; whisper_server = $WhisperServer; tts_server = $TtsServer; qwen_codec = $QwenCodec; rhubarb = $Rhubarb }
$info.models = $Model
$info | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 (Join-Path $Cache 'install.json')
Say "installed tiers: $($Tiers -join ' ') -> $Cache\install.json"
Say 'the game server starts and stops the sidecar itself (--bartender=auto|full|compact|prerender|off)'
