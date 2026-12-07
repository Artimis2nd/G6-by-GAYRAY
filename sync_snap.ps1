# Sync Artimis-Snap.cs from the sibling Artimis-Snap repo into src\ArtimisSnap.cs
# usage: powershell -ExecutionPolicy Bypass -File sync_snap.ps1
param(
    [string]$Source = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Artimis-Snap\Artimis-Snap.cs')
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Source)) { throw "Artimis-Snap.cs not found at: $Source" }

$dest = Join-Path $PSScriptRoot 'src\ArtimisSnap.cs'
Copy-Item -Path $Source -Destination $dest -Force

$ver = (Select-String -Path $dest -Pattern 'AppVersion\s*=\s*"([^"]+)"' | Select-Object -First 1).Matches.Groups[1].Value
"synced Artimis-Snap v$ver -> $dest"
