# Разработка BatteryBar

[← README](../README.md)

## Сборка и запуск

Нужен [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet run --project BatteryBar.csproj
```

Собрать Release и обновить установленную копию в `%LOCALAPPDATA%\Programs\BatteryBar` (на неё указывает автозапуск; запущенное приложение перезапустится):

```bash
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

Перерисовать иконку приложения (`assets/BatteryBar.ico`): `tools\make-icon.ps1`.

### Релиз

Версия берётся из `<Version>` в `BatteryBar.csproj`. Собрать установщик и портативную версию в папку `dist/<версия>` (нужен [Inno Setup 6](https://jrsoftware.org/isinfo.php): `winget install JRSoftware.InnoSetup`):

```bash
powershell -ExecutionPolicy Bypass -File tools\release.ps1
```

К релизу на GitHub прикладываются все три файла из `dist/<версия>`: установщик, портативный архив и `SHA256SUMS.txt`. По файлу с суммами программа сверяет обновление, когда API GitHub исчерпало лимит запросов; без него в этом случае обновление не установится.

Сценарий установщика — `installer\BatteryBar.iss` (сохранять в UTF-8 с BOM, иначе русские строки испортятся). Портативный режим включается файлом-меткой `portable` рядом с exe: тогда настройки и журнал пишутся в папку `data` рядом с программой.

### Ключи запуска

| Ключ | Что делает |
|---|---|
| `--settings` | сразу открыть окно настроек |
| `--report` | сразу открыть окно «Устройство не определилось?» |
| `--menu` | сразу открыть меню трея у курсора |
| `--list-hid` | записать все HID-устройства в `%LOCALAPPDATA%\BatteryBar\hid-devices.txt` и выйти |

Журнал: `%LOCALAPPDATA%\BatteryBar\log.txt`. Настройки: `settings.json` там же.

## Как устроено

| Файл | Назначение |
|---|---|
| `src/TrayApp.cs` | точка сборки: иконка в трее, меню, окна, опрос, отрисовка |
| `src/BatteryMonitor.cs` | опрос модулей в фоне, сглаживание пропусков, скрытие выключенных устройств, дубли |
| `src/TaskbarLocator.cs` | находит панели задач и через UI Automation — кнопки `WidgetsButton` и `StartButton`, считает свободное место (горизонтальная и вертикальная панель) |
| `src/OverlayWindow.cs` | прозрачное дочернее окно панели задач (`UpdateLayeredWindow`), не перехватывает мышь и фокус |
| `src/DeviceTrayIcons.cs` | иконки устройств в трее с постоянными uID |
| `src/TrayMenu.cs` | меню трея (WPF ContextMenu с темой Fluent) |
| `src/SettingsWindow.xaml`, `src/ReportWindow.xaml` | окна настроек и отчёта (WPF, тема Fluent .NET 10) |
| `src/DeviceReport.cs` | сбор обезличенного отчёта и ссылка на заявку GitHub |
| `src/L.cs` | строки интерфейса на русском и английском |
| `src/Providers/*` | по модулю на семейство устройств |

### Модули устройств

| Модуль | Протокол |
|---|---|
| `LogitechProvider` | HID++ 2.0: фичи 0x1004 / 0x1000 / 0x1001 / 0x1F20; ошибка «недоступно» приходит короткими отчётами — слушаем обе коллекции |
| `RazerProvider` | feature-отчёт 90 байт, команды 0x07/0x80 и 0x07/0x84 (по OpenRazer) |
| `HeadsetsProvider` | таблица моделей SteelSeries / HyperX / Corsair (по HeadsetControl) |
| `HyperXProvider` | HyperX Cloud III Wireless, отчёт 0x66 (по HyperHeadset) |
| `ZornherProvider` | ZH870: команда 0x20 через MI_03; зарядка распознаётся по устойчивому скачку процента |
| `DualSenseProvider`, `DualShock4Provider` | байт статуса во входном отчёте (по драйверу Linux hid-playstation) |
| `XboxProvider` | Windows.Gaming.Input |
| `CompxMouseProvider` | мыши CompX (ресиверы 3554, 373B): по коллекции FF02:0002 с отчётами 17 байт, отчёт 0x08, команда 0x04 |
| `LamzuProvider` | LAMZU Maya X: feature-отчёт 65 байт, команда 0x83 на коллекции FFFF:0000 (как LAMZU Aurora) |
| `AirPodsProvider` | Bluetooth-реклама Apple (Proximity Pairing, по OpenPods), только пока AirPods подключены |
| `BluetoothProvider` | свойство Windows `DEVPKEY_Bluetooth_Battery`; общий модуль, уступает специализированным |

Важно: HeadsetControl работает через hidapi, которая на Windows отбрасывает нулевой номер отчёта в начале ответа, а HidSharp его оставляет — у моделей без номера отчёта индексы байтов ответа здесь на 1 больше.

### Правило безопасности

Команды отправляются только устройствам, точно опознанным по VID/PID (и, где нужно, по названию и интерфейсу), и только команды чтения. Остальные устройства BatteryBar не трогает.

## Как добавить новое устройство

1. Узнайте VID, PID и интерфейсы: `BatteryBar.exe --list-hid` или отчёт из окна «Устройство не определилось?».
2. Если у производителя есть программа, показывающая заряд, — послушайте ответы на служебных интерфейсах (входные отчёты приходят всем, кто читает канал) или запишите трафик через Wireshark + USBPcap.
3. Добавьте модель в подходящий модуль, например строку в таблицу `Models` в `src/Providers/HeadsetsProvider.cs`, или новый модуль, реализующий `IBatteryProvider`, и зарегистрируйте его в `TrayApp`.
4. Проверьте на устройстве: заряд, зарядку, выключение и сон.


## Проверки совместимости

Команда `dotnet run --project tests/ReceiverChecks.csproj -c Release` проверяет ответы приёмников, свободное место на панели и переключение между панелью и треем.

Перед стабильным выпуском 0.3.0 проверьте установщик и Portable на чистых Windows 10 LTSC 2019, Windows 10 22H2 и Windows 11 без установленного Desktop Runtime. Проверьте обновление с 0.2.10 с сохранением настроек. Сравните показания одного устройства в блоке и трее.

- Windows 10. Проверьте горизонтальную и вертикальную панель, поиск, закреплённые приложения, дополнительный монитор и масштаб 100–200 %. Блок должен находиться между приложениями и областью уведомлений.
- Windows 11. Проверьте выравнивание кнопок слева и по центру, виджеты и второй монитор.
- Обе системы. Заполните панель окнами, затем освободите место. Проверьте временные значки в трее и возврат блока. Повторите после перезапуска Проводника, проверьте автоскрытие и режимы отображения.
