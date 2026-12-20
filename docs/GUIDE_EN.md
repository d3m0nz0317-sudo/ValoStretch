# ValoStretch v4.5 — Full Visual Setup Guide (English)

> **Tip:** Click **`● Setup Check`** in the bottom bar → **Open Visual Guide** (or tray right-click → Visual Guide) and ValoStretch automatically detects your GPU vendor, hybrid laptop setup, monitor tier (including Ultrawide), multi-monitor layout, and Windows DPI to highlight **the exact steps for your PC** in your browser! You can also double-click **`使用教程（双击打开）.html`** in the extracted folder directly.

> If you play VALORANT (Global / Riot Client or CN WeGame) on true stretched 4:3 / 5:4 (e.g. `1280×960`, `1440×1080`, `1920×1440`), this guide walks you through a **one-time 5-minute setup** so you never have to manually toggle back to `1280×882` / `1568×1080` between matches again.

---

## Table of Contents

- [1. Download & Install](#1-download--install)
- [2. Enable GPU Full-Screen Scaling (Required)](#2-enable-gpu-full-screen-scaling-required)
- [3. Add Custom Resolutions (1080p / 1440p / 1600p / 4K Chart)](#3-add-custom-resolutions-1080p--1440p--1600p--4k-chart)
- [4. First-Time App Setup (4 Simple Steps)](#4-first-time-app-setup-4-simple-steps)
- [5. Daily Automatic Workflow & Hotkeys](#5-daily-automatic-workflow--hotkeys)
- [6. External Monitor & Lobby / In-Match Detection Checklist](#6-external-monitor--lobby--in-match-detection-checklist)
- [7. FAQ & Anti-Cheat Safety Transparency](#7-faq--anti-cheat-safety-transparency)

---

## 1. Download & Install

1. Download `ValoStretch_v4.5.zip` from the **[Latest Release](https://github.com/d3m0nz0317-sudo/ValoStretch/releases/latest)**.
2. **Extract the entire zip** to a normal folder first, then run `ValoStretchSetup.exe`.
   - If Windows SmartScreen pops up ("Windows protected your PC"), click **More info → Run anyway** (standard for unsigned open-source indie tools; you can also inspect every line under `src/` and compile locally via `src/build.ps1`).
3. Use the graphical setup wizard (switch EN / 中文 at the top right):

![Graphical Setup Wizard](../assets/setup-bilingual.png)

4. Launch `ValoStretch` and click **`● Setup Check`** in the bottom bar to run the built-in **6-Point Setup Check** (GPU scaling hint, full-Hz resolution health, `GameUserSettings.ini` lock & crop-sync, PnP monitor status, match log channel, and High-DPI corner-crop check) with 1-click fixes:

![6-Point Setup Diagnostics](../assets/setup-check-bilingual.png)

**What each option does:**
- **Stretched Resolution Health Check**: Scans your monitor on startup and shows whether common stretched modes are created and running at your monitor's max refresh rate.
- **Build locally from source** *(recommended)*: Compiles `ValoStretchHelper.exe` natively on your machine from `src/` using built-in Windows `csc.exe` — no download zone flag, fewer SmartScreen prompts.
- **Bind desktop shortcut: VALORANT** *(recommended)*: Links your desktop VALORANT shortcut (the original `.lnk` is safely backed up and restored automatically on uninstall). Launching VALORANT silently starts ValoStretch in the system tray and exits automatically once both the game and launcher close.
- Click **Install** (or **Update Install**). Total disk footprint in `%LocalAppData%\ValoStretchHelper` is roughly **202 KB**.

---

## 2. Enable GPU Full-Screen Scaling (Required)

Without full-screen scaling, 4:3 resolutions will show black bars on the left and right. Configure this once in your GPU driver:

### NVIDIA (Desktop or Laptop with MUX / External Direct Output)
1. Right-click desktop → **NVIDIA Control Panel**.
2. Go to **Display → Adjust desktop size and position**.
3. Select the **exact monitor you play VALORANT on** at the top.
4. Select **Full-screen** scaling mode.
5. Set **Perform scaling on** to **GPU**, and check **Override the scaling mode set by games and programs**.
6. Click **Apply**.

### AMD Radeon
1. Open **AMD Software: Adrenalin Edition**.
2. Go to **Gaming → Display** (select your gaming monitor).
3. Turn on **GPU Scaling** and set **Scaling Mode** to **Full panel**.

### Intel Integrated Graphics / Intel Arc
1. Open **Intel Graphics Command Center** (or **Intel Graphics Software**) → **Display → General → Scale** → set to **Stretched**.
   - If the Scale option is hidden at native resolution, temporarily switch Windows to a lower mode (e.g. `1280×720`), set Scale to **Stretched**, then switch back to native.
2. To add custom stretched modes on Intel GPUs, use **CRU (Custom Resolution Utility)** (add your Bridge & Target resolutions at max Hz under Detailed/Standard resolutions, click OK, and run `restart64.exe`).
3. ValoStretch v4.5 automatically passes Win32 `DMDFO_STRETCH` on stretched switches so Intel & AMD iGPUs stretch full-panel cleanly.

### Hybrid Graphics Laptops (AMD iGPU Output + NVIDIA dGPU / Intel iGPU + NVIDIA dGPU)
> **Key rule**: In hybrid mode, the **integrated GPU wired to the display (AMD Radeon iGPU or Intel iGPU)** controls full-screen scaling and custom modes — even while NVIDIA RTX renders VALORANT. That is why NVIDIA Control Panel hides the Display tab or ignores scaling changes on hybrid laptops.

- **AMD iGPU Output + NVIDIA dGPU Rendering**: Configure **GPU Scaling + Full Panel** and custom resolutions inside **AMD Software** (or CRU). ValoStretch v4.5 automatically routes Digital Vibrance per display (AMD ADL for the iGPU display, NVIDIA NvAPI for any dGPU-wired external monitor).
- **Intel iGPU Output + NVIDIA dGPU Rendering**: Set **Stretched** in Intel Graphics Command Center and add custom modes via CRU (or enable **Discrete GPU / MUX Switch** in BIOS / OEM software for lower latency and direct NVIDIA display control).

### Laptops with an External High-Refresh Monitor
- Check the display vendor tag shown in ValoStretch Setup or the `More ▾ → Screen` dropdown (`NVIDIA` / `AMD` / `Intel`), then configure scaling and custom resolutions in that exact vendor's driver panel.

---

## 3. Add Custom Resolutions (1080p / 1440p / 1600p / 4K Chart)

VALORANT natively keeps **Windowed Fullscreen → Fill** enabled only when the display aspect ratio is **≥ 1.451**. To use true 4:3 / 5:4 stretched without losing Fill after every match, add a matched **Bridge (Fill-safe)** + **Target (Stretched)** pair sharing the same height or width for fast switching:

![Workflow & Resolution Pairing Guide](../assets/workflow-guide-en.png)

| Native Display Tier | Bridge (Lobby / Fill-safe) | Target (In-Match Stretched) | Aspect | Notes |
| :--- | :--- | :--- | :--- | :--- |
| **Ultrawide 1440p (`3440×1440` / `5120×1440`)** | `2560×1440` or `2096×1440` | `2560×1440` (1-Step) / `1920×1440` | 16:9 / 4:3 | `2560×1440` is usually built-in (1-step stretched on 21:9); use `2096/2560 → 1920×1440` for wider 4:3 |
| **Ultrawide 1080p (`2560×1080` / `3840×1080`)** | `1920×1080` or `1568×1080` | `1920×1080` (1-Step) / `1440×1080` | 16:9 / 4:3 | `1920×1080` stretches full-panel on 21:9 with zero custom modes |
| **Ultrawide 1600p (`3840×1600`)** | `2560×1600` or `2324×1600` | `2560×1600` (1-Step) / `2132×1600` | 16:10 / 4:3 | Full vertical resolution for 1600p ultrawides |
| **1080p (`1920×1080`)** | `1568×1080` | `1440×1080` / `1350×1080` | 4:3 / 5:4 | Best clarity & fastest switch on 1080p |
| **1440p (`2560×1440`)** | `2096×1440` | `1920×1440` / `1800×1440` | 4:3 / 5:4 | Sharp native vertical pixels on 2K |
| **1600p (`2560×1600`)** | `2324×1600` | `2132×1600` | 4:3 | Full vertical height for 16:10 laptops |
| **4K (`3840×2160`)** | `3136×2160` | `2880×2160` | 4:3 | Crisp 4K true stretched |
| **Classic (Any Screen)** | `1280×882` | `1280×960` / `1280×1024` | 4:3 / 5:4 | Classic CS / VALORANT feel on any monitor |

### How to create them
- **NVIDIA**: Open **NVIDIA Control Panel → Change resolution** (pick your gaming display) → **Customize...** → check **Enable resolutions not exposed by the display** → **Create Custom Resolution...**. Enter your Bridge and Target sizes with your **monitor's maximum refresh rate**, click **Test → Yes → OK**, then switch back to your native desktop resolution before closing.
- **AMD**: Open **AMD Software → Display → Custom Resolutions → Create New** and add both resolutions at max refresh rate.
- **If "Customize" is greyed out on NVIDIA**: Disable **DSR - Factors** under *Manage 3D settings*. On DSC displays where driver custom resolutions are locked, you can add them with **CRU (Custom Resolution Utility)** and run `restart64.exe`.

---

## 4. First-Time App Setup (4 Simple Steps)

Launch `ValoStretch` from the desktop and follow the numbered controls below:

![Annotated UI Walkthrough](../assets/annotated-ui-en.png)

1. **Pick your preset (`②`)**: Click **Preset ▾** (or the center blue pill). Available full-refresh pairs are auto-detected — click the pair you just created (e.g. `[1080P] 1568×1080 → 1440×1080`). You can also open **More ▾ (`⑤`)** to manually pick any custom bridge/target resolution with live Hz health tags.
2. **Lock VALORANT config (`④`)**: With VALORANT closed, click **Lock Config** (turns green: **Config Locked**). This sets `GameUserSettings.ini` to **Windowed Fullscreen + Fill + Read-Only** and saves a `.valostretch.bak` backup. If your game lives in a non-standard folder and shows **Locate INI**, click it once to select `GameUserSettings.ini` — ValoStretch will permanently remember the folder for both config locking and match log detection.
3. **Disable Generic PnP Monitor (`⑤` left chip)**: Click **Monitor**.
   - **Single display**: One click toggles it to **Disabled** (green dot). Click again anytime to re-enable.
   - **Multi-monitor / Laptop + External display**: Shows **Monitor ▾** — click to open the list and **disable only the monitor you play VALORANT on**.
4. **Verify Auto Sync (`⑤`, `⑦`)**:
   - Keep **Auto Sync** on (bottom bar).
   - Expand **More ▾** and confirm **Match Auto (`⑦`)** and **Auto Exit** are enabled.
   - On multi-monitor setups, leave **Screen (`⑥`)** on **Auto (Follow Game)** unless you want to pin a specific monitor.
   - *(Optional)* Enable **Vibrance (`⑧`)** if you want automatic GPU Digital Vibrance boost in-game and automatic restore on desktop (off by default with zero GPU DLL loaded).

Close the window (`×`) to minimize it to the tray. Setup is complete.

---

## 5. Daily Automatic Workflow & Hotkeys

Once configured, you don't have to touch the app at all:

1. **Launch VALORANT as usual**: ValoStretch boots silently in the tray (**Zero-UI lazy boot**, ~**3.8 MB** working set) and switches to your Bridge resolution once the game opens so Fill stays intact.
2. **Load into a match**: Kernel-level read-only log polling detects `InGame` and switches automatically to your Target stretched resolution (double beep confirmation, toggleable).
3. **Return to lobby**: Reverts to your Bridge resolution immediately so the next game never loses Fill.
4. **Exit VALORANT**: Restores your native desktop resolution, max Hz, and default vibrance automatically.
5. **Close the launcher**: ValoStretch exits completely with zero background residue.

**Manual Hotkeys (customizable in More ▾):**
- **`F9`**: Manually toggle between Bridge and Target stretched resolution.
- **`F10`**: Instantly restore native desktop resolution.
- **Right-click tray icon**: Switch presets, restore desktop, or reopen the window anytime.

---

## 6. External Monitor & Lobby / In-Match Detection Checklist

If you previously experienced lobby or match transitions not triggering (forcing manual `F9`), **v4.4 resolves the remaining edge cases** and gives you instant visual diagnostics:

1. **Check the top-right status indicator inside ValoStretch while VALORANT is running**:
   - Green **`● Lobby` / `● Agent` / `● In-Game` / `● Log OK`**: Log tracking is active. If switching still doesn't happen, verify **More ▾ → Match Auto** is ON and the target resolution exists on your active gaming display.
   - Amber **`⚠ Locate Log`**: Your game is in a very unusual folder — **click the amber text directly** and select `ShooterGame.log` or `GameUserSettings.ini` once to link it permanently.
   - Amber **`⚠ Log R/O`**: Some FPS tweak guides tell players to mark `ShooterGame.log` or the `Logs` folder Read-Only (or add `-nolog`), which prevents VALORANT from writing match states! **Click `⚠ Log R/O`** and pick the log file — ValoStretch clears the Read-Only attribute automatically.
2. **Keep `Screen` on `Auto (Follow Game)`** on multi-monitor / laptop setups so ValoStretch tracks the largest visible VALORANT render window and restores that monitor's own native max Hz/resolution.
3. **Ensure custom resolutions exist on the external display itself** in NVIDIA/AMD settings (custom modes are per-display).
4. **Dual-client & `ShooterGame_2.log` support**: v4.4 tracks live kernel file-size growth across all non-backup `ShooterGame*.log` candidates (including `ShooterGame_2.log` and dual Riot/WeGame installs) via an 8-layer zero-`OpenProcess` discovery engine (`MuiCache`, `AppCompat`, Firewall rules, Start Menu/Desktop shortcuts, Riot YAML, registry, and shallow drive scan).

---

## 7. FAQ & Anti-Cheat Safety Transparency

### Why does VALORANT only show the top-left corner / appear zoomed in and cropped?
This happens most often on **high-DPI laptops (125%–200% Windows scaling)**, **ultrawide monitors**, or **hybrid/integrated GPUs**. Fix it in 3 quick steps:
1. **Sync Config Lock**: Close VALORANT, open ValoStretch v4.5, and click **Sync Config / Lock Config** if amber — v4.5 fills in any missing video keys, updates stale high-res dimensions to match your current preset, and resets `WindowPosX/Y=0`.
2. **Override High-DPI Scaling (Most Common Fix)**:
   - Right-click `...\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe` → **Properties → Compatibility → Change high DPI settings**;
   - Check **Override high DPI scaling behavior** and set **Scaling performed by** to **Application** → OK → Apply.
3. **Disable Virtual Super Resolution (AMD VSR / NVIDIA DSR)** and verify full-panel scaling is enabled in the **actual display-driving GPU panel** (AMD Software or Intel Graphics Command Center on hybrid laptops).

### Will this get me banned (Vanguard / ACE)?
**No.** ValoStretch is 100% open-source (`src/`), auditable, and strictly zero-intrusion:
- **Zero `OpenProcess` calls**, zero memory reads/writes, zero DLL injection;
- **Zero game window tampering**, zero keyboard/mouse hooks (`SetWindowsHookEx`), zero simulated input (`SendInput`) or macros;
- **Resolution switching** uses standard Windows `ChangeDisplaySettingsEx` (identical to Windows Display Settings);
- **Monitor toggle** uses built-in Windows `pnputil.exe` (identical to Device Manager → Disable device);
- **Match detection** opens `ShooterGame.log` strictly read-only with full share flags (`FILE_SHARE_READ|WRITE|DELETE`) and closes the handle within microseconds — never locks or modifies the file;
- **Digital Vibrance** calls official NVIDIA NvAPI only when manually enabled (zero GPU driver DLL loaded when off).

### Why does my screen briefly flash black when switching?
- Matching the **same height or width AND same refresh rate** between Bridge and Target minimizes switching flicker.
- If it suddenly started flashing black after tweaking Windows services, ensure **`NVIDIA Display Container LS` (`NVDisplay.ContainerLocalSystem`)** is set to Automatic and running — disabling it forces display-side re-sync instead of instant GPU scaling.

### Does it impact FPS or input latency?
**No.**
- Runs at `BelowNormal` CPU priority and never competes with VALORANT;
- Silent tray boot uses **Zero-UI lazy loading** (no window controls, no fonts, no `System.Core`, no `Regex` engine) + post-JIT `K32EmptyWorkingSet`, holding steady at **`~1 MB` working set** and **202 KB** binary size (`80 KB` Setup);
- Idle match-log polling takes **~0.009 ms per check** with **0 GC allocations** (`< 0.01%` CPU).

### How do I completely uninstall and revert everything?
1. *(Optional)* Open ValoStretch → **More ▾ → Restore Game Config**, and click the **Disabled** monitor chip to re-enable your PnP monitor.
2. Run `ValoStretchSetup.exe` and click **Uninstall** — it cleanly restores your original VALORANT desktop shortcut, removes startup entries, and deletes all installed files.
