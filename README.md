<p align="right">🌐 <b>English</b> · <a href="README.ko.md">한국어</a></p>

<div align="center">

<img src="app/docs/icon.png" alt="Woodada icon" width="128" height="128">

<h1>Woodada Multi-Monitor</h1>

**One cat. Multiple monitors. Endless zoomies.**

The busier your computer gets, the faster your cat runs — now across all your monitors.

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D4?logo=windows&logoColor=white) ![.NET](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?logo=dotnet&logoColor=white) ![Avalonia](https://img.shields.io/badge/UI-Avalonia-8B44AC) ![License](https://img.shields.io/badge/License-MIT%20%2B%20asset%20exceptions-yellow) [![Upstream](https://img.shields.io/badge/Upstream-Woodada-24292f?logo=github)](https://github.com/Hyuntae-Jeong/Woodada)

An unofficial community fork of [Woodada](https://github.com/Hyuntae-Jeong/Woodada) by Hyuntae Jeong, enhanced by [mybrainz-git](https://github.com/mybrainz-git).

<img src="app/docs/demo.gif" alt="Original Woodada taskbar animation" width="100%">

<sub>Original Woodada demo — illustrates the inherited features, not the new multi-monitor mode.</sub>

<br><br>
<a href="https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/download/mm-v1.1.0/Woodada-MultiMonitor-v1.1.0-win-x64.zip"><img src="app/docs/download-windows.svg" alt="Download Windows x64 v1.1.0" height="64"></a>

[v1.1.0 release notes](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/tag/mm-v1.1.0) · [Latest release](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/latest) · [Source code](https://github.com/mybrainz-git/Woodada-MultiMonitor) · [Original Woodada](https://github.com/Hyuntae-Jeong/Woodada)

</div>

> [!NOTE]
> **v1.1.0 released — December 10, 2026.** Includes the upstream Christmas update (`8a84394`) and a self-contained Windows x64 build with .NET runtime 10.0.16. All 110 automated checks passed, and the app was manually verified on a Windows 11 four-monitor setup with mixed portrait and landscape displays. Applicable licenses and end-user terms are included in the distribution.

## ✨ What's new in this fork

### 🖥️ Run across all monitors

The original Woodada lets you select one monitor. This fork adds an **All monitors** mode so that each CPU or memory cat can run across the entire horizontal monitor arrangement and back again.

- Uses real desktop coordinates rather than Windows display numbers.
- Supports mixed portrait and landscape layouts, negative coordinates and different screen heights.
- Hands the same runner to the next monitor, reversing direction only at the outer ends of the route.
- Keeps single-monitor mode, per-monitor distance calculation and full-screen hiding behavior.
- Refreshes the route as connected displays change.

```text
 [Monitor 4] ↔ [Monitor 3] ↔ [Monitor 1] ↔ [Monitor 2]
      leftmost                              rightmost
```

Example tested layout: two portrait displays and two landscape displays. On monitors with different taskbar heights, the cat transfers to the next runway rather than performing a continuous vertical jump animation.

<p align="center">
  <img src="app/docs/settings-multimonitor.png" alt="Woodada Multi-Monitor General settings with All monitors selected and four displays listed" width="691"><br>
  <sub>Actual R3 screenshot (Korean UI): General → Monitor → All monitors (left ↔ right). Individual monitors remain selectable.</sub>
</p>

### ⚡ Better Windows CPU utilization monitoring

This fork uses the Windows **Performance Data Helper (PDH)** API, prioritizing `% Processor Utility` from `Processor Information(_Total)` instead of relying only on the legacy `GetSystemTimes` CPU-time ratio.

- Processor Utility is the default; Processor Time remains selectable.
- English counter paths work without localized counter names on Korean and other Windows installations.
- If the preferred counter is unavailable, the alternate PDH counter and then `GetSystemTimes` are used. Failed PDH queries are retried.
- The tray tooltip identifies the CPU measurement source. Usage passed to the runner is limited to 0–100%.
- The original speed curve, memory sampling and reward calculation are preserved.

On the developer's Windows 11 laptop (AMD Ryzen 7 PRO 4750U, 8 cores / 16 threads), a 30-sample diagnostic recorded a mean of 1.50% using PDH Processor Time and 28.43% using PDH Processor Utility. Switching to Utility resolved the observed slow-running behavior in a subsequent manual test. These are measurements from one machine, not a guarantee of exact Task Manager parity on every Windows version.

| Feature | Original Woodada | Multi-Monitor |
|---|---|---|
| Monitor selection | One monitor | One or all monitors |
| Horizontal route | Single screen | Entire left-to-right monitor arrangement |
| Windows CPU sampling | GetSystemTimes | PDH Utility / Time, legacy fallback |
| CPU source in tray tooltip | — | Available |
| Memory cats, customization and rewards | Available | Retained |
| Existing user data | `%APPDATA%\Woodada` | Same location |
| Automatic updates | Official releases | Disabled in all fork builds |

## 🐈 What it does

- 🏃 **Runs faster when your computer is busy** — CPU and memory cats run along the taskbar according to resource usage.
- 🐟 **Earn fish as they run** — Collect fish and spend them on colors and new friends.
- 🎨 **Make it yours** — Choose from 20 colors for each cat and adjust its size.
- 🎰 **Cat Gacha** — Save fish and try your luck for a special cat.
- 📏 **Track running distance** — Distance is calculated from the monitor's physical pixel size when available; otherwise an estimate is used.
- 🪶 **Stays out of your way** — Click-through overlays, full-screen hiding and optional capture exclusion remain available.

<p align="center">
  <img src="app/docs/settings-en.png" alt="Original Woodada settings" width="600"><br>
  <sub>Original settings screenshot; the R3 Monitor selector adds the All monitors option.</sub>
</p>

### 🎰 Special cats from the Cat Gacha

| | Cat | What it looks like |
|:-:|---|---|
| ★★ | **Ghost Cat** | Floats along with a see-through body |
| ★★ | **Neon Cat** | Its outline glows like a neon sign and flickers now and then. The busier it gets, the brighter it glows |
| ★★★ | **Flash Cat** | Leaves afterimages and sparks behind. The faster it runs, the longer the trail |
| ★★★ | **Yarn Cat** | Kicks a ball of yarn as it runs. Two cats wearing it pass one ball back and forth |
| ★★★ | **Sticker Cat** | Runs as a sticker and decorates its trail with stickers. The busier it gets, the more it sticks |
| ★★★★ | **Glitch Cat** | Every now and then it flickers like a broken screen |

The original project also includes dachshund and rabbit artwork. 🐕 🐇

> Special skins are inherited from the original project and remain subject to their separate license. The fork does not claim ownership of those designs.

### 🎄 Christmas limited — December 1–31, 2026

Santa and Rudolph are available from the **Limited** tab for 500 fish each during December 2026 (local PC time). Purchased skins remain usable after the sale.

- **Santa Cat:** tosses gifts more frequently under higher load.
- **Rudolph Cat:** glowing red nose and musical notes from the bell.
- **Sled team:** wear both skins to ride together, with occasional flight and snowfall. The multi-monitor mode routes the entire team using Rudolph's position; parts of the sled may be clipped at display edges. On a real four-monitor Windows setup the feature was tested. Click **Riding** to dismount and **Ride the sled** to reunite them without changing skins. The preference is saved across restarts.

Upstream skin availability rules remain unchanged, including unreleased skins.

## 📥 Getting started

### Windows x64

1. Download the [Windows x64 ZIP](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/download/mm-v1.1.0/Woodada-MultiMonitor-v1.1.0-win-x64.zip), verify its SHA-256 checksum from the [release page](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/tag/mm-v1.1.0), and extract all files. Review the included licenses and end-user terms.
2. Quit any existing Woodada instance using the tray menu.
3. Run `Woodada.exe` from a folder you control. The self-contained build includes its .NET runtime.
4. Open settings from the cat icon in the Windows system tray.
5. Go to **General → Monitor → All monitors (left ↔ right)**. Select an individual monitor instead to use the original behavior.

> [!TIP]
> Arrange the displays in Windows **Settings → System → Display** first. Woodada follows their desktop coordinates, not their display numbers. If Windows flags an unsigned build, verify its source and integrity before deciding whether to run it.

### CPU measurement mode

Utility is used by default when `cpu_mode.txt` is missing, empty or invalid. To explicitly select a mode, quit Woodada, create a plain-text `cpu_mode.txt` alongside `Woodada.exe` containing either `utility` or `time`, then restart the app. Hover over the tray icon to see the active data source. Short-term differences from Task Manager are expected because sampling intervals and metrics may differ.

## 🛠️ Build from source

Run the following in PowerShell on Windows with Git and the .NET 10 SDK installed. The project sets its version in `Woodada.csproj`.

```powershell
git clone https://github.com/mybrainz-git/Woodada-MultiMonitor.git
cd Woodada-MultiMonitor

dotnet publish app/src/Woodada/Woodada.csproj -c Release -r win-x64 --self-contained true -o dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none
```

Output: `dist/Woodada.exe`. Upstream automatic updates are disabled regardless of version. The application targets .NET 10 LTS. The upstream skin-preview tools are preserved as-is and are not part of this Windows build. Public distribution remains subject to the original asset licenses.

### Tests

```powershell
dotnet run --project app/tests/Woodada.RouteTests/Woodada.RouteTests.csproj -c Release
dotnet run --project app/tests/Woodada.CpuTests/Woodada.CpuTests.csproj -c Release
dotnet run --project app/tests/Woodada.IntegrationTests/Woodada.IntegrationTests.csproj -c Release
```

v1.1.0 passed 24 multi-monitor, 57 CPU monitoring and 29 integration checks (110 total), and was manually verified on a Windows 11 four-monitor setup, including sleigh boarding and dismounting. Rerun these tests before packaging future revisions.

## 💬 FAQ

<details>
<summary><b>Can it start when I turn on my computer?</b></summary>

Yes. Enable **Start with Windows** from the tray menu. If you move the executable, refresh this setting from the new location.
</details>

<details>
<summary><b>How do I update it?</b></summary>

All fork builds disable the original automatic updater. Check this fork for changes, close the running instance and replace the executable with a verified newer build. Do not assume the upstream binary contains the fork's changes.
</details>

<details>
<summary><b>Will my existing cats, fish and records be kept?</b></summary>

Release builds use the same `%APPDATA%\Woodada` folder as the original app. Back it up before switching builds. The original and fork also share the release-build single-instance lock, so close one before starting the other.
</details>

<details>
<summary><b>Does it support macOS?</b></summary>

The original project supports macOS, but the all-monitor mode and PDH changes in this fork are Windows-specific. For official macOS builds, visit [upstream releases](https://github.com/Hyuntae-Jeong/Woodada/releases).
</details>

<details>
<summary><b>How do I uninstall it?</b></summary>

Disable Start with Windows if enabled, quit from the tray and delete the executable. Only delete `%APPDATA%\Woodada` if you also intend to erase settings, fish and running records; it is shared with the original release build.
</details>

## 🙏 Credits

- **Original application, UI and special skin effects:** [Hyuntae Jeong / Woodada](https://github.com/Hyuntae-Jeong/Woodada).
- **Multi-monitor navigation and Windows CPU monitoring enhancements:** [mybrainz-git](https://github.com/mybrainz-git).
- **Cat sprites:** [RunCat365](https://github.com/runcat-dev/RunCat365) by runcat-dev (Apache License 2.0).
- **Dachshund and rabbit sprites:** hand-drawn for the original Woodada project.

Thanks to the original author for sharing Woodada and making this contribution possible.

## 📄 License

The original MIT license and asset-specific notices remain in effect. This is an unofficial fork, not an official Woodada release.

- **General source code:** [MIT License](LICENSE).
- **Cat sprites:** [Apache License 2.0](app/src/Woodada/Assets/RunCat/LICENSE).
- **Special skin designs and covered effects:** [separate copyright notice](app/src/Woodada/Sprites/Skins/LICENSE), not MIT. GitHub forking, contribution by pull request, and screenshots or recordings to introduce Woodada are permitted as described there. Other uses or distribution involving the covered material may require prior written permission from the copyright holder. Public modified binaries containing these materials must not be distributed without the necessary permission.

Please preserve all original copyright and license notices.
