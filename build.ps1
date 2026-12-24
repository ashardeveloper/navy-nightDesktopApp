# Builds dist\NavyNight.exe with the C# compiler that is already part of Windows. Nothing is downloaded.
#   .\build.ps1          build the app
#   .\build.ps1 -Test    build, then run the unit tests and the on-screen tests
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = '/r:System.Runtime.Serialization.dll', '/r:System.Xml.dll'
$common = '/nologo', '/optimize+', '/platform:x64', '/warn:4', '/warnaserror+'
New-Item -ItemType Directory -Force dist, build | Out-Null

& $csc $common $refs /target:winexe /out:dist\NavyNight.exe /win32manifest:src\app.manifest /win32icon:assets\NavyNight.ico src\*.cs
if ($LASTEXITCODE) { throw 'App build failed' }
Write-Host "Built dist\NavyNight.exe ($([math]::Round((Get-Item dist\NavyNight.exe).Length / 1KB)) KB)"

if ($Test) {
    & $csc $common $refs /out:build\UnitTests.exe src\ColorMath.cs src\Settings.cs src\Hotkeys.cs src\Native.cs tests\UnitTests.cs
    if ($LASTEXITCODE) { throw 'Unit test build failed' }
    & $csc $common /out:build\ScreenTests.exe /win32manifest:src\app.manifest tests\ScreenTests.cs
    if ($LASTEXITCODE) { throw 'Screen test build failed' }
    & build\UnitTests.exe
    if ($LASTEXITCODE) { throw 'Unit tests failed' }
    & build\ScreenTests.exe
    if ($LASTEXITCODE) { throw 'Screen tests failed' }
}
