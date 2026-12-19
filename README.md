# ValoStretch

<p align="center">
  <strong>Automated 4:3 True Stretched Resolution Switcher for VALORANT (Global & CN · EN / 中文)</strong><br>
  <strong>面向《无畏契约》（国际服 / 国服 · 原生中英双语）的 4:3 真拉伸分辨率全自动切换工具</strong>
</p>

<p align="center">
  <a href="#english">English</a> · <a href="#简体中文">简体中文</a> · <a href="https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest">Download v4.2</a>
</p>

---

<a id="english"></a>

## English

### Overview

When playing VALORANT in true 4:3 stretched resolution (with *Generic PnP Monitor* disabled in Device Manager), native 4:3 modes like `1280×960` or `1440×1080` do not natively allow the **Windowed Fullscreen + Fill** option, and the Fill state resets after every match.

**ValoStretch** automates the entire workflow cleanly and safely — **zero game-process access, zero memory reading, zero DLL injection, zero window-style tampering, zero keyboard hooks, and zero input macros**.

### Key Features

- **Native Bilingual UI (English & 简体中文)**
  - Automatically matches your Windows system language on first run (English on non-Chinese Windows, Simplified Chinese on Chinese Windows), with a one-click **`EN / 中`** toggle right in the top bar for both the main app and setup wizard.
- **Fully Automatic Match Switching (Enabled by Default)**
  - Automatically switches to a native Fill-capable bridge resolution (aspect ratio `≥ 1.451`) when VALORANT launches.
  - Incrementally tails the local `ShooterGame.log` in read-only shared mode: switches to your target stretched resolution upon entering a match, switches back to the bridge resolution when returning to the lobby (preserving Fill), and restores your native desktop resolution & max refresh rate when exiting the game.
  - Optional desktop launcher binding: starts silently in the tray with VALORANT and exits automatically once both the game and launcher close.
- **Full-Tier Quick Presets (1080P / 2K / 2.5K 16:10 / 4K / Classic)**
  - **4K (`3840×2160`)**: `3136×2160 → 2880×2160` / `3136×2160` only
  - **2.5K 16:10 (`2560×1600`)**: `2324×1600 → 2132×1600` / `2324×1600` only
  - **2K (`2560×1440`)**: `2096×1440 → 1920×1440` (compatible with `2092×1440`) / `2096×1440 → 1800×1440` / `2096×1440` only
  - **1080P (`1920×1080`)**: `1568×1080 → 1440×1080` / `1568×1080 → 1350×1080` / `1568×1080` only
  - **Classic (All Displays)**: `1280×882 → 1280×960` / `1280×882 → 1280×1024` / `1280×882` only
  - Automatically detects actual maximum refresh rates per mode and warns on refresh-rate drops. Accessible from the main window, settings panel, and dark tray menu.
- **Ultra-Low Footprint & Zero Added Latency**
  - ~`2–5 MB` RAM in tray, `< 0.01%` background CPU usage.
  - Lazy-loaded settings UI; zero GPU driver DLLs loaded unless Vibrance sync is explicitly enabled.
  - Zero rendering when hidden, zero directory polling during matches, and zero-allocation log length checks via Win32 `GetFileAttributesExW` (`~0.013 ms/poll`).
- **Universal Compatibility & Extras**
  - Dark bilingual graphical installer & uninstaller (`ValoStretchSetup.exe`) with automatic display refresh-rate health checks and optional **local native compilation** via Windows built-in `csc.exe` (no Mark-of-the-Web SmartScreen prompt).
  - One-click *Generic PnP Monitor* toggle with automatic offline ghost-device filtering and primary/secondary screen identification for multi-monitor setups.
  - One-click `GameUserSettings.ini` lock (Windowed Fullscreen + Fill + Read-Only) with automatic backup & restore.
  - Optional driver-level Digital Vibrance / Saturation sync (NVIDIA NVAPI & AMD ADL, zero rendering latency, restores to 50% on exit).
  - Full 100%–200% DPI scaling, multi-monitor target display selection, and modifier-tolerant global hotkeys (`F9` works even while holding `Shift`/`Ctrl`/`Alt`; `F10` restores native desktop without hijacking `Shift+F10`).

### Quick Start

1. Download `ValoStretch_v4.2.zip` from **[Releases](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)** and extract it.
2. Run **`ValoStretchSetup.exe`** (recommended graphical setup with refresh-rate check, local native build & launcher binding), or launch **`ValoStretchHelper.exe`** directly (portable).
3. First-time setup:
   - Enable Full-Screen GPU Scaling in your GPU control panel (NVIDIA / AMD / Intel).
   - Toggle off *Generic PnP Monitor* from the bottom bar in ValoStretch.
   - Pick a full-refresh preset from the main window's `Preset ▾` menu.
   - Click `Lock Config` to lock `GameUserSettings.ini` to Windowed Fullscreen + Fill + Read-Only.
4. Launch VALORANT normally. Fallback hotkeys: `F9` (toggle bridge/stretched) and `F10` (restore native desktop).

### Build from Source

No Visual Studio required — uses the built-in .NET Framework 4.x `csc.exe` on Windows 10/11:

```powershell
.\build.ps1
```

This builds both `ValoStretchHelper.exe` and `ValoStretchSetup.exe` with embedded multi-size icons.

### Anti-Cheat & Security Statement

