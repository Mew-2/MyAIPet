param(
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms | Out-Null

$root = Split-Path -Parent $PSScriptRoot
$backendScript = '/home/zzdw/ai-gallery/scripts/start_server.sh'

function Show-ErrorDialog([string]$message) {
    [System.Windows.Forms.MessageBox]::Show(
        $message,
        '希格雯',
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Warning
    ) | Out-Null
}

function Read-ConfigValue([string]$key, [string]$fallback) {
    $candidates = @(
        (Join-Path $root 'dist\config.txt'),
        (Join-Path $root 'MyAIPet\config.txt')
    )
    foreach ($path in $candidates) {
        if (-not (Test-Path -LiteralPath $path)) { continue }
        foreach ($rawLine in Get-Content -LiteralPath $path -Encoding UTF8) {
            $line = $rawLine.Trim()
            if ($line.Length -eq 0 -or $line.StartsWith('#')) { continue }
            $separator = $line.IndexOf('=')
            if ($separator -le 0) { continue }
            if ($line.Substring(0, $separator).Trim() -ieq $key) {
                $value = $line.Substring($separator + 1).Trim()
                if ($value.Length -gt 0) { return $value }
            }
        }
    }
    return $fallback
}

function Find-FrontendExe {
    $candidates = @(
        (Join-Path $root 'dist\MyAIPet.exe'),
        (Join-Path $root 'MyAIPet\bin\Release\net10.0-windows\MyAIPet.exe'),
        (Join-Path $root 'MyAIPet\bin\Debug\net10.0-windows\MyAIPet.exe')
    )
    foreach ($path in $candidates) {
        if (Test-Path -LiteralPath $path) { return $path }
    }
    return $null
}

function Get-BackendHealth([string]$healthUrl) {
    try {
        return Invoke-RestMethod -Uri $healthUrl -TimeoutSec 5
    } catch {
        return $null
    }
}

$exe = Find-FrontendExe
if (-not $exe) {
    Show-ErrorDialog "找不到 MyAIPet.exe，请先执行 dotnet publish -c Release 发布前端。`n预期路径：$root\dist\MyAIPet.exe"
    exit 1
}

if (Get-Process -Name 'MyAIPet' -ErrorAction SilentlyContinue) {
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe)
    exit 0
}

# Windows 上 localhost 会先尝试 IPv6 ::1，连接失败后才回退 IPv4，导致约 2 秒延迟
$backendUrl = (Read-ConfigValue 'BACKEND_URL' 'http://127.0.0.1:8000').TrimEnd('/')
$backendUrl = $backendUrl -replace '^(https?://)localhost\b', '${1}127.0.0.1'
$healthUrl = "$backendUrl/health"
$health = Get-BackendHealth $healthUrl

if (-not $health) {
    try {
        Start-Process -FilePath 'wsl.exe' `
            -ArgumentList @('-d', 'Ubuntu', '--', $backendScript) `
            -WindowStyle Hidden
    } catch {
        Show-ErrorDialog "无法启动 WSL 后端：$($_.Exception.Message)"
        exit 1
    }

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        $health = Get-BackendHealth $healthUrl
        if ($health) { break }
    }
}

if (-not $health) {
    Show-ErrorDialog "后端在 $TimeoutSeconds 秒内没有就绪。`n请检查 WSL 是否可用，或查看 /home/zzdw/ai-gallery/logs/server.log。"
    exit 1
}

if ($health.status -ne 'ok') {
    Show-ErrorDialog "后端已启动但状态异常：$($health.status)`n$($health.checks | ConvertTo-Json -Compress)"
    exit 1
}

Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe)
exit 0
