<p align="center">
  <img src="assets/icon-preview.png" width="96" alt="BatteryBar icon">
</p>

<h1 align="center">BatteryBar</h1>

<p align="center">
  Battery levels of your wireless mouse, keyboard, headset and gamepads on the Windows 10 and 11 taskbar.
</p>

<p align="center">
  <a href="README.md"><img src="docs/flags/ru.svg" height="14" alt=""> Русский</a>
  &nbsp;·&nbsp;
  <img src="docs/flags/gb.svg" height="14" alt=""> <b>English</b>
</p>

<p align="center">
  <img src="docs/screenshots/taskbar.png" alt="BatteryBar on the taskbar: keyboard 69%, mouse 98% (charging), headset 86%, DualSense 85%, Xbox controller 96%">
</p>

## Features

- **On the taskbar, next to the weather.** A compact block with an icon and percentage for every device. Works with the taskbar at the bottom or on the side, on one or all monitors.
- **Or in the tray.** Each device can get its own tray icon with the charge level — or use both at once.
- **Charging and low battery at a glance.** A green bolt while charging; the percentage turns red at 20% and below.
- **Devices come and go automatically.** A device appears when it is turned on and disappears when it is turned off. A sleeping mouse keeps its last known level instead of blinking.
- **Make it yours.** Six positions on the taskbar (after the weather, next to Start, after the apps, next to the tray, or centered), a space or a line between devices, device order by dragging — right on the taskbar or in Settings — your own device names and icons, the charge as a number or a battery with bars, and the size of icons and text. Devices appear and disappear with a smooth animation.
- **Several gamepads.** Gamepads are labelled PS / PS4 / XB, with a number if you have two of the same kind.
- **Windows 11 look.** Settings window and tray menu in the native Fluent style, light or dark — follows your Windows theme.
- **English and Russian.** Picks your system language by default.
- **Starts with Windows**, if you want it to.
- **The tray icon can be hidden** — then launching BatteryBar again opens Settings.
- **One-click updates.** A red dot on the tray icon tells you a new version is out; install it right from Settings.

## Tray icons

Instead of the taskbar block (or together with it), every device can get its own tray icon: the device glyph and a battery bar. The bar is green while charging and red when low; the exact percentage is in the tooltip.

<p align="center">
  <img src="docs/screenshots/tray.png" width="516" alt="Tray icons: keyboard, mouse, headset, PS and Xbox controllers with battery bars">
</p>

## Settings window

<p align="center">
  <img src="docs/screenshots/settings-en.png" width="460" alt="Settings window">
</p>

## Supported devices

| Devices | Status |
|---|---|
| Logitech mice and keyboards (Lightspeed, Unifying, Bolt receivers and cable) | ✅ tested with PRO X Superlight 2 |
| HyperX Cloud III Wireless | ✅ tested |
| Xbox controllers (adapter, Bluetooth, USB) | ✅ tested |
| DualSense / DualSense Edge (USB, Bluetooth) | ✅ tested |
| AirPods and Beats | ✅ tested with AirPods Pro 2 |
| Zornher ZH870 keyboard | ✅ tested |
| DualShock 4 | 🧪 should work |
| Razer wireless mice, including through the Mouse Dock Pro | ✅ tested with Basilisk V3 Pro and with Cobra Pro on a Mouse Dock Pro |
| CompX-based mice: LAMZU TORN and Atlantis, VXE R1, VGN, io Ergo, Lunacy and others (receiver and cable) | 🧪 should work |
| LAMZU Maya X mouse (8K receiver, 1K receiver and cable) | ✅ tested with Maya X on the 8K receiver and over the cable |
| Attack Shark X11PRO V2 and Furycube G11 (`1D57:FA60`) | 🧪 experimental support via 2.4 GHz receiver |
| Logitech G435 (`046D:0ADF` only) | 🧪 approximate level based on battery voltage |
| Razer keyboards and headsets | 🧪 should work |
| Razer Barracuda X (`1532:054E`, `1532:0550`, `1532:0552`) and MCHOSE K7 Ultra (`3837:4150`) | 🧪 experimental support via 2.4 GHz USB receiver |
| AULA keyboards with a 2.4G receiver (F75, F87, AU75 and others) | ✅ tested with AU75 |
| Akko and MonsGeek keyboards with a 2.4G receiver (including magnetic ones such as Akko 5075 V5 TMR) | ✅ tested with MonsGeek |
| Rongyuan, SONiX (including AJAZZ AK820 Pro), ASUS ROG / TUF mice and keyboards | 🧪 selected revisions |
| Glorious, LAMZU, WLMOUSE, Hitscan, VGN, Keychron, MCHOSE, Incott and CompX mice | 🧪 selected revisions |
| JBL Quantum, Jabra Link 390, Corsair Bragi and Razer Nari headsets | 🧪 selected revisions |
| [USB IDs and limitations, in Russian](docs/receivers.md) | 295 VID/PID pairs in the new 0.4.0 module |
| SteelSeries Arctis Nova 7 / 7P / 7X, Nova 5, Nova Pro Wireless, Arctis 7 / 7+ / 1 / 9 / Pro | 🧪 should work |
| HyperX Cloud III S Wireless, Cloud Alpha Wireless, Cloud II Wireless, Cloud Flight | 🧪 should work |
| Corsair Void and related headsets | 🧪 should work |
| Logitech G headsets (G535, G733, PRO X and others) | 🧪 should work |
| Any Bluetooth device whose battery Windows shows in Settings | 🧪 should work |

