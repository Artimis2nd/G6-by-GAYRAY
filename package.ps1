# Build G6Tool.exe, then make the files to share in dist\:
#   G6byGAYRAY-<ver>-Setup.exe    portable setup (unpacks to a chosen folder; Inno Setup 6)
#   G6byGAYRAY-<ver>-Portable.zip same files as a zip
# and print their SHA-256 (needed when reporting a false positive to an antivirus vendor).
# usage: powershell -ExecutionPolicy Bypass -File package.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& (Join-Path $root 'build.ps1') | Out-Host

$exe = Join-Path $root 'bin\G6Tool.exe'
$ver = (Get-Item $exe).VersionInfo.ProductVersion   # AssemblyInformationalVersion, e.g. 1.0.0
if (-not $ver) { throw "no version in $exe" }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found (ISCC.exe)" }
& $iscc /Q "/DAppVersion=$ver" (Join-Path $root 'installer\G6byGAYRAY.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

$zip = Join-Path $dist "G6byGAYRAY-$ver-Portable.zip"
$stage = Join-Path $dist 'G6 by GAYRAY'
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item $exe, (Join-Path $root 'installer\README.txt') $stage
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $stage -DestinationPath $zip
Remove-Item -Recurse -Force $stage

Get-ChildItem $dist -Filter "G6byGAYRAY-$ver-*" | ForEach-Object {
    "{0}  {1,8} KB  SHA256 {2}" -f $_.Name, [math]::Round($_.Length / 1KB), (Get-FileHash $_.FullName).Hash
}
"G6Tool.exe  SHA256 " + (Get-FileHash $exe).Hash
