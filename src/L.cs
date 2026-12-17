using System;
using System.Globalization;

namespace BatteryBar;

internal enum Language { Auto, Russian, English }

/// <summary>
/// Строки интерфейса на русском и английском. В XAML — через {x:Static local:L.Имя}, поэтому класс публичный.
/// Язык применяется к окнам при их открытии; меню и подсказки читают строки каждый раз заново.
/// </summary>
public static class L
{
    /// <summary>true — английский интерфейс.</summary>
    public static bool En { get; private set; }

    internal static void Apply(Language language) => En = language switch
    {
        Language.English => true,
        Language.Russian => false,
        // «Как в системе»: русский для русской, украинской и белорусской Windows, иначе английский.
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is not ("ru" or "uk" or "be"),
    };

    private static string T(string ru, string en) => En ? en : ru;
    public static string Quick => T("Обзор заряда", "Battery overview");
    public static string QuickClick => T("Левый клик в трее открывает обзор заряда", "Left-click a tray icon to open the overview");
    public static string Alerts => T("Уведомления о заряде", "Battery notifications");
    public static string AlertHint => T("При 20%, 10% и после зарядки. Пороги меняются в меню «…» у устройства. В полноэкранных играх уведомления приостанавливаются.",
        "At 20%, 10% and after charging. Adjust thresholds in each device’s … menu. Notifications pause during full-screen games.");
    public static string Sound => T("Звук уведомлений", "Notification sound");
    public static string Sleeping => T("Возможно, спит · последний заряд", "Possibly asleep · last reading");
    public static string Critical => T("Критический заряд", "Critical battery");
    public static string Options => T("Настройки устройства", "Device settings");
    public static string HideDevice => T("Скрыть устройство", "Hide device");
    public static string HideSleeping => T("Скрывать во время сна", "Hide while asleep");
    public static string Muted => T("Отключить уведомления устройства", "Mute this device");
    public static string AlertFull => T("Сообщать о полной зарядке", "Notify when fully charged");
    public static string Hidden => T("Скрыто", "Hidden");
    public static string SaveOptions => T("Сохранить", "Save");
    public static string LevelsHint => T("От 1 до 99%. Критический порог должен быть ниже первого.", "Use 1–99%. The critical threshold must be lower than the first.");
    public static string KeepOffline => T("Оставлять отключённые полупрозрачными", "Dim disconnected devices instead of hiding");
    public static string Inherit => T("Как в общих настройках", "Use global settings");
    public static string PlacementTitle => T("Расположение", "Location");
    public static string FormatTitle => T("Вид", "Format");
    public static string OnlyIcon => T("Значок", "Icon");
    public static string IconPercent => T("Значок и проценты", "Icon and percentage");
    public static string DeviceColor => T("Цвет", "Color");
    public static string ThemeColor => T("Цвет темы", "Theme color");
    public static string PickColor => T("Выбрать…", "Choose…");
    public static string Offline => T("Отключено", "Disconnected");
    public static string Stale => T("Данные устарели", "Last known reading");
    internal static string Detail(DeviceBattery d)
    {
        string radio = T("2,4 ГГц", "2.4 GHz");
        string link = (d.Transport ?? d.Id.Split(':')[0]) switch
        {
            "bt" or "airpods" or "Bluetooth" => "Bluetooth",
            "USB" or "lamzu-usb" or "compx-usb" => "USB",
            "logi" => d.Id.EndsWith("|255", StringComparison.Ordinal) ? "USB" : radio,
            "2.4" or "zh870" or "lamzu" or "compx" or "aula" or "akko" or "hyperx" or "g435" or "xenta" or "ajazz" or "mchose" or "nk" => radio,
            _ => T("Тип связи неизвестен", "Connection unknown")
        };
        if (d.UpdatedUtc == default) return link;
        int minutes = Math.Max(0, (int)(DateTime.UtcNow - d.UpdatedUtc).TotalMinutes);
        string age = minutes == 0 ? T("только что", "just now") : T($"{minutes} мин назад", $"{minutes} min ago");
        return link + " · " + T("обновлено ", "updated ") + age;
    }
    internal static string Estimate(TimeSpan t) => T(
        $"Осталось ≈ {(int)t.TotalHours} ч {t.Minutes} мин", $"≈ {(int)t.TotalHours} h {t.Minutes} min left");
    internal static string Status(DeviceBattery d) => d.Offline ? Offline : d.Stale ? Stale : d.Sleeping ? Sleeping : d.State switch
    {
        ChargeState.Charging => Charging,
        ChargeState.Full => FullyCharged,
        _ when d.Percent <= d.CriticalLevel => Critical,
        _ when d.IsLow => LowBattery,
        ChargeState.Unknown => T("Подключено", "Connected"),
        _ => OnBattery
    };

