[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET 10 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/10.0"
}

Write-Host "Restoring JARVIS V3..." -ForegroundColor Cyan
dotnet restore .\JARVIS_V3.sln
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

Write-Host "Building solution..." -ForegroundColor Cyan
dotnet build .\JARVIS_V3.sln -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

if (-not $SkipTests) {
    Write-Host "Running tests..." -ForegroundColor Cyan
    dotnet test .\tests\JARVIS.Tests\JARVIS.Tests.csproj -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw "Automated tests failed." }
}

$publish = Join-Path $root "publish"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Write-Host "Publishing self-contained win-x64 app..." -ForegroundColor Cyan
dotnet publish .\src\JARVIS.App\JARVIS.App.csproj -c $Configuration -r win-x64 --self-contained true -o $publish -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

if (-not $SkipInstaller) {
    $iscc = Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"
    if (-not (Test-Path $iscc)) { throw "Inno Setup 6 not found. Install it or pass -SkipInstaller." }
    & $iscc "/DAppVersion=3.0.0" "/DSourceDir=$publish" .\installer\JARVIS.iss
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed." }
    Write-Host "Installer created: .\installer\Output\JARVIS_V3_Setup.exe" -ForegroundColor Green
}
