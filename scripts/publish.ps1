$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'MyAIPet\MyAIPet.csproj'
$output = Join-Path $root 'dist'

dotnet publish $project -c Release -o $output