    // Общее
    public static string Charging => T("Заряжается", "Charging");
    public static string FullyCharged => T("Полностью заряжено", "Fully charged");
    public static string LowBattery => T("Низкий заряд", "Low battery");
    public static string OnBattery => T("Работает от батареи", "On battery");
    public static string ChargingSuffix => T(" — заряжается", " — charging");
    public static string FullSuffix => T(" — заряжено", " — charged");
    public static string NoDevicesTooltip => T("BatteryBar — устройства не найдены", "BatteryBar — no devices found");
    public static string CaseLabel => T("футляр", "case");

    // Меню трея
    public static string MenuSettings => T("Настройки", "Settings");
    public static string MenuRefresh => T("Обновить заряд", "Refresh battery");
    public static string MenuExit => T("Выход", "Exit");

    // Окно настроек
    public static string SettingsTitle => T("BatteryBar — настройки", "BatteryBar — settings");
    public static string AppSubtitle => T("Заряд беспроводных устройств на панели задач Windows", "Battery levels of your wireless devices on the Windows taskbar");
    public static string DevicesHeader => T("Устройства", "Devices");
    public static string GenericMouse => T("Мышь", "Mouse");
    public static string IconTip => T("Выбрать значок", "Choose an icon");
    public static string IconAuto => T("Автоматически", "Automatic");
    internal static string IconName(DeviceIcon icon) => icon switch
    {
        DeviceIcon.Keyboard => T("Клавиатура", "Keyboard"),
        DeviceIcon.Mouse => T("Мышь", "Mouse"),
        DeviceIcon.Headset => T("Гарнитура", "Headset"),
        DeviceIcon.Earbuds => T("Вкладыши", "Earbuds"),
        DeviceIcon.Speaker => T("Колонка", "Speaker"),
        DeviceIcon.Gamepad => T("Геймпад", "Gamepad"),
        DeviceIcon.PlayStation => T("Геймпад PlayStation", "PlayStation controller"),
        DeviceIcon.Xbox => T("Геймпад Xbox", "Xbox controller"),
        DeviceIcon.Phone => T("Телефон", "Phone"),
        DeviceIcon.Watch => T("Часы", "Watch"),
        _ => T("Другое", "Other"),
    };
    public static string RenameTip => T("Переименовать. Пустое название — вернуть исходное", "Rename. Leave empty to restore the original name");
    public static string NoDevices => T("Подключённых устройств не найдено. Включите мышь, клавиатуру, гарнитуру или геймпад — они появятся здесь в течение нескольких секунд.",
        "No connected devices found. Turn on your mouse, keyboard, headset or gamepad — they will show up here within a few seconds.");
    public static string NotDetectedTitle => T("Устройство не определилось или работает неправильно?", "Device not detected or not working correctly?");
    public static string NotDetectedHint => T("Отправьте отчёт об устройстве — по нему можно будет добавить поддержку или исправить ошибку", "Send a device report so support can be added or the problem fixed");
    public static string DisplayHeader => T("Отображение", "Display");
    public static string WhereTitle => T("Где показывать заряд", "Where to show battery");
    public static string WhereHint => T("Блок на панели задач рядом с погодой или отдельные иконки в трее", "A block on the taskbar next to the weather, or separate tray icons");
    public static string WhereTaskbar => T("На панели задач", "On the taskbar");
    public static string WhereTray => T("В трее", "In the tray");
    public static string WhereBoth => T("На панели задач и в трее", "Taskbar and tray");
    public static string HideIconTitle => T("Скрыть значок BatteryBar в трее", "Hide the BatteryBar tray icon");
    public static string HideIconHint => T("Настройки откроются, если запустить BatteryBar ещё раз — из меню «Пуск» или файлом программы", "Settings open when you launch BatteryBar again — from the Start menu or the program file");
    public static string MonitorsTitle => T("Мониторы", "Monitors");
    public static string MonitorsHint => T("На панелях задач каких мониторов показывать блок", "Which monitors' taskbars show the block");
    public static string MonitorsPrimary => T("Только главный", "Primary only");
    public static string MonitorsAll => T("Все мониторы", "All monitors");
    public static string MonitorsSelected => T("Выбранные", "Selected");
    public static string Monitor => T("Монитор", "Monitor");
    public static string PrimarySuffix => T(" (главный)", " (primary)");
    public static string NoTaskbarSuffix => T(" — нет панели задач", " — no taskbar");
    public static string LanguageTitle => T("Язык", "Language");
    public static string LanguageHint => T("Язык окон, меню и подсказок BatteryBar", "Language of BatteryBar windows, menus and tooltips");
    public static string LanguageAuto => T("Как в системе", "System default");
    public static string AppearanceHeader => T("Оформление", "Appearance");
    public static string PositionTitle => T("Место на панели задач", "Position on the taskbar");
    public static string PositionHint => T("Если для блока нет места, заряд появится в трее", "If the block does not fit, battery levels appear in the tray");
    public static string PositionAfterWidgets => T("Справа от погоды", "Right of the weather");
    public static string OffsetFromWidgets => T("Отступ от погоды", "Space after the weather");
    public static string OffsetFromTray => T("Отступ от трея", "Space before the tray");
    public static string PositionCenterLeft => T("По центру слева (между погодой и «Пуском»)", "Centered on the left (between weather and Start)");
    public static string PositionCenterRight => TaskbarCompatibility.Classic
        ? T("По центру свободного места", "Center of free space")
        : T("По центру справа (между приложениями и треем)", "Centered on the right (between apps and tray)");
    public static string PositionBeforeStart => T("Слева от «Пуска»", "Left of Start");
    public static string PositionAfterApps => T("После приложений", "After apps");
    public static string PositionBeforeTray => T("Перед треем", "Before the tray");
    public static string ChargeTitle => T("Как показывать заряд", "Battery display");
    public static string ChargeHint => T("Батарейка заполняется при зарядке и краснеет при низком заряде", "The battery fills up while charging and turns red at the low threshold");
    public static string ChargePercent => T("Проценты", "Percentage");
    public static string ChargeBattery => T("Батарейка", "Battery");
    public static string ChargeBoth => T("Батарейка и проценты", "Battery and percentage");
    public static string ScaleTitle => T("Размер значков и текста", "Icon and text size");
    public static string ScaleHint => T("На панели задач", "On the taskbar");
    public static string SeparatorTitle => T("Разделитель между устройствами", "Separator between devices");
    public static string SeparatorHint => T("Как отделять устройства друг от друга на панели задач", "How devices are set apart on the taskbar");
    public static string SeparatorGap => T("Отступ", "Space");
    public static string SeparatorLine => T("Линия", "Line");
    public static string StartupHeader => T("Запуск", "Startup");
    public static string AutostartTitle => T("Запускать вместе с Windows", "Start with Windows");
    public static string AutostartHint => T("BatteryBar будет стартовать после входа в систему", "BatteryBar will start after you sign in");
    public static string AutostartDebugHint => T("Сейчас запущена отладочная сборка — автозапуск будет указывать на неё", "A debug build is running — autostart will point to it");
    public static string MaintenanceHeader => T("Обслуживание", "Maintenance");
    public static string RefreshTitle => T("Обновить заряд", "Refresh battery");
    public static string RefreshHint => T("Опросить все устройства прямо сейчас, не дожидаясь очередного опроса", "Poll all devices right now instead of waiting for the next poll");
    public static string RefreshButton => T("Обновить сейчас", "Refresh now");
    public static string UpdatesTitle => T("Обновления", "Updates");
    public static string Telink => T("Опрос клавиатуры Telink (экспериментально)", "Check Telink keyboard battery (experimental)");
    public static string TelinkHint => T("Приёмник 320F:5088 · раз в 5 минут. Если клавиши начнут повторяться, отключите опрос.", "Receiver 320F:5088 · every 5 minutes. Turn this off if keystrokes start repeating.");
    public static string UpdatesAuto => T("Проверять обновления автоматически", "Check for updates automatically");
    public static string UpdateCurrent(Version v) => T($"Версия {v}", $"Version {v}");
    public static string UpdateChecking => T("Проверяем обновления…", "Checking for updates…");
    public static string UpdateUpToDate(Version v) => T($"Установлена последняя версия ({v})", $"You have the latest version ({v})");
    public static string UpdateAvailable(Version v) => T($"Доступна версия {v}", $"Version {v} is available");
    public static string UpdateDownloading(int p) => T($"Загрузка обновления… {p}%", $"Downloading the update… {p}%");
    public static string UpdateInstalling => T("Устанавливаем — BatteryBar перезапустится", "Installing — BatteryBar will restart");
    public static string UpdateFailed(string e) => T($"Не удалось: {e}", $"Failed: {e}");
    public static string UpdateNoConnection => T("нет связи с GitHub", "can't reach GitHub");
    public static string UpdateRateLimited(int minutes) => T(
        $"GitHub временно ограничил проверки с этого адреса — попробуйте через {minutes} мин",
        $"GitHub is temporarily limiting checks from this address — try again in {minutes} min");
    public static string UpdateNoChecksum => T("нет контрольной суммы файла — скачайте обновление со страницы релиза", "the file has no checksum — download the update from the release page");
    public static string UpdateWindowsRequired => T("для установки нужна Windows 10 сборки 17763 или новее", "installation requires Windows 10 build 17763 or newer");
    public static string UpdateNoFile => T("в релизе нет файла для этой версии программы", "the release has no file for this edition");
    public static string UpdateBadChecksum => T("скачанный файл повреждён (не совпала контрольная сумма)", "the downloaded file is corrupted (checksum mismatch)");
    public static string UpdateCheckButton => T("Проверить", "Check");
    public static string UpdateInstallButton => T("Установить", "Install");
    public static string UpdateRetryButton => T("Повторить", "Retry");
    public static string UpdateWhatsNew => T("Что нового", "What's new");
    public static string MenuInstallUpdate(Version v) => T($"Установить обновление {v}", $"Install update {v}");

