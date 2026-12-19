$ErrorActionPreference = 'Stop'
$fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$md = "$env:windir\System32\WinMetadata"
$refs = @(
    "/r:$fw\System.Runtime.dll"
    "/r:$fw\System.Runtime.WindowsRuntime.dll"
    "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll"
    "/r:$md\Windows.Gaming.winmd"
    "/r:$md\Windows.Foundation.winmd"
    "/r:$md\Windows.Devices.winmd"
    "/r:$md\Windows.System.winmd"
)
$compiler = Join-Path $fw 'csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (!(Test-Path -LiteralPath 'build')) { New-Item -ItemType Directory -Name 'build' | Out-Null }
    $common = @('src\Settings.cs','src\Pad.cs','src\Devices.cs')
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ /out:build\BatteryTray.exe @refs @common src\Tray.cs src\Flyout.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    & $compiler /nologo /codepage:65001 /target:exe /out:build\Verify.exe @refs @common src\Verify.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
    Copy-Item -LiteralPath 'devices.example.ini' -Destination 'build\devices.example.ini'
    & '.\build\Verify.exe'
    if ($LASTEXITCODE -ne 0) { throw 'Verification failed' }
}
finally { Pop-Location }
