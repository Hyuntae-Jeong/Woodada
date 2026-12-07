<p align="right">🌐 <b>English</b> · <a href="README.ko.md">한국어</a></p>

<div align="center">

<img src="app/docs/icon.png" alt="Woodada icon" width="128" height="128">

<h1><b>Woodada</b></h1>

**A cat that gets the zoomies on your taskbar**

The busier your computer gets, the faster the cat runs.

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white) ![macOS](https://img.shields.io/badge/macOS-12%2B-000000?logo=apple&logoColor=white) ![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white) ![Avalonia](https://img.shields.io/badge/UI-Avalonia-8B44AC) ![License](https://img.shields.io/badge/License-MIT-yellow.svg)

<br>
<img src="app/docs/demo.gif" alt="Woodada cats running across the taskbar" width="100%">

<br><br>

<!-- 앱 아이콘처럼 왼쪽 검정(Windows)·오른쪽 크림(macOS) 반반 버튼. 두 링크 사이에 공백이 없어야 한 알약처럼 붙는다. -->
<a href="https://github.com/Hyuntae-Jeong/Woodada/releases/latest/download/Woodada.exe"><img src="app/docs/download-windows.svg" alt="Download for Windows" height="64"></a><a href="https://github.com/Hyuntae-Jeong/Woodada/releases/latest/download/Woodada-mac-arm64.dmg"><img src="app/docs/download-macos-en.svg" alt="Download for macOS (Apple Silicon)" height="64"></a>

On an Intel Mac? Grab [this one](https://github.com/Hyuntae-Jeong/Woodada/releases/latest/download/Woodada-mac-x64.dmg) instead.

</div>

<br>

## 🐈 What it does

- 🏃 **Runs faster when your computer is busy** — A CPU cat and a memory cat dash back and forth along your taskbar (or the Dock on a Mac).
- 🐟 **Earn fish as they run** — The more they run, the more fish you collect. Spend fish on new colors and new friends.
- 🎨 **Make it yours** — Pick from 20 colors for each cat and change its size.
- 🎰 **Cat Gacha** — Save up fish and try your luck for a special cat.
- 📏 **How far did it run today?** — Distance is based on your monitor's real size, so you'll see things like "1.2 km today".
- 🪶 **Stays out of your way** — Clicks pass right through the cats to the window underneath, they hide on their own in full-screen apps like games or presentations, and you can keep them out of screenshots and screen sharing.
- 🔄 **Always up to date** — Updates itself when a new version comes out.

<p align="center">
  <img src="app/docs/settings-en.png" alt="Woodada settings — choosing cat colors and special skins" width="600">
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

### 🎄 Christmas limited (Dec 1–31)

Not in the gacha: get them from the **Limited** tab for 500 fish each.

| | Cat | What it looks like |
|:-:|---|---|
| ★★★ | **Santa Cat** | Wears a Santa suit and tosses gift boxes from its sack. The busier it gets, the more it tosses |
| ★★★ | **Rudolph Cat** | Its red nose lights the way and blinks when busy, and music notes float up from the bell |

Put Rudolph on one cat and Santa on the other, and Rudolph pulls Santa in a sled — sometimes it even takes off into the sky.

A dachshund and a rabbit will be joining the run soon. 🐕 🐇

<br>

## 📥 Install

### Windows

1. Use the **Windows** button above to download `Woodada.exe`.
2. Put it somewhere handy, like your desktop, and double-click it. There's nothing to install.
3. The cats show up on your taskbar. Click the cat icon in the system tray (bottom right) to open the settings.

> [!TIP]
> If you see a "Windows protected your PC" message, click **More info → Run anyway**.
> Automatic updates won't work if you keep the app in a folder that needs admin rights, like `Program Files`.

### macOS

1. Use the **macOS** button above to download the `.dmg`. (Intel Macs: use the link under the button.)
2. Open the `.dmg` and drag Woodada into your Applications folder.
3. Launch it and the cats show up on your Dock. Open the settings from the cat icon in the menu bar.

> [!TIP]
> If macOS says the app is from an "unidentified developer" the first time you open it, go to **System Settings → Privacy & Security** and click **Open Anyway**. You only need to do this once.

<br>

## 💬 FAQ

<details>
<summary><b>Can it start when I turn on my computer?</b></summary>

<br>

Yes. Turn on **Start with Windows** (or **Open at Login** on a Mac) from the tray or menu bar icon.
</details>

<details>
<summary><b>How do I update it?</b></summary>

<br>

You don't have to. Every time the app starts, it checks for a new version and swaps it in on its own.
</details>

<details>
<summary><b>I have more than one monitor.</b></summary>

<br>

Pick which monitor the cats run on in the **General** tab of the settings. They follow your taskbar whether it's at the top, bottom, left, or right.
</details>

<details>
<summary><b>I hide the Dock on my Mac.</b></summary>

<br>

If the Dock is hidden or on the side of the screen, the cats run along the bottom of the screen instead.
</details>

<details>
<summary><b>How do I uninstall it?</b></summary>

<br>

- **Windows** — Quit from the tray icon, then delete `Woodada.exe`. To erase your records too, delete the `%APPDATA%\Woodada` folder.
- **macOS** — Quit from the menu bar icon, then move Woodada from your Applications folder to the Trash. Your records are in `~/Library/Application Support/Woodada`.
</details>

<br>

## 🙏 Credits

The cat sprites come from [RunCat365](https://github.com/runcat-dev/RunCat365) (runcat-dev, Apache License 2.0).
The dachshund and rabbit were hand-drawn to match the cat's style.
The special skins (Flash, Ghost, Glitch, Yarn, Sticker, Ice, Kittens, Neon, Portal, Angel-Devil, Santa, Rudolph) are original effects designed on top of these cat sprites.

## 📄 License

Woodada is free and open source under the [MIT License](LICENSE), with two exceptions.

- **The cat sprites** follow their original license (Apache License 2.0, [`app/src/Woodada/Assets/RunCat/LICENSE`](app/src/Woodada/Assets/RunCat/LICENSE)).
- **The special skin designs** are not covered by the MIT License. You're free to use them in official releases, but copying them into other products or distributing modified versions needs permission. The covered files and terms are in [`app/src/Woodada/Sprites/Skins/LICENSE`](app/src/Woodada/Sprites/Skins/LICENSE).
