# ValoStretch v4.4

**Automatic true stretched resolution helper for VALORANT (EN / 简体中文)**  
**无畏契约全自动真拉伸辅助工具（原生中英双语 · 国服 / 国际服通用）**

[![Release](https://img.shields.io/github/v/release/d3m0nz0317-sudo/ValoStretch?style=flat-square&color=3b82f6)](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0ea5e9?style=flat-square)](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)
[![Footprint](https://img.shields.io/badge/Size-191%20KB%20%7C%20~3.8%20MB%20RAM-10b981?style=flat-square)](#体积与内存实测--performance--footprint)
[![License](https://img.shields.io/badge/License-MIT-64748b?style=flat-square)](LICENSE)

> ### 📖 完整保姆级图文教程 / Full Visual Setup Guides
> - **[🇨🇳 详细中文图文教程（显卡设置 / 1080P-4K 参数表 / 笔记本外接屏排查）](docs/GUIDE_ZH.md)**
> - **[🇺🇸 Full Visual Setup Guide in English (GPU Scaling / Resolution Chart / External Monitor Fix)](docs/GUIDE_EN.md)**

![ValoStretch v4.3 Bilingual Overview](assets/hero-bilingual.png)

---

## 简介 / Overview

**中文：**  
在无畏契约里玩 4:3 / 5:4 真拉伸（`1280×960`、`1440×1080`、`1920×1440` 等）时，每次开游戏和打完一局都要先切回 `1280×882` / `1568×1080` 保住「全屏窗口 + 填充」，手动切特别麻烦。  
**ValoStretch** 帮你把整套流程彻底全自动化：**随启动器静默自启 → 大厅自动切引导保填充 → 进对局自动切目标真拉伸 → 打完回大厅抢先切回引导 → 退游自动恢复原生桌面与最高刷新率 → 关启动器自动退出不留后台。**

**English:**  
Playing VALORANT in true stretched 4:3 / 5:4 (`1280×960`, `1440×1080`, `1920×1440`, etc.) normally requires switching back to a Fill-safe bridge resolution (`1280×882` / `1568×1080`) before and after every match.  
**ValoStretch** automates the entire loop: **silent start with launcher → bridge mode in lobby → auto true-stretch on match load → auto bridge on lobby return → native desktop & max-Hz restore on exit → auto quit when the launcher closes.**

---

## v4.4 更新重点 / What's New in v4.4

- **彻底根治极少数电脑仍检测不到大厅 / 选人 / 局内切换的问题 / Bulletproof Lobby & In-Match Detection**
  - **多候选日志实时内核大小追踪 + `ShooterGame_2.log` 兼容**：同时监控发现的全部非备份 `ShooterGame*.log`（含国服 / 国际服双路径与进程锁导致的 `ShooterGame_2.log`），不再依赖 Windows NTFS 写句柄未关时滞后的 `LastWriteTime`，哪份日志在真实增长就瞬间锁定哪份。
  - **8 层零进程接触路径发现引擎**：新增 Windows 只读 `MuiCache`、`AppCompat`、防火墙规则、桌面与开始菜单快捷方式反推及全盘 1~2 级极速浅扫，哪怕游戏装在冷门自定义多层文件夹也能秒定位（全程零 `OpenProcess`）。
  - **四重 UE 状态机特征 + 周期心跳自愈**：除状态跃迁广播外，新增 `Transitioning from ... to` 与游戏周期自检 `current state:` 心跳自愈，并支持区分 `● 大厅` / `● 选人` / `● 局内`；单次流式扫描扩容至 4 MB，游戏开着再启软件也能立即接管。
  - **可视化日志诊断与一键定位**：未找到日志或玩家此前误将 `ShooterGame.log` 设为只读导致游戏无法写日志时，主界面右上角自动亮起橙色 **`⚠ 定位日志` / `⚠ 日志只读`**，点击即可手动选择并自动解除日志文件只读属性。
- **物理级储存与内存极简架构（100% 反作弊零接触） / Physical Footprint Optimization**
  - 彻底移除 `System.Core.dll`、`System.Linq` 与 `Regex` 引擎，仅依赖 4 个 Windows 原生组件；
  - 随启动器静默托盘启动采用 **Zero-UI 懒加载**（0 主界面控件/字体创建，图标直读自身 PE 资源零 `shell32` 负载），静默物理工作集约 **~3.87 MB**，双文件并发内核轮询实测 **`0.06 ms/次`、`0 GC`**；
  - 主程序仅 **191.5 KB**、安装向导仅 **92.5 KB**。
- **全套中英双语高清图文教程 / Complete Bilingual Visual Guides**
  - [`docs/GUIDE_ZH.md`](docs/GUIDE_ZH.md) 与 [`docs/GUIDE_EN.md`](docs/GUIDE_EN.md) 同步补全日志只读排查与一键定位指引。

---

## 全自动流程速览 / Automatic Workflow

![Workflow & Resolution Pairing Guide ZH](assets/workflow-guide-zh.png)

<details>
<summary><b>View English Workflow & Resolution Pairing Chart</b></summary>

![Workflow & Resolution Pairing Guide EN](assets/workflow-guide-en.png)

</details>

---

## 为什么不会封号 / Anti-Cheat Safety (Vanguard & ACE)

全部源码位于 [`src/`](src/)，干净透明，欢迎逐行审计或运行 `src/build.ps1` 自行编译：

| 维度 / Area | 实现方式 / Implementation | 风险评估 / Risk |
| :--- | :--- | :--- |
| 游戏进程与内存 | **零 `OpenProcess`**、零内存读写、零 DLL 注入 | 零接触 |
| 游戏窗口与键鼠 | 零修改游戏窗口样式、零 `SetWindowsHookEx` 钩子、零 `SendInput` 宏（热键仅用官方 `RegisterHotKey`） | 零接触 |
| 分辨率切换 | 仅调用 Windows 官方 `ChangeDisplaySettingsEx`（与系统显示设置完全一致） | 官方 API |
| 监视器禁用 | 仅调用系统自带 `pnputil.exe`（与设备管理器右键禁用完全一致） | 系统内置 |
| 进局自动检测 | 以全共享只读模式读取本地明文 `ShooterGame.log`，微秒即关句柄不锁文件 | 纯只读 |
| 显卡鲜艳度 | 默认关闭（未开启时连 DLL 都不加载），开启后仅调官方公开 NvAPI | 官方 API |

---

## 体积与内存实测 / Performance & Footprint

| 指标 / Metric | ValoStretch v4.4 实测数据 / Measured |
| :--- | :--- |
| 安装后硬盘占用 / Installed Disk Size | **191.5 KB** (`ValoStretchHelper.exe`) + `< 1 KB` (`settings.ini`)，零日志零缓存 |
| 安装向导体积 / Setup Wizard Size | **92.5 KB** (`ValoStretchSetup.exe`) |
| 静默后台物理内存 / Silent Tray Working Set | **~3.87 MB**（Zero-UI 懒加载，0 主界面控件与字体创建） |
| 对局日志轮询开销 / Match Log Poll Cost | **`0.06 ms/次`**（双文件并发 500 次耗时 29.8 ms，**0 Gen0 GC**，CPU `< 0.01%`） |
| 进程调度优先级 / Process Priority | `BelowNormal`（绝不与游戏争抢 CPU 时间片） |
| 运行时依赖 / Runtime Dependencies | Windows 10/11 原生内置 .NET Framework 4.x（仅 `mscorlib / System / System.Drawing / System.Windows.Forms`，零第三方库） |

---

## 快速开始 / Quick Start

1. 前往 **[Releases](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)** 下载 `ValoStretch_v4.4.zip` 并解压。
2. 运行 `ValoStretchSetup.exe` 完成图形化安装（支持现场原生编译免 SmartScreen 提示、自动检测满刷、无损绑定/解绑桌面启动图标）。
3. 首次使用请对照图文教程完成显卡全屏缩放与 4 步初始化：
   - **[🇨🇳 中文保姆级图文教程](docs/GUIDE_ZH.md)**
   - **[🇺🇸 English Visual Setup Guide](docs/GUIDE_EN.md)**

---

## 自行编译 / Build from Source

无需安装 Visual Studio，在 Windows 10/11 上打开 PowerShell 直接运行即可：

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

---

## License

[MIT License](LICENSE)
