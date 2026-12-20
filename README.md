# ValoStretch v4.5

**Automatic true stretched resolution helper for VALORANT (EN / 简体中文)**  
**无畏契约全自动真拉伸辅助工具（原生中英双语 · 国服 / 国际服通用）**

[![Release](https://img.shields.io/github/v/release/d3m0nz0317-sudo/ValoStretch?style=flat-square&color=3b82f6)](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0ea5e9?style=flat-square)](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)
[![Footprint](https://img.shields.io/badge/Size-202%20KB%20%7C%20~1%20MB%20Idle%20RAM-10b981?style=flat-square)](#体积与内存实测--performance--footprint)
[![License](https://img.shields.io/badge/License-MIT-64748b?style=flat-square)](LICENSE)

---

## 📖 新手 3 分钟图文教程直达 / Visual Setup Guides (Start Here!)

> **自动匹配硬件看专属教程：** 从软件底栏「**● 配置体检**」→「**打开图文教程**」（或托盘右键「图文教程」）打开时，软件会自动读取你的显卡厂商、混合显卡状态、屏幕档位、多屏与系统 DPI，直接为你在浏览器中高亮并列出**只属于你这台电脑的配置步骤**！也可直接双击解压目录的 **`使用教程（双击打开）.html`** 手动筛选查看。

| 你想看什么 / Topic | 中文直达链接 | English Link |
| :--- | :--- | :--- |
| **完整手把手图文教程（从零安装到进游戏）** | **[👉 点此阅读完整中文图文教程](docs/GUIDE_ZH.md)** | **[👉 Full Visual Guide (EN)](docs/GUIDE_EN.md)** |
| **按显卡开全屏缩放（N卡 / A卡 / Intel 核显 / A+N 混合本）** | **[👉 显卡全屏缩放与混合显卡教程](docs/GUIDE_ZH.md#二显卡驱动全屏缩放设置必须先开)** | **[👉 GPU & Hybrid Scaling](docs/GUIDE_EN.md#2-enable-gpu-full-screen-scaling-required)** |
| **带鱼屏 / 1080P / 2K / 2.5K / 4K 参数表 + CRU 教程** | **[👉 分辨率速查表与 CRU 填法](docs/GUIDE_ZH.md#三添加自定义分辨率含带鱼屏--1080p--2k--25k--4k-与-cru-教程)** | **[👉 Resolution Chart & CRU](docs/GUIDE_EN.md#3-add-custom-resolutions-1080p--1440p--1600p--4k-chart)** |
| **画面只显示左上角一个角落 / 显示不全秒修** | **[👉 画面只显示一个角落 3 步秒修](docs/GUIDE_ZH.md#0-切换后游戏画面只显示左上角一个角落--显示不全--放大裁切怎么办必看-3-步秒修)** | **[👉 Fix Cropped / Corner-Only Screen](docs/GUIDE_EN.md#why-does-valorant-only-show-the-top-left-corner--appear-zoomed-in-and-cropped)** |
| **笔记本外接屏 / 检测不到大厅局内排查** | **[👉 外接屏与对局日志自查清单](docs/GUIDE_ZH.md#六笔记本外接显示器与检测不到大厅局内排查必看)** | **[👉 External Monitor & Log Checklist](docs/GUIDE_EN.md#6-external-monitor--lobby--in-match-detection-checklist)** |

---

## 内置「首次配置 6 项一键体检」 / Built-in 6-Point Setup Diagnostics

首次使用打开软件，直接点击底栏 **`● 配置体检`**（英文 `● Setup Check`），软件会自动检测你的显卡输出、分辨率满刷状态、配置文件锁、监视器禁用、对局日志通道及 Windows 高 DPI 裁切风险，哪项没配好直接在右侧一键修复：

![ValoStretch v4.5 Setup Diagnostics](assets/setup-check-bilingual.png)

![ValoStretch v4.5 Bilingual Overview](assets/hero-bilingual.png)

---

## v4.5 更新重点 / What's New in v4.5

- **新增显眼的「首次配置 6 项一键体检」窗口 & 硬件自动匹配离线网页教程**
  - 主界面底栏整合为 **`● 配置体检 / ● 已就绪`** 统一入口，彻底消除旧版重复按钮（有待配项亮橙点、全就绪亮绿点；按需创建、关闭即彻底释放，后台零内存增量），一站式检测并修复显卡缩放指引、分辨率满刷、配置锁防裁切、监视器禁用、日志只读/缺失与高 DPI 缩角风险。
  - 新增 **`使用教程（双击打开）.html`** 离线交互教程：从软件内打开会自动识别你的显卡（NVIDIA / AMD / Intel / 混合显卡）、屏幕档位（含带鱼屏）、外接多屏及系统高 DPI，自动生成顶部专属步骤卡、切换对应显卡标签并绿框高亮推荐分辨率行（无本地网页时也会按显卡自动跳转在线对应章节）。
- **储存与内存再压至物理下限（静默后台稳态仅 ~1 MB！）**
  - 引入原生内核 `K32EmptyWorkingSet` + 首次轮询 JIT 后自动延时二次回收，待机静默轮询拉宽至 3.5s：**真机 10 秒实测静默后台常驻物理工作集从 9.2 MB 暴降至 `1.01 MB` 稳态不反弹！**
  - 双图标重压缩减重 67%，`ValoStretchSetup.exe` 仅 **`80 KB`**，`ValoStretchHelper.exe`（含 6 项体检与硬件匹配教程引擎）仅 **`202 KB`**；彻底零 `System.Core`、零 `Regex`、零第三方库。
- **全面覆盖核显 / Intel / 混合显卡（A+N / I+N） / 带鱼屏（21:9 & 32:9） / 画面只显示角落**
  - 拉伸切换主动传递 Win32 `DMDFO_STRETCH`（不支持自动回退），防止 Intel / AMD 核显居中缩角；
  - 鲜艳度支持**混合双显卡逐屏路由**（AMD 核显驱动内屏走 AMD ADL，NVIDIA 直连外接屏走 NvAPI）；
  - 原生识别 `2560×1080`、`3440×1440`、`3840×1600`、`5120×1440` 带鱼屏，内置 16:9 免二段与 4:3 两段方案；
  - `GameUserSettings.ini` 自动补全缺失视频键并归零窗口坐标，换方案自动检测旧尺寸提示「更新配置」防裁切；
  - 保留 8 层零 `OpenProcess` 目录发现 + 多候选 `ShooterGame*.log`（含 `ShooterGame_2.log`）实时字节追踪与心跳自愈。

---

## 为什么不会封号 / Anti-Cheat Safety (Vanguard & ACE)

全部源码位于 [`src/`](src/)，干净透明，欢迎逐行审计或运行 `src/build.ps1` 自行编译：

| 维度 / Area | 实现方式 / Implementation | 风险评估 / Risk |
| :--- | :--- | :--- |
| 游戏进程与内存 | **零 `OpenProcess`**、零内存读写、零 DLL 注入 | 零接触 |
| 游戏窗口与键鼠 | 零修改游戏窗口样式、零 `SetWindowsHookEx` 钩子、零 `SendInput` 宏（热键仅用官方 `RegisterHotKey`） | 零接触 |
| 分辨率切换 | 仅调用 Windows 官方 `ChangeDisplaySettingsEx`（与系统显示设置完全一致） | 官方 API |
| 监视器禁用 | 仅调用系统自带 `pnputil.exe`（与设备管理器右键禁用完全一致） | 系统内置 |
| 进局自动检测 | 以全共享只读模式读取本地明文 `ShooterGame*.log`，微秒即关句柄不锁文件 | 纯只读 |
| 显卡鲜艳度 | 默认关闭（未开启时连 DLL 都不加载），开启后仅调官方公开 NvAPI / AMD ADL | 官方 API |

---

## 体积与内存实测 / Performance & Footprint

| 指标 / Metric | ValoStretch v4.5 实测数据 / Measured |
| :--- | :--- |
| 安装后硬盘占用 / Installed Disk Size | **202 KB** (`ValoStretchHelper.exe`) + `< 1 KB` (`settings.ini`)，零日志零缓存 |
| 安装向导体积 / Setup Wizard Size | **80 KB** (`ValoStretchSetup.exe`) |
| 静默后台稳态物理内存 / Silent Tray Steady RAM | **`1.01 MB`**（Zero-UI 懒加载 + 首次 JIT 后 `K32EmptyWorkingSet` 归还） |
| 对局日志轮询开销 / Match Log Poll Cost | **`0.06 ms/次`**（双文件并发 500 次耗时 <30 ms，**0 Gen0 GC**，CPU `< 0.01%`） |
| 进程调度优先级 / Process Priority | `BelowNormal`（绝不与游戏争抢 CPU 时间片） |
| 运行时依赖 / Runtime Dependencies | Windows 10/11 原生内置 .NET Framework 4.x（仅 `mscorlib / System / System.Drawing / System.Windows.Forms`，零第三方库） |

---

## 自行编译 / Build from Source

无需安装 Visual Studio，在 Windows 10/11 上打开 PowerShell 直接运行即可：

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

---

## License

[MIT License](LICENSE)
