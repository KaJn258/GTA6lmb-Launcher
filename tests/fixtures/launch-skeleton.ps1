# Minimal launch script used by tests to verify Core.Runner integration points.
# It mirrors only the anchors and process/log blocks the launcher patches; it is never executed.
param([switch]$NoAutoPreset,[switch]$SeriesS)
$ErrorActionPreference = 'Stop'
$bin = $PSScriptRoot
$here = Split-Path -Parent $bin
$gameIniPath = Get-GameSettingsPath $dataRoot
$dataRoot = $here
$logs = Join-Path $here 'logs'
$log = Join-Path $logs 'play.log'
$exe = Join-Path $bin 'larp.exe'
$pickedCpu = @{ Exe = 'larp.exe' }
$exe = $pickedCpu.Exe
$environmentOverrides = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$opt = @{}
$args_ = @()
if ($false) {
} elseif (Test-Path -LiteralPath $log) {
    $one = Join-Path $logs 'play-1.log'
    Move-Item -LiteralPath $log $one -Force
}
# logs\system.log:
Set-EnvIni (Join-Path $here 'env.ini') $environmentOverrides
$env:LARP_DATA_DIR = Join-Path $dataRoot 'data'
$primaryGpuName = ''
Set-FrameGenerationEnvironment $opt $gameIniPath $bin $primaryGpuName
$p = Start-Process -FilePath $exe -ArgumentList $args_ -NoNewWindow -PassThru `
    -RedirectStandardOutput $log -RedirectStandardError "$log.err"
$null = $p.Handle
$p.WaitForExit()
Get-Content -LiteralPath "$log.err" | Add-Content -LiteralPath $log
Remove-Item -LiteralPath "$log.err"
