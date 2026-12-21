using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BatteryBar;

internal enum MonitorMode { Primary, All, Selected }

internal enum DisplayMode { Taskbar, Tray, Both }

/// <summary>
/// Где на панели задач стоит блок. Слева от «Пуска»: сразу за погодой, посередине или вплотную к «Пуску».
/// Справа: сразу за приложениями, посередине или вплотную к трею. Порядок — как в списке настроек.
/// </summary>
internal enum TaskbarPosition { AfterWidgets, CenterLeft, BeforeStart, AfterApps, CenterRight, BeforeTray }

/// <summary>Настройки пользователя в %LOCALAPPDATA%\BatteryBar\settings.json.</summary>
internal sealed class Settings
{
    private static readonly string FilePath = Path.Combine(Log.Directory, "settings.json");

    // Keep saved numeric IDs stable. Retired languages use the system default.
    public Language Language
    {
        get;
        set => field = Enum.IsDefined(value) ? value : Language.Auto;
    } = Language.Auto;

    /// <summary>Проверять обновления на GitHub автоматически (после запуска и раз в 12 часов).</summary>
    public bool AutoCheckUpdates { get; set; } = true;

    public DisplayMode Display { get; set; } = DisplayMode.Taskbar;

    /// <summary>Скрыть значок самой программы в трее (настройки тогда открываются повторным запуском BatteryBar).</summary>
    public bool HideAppIcon { get; set; }
    public bool HistoryEnabled { get; set; }
    public bool TelinkEnabled { get; set; }
    public bool PmoEnabled { get; set; }
    public bool AlertsEnabled { get; set; }
    public bool AlertSound { get; set; }
    public bool QuickClick { get; set; }
    public Dictionary<string, DeviceOptions> Options { get; set; } = new();
    public DeviceOptions For(string id) => Options.GetValueOrDefault(id) ?? DeviceOptions.Default;

    [JsonIgnore] public bool ShowOnTaskbar => Display != DisplayMode.Tray;

    [JsonIgnore] public bool ShowInTray => Display != DisplayMode.Taskbar;

    public MonitorMode Monitors { get; set; } = MonitorMode.Primary;

    public SeparatorStyle Separator { get; set; } = SeparatorStyle.Gap;

    public ChargeDisplay Charge { get; set; } = ChargeDisplay.Percent;

    /// <summary>Старые настройки задавали один масштаб для текста и значков.</summary>
    public int IconScale { get; set; } = 100;
    public int? TextScale { get; set; }
    public int? DeviceGap { get; set; }
    public int LineWidth { get; set; } = 1;
    public int? LineColor { get; set; }
    public string LabelFont { get; set; } = "Segoe UI";
    public int LabelWeight { get; set; } = 1;
    public bool LevelColors { get; set; }
    public bool HidePercent { get; set; }

    internal OverlayStyle Appearance() => new(Separator, Charge, Math.Clamp(IconScale, 80, 150) / 100f,
        Math.Clamp(TextScale ?? IconScale, 80, 150) / 100f, DeviceGap, Math.Clamp(LineWidth, 1, 4),
        LineColor, LabelFont, LabelWeight, LevelColors, HidePercent);

    private TaskbarPosition _position = TaskbarCompatibility.Classic
        ? TaskbarPosition.BeforeTray : TaskbarPosition.AfterWidgets;
    public TaskbarPosition Position
    {
        get => _position;
        set => _position = TaskbarCompatibility.Classic ? value switch
        {
            TaskbarPosition.AfterWidgets => TaskbarPosition.AfterApps,
            TaskbarPosition.CenterLeft => TaskbarPosition.CenterRight,
            TaskbarPosition.BeforeStart => TaskbarPosition.BeforeTray,
            _ => value
        } : value;
    }

    /// <summary>Дополнительный отступ (пиксели при 100% масштабе) от погоды — для положения «справа от погоды».</summary>
    public int OffsetFromWidgets { get; set; }

    /// <summary>Дополнительный отступ от трея — для положения «слева от трея».</summary>
    public int OffsetFromTray { get; set; }

    /// <summary>Отступ для текущего положения: у остальных положений его нет.</summary>
    [JsonIgnore]
    public int EdgeOffset => Position switch
    {
        TaskbarPosition.AfterWidgets => OffsetFromWidgets,
        TaskbarPosition.BeforeTray => OffsetFromTray,
        _ => 0,
    };

    /// <summary>
    /// Порядок устройств, который пользователь задал перетаскиванием (Id устройств). Устройства не из списка
    /// идут после, в обычном порядке: клавиатуры, мыши, гарнитуры, геймпады.
    /// </summary>
    public List<string> DeviceOrder { get; set; } = new();

    /// <summary>Свои названия устройств (Id → название), например «Cobra Pro» вместо «Razer Mouse Dock Pro».</summary>
    public Dictionary<string, string> CustomNames { get; set; } = new();

    /// <summary>Значки, выбранные пользователем (Id → значок), — для устройств, которым программа не подобрала подходящий.</summary>
    public Dictionary<string, DeviceIcon> CustomIcons { get; set; } = new();

    /// <summary>Имена дисплеев (\\.\DISPLAY2) для режима Selected.</summary>
    public List<string> SelectedMonitors { get; set; } = new();

    /// <summary>Какие панели задач показывать. Если выбранных мониторов сейчас нет — показываем на главном.</summary>
    public List<TaskbarLayout> Filter(IReadOnlyList<TaskbarLayout> taskbars)
    {
        var shown = Monitors switch
        {
            MonitorMode.All => taskbars.ToList(),
            MonitorMode.Selected => taskbars.Where(t => SelectedMonitors.Contains(t.Monitor)).ToList(),
            _ => taskbars.Where(t => t.IsPrimary).ToList(),
        };
        return shown.Count > 0 ? shown : taskbars.Where(t => t.IsPrimary).ToList();
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception ex)
        {
            Log.Error("settings load", ex);
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Log.Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Log.Error("settings save", ex);
        }
    }
}
