###############################################################################
#  PatreonArchiver - 一键生成 EXE 安装包
#  使用方法: 右键此文件 → "使用 PowerShell 运行"
#  或在终端中: .\publish-portable.ps1
#
#  产出: releases/build-portable/PatreonArchiver_Setup_1.1.0_x64.exe
#        发给朋友，双击就能安装，自带桌面快捷方式，无需证书。
###############################################################################

$ErrorActionPreference = 'Stop'

# ── 路径 ──
$repoRoot     = Resolve-Path "$PSScriptRoot\..\.."
$projectFile  = Join-Path $repoRoot 'PatreonArchiver\PatreonArchiver.csproj'
$publishDir   = Join-Path $PSScriptRoot 'publish-output'
$issFile      = Join-Path $PSScriptRoot 'installer.iss'

# 查找 Inno Setup 编译器
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Host "ERROR: Inno Setup 6 not found!" -ForegroundColor Red
    Write-Host "Install it:  winget install JRSoftware.InnoSetup" -ForegroundColor Yellow
    Read-Host "Press Enter to exit"
    exit 1
}

# ── 清理旧产出 ──
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

Write-Host ""
Write-Host "=============================================" -ForegroundColor Cyan
Write-Host "  PatreonArchiver EXE Installer Build" -ForegroundColor Cyan
Write-Host "=============================================" -ForegroundColor Cyan
Write-Host ""

# ── 1. 发布 (self-contained, 未打包模式) ──
Write-Host "[1/4] Publishing self-contained build..." -ForegroundColor Yellow

dotnet publish $projectFile `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -o $publishDir `
    /p:WindowsPackageType=None `
    /p:EnableMsixTooling=false `
    /p:Platform=x64 `
    /p:PublishReadyToRun=true

if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: dotnet publish failed!" -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

# ── 2. 复制 WinUI XAML 资源 (dotnet publish 不会自动复制) ──
Write-Host "[2/4] Copying WinUI XAML resources..." -ForegroundColor Yellow

$binDir = Join-Path $repoRoot "PatreonArchiver\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64"

# Copy .xbf (compiled XAML) files
Copy-Item "$binDir\*.xbf" $publishDir -Force -ErrorAction SilentlyContinue
# Copy app resource index
Copy-Item "$binDir\PatreonArchiver.pri" $publishDir -Force -ErrorAction SilentlyContinue
# Copy Views subfolder xbf files
$viewsSrc = Join-Path $binDir "Views"
$viewsDst = Join-Path $publishDir "Views"
if (Test-Path $viewsSrc) {
    New-Item $viewsDst -ItemType Directory -Force | Out-Null
    Copy-Item "$viewsSrc\*.xbf" $viewsDst -Force
}

# ── 3. 清理不需要的文件(减小体积) ──
Write-Host "[3/4] Cleaning up debug files..." -ForegroundColor Yellow

$junkPatterns = @('*.pdb', '*.xml', '*.Development.json')
foreach ($pattern in $junkPatterns) {
    Get-ChildItem -Path $publishDir -Filter $pattern -Recurse |
        Remove-Item -Force -ErrorAction SilentlyContinue
}

# ── 4. 用 Inno Setup 打包成单个 EXE 安装包 ──
Write-Host "[4/4] Building EXE installer with Inno Setup..." -ForegroundColor Yellow

& $iscc $issFile

if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Inno Setup compilation failed!" -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

$exeFile = Get-ChildItem -Path $PSScriptRoot -Filter 'PatreonArchiver_Setup_*.exe' |
           Sort-Object LastWriteTime -Descending | Select-Object -First 1
$exeSize = [math]::Round($exeFile.Length / 1MB, 1)

Write-Host ""
Write-Host "=============================================" -ForegroundColor Green
Write-Host "  Done!" -ForegroundColor Green
Write-Host "  Output: $($exeFile.FullName)" -ForegroundColor Green
Write-Host "  Size:   ${exeSize} MB" -ForegroundColor Green
Write-Host "=============================================" -ForegroundColor Green
Write-Host ""
Write-Host "Send this EXE to your friends!" -ForegroundColor White
Write-Host "Double-click to install, desktop shortcut included." -ForegroundColor White
Write-Host ""
Read-Host "Press Enter to exit"
