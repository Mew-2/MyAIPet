$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$desktop = [Environment]::GetFolderPath('Desktop')
$shortcutPath = Join-Path $desktop '希格雯.lnk'
$vbsPath = Join-Path $PSScriptRoot 'start-pet.vbs'
$iconPath = Join-Path $root 'MyAIPet\Resources\Icons\sigewinne.ico'

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = 'wscript.exe'
$shortcut.Arguments = "`"$vbsPath`""
$shortcut.WorkingDirectory = $root
$shortcut.IconLocation = "$iconPath,0"
$shortcut.Description = '启动希格雯桌宠'
$shortcut.Save()

Write-Output $shortcutPath
