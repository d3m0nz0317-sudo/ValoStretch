$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Get-ChildItem "$env:WINDIR\Microsoft.NET\Framework64" -Filter csc.exe -Recurse -ErrorAction SilentlyContinue |
    Select-Object -Last 1 -ExpandProperty FullName

if (-not $csc) {
    $csc = Get-ChildItem "$env:WINDIR\Microsoft.NET\Framework" -Filter csc.exe -Recurse -ErrorAction SilentlyContinue |
        Select-Object -Last 1 -ExpandProperty FullName
}

if (-not $csc) {
    throw "No .NET Framework csc.exe compiler found."
}

$manifest = Join-Path $dir "app.manifest"
$appIco = Join-Path $dir "app.ico"
$setupIco = Join-Path $dir "setup.ico"

# 1. Build ValoStretchHelper.exe (Bilingual EN/ZH + embedded multi-size app.ico)
$outHelper = Join-Path $dir "ValoStretchHelper.exe"
$helperSources = @(
    (Join-Path $dir "I18n.cs"),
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
    (Join-Path $dir "SetupCheckForm.cs"),
    (Join-Path $dir "MainForm.cs")
)

$helperArgs = @(
    "/nologo", "/warn:4", "/target:winexe", "/optimize+", "/debug-", "/filealign:512", "/codepage:65001", "/platform:anycpu",
    "/win32manifest:$manifest",
    "/r:System.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
    "/out:$outHelper"
)
if (Test-Path $appIco) { $helperArgs += "/win32icon:$appIco" }
$helperArgs += $helperSources

Write-Host "Compiler: $csc"
& $csc @helperArgs
if ($LASTEXITCODE -ne 0) { throw "Helper build failed, exit code: $LASTEXITCODE" }
Write-Host "Built: $outHelper"

# 2. Build ValoStretchSetup.exe (Bilingual GUI Setup & Uninstaller + embedded setup.ico)
$installerCs = Join-Path $dir "Installer.cs"
if (Test-Path $installerCs) {
    $outSetup = Join-Path $dir "ValoStretchSetup.exe"
    $setupArgs = @(
        "/nologo", "/warn:4", "/target:winexe", "/optimize+", "/debug-", "/filealign:512", "/codepage:65001", "/platform:anycpu",
        "/win32manifest:$manifest",
        "/r:System.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll",
        "/out:$outSetup"
    )
    if (Test-Path $setupIco) { $setupArgs += "/win32icon:$setupIco" }
    $setupArgs += @(
        (Join-Path $dir "I18n.cs"),
        $installerCs,
        (Join-Path $dir "DisplayManager.cs")
    )
    & $csc @setupArgs
    if ($LASTEXITCODE -ne 0) { throw "Setup build failed, exit code: $LASTEXITCODE" }
    Write-Host "Built: $outSetup"
}
