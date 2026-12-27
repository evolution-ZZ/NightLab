[CmdletBinding()]
param([switch]$Preview,[switch]$Test,[switch]$MotionTest,[string]$FFmpeg)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 on Windows x64 first.' }
$bin = (New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'bin') -Force).FullName
$wpf = Join-Path (Split-Path $compiler) 'WPF'
$flags = @('/nologo','/utf8output','/optimize+','/platform:x64','/codepage:65001',"/lib:$wpf",
    '/r:UIAutomationClient.dll','/r:UIAutomationTypes.dll','/r:WindowsBase.dll',
    '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/win32icon:../assets/mark.ico',
    '/resource:../assets/city.png,city','/resource:../assets/mark.ico,icon',
    '/resource:../assets/nightlab-theme.txt,theme')
if ($FFmpeg) { $FFmpeg = (Resolve-Path -LiteralPath $FFmpeg).Path }
Push-Location -LiteralPath $bin
try {
    $sources = Get-ChildItem -LiteralPath ../src -Filter '*.cs' -File |
        Sort-Object Name | Select-Object -ExpandProperty FullName
    & $compiler @flags /target:winexe /out:NightLab.exe @sources
    if ($LASTEXITCODE) { throw 'NightLab compilation failed' }
    Get-Item -LiteralPath NightLab.exe | Select-Object FullName,Length
    if ($Test) {
        & ../tests/chat.ps1
        & ../tests/activity.ps1
        & ../tests/watch.ps1
        $specs = Get-ChildItem -LiteralPath ../tests -Filter '*Spec.cs' -File |
            Sort-Object Name | Select-Object -ExpandProperty FullName
        & $compiler @flags /target:exe /main:NightLab.Lab /out:HubSpec.exe @sources @specs
        if ($LASTEXITCODE) { throw 'Hub tests failed to compile' }
        & ./HubSpec.exe
        if ($LASTEXITCODE) { throw 'Hub tests failed' }
    }
    if ($Preview) {
        $proc = Start-Process -FilePath "$bin\NightLab.exe" -WorkingDirectory $bin -ArgumentList '--preview' -WindowStyle Hidden -Wait -PassThru
        if ($proc.ExitCode -ne 0) { throw 'Preview failed. See bin/test-error.txt.' }
        Write-Output "Synthetic preview saved in $bin\demo.png"
    }
    if ($MotionTest) {
        & $compiler @flags /target:exe /main:NightLab.Lab /out:MotionTest.exe @sources (Join-Path $PSScriptRoot 'tests/MotionTest.cs')
        if ($LASTEXITCODE) { throw 'Motion test compilation failed' }
        & ./MotionTest.exe
        if ($LASTEXITCODE) { throw 'Motion test failed' }
    }
    if ($FFmpeg) {
        & $compiler @flags /target:exe /main:NightLab.Lab /out:Clip.exe @sources (Join-Path $PSScriptRoot 'tools/Clip.cs')
        if ($LASTEXITCODE) { throw 'Clip compilation failed' }
        & ./Clip.exe $FFmpeg
        if ($LASTEXITCODE) { throw 'Video export failed' }
    }
} finally { Pop-Location }
