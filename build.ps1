# Build G6Tool.exe (.NET Framework 4.8, single exe) with the C# compiler from Visual Studio, then run --selftest.
# usage: powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = $null
$isRoslyn = $false
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
    $csc = & $vswhere -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
    if ($csc) { $isRoslyn = $true }
}
if (-not $csc) {
    $csc = "$fw\csc.exe"
    if (-not (Test-Path $csc)) { throw "csc.exe not found" }
}

$winmd = "$env:WINDIR\System32\WinMetadata"
$refs = @(
    "$fw\System.dll", "$fw\System.Core.dll", "$fw\System.Drawing.dll", "$fw\System.Windows.Forms.dll",
    "$fw\System.Runtime.Serialization.dll", "$fw\System.Xml.dll",
    "$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.dll", "$fw\System.Threading.Tasks.dll",
    "$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
    "$winmd\Windows.Foundation.winmd", "$winmd\Windows.Devices.winmd", "$winmd\Windows.Storage.winmd"
)
foreach ($r in $refs) { if (-not (Test-Path $r)) { throw "missing reference: $r" } }

$out = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
$exe = Join-Path $out 'G6Tool.exe'
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName

$ico = Join-Path $out 'g6.ico'
& (Join-Path $root 'make_icon.ps1') -Out $ico
$avatar = Join-Path $root 'assets\gayray.jpg'

$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+')
if ($isRoslyn) { $args += @('/langversion:latest', '/nostdlib-') }
$args += @('/define:EMBEDDED_SNAP', '/codepage:65001', "/out:$exe", "/win32icon:$ico", "/resource:$ico,G6Tool.g6.ico", "/resource:$avatar,G6Tool.gayray.jpg") +
        ($refs | ForEach-Object { "/reference:$_" }) + $src
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
"built: $exe ($([math]::Round((Get-Item $exe).Length / 1KB)) KB)"

$p = Start-Process -FilePath $exe -ArgumentList '--selftest' -Wait -PassThru
Get-Content (Join-Path $out 'G6Tool.selftest.txt')
if ($p.ExitCode -ne 0) { throw "selftest failed" }
