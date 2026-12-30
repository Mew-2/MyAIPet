param(
    [switch]$KeepBackend
)

$ErrorActionPreference = 'SilentlyContinue'

Get-Process -Name 'MyAIPet' | Stop-Process -Force

if (-not $KeepBackend) {
    & wsl.exe -d Ubuntu -- /home/zzdw/ai-gallery/scripts/stop_server.sh | Out-Null
}
