param(
    [string]$Version = "1.0.0",
    [switch]$Package
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$ProjectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $ProjectDir "src"
$DistDir = Join-Path $ProjectDir "dist"
$CscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $CscPath)) {
    throw "找不到 .NET Framework C# 編譯器：$CscPath"
}

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

$OutExe = Join-Path $DistDir "MpAutoEnd.exe"
$Sources = @(
    (Join-Path $SrcDir "AssemblyInfo.cs"),
    (Join-Path $SrcDir "Program.cs"),
    (Join-Path $SrcDir "NativeMethods.cs"),
    (Join-Path $SrcDir "ConfigManager.cs"),
    (Join-Path $SrcDir "MpDetector.cs"),
    (Join-Path $SrcDir "OverlayForms.cs"),
    (Join-Path $SrcDir "MainForm.cs")
)

Write-Host "正在編譯 MpAutoEnd.exe（HP + MP 雙條版 v$Version）..."
& $CscPath `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /utf8output `
    /out:$OutExe `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    @Sources

if ($LASTEXITCODE -ne 0) {
    throw "編譯失敗，結束代碼：$LASTEXITCODE"
}

$ExeInfo = Get-Item $OutExe
Write-Host "編譯成功：$($ExeInfo.FullName)（大小：$([Math]::Round($ExeInfo.Length / 1KB, 1)) KB）"

if ($Package) {
    $ZipName = "MpAutoEnd-v$Version-win.zip"
    $ZipPath = Join-Path $DistDir $ZipName
    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }

    $StageDir = Join-Path $DistDir "_stage"
    if (Test-Path $StageDir) { Remove-Item $StageDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $StageDir | Out-Null

    Copy-Item $OutExe -Destination $StageDir
    Copy-Item (Join-Path $ProjectDir "README.md") -Destination $StageDir
    Copy-Item (Join-Path $ProjectDir "LICENSE") -Destination $StageDir

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($StageDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    Remove-Item $StageDir -Recurse -Force

    # 產生 SHA256 校驗檔案
    $ExeHash = (Get-FileHash -Path $OutExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $ZipHash = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $SumsPath = Join-Path $DistDir "SHA256SUMS.txt"
    @(
        "$ExeHash  MpAutoEnd.exe",
        "$ZipHash  $ZipName"
    ) | Set-Content -Path $SumsPath -Encoding ASCII

    Write-Host "已產生發佈壓縮檔：$ZipPath"
    Write-Host "已產生校驗碼檔案：$SumsPath"
}