- 100% open-source C# code; inspect every line or compile locally via `build.ps1`.
- Uses only documented Windows Win32 APIs (`ChangeDisplaySettingsEx`, `RegisterHotKey`, `CreateToolhelp32Snapshot`, `pnputil.exe`), official GPU color APIs (NVAPI / ADL), and read-only tail reads of the plain-text `ShooterGame.log`.
- Never calls `OpenProcess` on the game, never reads/writes memory, never injects DLLs, never alters game window styles, and never simulates keyboard/mouse input.

---

<a id="简体中文"></a>

## 简体中文

### 简介

《无畏契约》（国际服 / 国服）玩家在禁用设备管理器「即插即用监视器」玩 4:3 真拉伸时，原生 4:3 分辨率（如 `1280×960`、`1440×1080`）不支持游戏内 **全屏窗口 + 填充**，且每打完一局填充都会重置。

**ValoStretch** 将整套切换流程全自动化，仅调用 Windows 官方显示设置 API（`ChangeDisplaySettingsEx`）、显卡驱动官方色彩接口（NVAPI / ADL）与只读本地日志增量，**绝不触碰游戏进程与内存，无 DLL 注入、无窗口样式篡改、无键盘钩子、无键鼠宏**。

### 核心特性

- **原生内置中英双语界面（自动识别 + 一键切换）**
  - 首次打开自动匹配 Windows 系统语言（中文系统默认简体中文，海外系统默认纯正英文），主程序与安装向导顶栏均提供 **`EN / 中`** 一键实时切换。
- **全自动对局切换（默认开启）**
  - 启动游戏自动切换至引导分辨率（满足 `≥ 1.451` 比例原生允许全屏窗口 + 填充）。
  - 只读增量监听本地 `ShooterGame.log`：进入对局自动切目标拉伸分辨率，退回大厅自动切回引导分辨率（防止每局结束填充消失），退出游戏自动恢复原生桌面与最高刷新率。
  - 绑定桌面游戏图标后，支持随启动器同开、关掉启动器后自动退出。
- **全屏幕档位快速方案**
  - **4K 屏**：`3136×2160 → 2880×2160` / `仅 3136×2160`
  - **2.5K 16:10 屏**：`2324×1600 → 2132×1600` / `仅 2324×1600`
  - **2K 屏**：`2096×1440 → 1920×1440`（兼容 `2092×1440`） / `2096×1440 → 1800×1440` / `仅 2096×1440`
  - **1080P 屏**：`1568×1080 → 1440×1080` / `1568×1080 → 1350×1080` / `仅 1568×1080`
  - **经典通用**：`1280×882 → 1280×960` / `1280×882 → 1280×1024` / `仅 1280×882`
  - 自动检测各分辨率实际最高刷新率与降刷提醒；主界面、设置面板、托盘右键三处一键切换。
- **极低占用与零额外延迟**
  - 托盘常驻约 `2~5 MB` 内存，后台 CPU `< 0.01%`。
  - 设置面板懒加载，未开启鲜艳度联动时不加载任何显卡 DLL。
  - 对局中窗口隐藏零绘制、零目录扫描、日志轮询零堆分配（`GetFileAttributesExW` 约 `0.013 ms/次`）。
- **通用适配与实用功能**
  - 图形化暗色双语安装/卸载向导（`ValoStretchSetup.exe`），支持现场调用 Windows 原生 `csc.exe` 本机编译（无下载标记、免蓝屏拦截）。
  - 一键禁用/启用即插即用监视器（自动过滤历史离线设备，多屏弹窗区分主/副屏防禁错）。
  - 一键锁定全部 `GameUserSettings.ini` 为全屏窗口 + 填充 + 只读（自动备份，支持一键还原）。
  - 可选驱动级鲜艳度联动（NVIDIA NVAPI / AMD ADL，进游拉高、退游恢复 50%，零渲染延迟）。
  - 100%~200% 高分屏 DPI 等比缩放、多屏目标显示器选择、游戏内热键兼容按住 `Shift/Ctrl/Alt`。

### 下载与使用

1. 前往 **[Releases](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)** 下载最新版 `ValoStretch_v4.2.zip` 并解压。
2. 运行 **`ValoStretchSetup.exe`**（推荐，内置本机满刷体检、现场原生编译与游戏图标绑定），或直接免安装运行 **`ValoStretchHelper.exe`**。
3. 首次配置：
   - 在显卡驱动开启全屏 GPU 缩放（N 卡 / A 卡 / 笔记本核显对应设置）。
   - 在软件底栏点击「监视器」禁用即插即用监视器。
   - 在主界面「方案 ▾」选择适配本机屏幕的满刷方案。
   - 点击「锁定配置」锁定游戏视频配置为全屏窗口 + 填充 + 只读。
4. 之后双击桌面游戏图标即可全自动运行；手动兜底热键默认 `F9` 切换、`F10` 恢复桌面。

### 自行编译

无需安装 Visual Studio，Windows 10 / 11 自带 .NET Framework 4.x 编译器，在源码目录右键 PowerShell 运行：

```powershell
.\build.ps1
```

即可直接编译出 `ValoStretchHelper.exe` 与 `ValoStretchSetup.exe`。

### 安全与合规声明

- 本工具为完全开源的辅助系统分辨率管理工具，全部源码公开可审阅。
- 仅调用 Windows 官方 Win32 API（`ChangeDisplaySettingsEx`、`RegisterHotKey`、`CreateToolhelp32Snapshot`、`pnputil.exe`）与显卡驱动官方色彩接口（NVAPI / ADL），只读解析本地文本日志 `ShooterGame.log`。
- 不读取/修改游戏进程内存，不注入 DLL，不修改游戏客户端文件或窗口样式，不模拟任何键盘鼠标输入。

---

## License

[MIT License](LICENSE)
