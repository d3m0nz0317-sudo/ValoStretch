$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Get-ChildItem "$env:WINDIR\Microsoft.NET\Framework64" -Filter csc.exe -Recurse -ErrorAction SilentlyContinue |
    Select-Object -Last 1 -ExpandProperty FullName

if (-not $csc) {
    $csc = Get-ChildItem "$env:WINDIR\Microsoft.NET\Framework" -Filter csc.exe -Recurse -ErrorAction SilentlyContinue |
        Select-Object -Last 1 -ExpandProperty FullName
}

if (-not $csc) {
    throw "未找到 .NET Framework csc.exe 编译器。"
}

$manifest = Join-Path $dir "app.manifest"
$appIco = Join-Path $dir "app.ico"
$setupIco = Join-Path $dir "setup.ico"

# 1. 编译主程序 ValoStretchHelper.exe（内嵌高清多尺寸 app.ico）
$outHelper = Join-Path $dir "ValoStretchHelper.exe"
$helperSources = @(
    (Join-Path $dir "Program.cs"),
    (Join-Path $dir "AppConfig.cs"),
    (Join-Path $dir "DisplayManager.cs"),
    (Join-Path $dir "VibranceManager.cs"),
    (Join-Path $dir "ProcessWatcher.cs"),
    (Join-Path $dir "GameLogWatcher.cs"),
    (Join-Path $dir "HotkeyManager.cs"),
    (Join-Path $dir "MonitorDeviceHelper.cs"),
    (Join-Path $dir "ValorantConfigHelper.cs"),
    (Join-Path $dir "LauncherBinder.cs"),
    (Join-Path $dir "MainForm.cs")
)

$helperArgs = @(
    "/nologo", "/warn:4", "/target:winexe", "/optimize+", "/platform:anycpu",
    "/win32manifest:$manifest",
    "/r:System.dll", "/r:System.Core.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
    "/out:$outHelper"
)
if (Test-Path $appIco) { $helperArgs += "/win32icon:$appIco" }
$helperArgs += $helperSources

Write-Host "使用编译器: $csc"
& $csc @helperArgs
if ($LASTEXITCODE -ne 0) { throw "主程序编译失败，退出码: $LASTEXITCODE" }
Write-Host "主程序编译成功: $outHelper"

# 2. 若包含 Installer.cs，同步编译图形化安装程序 ValoStretch安装程序.exe（内嵌高清 setup.ico）
$installerCs = Join-Path $dir "Installer.cs"
if (Test-Path $installerCs) {
    $outSetup = Join-Path $dir "ValoStretch安装程序.exe"
    $setupArgs = @(
        "/nologo", "/warn:4", "/target:winexe", "/optimize+", "/platform:anycpu",
        "/win32manifest:$manifest",
        "/r:System.dll", "/r:System.Core.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
        "/out:$outSetup"
    )
    if (Test-Path $setupIco) { $setupArgs += "/win32icon:$setupIco" }
    $setupArgs += @(
        $installerCs,
        (Join-Path $dir "DisplayManager.cs")
    )
    & $csc @setupArgs
    if ($LASTEXITCODE -ne 0) { throw "安装程序编译失败，退出码: $LASTEXITCODE" }
    Write-Host "安装程序编译成功: $outSetup"
}
