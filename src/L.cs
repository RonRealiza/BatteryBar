using System;
using System.Globalization;

namespace BatteryBar;

internal enum Language { Auto, Russian, English, Spanish = 4 }

/// <summary>
/// Строки интерфейса на трёх языках. В XAML — через {x:Static local:L.Имя}, поэтому класс публичный.
/// Язык применяется к окнам при их открытии; меню и подсказки читают строки каждый раз заново.
/// </summary>
public static class L
{
    internal static Language Current { get; private set; } = Language.English;
    // GitHub templates are available in Russian and English.
    public static bool En => Current != Language.Russian;
    internal static void Apply(Language language) => Current = language == Language.Auto
        ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "ru" or "be" => Language.Russian,
            "es" => Language.Spanish,
            _ => Language.English
        } : language;

    private static string T(string ru, string en, string es) => Current switch
    {
        Language.Russian => ru, Language.Spanish => es, _ => en
    };

    public static string History => T("История заряда", "Battery history", "Historial de batería");
    public static string HistoryHint => T("Записывать показания каждые 10 минут. Данные хранятся на этом ПК до 30 дней.",
        "Record readings every 10 minutes. Data stays on this PC for up to 30 days.",
        "Registrar el nivel cada 10 minutos. Los datos se guardan en este equipo hasta 30 días.");
    public static string ClearHistory => T("Очистить", "Clear", "Borrar");
    public static string ConfirmClear => T("Удалить историю всех устройств с этого ПК?", "Delete battery history for all devices on this PC?", "¿Borrar el historial de todos los dispositivos de este equipo?");
    public static string HistoryDay => T("24 часа", "24 hours", "24 horas");
    public static string HistoryWeek => T("7 дней", "7 days", "7 días");
    public static string HistoryMonth => T("30 дней", "30 days", "30 días");
    public static string HistoryEmpty => T("Ждём первое показание активного устройства.", "Waiting for a reading from an active device.", "Esperando la primera lectura de un dispositivo activo.");
    public static string HistoryError => T("Не удалось обновить файл истории.", "Could not update the history file.", "No se pudo actualizar el archivo de historial.");
    public static string HistoryStart => T("График появится после второго замера.", "The chart will appear after the second reading.", "El gráfico aparecerá tras la segunda lectura.");
    public static string HistoryRate => T("Средний расход", "Average drain", "Consumo medio");
    public static string HistoryLast => T("Последняя зарядка", "Last charge", "Última carga");
    public static string HistoryUnit => T("п. п./ч", "pp/h", "pp/h");
    public static string CycleHeading => T("Между зарядками", "Between charges", "Entre cargas");
    public static string CycleHint => T(
        "Учитываются два последних завершённых периода работы от 30 минут. Паузы дольше 16 минут исключаются.",
        "Includes the last two completed periods of at least 30 minutes. Gaps longer than 16 minutes are excluded.",
        "Se incluyen los dos últimos períodos completos de al menos 30 minutos. Se excluyen las pausas de más de 16 minutos.");
    public static string CycleRow(DateTime start, TimeSpan active, int drop)
    {
        string time = $"{(int)active.TotalHours}:{active.Minutes:00}";
        string usage = T($"{time} в работе", $"{time} in use", $"{time} de uso");
        string points = T("п. п.", "pp", "p. p.");
        return $"{start.ToLocalTime():dd.MM HH:mm}    ·    {usage}    ·    −{drop} {points}    ·    {drop / active.TotalHours:0.##} {HistoryUnit}";
    }
    public static string Quick => T("Обзор заряда", "Battery overview", "Resumen de batería");
    public static string QuickClick => T("Левый клик в трее открывает обзор заряда", "Left-click a tray icon to open the overview", "Abrir el resumen con un clic izquierdo en el icono de la bandeja");
    public static string Alerts => T("Уведомления о заряде", "Battery notifications", "Avisos de batería");
    public static string AlertHint => T("Пороги можно изменить по кнопке с шестерёнкой рядом с устройством. В полноэкранных играх уведомления приостанавливаются.",
        "Select the gear next to a device to adjust its thresholds. Notifications pause during full-screen games.",
        "Usa el engranaje junto al dispositivo para ajustar los umbrales. Los avisos se pausan en juegos a pantalla completa.");
    public static string VisibilityHeader => T("Видимость", "Visibility", "Visibilidad");
    public static string CancelOptions => T("Отмена", "Cancel", "Cancelar");
    public static string CloseOptions => T("Закрыть", "Close", "Cerrar");
    public static string OptionsApplied => T("Применено", "Applied", "Aplicado");
    public static string AlertsOff => T("Уведомления выключены в общих настройках.", "Notifications are off in global settings.", "Los avisos están desactivados en la configuración general.");
    public static string Sound => T("Звук уведомлений", "Notification sound", "Sonido de avisos");
    public static string Sleeping => T("Возможно, спит · последний заряд", "Possibly asleep · last reading", "Posible reposo · última lectura");
    public static string Critical => T("Критический заряд", "Critical battery", "Batería crítica");
    public static string Options => T("Настройки устройства", "Device settings", "Ajustes del dispositivo");
    public static string HideDevice => T("Скрыть устройство", "Hide device", "Ocultar dispositivo");
    public static string HideSleeping => T("Скрывать во время сна", "Hide while asleep", "Ocultar en reposo");
    public static string Muted => T("Отключить уведомления устройства", "Mute this device", "Silenciar este dispositivo");
    public static string AlertFull => T("Сообщать о полной зарядке", "Notify when fully charged", "Avisar al completar la carga");
    public static string Hidden => T("Скрыто", "Hidden", "Oculto");
    public static string SaveOptions => T("Сохранить", "Save", "Guardar");
    public static string KeepOffline => T("Показывать полупрозрачным при отключении", "Dim disconnected devices instead of hiding", "Atenuar al desconectar");
    public static string Inherit => T("Как в общих настройках", "Use global settings", "Usar ajustes generales");
    public static string PlacementTitle => T("Расположение", "Location", "Ubicación");
    public static string FormatTitle => T("Вид", "Format", "Formato");
    public static string OnlyIcon => T("Значок", "Icon", "Icono");
    public static string IconPercent => T("Значок и проценты", "Icon and percentage", "Icono y porcentaje");
    public static string DeviceColor => T("Цвет", "Color", "Color");
    public static string ThemeColor => T("Цвет темы", "Theme color", "Color del tema");
    public static string PickColor => T("Выбрать…", "Choose…", "Elegir…");
    public static string Offline => T("Отключено", "Disconnected", "Desconectado");
    public static string Stale => T("Данные устарели", "Last known reading", "Última lectura");
    internal static string Detail(DeviceBattery d)
    {
        string radio = T("2,4 ГГц", "2.4 GHz", "2,4 GHz");
        string link = (d.Transport ?? d.Id.Split(':')[0]) switch
        {
            "bt" or "airpods" or "Bluetooth" => "Bluetooth",
            "USB" or "lamzu-usb" or "compx-usb" => "USB",
            "logi" => d.Id.EndsWith("|255", StringComparison.Ordinal) ? "USB" : radio,
            "2.4" or "zh870" or "lamzu" or "compx" or "aula" or "akko" or "hyperx" or "g435" or "xenta" or "ajazz" or "mchose" or "nk" => radio,
            _ => T("Тип связи неизвестен", "Connection unknown", "Conexión desconocida")
        };
        if (d.UpdatedUtc == default) return link;
        int minutes = Math.Max(0, (int)(DateTime.UtcNow - d.UpdatedUtc).TotalMinutes);
        string age = minutes == 0 ? T("только что", "just now", "ahora") : T($"{minutes} мин назад", $"{minutes} min ago", $"hace {minutes} min");
        return link + " · " + T("обновлено ", "updated ", "actualizado ") + age;
    }
    internal static string Confidence(ForecastConfidence value) => value switch
    {
        ForecastConfidence.High => T("Высокая", "High", "Alta"),
        ForecastConfidence.Medium => T("Средняя", "Medium", "Media"),
        ForecastConfidence.Low => T("Низкая", "Low", "Baja"),
        _ => T("За сеанс", "Session", "Sesión")
    };
    internal static string ForecastHint(ForecastConfidence value) => value == ForecastConfidence.Session
        ? T("Прогноз по расходу за текущий сеанс.", "Based on the current session.", "Según el consumo de esta sesión.")
        : T($"Прогноз активной работы по последним циклам без учёта сна. Уверенность в оценке — {Confidence(value).ToLowerInvariant()}.",
            $"Estimated active time based on recent cycles, excluding sleep. Confidence — {Confidence(value).ToLowerInvariant()}.",
            $"Tiempo de uso según los últimos ciclos, sin contar el reposo. Confianza {Confidence(value).ToLowerInvariant()}.");
    internal static string ForecastSource(ForecastConfidence value) => value == ForecastConfidence.Session
        ? Confidence(value) : T("По истории", "History", "Historial");
    internal static string ForecastDetail(ForecastConfidence value) => value == ForecastConfidence.Session
        ? Confidence(value) : T($"Уверенность — {Confidence(value).ToLowerInvariant()}",
            $"{Confidence(value)} confidence", $"Confianza {Confidence(value).ToLowerInvariant()}");
    internal static string Estimate(TimeSpan t) => t.TotalHours < 1
        ? T($"Осталось ≈ {Math.Max(1, t.Minutes)} мин", $"≈ {Math.Max(1, t.Minutes)} min left", $"Quedan ≈ {Math.Max(1, t.Minutes)} min")
        : T($"Осталось ≈ {(int)t.TotalHours} ч {t.Minutes} мин", $"≈ {(int)t.TotalHours} h {t.Minutes} min left", $"Quedan ≈ {(int)t.TotalHours} h {t.Minutes} min");
    internal static string Status(DeviceBattery d) => d.Offline ? Offline : d.Stale ? Stale : d.Sleeping ? Sleeping : d.State switch
    {
        ChargeState.Charging => Charging,
        ChargeState.Full => FullyCharged,
        _ when d.Percent <= d.CriticalLevel => Critical,
        _ when d.IsLow => LowBattery,
        ChargeState.Unknown => T("Подключено", "Connected", "Conectado"),
        _ => OnBattery
    };

    // Общее
    public static string Charging => T("Заряжается", "Charging", "Cargando");
    public static string FullyCharged => T("Полностью заряжено", "Fully charged", "Carga completa");
    public static string LowBattery => T("Низкий заряд", "Low battery", "Batería baja");
    public static string OnBattery => T("Работает от батареи", "On battery", "Con batería");
    public static string ChargingSuffix => T(" — заряжается", " — charging", " — cargando");
    public static string FullSuffix => T(" — заряжено", " — charged", " — cargado");
    public static string NoDevicesTooltip => T("BatteryBar — устройства не найдены", "BatteryBar — no devices found", "BatteryBar — no se encontraron dispositivos");
    public static string CaseLabel => T("футляр", "case", "estuche");

    // Меню трея
    public static string MenuSettings => T("Настройки", "Settings", "Configuración");
    public static string MenuRefresh => T("Обновить заряд", "Refresh battery", "Actualizar batería");
    public static string MenuExit => T("Выход", "Exit", "Salir");

    // Окно настроек
    public static string SettingsTitle => T("BatteryBar — настройки", "BatteryBar — settings", "BatteryBar — configuración");
    public static string AppSubtitle => T("Заряд беспроводных устройств на панели задач Windows",
        "Battery levels of your wireless devices on the Windows taskbar",
        "Nivel de batería de los dispositivos inalámbricos en la barra de tareas de Windows");
    public static string VerifiedSupport => T("Поддержка подтверждена", "Verified support", "Compatibilidad confirmada");
    public static string TrialSupport => T("Экспериментальная поддержка", "Experimental support", "Compatibilidad experimental");
    public static string BatteryRead => T("Заряд считывается", "Battery level detected", "Nivel de batería detectado");
    public static string NoReading => T("Нет свежих данных", "No recent reading", "Sin lectura reciente");
    public static string ConfirmWorks => T("Подтвердить работу", "Confirm compatibility", "Confirmar compatibilidad");
    public static string ExactModel => T(
        "Укажите модель с корпуса или коробки. 2.4G Wireless Receiver — общее имя приёмника.",
        "Enter the model printed on the device or box. A generic receiver name can refer to several models.",
        "Indica el modelo que figura en el dispositivo o en la caja. Varios modelos pueden compartir el nombre del receptor.");
    public static string ConfirmHint => T(
        "Укажите точную модель и способ подключения. Проверьте текст ниже. На GitHub откроется черновик публичной заявки. Опубликовать его можно в браузере.",
        "Enter the exact model and connection type. Review the text below. GitHub will open a draft public issue for you to submit in your browser.",
        "Indica el modelo exacto y la conexión. Revisa el texto. GitHub abrirá un borrador de una incidencia pública que podrás publicar en el navegador.");
    public static string ConfirmDetails => T("Способ подключения", "Connection type", "Tipo de conexión");
    public static string ConfirmPreview => T("Текст подтверждения", "Confirmation preview", "Vista previa");
    public static string ConfirmOpen => T("Открыть на GitHub", "Open on GitHub", "Abrir en GitHub");
    public static string ConfirmStatement => T("Подтверждаю, что BatteryBar правильно показывает заряд.", "I confirm that BatteryBar displays the correct battery level.", "Confirmo que BatteryBar muestra el nivel de batería correcto.");
    public static string RequestSupport => T("Сообщить", "Report", "Informar");
    public static string WindowsDevices => T("Устройства Windows", "Windows devices", "Dispositivos de Windows");
    public static string WindowsHint => T("Windows видит эти устройства и приёмники. Совместимость по одному USB-идентификатору или имени Bluetooth определить нельзя.", "Windows detects these devices and receivers. A USB ID or Bluetooth name alone cannot establish compatibility.", "Windows detecta estos dispositivos y receptores. El identificador USB o el nombre Bluetooth por sí solo no confirma la compatibilidad.");
    public static string UnsupportedProfile => T("Профиль пока не поддерживается", "Profile not yet supported", "Perfil aún no compatible");
    public static string UnknownSupport => T("Поддержка не определена", "Support unknown", "Compatibilidad desconocida");
    public static string CatalogTitle => T("Каталог совместимости", "Compatibility catalog", "Catálogo de compatibilidad");
    public static string CatalogSearch => T("Модель или VID:PID", "Model or VID:PID", "Modelo o VID:PID");
    public static string CatalogHint => T(
        "Введите модель или VID:PID из раздела «Устройства Windows». У нескольких моделей может быть один код. Сверьте название и способ подключения.",
        "Enter a model or VID:PID from Windows devices. Several models can share an ID. Check the name and connection type.",
        "Escribe el modelo o VID:PID de Dispositivos de Windows. Varios modelos pueden compartir el código. Comprueba el nombre y la conexión.");
    public static string CatalogKinds => T("Все типы устройств", "All device types", "Todos los dispositivos");
    public static string CatalogLinks => T("Все подключения", "All connections", "Todas las conexiones");
    public static string CatalogCable => T("Кабель USB", "USB cable", "Cable USB");
    public static string CatalogReceiver => T("Приёмник", "Receiver", "Receptor");
    public static string CatalogEstimate => T("Оценка по напряжению", "Voltage estimate", "Estimación por voltaje");
    public static string CatalogGeneric => T("Без имени производителя · 0x55", "Blank manufacturer · 0x55", "Fabricante en blanco · 0x55");
    public static string CatalogManual => T("Ручная проверка прерывает звук и микрофон", "Manual check interrupts audio and microphone", "La comprobación manual interrumpe el audio y el micrófono");
    public static string CatalogReset => T("Сбросить", "Reset", "Restablecer");
    public static string CatalogIssue => T("Открыть отчёт на GitHub", "Open issue on GitHub", "Ver incidencia en GitHub");
    public static string CatalogEmpty => T("Совпадений нет. Сбросьте фильтры или введите часть названия.", "No matches. Reset the filters or enter part of the name.", "Sin resultados. Restablece los filtros o escribe parte del nombre.");
    public static string DevicesHeader => T("Устройства", "Devices", "Dispositivos");
    public static string GenericMouse => T("Мышь", "Mouse", "Ratón");
    public static string IconTip => T("Выбрать значок", "Choose an icon", "Elegir icono");
    public static string IconAuto => T("Автоматически", "Automatic", "Automático");
    internal static string IconName(DeviceIcon icon) => icon switch
    {
        DeviceIcon.Keyboard => T("Клавиатура", "Keyboard", "Teclado"),
        DeviceIcon.Mouse => T("Мышь", "Mouse", "Ratón"),
        DeviceIcon.Headset => T("Гарнитура", "Headset", "Auriculares con micrófono"),
        DeviceIcon.Earbuds => T("Вкладыши", "Earbuds", "Auriculares"),
        DeviceIcon.Speaker => T("Колонка", "Speaker", "Altavoz"),
        DeviceIcon.Gamepad => T("Геймпад", "Gamepad", "Mando"),
        DeviceIcon.PlayStation => T("Геймпад PlayStation", "PlayStation controller", "Mando de PlayStation"),
        DeviceIcon.Xbox => T("Геймпад Xbox", "Xbox controller", "Mando de Xbox"),
        DeviceIcon.Phone => T("Телефон", "Phone", "Teléfono"),
        DeviceIcon.Watch => T("Часы", "Watch", "Reloj"),
        _ => T("Другое", "Other", "Otro"),
    };
    public static string RenameTip => T("Переименовать. Пустое название — вернуть исходное", "Rename. Leave empty to restore the original name", "Cambiar nombre. Deja el campo vacío para restaurar el original");
    public static string NoDevices => T("Подключённых устройств не найдено. Включите мышь, клавиатуру, гарнитуру или геймпад — они появятся здесь в течение нескольких секунд.",
        "No connected devices found. Turn on your mouse, keyboard, headset or gamepad — they will show up here within a few seconds.",
        "No hay dispositivos conectados. Enciende el ratón, teclado, auriculares o mando. Aparecerán en unos segundos.");
    public static string NotDetectedTitle => T("Устройство не определилось или работает неправильно?", "Device not detected or not working correctly?", "¿El dispositivo no aparece o funciona mal?");
    public static string NotDetectedHint => T("Отправьте отчёт об устройстве — по нему можно будет добавить поддержку или исправить ошибку",
        "Send a device report so support can be added or the problem fixed",
        "Envía un informe para añadir compatibilidad o solucionar el problema");
    public static string DisplayHeader => T("Отображение", "Display", "Visualización");
    public static string WhereTitle => T("Где показывать заряд", "Where to show battery", "Dónde mostrar la batería");
    public static string WhereHint => T("Блок на панели задач рядом с погодой или отдельные иконки в трее",
        "A block on the taskbar next to the weather, or separate tray icons",
        "Un bloque junto al tiempo en la barra de tareas o iconos en la bandeja");
    public static string WhereTaskbar => T("На панели задач", "On the taskbar", "En la barra de tareas");
    public static string WhereTray => T("В трее", "In the tray", "En la bandeja");
    public static string WhereBoth => T("На панели задач и в трее", "Taskbar and tray", "Barra y bandeja");
    public static string HideIconTitle => T("Скрыть значок BatteryBar в трее", "Hide the BatteryBar tray icon", "Ocultar el icono de BatteryBar en la bandeja");
    public static string HideIconHint => T("Настройки откроются, если запустить BatteryBar ещё раз — из меню «Пуск» или файлом программы",
        "Settings open when you launch BatteryBar again — from the Start menu or the program file",
        "Para abrir los ajustes, vuelve a iniciar BatteryBar desde Inicio o desde el archivo del programa");
    public static string MonitorsTitle => T("Мониторы", "Monitors", "Monitores");
    public static string MonitorsHint => T("На панелях задач каких мониторов показывать блок", "Which monitors' taskbars show the block", "Monitores que muestran el bloque en la barra de tareas");
    public static string MonitorsPrimary => T("Только главный", "Primary only", "Solo el principal");
    public static string MonitorsAll => T("Все мониторы", "All monitors", "Todos");
    public static string MonitorsSelected => T("Выбранные", "Selected", "Seleccionados");
    public static string Monitor => T("Монитор", "Monitor", "Monitor");
    public static string PrimarySuffix => T(" (главный)", " (primary)", " (principal)");
    public static string NoTaskbarSuffix => T(" — нет панели задач", " — no taskbar", " — sin barra de tareas");
    public static string LanguageTitle => T("Язык", "Language", "Idioma");
    public static string LanguageHint => T("Язык окон, меню и подсказок BatteryBar", "Language of BatteryBar windows, menus and tooltips", "Idioma de ventanas, menús y sugerencias de BatteryBar");
    public static string LanguageAuto => T("Как в системе", "System default", "Del sistema");
    public static string AppearanceHeader => T("Оформление", "Appearance", "Apariencia");
    public static string PositionTitle => T("Место на панели задач", "Position on the taskbar", "Posición en la barra de tareas");
    public static string PositionHint => T("Если для блока нет места, заряд появится в трее",
        "If the block does not fit, battery levels appear in the tray",
        "Si no hay espacio, los niveles aparecerán en la bandeja");
    public static string PositionAfterWidgets => T("Справа от погоды", "Right of the weather", "A la derecha del tiempo");
    public static string OffsetFromWidgets => T("Отступ от погоды", "Space after the weather", "Espacio tras el tiempo");
    public static string OffsetFromTray => T("Отступ от трея", "Space before the tray", "Espacio antes de la bandeja");
    public static string PositionCenterLeft => T("По центру слева (между погодой и «Пуском»)", "Centered on the left (between weather and Start)", "Entre el tiempo e Inicio");
    public static string PositionCenterRight => TaskbarCompatibility.Classic
        ? T("По центру свободного места", "Center of free space", "Centro del espacio libre")
        : T("По центру справа (между приложениями и треем)", "Centered on the right (between apps and tray)", "Entre aplicaciones y bandeja");
    public static string PositionBeforeStart => T("Слева от «Пуска»", "Left of Start", "A la izquierda de Inicio");
    public static string PositionAfterApps => T("После приложений", "After apps", "Tras las aplicaciones");
    public static string PositionBeforeTray => T("Перед треем", "Before the tray", "Antes de la bandeja");
    public static string ChargeTitle => T("Как показывать заряд", "Battery display", "Indicador de batería");
    public static string ChargeHint => T("Батарейка заполняется при зарядке и краснеет при низком заряде",
        "The battery fills up while charging and turns red at the low threshold",
        "La batería se llena durante la carga");
    public static string ChargePercent => T("Проценты", "Percentage", "Porcentaje");
    public static string ChargeBattery => T("Батарейка", "Battery", "Batería");
    public static string ChargeBoth => T("Батарейка и проценты", "Battery and percentage", "Batería y porcentaje");
    public static string StylePreview => T("Предпросмотр панели задач", "Taskbar preview", "Vista previa de la barra de tareas");
    public static string Preset => T("Стиль", "Preset", "Estilo");
    public static string CustomStyle => T("Свой", "Custom", "Personalizado");
    public static string ClassicStyle => T("Классический", "Classic", "Clásico");
    public static string CompactStyle => T("Компактный", "Compact", "Compacto");
    public static string ColorStyle => T("Цветные кольца", "Color rings", "Anillos de color");
    public static string LargeStyle => T("Крупный", "Large", "Grande");
    public static string ChargeRing => T("Кольцо", "Ring", "Anillo");
    public static string IconSize => T("Размер значков", "Icon size", "Tamaño de iconos");
    public static string TextSize => T("Размер текста", "Text size", "Tamaño de texto");
    public static string FontTitle => T("Шрифт", "Font", "Fuente");
    public static string WeightTitle => T("Начертание", "Weight", "Grosor");
    public static string RegularWeight => T("Обычный", "Regular", "Normal");
    public static string MediumWeight => T("Полужирный", "Semibold", "Seminegrita");
    public static string BoldWeight => T("Жирный", "Bold", "Negrita");
    public static string GapTitle => T("Отступ", "Spacing", "Espaciado");
    public static string LineTitle => T("Разделитель", "Separator", "Separador");
    public static string LineSize => T("Толщина линии", "Line width", "Grosor de línea");
    public static string LineColor => T("Цвет линии", "Line color", "Color de línea");
    public static string NoSign => T("Скрыть знак процента", "Hide the percent sign", "Ocultar el signo de porcentaje");
    public static string ColorLevels => T("Цвет по уровню заряда", "Color by battery level", "Color según el nivel de batería");
    public static string ColorHint => T("Зелёный — обычный заряд, жёлтый — низкий, красный — критический. Пороги задаются для каждого устройства.",
        "Green for normal, amber for low and red for critical. Each device uses its own thresholds.",
        "Verde para nivel normal, ámbar para bajo y rojo para crítico. Cada dispositivo usa sus propios umbrales.");
    public static string ScaleTitle => T("Размер значков и текста", "Icon and text size", "Tamaño de iconos y texto");
    public static string ScaleHint => T("На панели задач", "On the taskbar", "En la barra de tareas");
    public static string SeparatorTitle => T("Разделитель между устройствами", "Separator between devices", "Separador entre dispositivos");
    public static string SeparatorHint => T("Как отделять устройства друг от друга на панели задач", "How devices are set apart on the taskbar", "Cómo separar los dispositivos en la barra de tareas");
    public static string SeparatorGap => T("Отступ", "Space", "Espacio");
    public static string SeparatorLine => T("Линия", "Line", "Línea");
    public static string StartupHeader => T("Запуск", "Startup", "Inicio");
    public static string AutostartTitle => T("Запускать вместе с Windows", "Start with Windows", "Iniciar con Windows");
    public static string AutostartHint => T("BatteryBar будет стартовать после входа в систему", "BatteryBar will start after you sign in", "BatteryBar se abrirá al iniciar sesión");
    public static string AutostartDebugHint => T("Сейчас запущена отладочная сборка — автозапуск будет указывать на неё", "A debug build is running — autostart will point to it", "Se está usando una versión de depuración. El inicio automático usará esa versión.");
    public static string MaintenanceHeader => T("Обслуживание", "Maintenance", "Mantenimiento");
    public static string RefreshTitle => T("Обновить заряд", "Refresh battery", "Actualizar batería");
    public static string RefreshHint => T("Опросить все устройства прямо сейчас, не дожидаясь очередного опроса",
        "Poll all devices right now instead of waiting for the next poll",
        "Consultar todos los dispositivos ahora");
    public static string RefreshButton => T("Обновить сейчас", "Refresh now", "Actualizar ahora");
    public static string UpdatesTitle => T("Обновления", "Updates", "Actualizaciones");
    public static string Telink => T("Опрос клавиатуры Telink (экспериментально)", "Check Telink keyboard battery (experimental)", "Consultar batería del teclado Telink (experimental)");
    public static string Pmo => T("Пробовать PMO, если клавиатура 36B0:3002 не отвечает через VIA (экспериментально)",
        "Try PMO if keyboard 36B0:3002 does not respond via VIA (experimental)",
        "Probar PMO si el teclado 36B0:3002 no responde por VIA (experimental)");
    public static string TelinkHint => T("320F:5088 / 5055 · раз в 5 минут. Если клавиши начнут повторяться, отключите опрос.",
        "320F:5088 / 5055 · every 5 minutes. Turn this off if keystrokes start repeating.",
        "320F:5088 / 5055 · cada 5 minutos. Desactiva esta opción si se repiten las teclas.");
    public static string UpdatesAuto => T("Проверять обновления автоматически", "Check for updates automatically", "Buscar actualizaciones automáticamente");
    public static string UpdateCurrent(Version v) => T($"Версия {v}", $"Version {v}", $"Versión {v}");
    public static string UpdateChecking => T("Проверяем обновления…", "Checking for updates…", "Buscando actualizaciones…");
    public static string UpdateUpToDate(Version v) => T($"Установлена последняя версия ({v})", $"You have the latest version ({v})", $"Tienes la versión más reciente ({v})");
    public static string UpdateAvailable(Version v) => T($"Доступна версия {v}", $"Version {v} is available", $"Versión {v} disponible");
    public static string UpdateDownloading(int p) => T($"Загрузка обновления… {p}%", $"Downloading the update… {p}%", $"Descargando actualización… {p}%");
    public static string UpdateInstalling => T("Устанавливаем — BatteryBar перезапустится", "Installing — BatteryBar will restart", "Instalando. BatteryBar se reiniciará");
    public static string UpdateFailed(string e) => T($"Не удалось: {e}", $"Failed: {e}", $"Error — {e}");
    public static string UpdateNoConnection => T("нет связи с GitHub", "can't reach GitHub", "no se puede acceder a GitHub");
    public static string UpdateRateLimited(int minutes) => T($"GitHub временно ограничил проверки с этого адреса — попробуйте через {minutes} мин",
        $"GitHub is temporarily limiting checks from this address — try again in {minutes} min",
        $"GitHub ha limitado las consultas desde esta dirección. Vuelve a intentarlo en {minutes} min");
    public static string UpdateNoChecksum => T("нет контрольной суммы файла — скачайте обновление со страницы релиза",
        "the file has no checksum — download the update from the release page",
        "falta la suma de verificación. Descarga la actualización desde la página de la versión");
    public static string UpdateWindowsRequired => T("для установки нужна Windows 10 сборки 17763 или новее", "installation requires Windows 10 build 17763 or newer", "se requiere Windows 10 compilación 17763 o posterior");
    public static string UpdateNoFile => T("в релизе нет файла для этой версии программы", "the release has no file for this edition", "no hay archivo para esta edición");
    public static string UpdateBadChecksum => T("скачанный файл повреждён (не совпала контрольная сумма)", "the downloaded file is corrupted (checksum mismatch)", "archivo dañado, la suma de verificación no coincide");
    public static string UpdateCheckButton => T("Проверить", "Check", "Comprobar");
    public static string UpdateInstallButton => T("Установить", "Install", "Instalar");
    public static string UpdateRetryButton => T("Повторить", "Retry", "Reintentar");
    public static string UpdateWhatsNew => T("Что нового", "What's new", "Novedades");
    public static string MenuInstallUpdate(Version v) => T($"Установить обновление {v}", $"Install update {v}", $"Instalar actualización {v}");

    public static string FeedbackHeader => T("Обратная связь", "Feedback", "Comentarios");
    public static string IdeaTitle => T("Предложить улучшение", "Suggest an improvement", "Sugerir mejora");
    public static string IdeaHint => T("Идея или пожелание для BatteryBar — откроется заявка на GitHub", "An idea or wish for BatteryBar — opens an issue on GitHub", "Propón una idea para BatteryBar en GitHub");
    public static string IdeaIssuePrefix => T("[Идея]", "[Idea]", "[Idea]");

    // Окно отчёта
    public static string ReportWindowTitle => T("BatteryBar — отчёт об устройстве", "BatteryBar — device report", "BatteryBar — informe de dispositivo");
    public static string ReportIntro => T("Отметьте устройство — по отчёту о нём можно будет добавить поддержку. Если мышь работает через ресивер или док, отметьте и его. Перед отправкой виден весь текст.",
        "Check the device — its report helps add support for it. If a mouse works through a receiver or dock, check that too. You will see the full text before sending.",
        "Selecciona el dispositivo para ayudarnos a añadir compatibilidad. Si usas un receptor o una base, selecciónalos también. Verás el informe antes de enviarlo.");
    public static string ReportDevice => T("Устройство", "Device", "Dispositivo");
    public static string LegacyHint => T("Экспериментальная проверка вручную. Звук и микрофон ненадолго прервутся. Примерный заряд сохраняется на 15 минут.",
        "Experimental manual check. Audio and microphone will briefly cut out. The estimate is kept for 15 minutes.",
        "Prueba manual experimental. El sonido y el micrófono se interrumpirán brevemente. La estimación se guarda 15 minutos.");
    public static string LegacyRead => T("Проверить заряд G435", "Check G435 battery", "Comprobar batería G435");
    public static string LegacyConfirm => T("Звук и микрофон G435 ненадолго прервутся. Дождитесь окончания звонка или обновления прошивки. Проверить заряд сейчас?",
        "G435 audio and microphone will briefly cut out. Wait for any call or firmware update to finish. Check now?",
        "El sonido y el micrófono de G435 se interrumpirán brevemente. Espera a que termine la llamada o la actualización del firmware. ¿Comprobar ahora?");
    public static string LegacyFailed => T("Нет ответа. Проверьте гарнитуру. Если звук не вернулся, переподключите приёмник.",
        "No reading. Check the headset. If audio does not resume, reconnect the receiver.",
        "Sin lectura. Revisa los auriculares. Si no vuelve el sonido, vuelve a conectar el receptor.");
    public static string ReportSearching => T("Ищем подключённые устройства…", "Looking for connected devices…", "Buscando dispositivos conectados…");
    public static string JieliHint => T("Для G435 с USB-устройством Jieli чтение заряда через USB не подтверждено. Уточните, как подключена гарнитура. Если по Bluetooth, виден ли заряд в настройках Windows?",
        "USB battery readings are unconfirmed for this G435 with a Jieli device. Please describe the connection. If using Bluetooth, does Windows Settings show the battery level?",
        "No se ha confirmado la lectura USB de G435 con Jieli. Indica el tipo de conexión. Si usas Bluetooth, ¿Windows muestra la batería?");
    public static string RefreshDevices => T("Обновить список", "Refresh list", "Actualizar lista");
    public static string SimilarReports => T("Найти похожие отчёты на GitHub", "Find similar issues on GitHub", "Buscar informes similares en GitHub");
    public static string ReceiverHint => T(
        "Выберите одно устройство. Для 2,4 ГГц отключите USB-приёмник и посмотрите, какая строка исчезнет после повторного поиска. Подключите его и обновите список.",
        "Select one device. For 2.4 GHz, unplug the USB receiver and rescan to see which entry disappears. Plug it back in and refresh the list.",
        "Selecciona un dispositivo. Para 2,4 GHz, desconecta el receptor USB y actualiza la lista para ver qué entrada desaparece. Vuelve a conectarlo y actualiza la lista.");
    public static string ReportPick => T("Отметьте одно или несколько устройств из списка подключённых", "Check one or more of the connected devices", "Selecciona uno o varios dispositivos conectados");
    public static string ReportModel => T("Модель", "Model", "Modelo");
    public static string ReportModelHint => T("Например, «Razer Viper V2 Pro» или «Attack Shark X3»", "For example, “Razer Viper V2 Pro” or “Attack Shark X3”", "Por ejemplo, Razer Viper V2 Pro o Attack Shark X3");
    public static string ReportDetails => T("Подробности", "Details", "Detalles");
    public static string ReportDetailsHint => T("Как подключено (ресивер, Bluetooth, провод), показывает ли заряд фирменная программа производителя",
        "How it is connected (receiver, Bluetooth, cable), and whether the vendor's own app shows the battery",
        "Indica la conexión (receptor, Bluetooth o cable) y si la aplicación del fabricante muestra la batería");
    public static string ReportPreview => T("Что будет отправлено", "What will be sent", "Contenido del informe");
    public static string ReportCopy => T("Скопировать отчёт", "Copy report", "Copiar informe");
    public static string ReportSend => T("Отправить на GitHub", "Send to GitHub", "Enviar a GitHub");
    public static string ReportCopied => T("Отчёт скопирован — можно вставить в письмо или сообщение", "Report copied — you can paste it into an email or message", "Informe copiado. Puedes pegarlo en un correo o mensaje");
    public static string ReportIssuePrefix => T("[Устройство]", "[Device]", "[Dispositivo]");
    public static string ReportShortened => T("GitHub получит сокращённый отчёт. Кнопка копирует полный текст.",
        "GitHub will get a shorter report. Copy retrieves the full text.",
        "GitHub recibirá una versión abreviada. El botón copia el informe completo.");
    public static string ReportTooLong => T("Полный отчёт скопирован. Нажмите ОК, затем в форме GitHub вставьте его в обязательное поле «Отчёт BatteryBar» (Ctrl+V). Перед отправкой проверьте, что текст начинается с версии BatteryBar.",
        "Full report copied. Click OK, then paste it into the required BatteryBar report field on GitHub (Ctrl+V). Check that the text starts with the BatteryBar version before submitting.",
        "Informe completo copiado. Pulsa Aceptar y pégalo en el campo obligatorio del informe BatteryBar en GitHub (Ctrl+V). Comprueba que empieza por la versión de BatteryBar.");
    public static string ReportOpening => T("Открываю GitHub — проверьте заявку и нажмите «Create»", "Opening GitHub — check the issue and press “Create”", "Abriendo GitHub. Revisa la solicitud y pulsa «Create»");
    public static string ReportUnnamed => T("Без названия", "Unnamed", "Sin nombre");
    public static string ReportConnected => T("подключено", "connected", "conectado");
}
