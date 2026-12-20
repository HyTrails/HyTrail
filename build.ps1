<#
  HyTrail one-command build (run in PowerShell on Windows).

    .\build.ps1                 publish + installer
    .\build.ps1 -SkipInstaller  publish only (artifacts\publish\HyTrail.exe)
    .\build.ps1 -Test           run unit tests first

  Needs: .NET SDK (see Directory.Build.props), and Inno Setup 6 for the installer step.
#>
param(
    [switch]$SkipInstaller,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$props   = [xml](Get-Content .\Directory.Build.props)
$version = $props.Project.PropertyGroup.Version
$out     = Join-Path $PSScriptRoot 'artifacts\publish'

if ($Test) {
    Write-Host "==> Running tests" -ForegroundColor Cyan
    dotnet test .\tests\HyTrail.Core.Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}

Write-Host "==> Publishing HyTrail $version (self-contained, win-x64)" -ForegroundColor Cyan
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish .\src\HyTrail.App -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

if ($SkipInstaller) {
    Write-Host "Done: $out\HyTrail.exe" -ForegroundColor Green
    return
}

$iscc = @(
    "$env:ProgramFiles(x86)\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) {
    Write-Warning "Inno Setup 6 not found. Install it from https://jrsoftware.org/isdl.php, then re-run."
    Write-Host "The app itself is ready: $out\HyTrail.exe" -ForegroundColor Yellow
    return
}

Write-Host "==> Building installer" -ForegroundColor Cyan
& $iscc "/DAppVersion=$version" .\installer\HyTrail.iss
if ($LASTEXITCODE -ne 0) { throw "Installer build failed." }
Write-Host "Done: artifacts\HyTrail-Setup-$version.exe" -ForegroundColor Green
