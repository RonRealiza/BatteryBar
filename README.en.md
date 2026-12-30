<p align="center"><img src="assets/icon-preview.png" width="76" alt=""></p>
<h1 align="center">BatteryBar</h1>
<p align="center"><strong>Battery levels for your mouse, keyboard, headset and controllers on the Windows taskbar</strong></p>
<p align="center">Windows 10 and 11 · x64 · Free · No account required</p>
<p align="center"><a href="README.md">Русский</a>　·　<strong>English</strong></p>

<p align="center"><img src="docs/screenshots/taskbar.png" width="760" alt="Five devices on the taskbar. A green lightning bolt shows that the mouse is charging."></p>

<p align="center"><a href="https://github.com/RonRealiza/BatteryBar/releases/latest"><strong>Download BatteryBar for Windows</strong></a>　·　<a href="releases/v0.5.2.md#english">What's new in 0.5.2</a>　·　<a href="#devices">Compatibility</a></p>

## What's new in 0.5.2

**How much time is left?** Click a taskbar icon to see an estimate based on your current session or previous discharge cycles. You can also hover over a device icon to check the time remaining.

Experimental support is available for **FIFINE HT6, MCHOSE K7 V2 Ultra+, MCHOSE G75 V2 and Razer BlackShark V3 X**. An owner confirmed the Attack Shark R5 Ultra works with its 2.4 GHz receiver. [Changes and limitations](releases/v0.5.2.md#english)

## Get started

1. On the [latest release page](https://github.com/RonRealiza/BatteryBar/releases/latest), choose **Setup.exe** for a per-user installation without admin rights or **Portable.zip** to run from a folder. Both include .NET 10.
2. Run the installer or extract the archive and open `BatteryBar.exe`. Connect a device and allow up to a minute for the first reading.
3. Click a device on the taskbar to open the overview. Click the BatteryBar tray icon or launch the app again to open Settings.

## See all your devices at a glance

<p align="center"><picture><source media="(prefers-color-scheme: light)" srcset="docs/screenshots/overview-en-light.png"><img src="docs/screenshots/overview-en.png" width="390" alt="Mouse forecast based on past cycles and headset estimate based on this session"></picture></p>

The estimate shows **active use remaining** while the device reports that it is discharging.

- **Session** needs at least 20 minutes of use and a drop of three percentage points.
- **History** uses up to five recent cycles when recording is enabled. After two qualifying cycles, you can get an estimate right after restarting. BatteryBar excludes sleep and adjusts for current usage. More filled bars indicate more consistent drain.

### Battery alerts

<p align="center"><img src="docs/screenshots/alert-en.png" width="364" alt="Low battery alert for a mouse at 18%"></p>

Turn on **Battery notifications** in Settings. The default thresholds are 20% and 10%. A separate alert tells you when charging finishes. Sound is optional. Notifications pause during full-screen games.

## Battery history

Enable **Battery history** in Settings and select a device. Choose 24 hours, 7 days or 30 days and hover over the chart to see a reading. Gaps mark periods without data. The chart appears after two readings, usually about 10 minutes apart.

<p align="center"><img src="docs/screenshots/settings-en.png" width="556" alt="Device support status and battery history between charges"></p>

**Between charges** shows the start time, recorded time in use, percentage points consumed and average drain per hour. BatteryBar needs to observe both charging sessions, at least 30 minutes of use and a drop in charge. Gaps longer than 16 minutes are excluded. Try the 7-day or 30-day view if a single day contains too few readings.

Recording is off by default. History stays on this PC for up to 30 days. **Clear** deletes the history of all devices. The screenshots use sample readings.

## Make BatteryBar your own

**Select the gear** next to a device to set alert thresholds, pick a monitor or move it to the tray. **Save** applies the changes and keeps the window open. Click a name or icon to change it, or drag the handle to reorder devices.

<p align="center"><img src="docs/screenshots/device-en.png" width="435" alt="Device settings with low and critical battery sliders, display and visibility options"></p>

Under **Appearance**, try Classic, Compact, Color rings or Large. The preview updates as you adjust spacing, dividers, font and icon size. Choose a ring, a battery gauge or a number, with or without the percent sign. Color by battery level uses each device’s thresholds.

<p align="center"><img src="docs/screenshots/appearance-en.png" width="540" alt="Live taskbar preview showing normal, low and critical battery colors"></p>

Windows 11 offers six positions on the taskbar. You can also use separate tray icons. The interface is available in English, Russian and Spanish.

<p align="center"><img src="docs/screenshots/tray.png" width="258" alt="Device icons with battery bars in the system tray"></p>

<details>
<summary><strong>Hidden icons and taskbar compatibility</strong></summary>

On Windows 11, drag an icon out of the overflow menu into the tray or open **Settings → Personalization → Taskbar → Other system tray icons**.

BatteryBar supports Windows 11 and Windows 10 x64 from version 1809 (build 17763). Classic taskbar support on Windows 10, including LTSC 2019, is experimental. The default position is next to the tray. If the taskbar is unavailable, the tray temporarily shows battery levels.

</details>

<a id="devices"></a>

## Compatibility

BatteryBar reads battery levels over Bluetooth, USB and 2.4 GHz receivers. Support varies by model, hardware revision and firmware. Tested devices include Logitech PRO X Superlight 2, Zornher ZH870, HyperX Cloud III Wireless, AirPods Pro 2 and DualSense.

Open **Settings → Devices → Compatibility catalog** to browse 166 connection profiles for 101 models and families offline. Search by name or VID:PID and check the connection type and revision. Different models can share a USB ID.

<p align="center"><img src="docs/screenshots/catalog-en.png" width="556" alt="MCHOSE receivers in the catalog with links to reports"></p>

<details>
<summary><strong>All device families and test status</strong></summary>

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
| Attack Shark X11 (`1D57:FA60`) | ✅ [confirmed by a user](https://github.com/RonRealiza/BatteryBar/issues/63) |
| Attack Shark X11 (LXDDZ, `1D57:FA60`) | 🧪 [awaiting a reading from the owner](https://github.com/RonRealiza/BatteryBar/issues/102) |
| Attack Shark X11PRO V2 and Furycube G11 (`1D57:FA60`) | 🧪 experimental support via 2.4 GHz receiver |
| Attack Shark R5 Ultra | ✅ [2.4 GHz receiver](https://github.com/RonRealiza/BatteryBar/issues/110) (`373E:0047`) · 🧪 cable (`373E:0046`) |
| FIFINE HT6 (`3142:00C3`) and MCHOSE K7 V2 Ultra+ (`3837:1018`) | 🧪 receiver |
| MCHOSE G75 V2 (`3837:3033`) | 🧪 after keyboard activity, at most once every 10 minutes |
| Razer BlackShark V3 X | 🧪 receiver (`1532:057D`) and cable (`1532:057C`) share one icon |
| Attack Shark X6 (Beken, 2.4 GHz, `1D57:FA60`) | ✅ [confirmed by a user](https://github.com/RonRealiza/BatteryBar/issues/104) |
| IO Nova SE / SE V2, Attack Shark R1, X3 Max, V3 Pro, X11 SE / Pro and X8 Pro | 🧪 passive receiver readings, also USB 1D57:2015 for IO Nova |
| Bloody R72 / R73 / R76 / R77 and AJAZZ AJ139 V2 MC / V3 MC compatible mice | 🧪 select receivers |
| Attack Shark G3 Pro (`1D57:FA60`, marker `0E`) | ✅ [level confirmed](https://github.com/RonRealiza/BatteryBar/issues/68) |
| HECATE G3M Pro, EWEADN S9SE, 2.4G Mouse (`32C2:0064`) | 🧪 2.4 GHz receivers |
| Dark Project HS5 and Attack Shark X98 Pro | 🧪 receivers only, X98 Pro wired level unavailable |
| MCHOSE S9 PRO and Graphite 2 Wireless | 🧪 Graphite 2 requires spontaneous battery reports |
| CIDOO QK75 (`36B0:3002`) | 🧪 VIA with optional PMO fallback in Settings. Awaiting hardware confirmation |
| Logitech G735 and G325 LIGHTSPEED | 🧪 receiver, G325 may report in 10% steps |
| Sony PULSE Explore | 🧪 both earbuds over PlayStation Link, no case level |
| Logitech G435 (`046D:0ADF`) | 🧪 approximate level based on battery voltage |
| Logitech G435 (`046D:0ACB`, from 0.4.5) | 🧪 Select “Check G435 battery” in Settings. Each manual check briefly interrupts audio and microphone. The estimate is kept for 15 minutes. |
| Razer keyboards and headsets | 🧪 should work |
| Razer Barracuda X (`1532:054E`, `1532:0550`, `1532:0552`) and MCHOSE K7 Ultra (`3837:4150`) | 🧪 experimental support via 2.4 GHz USB receiver |
| MCHOSE V9 Turbo+ (`3837:600A`) | 🧪 Automatic battery checks via the receiver |
| Telink Wireless Gaming Keyboard, VGN VXE75 / V2, S99, V98 Pro / V2, N75 Pro, VXE V87, ATK V75X, Rainy 75 | 🧪 Enable 320F:5088 / 5055 polling in Settings. Disable if keys repeat. |
| AULA keyboards with a 2.4G receiver (F75, F87, AU75 and others) | ✅ tested with AU75 |
| Akko and MonsGeek keyboards with a 2.4G receiver (including magnetic ones such as Akko 5075 V5 TMR) | ✅ tested with MonsGeek |
| Rongyuan, SONiX (including AJAZZ AK820 Pro), ASUS ROG / TUF mice and keyboards | 🧪 selected revisions |
| Glorious, LAMZU, WLMOUSE, Hitscan, VGN, Keychron, MCHOSE, Incott and CompX mice | 🧪 selected revisions |
| JBL Quantum, Jabra Link 390, Corsair Bragi and Razer Nari headsets | 🧪 selected revisions |
| SteelSeries Arctis Nova 7 / 7P / 7X, Nova 5, Nova Pro Wireless, Arctis 7 / 7+ / 1 / 9 / Pro | 🧪 should work |
| HyperX Cloud III S Wireless, Cloud Alpha Wireless, Cloud II Wireless, Cloud Flight | 🧪 should work |
| Corsair Void and related headsets | 🧪 should work |
| Logitech G headsets (G535, G733, PRO X and others) | 🧪 should work |
| Any Bluetooth device whose battery Windows shows in Settings | 🧪 should work |

✅ Tested on the listed models. 🧪 Experimental support pending feedback from owners.

</details>

The [USB catalog](docs/receivers.md) lists 298 VID/PID pairs for one of the device modules. Several models may share the same identifier.

### Confirm compatibility

See which devices have verified support in **Settings → Devices**. If the battery level matches your device, select **Confirm compatibility**, enter the model and connection type, then review the public issue before posting it on GitHub.

<p align="center"><img src="docs/screenshots/confirm-en.png" width="410" alt="Compatibility preview for a HyperX Cloud III Wireless headset connected over 2.4 GHz"></p>

### Missing device or incorrect battery level?

Open **Device not detected or not working correctly?** in Settings. Select the device and its receiver, then describe the model and connection. Review the report before clicking **Send to GitHub** to open the issue form in your browser.

<details>
<summary>Preview the device picker</summary>

<p align="center"><img src="docs/screenshots/report-en.png" width="540" alt="Receiver selection, report preview and GitHub issue search"></p>

</details>

[Open issues](https://github.com/RonRealiza/BatteryBar/issues) · [Report a problem or suggest an idea](https://github.com/RonRealiza/BatteryBar/issues/new/choose)

## Privacy and updates

BatteryBar runs locally without accounts or telemetry. The installed version stores settings and logs in `%LOCALAPPDATA%\BatteryBar`. The portable version uses the adjacent `data` folder. BatteryBar checks GitHub for updates at startup and every 12 hours. You can turn automatic checks off. Reports are published only when you submit them on GitHub.

To avoid waking the MCHOSE G75 V2, BatteryBar checks for keyboard activity only while a matching receiver is present. It reads the source device handle and tracks when the keyboard was active. It does not read key codes or typed text.

---

[MIT license](LICENSE) · [Source code](src/) · [Report a problem](https://github.com/RonRealiza/BatteryBar/issues/new?template=new-device-en.yml) · [Suggest an idea](https://github.com/RonRealiza/BatteryBar/issues/new?template=idea-en.yml)