🧪 — implemented from public protocol descriptions but not yet confirmed on real hardware. If it works (or doesn't) for you, please let us know.

### Your device isn't detected or doesn't work correctly?

Open **Settings → Device not detected or not working correctly?**, check the device (several are fine — for example, a mouse and its receiver or dock) and press **Send to GitHub**. A pre-filled issue opens in your browser — you see the whole report before sending. It contains only technical device IDs: no serial numbers and no personal names.

<p align="center">
  <img src="docs/screenshots/report-en.png" width="460" alt="Device not detected or not working correctly window">
</p>

## Installation

Download the latest version from [Releases](../../releases/latest) — pick one:

- **`BatteryBar-…-Setup.exe` — installer.** Installs for the current user (no admin rights needed), adds a Start menu shortcut and, optionally, starts with Windows. Uninstall it as usual in **Settings → Apps**.
- **`BatteryBar-…-Portable.zip` — portable.** Unpack anywhere, even to a USB stick, and run `BatteryBar.exe`. Settings are kept next to the program in the `data` folder.

Both the installer and the portable package include .NET 10 LTS. No separate runtime installation is needed.

Click the BatteryBar tray icon to open the settings. You can hide the icon — then launching BatteryBar again (for example, from the Start menu) opens the settings.

**BatteryBar 0.4.3** targets Windows 11 and Windows 10 x64 from version 1809 (build 17763). Classic taskbar support on Windows 10, including LTSC 2019, is experimental. The block defaults to the area before the tray on Windows 10. If the taskbar is unavailable or has no space, battery levels temporarily appear in the tray. The block returns automatically when space becomes available.

### Tray icons are hidden?

Windows 11 hides new tray icons under the ^ arrow. To keep them visible, open **Windows Settings → Personalization → Taskbar → Other system tray icons** and turn on the ones you need, or simply drag an icon from under the arrow onto the taskbar.

## Privacy

BatteryBar works on your computer: no accounts, no telemetry. It only reads battery information from your devices and sends them nothing but read-only battery queries — and only to devices it recognises exactly.

It goes online in two cases:
- **update check** — after start and every 12 hours it asks GitHub for the latest version number. Nothing about you or your devices is sent. Automatic checks can be turned off in Settings;
- when you press **Send to GitHub** or **Suggest an improvement** yourself — a page opens in your browser.

## For developers

Building from source, project structure and how to add support for a new device: [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).

Device protocols are based on the public descriptions from [HeadsetControl](https://github.com/Sapd/HeadsetControl), [HyperHeadset](https://github.com/LennardKittner/HyperHeadset), [OpenRazer](https://github.com/openrazer/openrazer), [OpenPods](https://github.com/adolfintel/OpenPods) and [Solaar](https://github.com/pwr-Solaar/Solaar); the code is written from scratch.