    public static string FeedbackHeader => T("Обратная связь", "Feedback");
    public static string IdeaTitle => T("Предложить улучшение", "Suggest an improvement");
    public static string IdeaHint => T("Идея или пожелание для BatteryBar — откроется заявка на GitHub", "An idea or wish for BatteryBar — opens an issue on GitHub");
    public static string IdeaIssuePrefix => T("[Идея]", "[Idea]");

    // Окно отчёта
    public static string ReportWindowTitle => T("BatteryBar — отчёт об устройстве", "BatteryBar — device report");
    public static string ReportIntro => T("Отметьте устройство — по отчёту о нём можно будет добавить поддержку. Если мышь работает через ресивер или док, отметьте и его. Перед отправкой виден весь текст.",
        "Check the device — its report helps add support for it. If a mouse works through a receiver or dock, check that too. You will see the full text before sending.");
    public static string ReportDevice => T("Устройство", "Device");
    public static string LegacyHint => T("Экспериментальная проверка вручную. Звук и микрофон ненадолго прервутся. Примерный заряд сохраняется на 15 минут.",
        "Experimental manual check. Audio and microphone will briefly cut out. The estimate is kept for 15 minutes.");
    public static string LegacyRead => T("Проверить заряд G435", "Check G435 battery");
    public static string LegacyConfirm => T("Звук и микрофон G435 ненадолго прервутся. Дождитесь окончания звонка или обновления прошивки. Проверить заряд сейчас?",
        "G435 audio and microphone will briefly cut out. Wait for any call or firmware update to finish. Check now?");
    public static string LegacyFailed => T("Нет ответа. Проверьте гарнитуру. Если звук не вернулся, переподключите приёмник.",
        "No reading. Check the headset. If audio does not resume, reconnect the receiver.");
    public static string ReportSearching => T("Ищем подключённые устройства…", "Looking for connected devices…");
    public static string ReportPick => T("Отметьте одно или несколько устройств из списка подключённых", "Check one or more of the connected devices");
    public static string ReportModel => T("Модель", "Model");
    public static string ReportModelHint => T("Например, «Razer Viper V2 Pro» или «Attack Shark X3»", "For example, “Razer Viper V2 Pro” or “Attack Shark X3”");
    public static string ReportDetails => T("Подробности", "Details");
    public static string ReportDetailsHint => T("Как подключено (ресивер, Bluetooth, провод), показывает ли заряд фирменная программа производителя",
        "How it is connected (receiver, Bluetooth, cable), and whether the vendor's own app shows the battery");
    public static string ReportPreview => T("Что будет отправлено", "What will be sent");
    public static string ReportCopy => T("Скопировать отчёт", "Copy report");
    public static string ReportSend => T("Отправить на GitHub", "Send to GitHub");
    public static string ReportCopied => T("Отчёт скопирован — можно вставить в письмо или сообщение", "Report copied — you can paste it into an email or message");
    public static string ReportIssuePrefix => T("[Устройство]", "[Device]");
    public static string ReportShortened => T("GitHub получит сокращённый отчёт. Кнопка копирует полный текст.", "GitHub will get a shorter report. Copy retrieves the full text.");
    public static string ReportTooLong => T("Полный отчёт скопирован. Нажмите ОК, затем в форме GitHub вставьте его в обязательное поле «Отчёт BatteryBar» (Ctrl+V). Перед отправкой проверьте, что текст начинается с версии BatteryBar.",
        "Full report copied. Click OK, then paste it into the required BatteryBar report field on GitHub (Ctrl+V). Check that the text starts with the BatteryBar version before submitting.");
    public static string ReportOpening => T("Открываю GitHub — проверьте заявку и нажмите «Create»", "Opening GitHub — check the issue and press “Create”");
    public static string ReportUnnamed => T("Без названия", "Unnamed");
    public static string ReportConnected => T("подключено", "connected");
}
