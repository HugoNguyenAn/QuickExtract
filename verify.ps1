param(
    [switch]$NoPause
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "=== QuickExtract verify.ps1 ===" -ForegroundColor Cyan

# 1. Check required files
$required = @(
    "QuickExtract.csproj",
    "App.xaml.cs",
    "app.manifest",
    "Assets\QuickExtract.ico",
    "LICENSE",
    "README.md",
    "SECURITY.md",
    "CHANGELOG.md",
    "extras\winrar_doubleclick_extract.reg",
    "extras\winrar_doubleclick_undo.reg"
)
foreach ($f in $required) {
    if (-not (Test-Path (Join-Path $root $f))) {
        Write-Host "[FAIL] Missing required file: $f" -ForegroundColor Red
        exit 1
    }
}
Write-Host "[PASS] Required files present ($($required.Count) checked)" -ForegroundColor Green

# 2. Check version sync between QuickExtract.csproj and App.xaml.cs
[xml]$csproj = Get-Content (Join-Path $root "QuickExtract.csproj")
$projVer = ($csproj.Project.PropertyGroup.Version | Select-Object -First 1).Trim()
$appCs = Get-Content (Join-Path $root "App.xaml.cs") -Raw
if ($appCs -notmatch 'AppVersion\s*=\s*"([^"]+)"') {
    Write-Host "[FAIL] Could not find AppVersion constant in App.xaml.cs" -ForegroundColor Red
    exit 1
}
$appVer = $Matches[1].Trim()
if ($projVer -ne $appVer) {
    Write-Host "[FAIL] Version mismatch: QuickExtract.csproj ($projVer) != App.xaml.cs ($appVer)" -ForegroundColor Red
    exit 1
}
Write-Host "[PASS] Version synced: v$projVer" -ForegroundColor Green

# 3. Check no hardcoded personal paths or secrets in source files
$sourceFiles = Get-ChildItem -Recurse -File -Include *.cs,*.xaml,*.csproj,*.json,*.manifest |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|dist|\.git|graphify-out)\\' }
$leakMatches = Select-String -Path $sourceFiles.FullName -Pattern 'C:\\Users\\[^\\]+|ghp_|gho_|AKIA|-----BEGIN' -AllMatches
if ($leakMatches) {
    Write-Host "[FAIL] Potential personal path or secret detected:" -ForegroundColor Red
    $leakMatches | ForEach-Object { Write-Host "  $($_.Path):$($_.LineNumber): $($_.Line.Trim())" -ForegroundColor Red }
    exit 1
}
Write-Host "[PASS] Privacy scan clean ($($sourceFiles.Count) source files)" -ForegroundColor Green

# 4. Build Release
Write-Host "[INFO] Running dotnet build -c Release ..." -ForegroundColor Cyan
dotnet build (Join-Path $root "QuickExtract.csproj") -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAIL] dotnet build failed (exit $LASTEXITCODE)" -ForegroundColor Red
    exit $LASTEXITCODE
}
Write-Host "[PASS] dotnet build -c Release succeeded" -ForegroundColor Green

Write-Host "=== ALL CHECKS PASSED (v$projVer) ===" -ForegroundColor Green
if (-not $NoPause) {
    # Keep script friendly for interactive runs without hanging CI
}
