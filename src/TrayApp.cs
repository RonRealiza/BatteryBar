using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using BatteryBar.Providers;
using Microsoft.Win32;

namespace BatteryBar;

internal sealed class TrayApp : ApplicationContext, ISettingsHost
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "BatteryBar";

    // По окну на каждую панель задач, где показываем блок. Ключ — окно панели.
    private readonly Dictionary<IntPtr, OverlayWindow> _overlays = new();
    private readonly SynchronizationContext _ui;
    private readonly Settings _settings = Settings.Load();
    private readonly NotifyIcon _tray;
    private readonly DeviceTrayIcons _deviceTray;
    private readonly TrayMenu _menu;
    private readonly Updater _updater;
    private readonly System.Windows.Forms.Timer _updateTimer;
    private readonly Icon _icon;
    private readonly Icon _iconWithDot; // с красной точкой — есть обновление
    private SettingsWindow? _settingsWindow;
    private BatteryPanel? _overview, _notice;
    private readonly Dictionary<string, DischargeEstimate> _estimates = new();
    private readonly Dictionary<string, BatteryAlerts> _alerts = new();
    private List<DeviceBattery> VisibleDevices() => _devices.Where(d => _settings.For(d.Id).Visible(d)).ToList();
    private readonly BatteryMonitor _monitor;
    private readonly ChargeHistory _history = new(System.IO.Path.Combine(Log.Directory, "charge-history.json"));
    ChargeHistory ISettingsHost.History => _history;
    private readonly G435Legacy _legacyHeadset = new();
    int? ISettingsHost.ReadLegacyHeadset() => _legacyHeadset.ReadOnce();
    private readonly System.Windows.Forms.Timer _topmostTimer;
    private readonly Thread _layoutThread;
    private volatile bool _stopped;

    private IReadOnlyList<DeviceBattery> _devices = Array.Empty<DeviceBattery>();
    private IReadOnlyList<DeviceBattery> _polled = Array.Empty<DeviceBattery>();
    private volatile IReadOnlyList<TaskbarLayout> _layouts = Array.Empty<TaskbarLayout>();

    public TrayApp()
    {
        L.Apply(_settings.Language);

        // Первый контрол ставит WindowsFormsSynchronizationContext для UI-потока.
        using (var probe = new Control()) _ = probe.Handle;
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _updater = new Updater(_ui);
        // Обработчики, поставленные в очередь до выхода (например, «Установка…» перед обновлением),
        // могут сработать после ExitThreadCore — значок трея к тому времени уже освобождён.
        _updater.Changed += () =>
        {
            if (!_stopped) _tray!.Icon = _updater.Available != null ? _iconWithDot : _icon;
        };

        // Окно настроек и меню трея — WPF с темой Fluent (стиль Windows 11, светлая/тёмная по системе).
        // Объект Application нужен для ресурсов темы; цикл сообщений остаётся у WinForms.
        var wpf = System.Windows.Application.Current
                  ?? new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        // Ошибка в окне настроек или отчёта не должна ронять всю программу: пишем в журнал и продолжаем.
        System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (_, e) =>
        {
            Log.Write($"[wpf] {e.Exception}");
            e.Handled = true;
        };
#pragma warning disable WPF0001 // ThemeMode в .NET 9 помечен как экспериментальный
        wpf.ThemeMode = System.Windows.ThemeMode.System;
#pragma warning restore WPF0001
        _icon = CreateTrayIcon(withDot: false);
        _iconWithDot = CreateTrayIcon(withDot: true);

        var menu = _menu = new TrayMenu();
        menu.Add(() => L.Quick, "\uE83F", ShowOverview);
        menu.Add(() => L.MenuSettings, "", OpenSettings);
        menu.Add(() => L.MenuRefresh, "", () => _monitor!.RefreshNow());
        menu.Add(() => L.MenuInstallUpdate(_updater!.Available!.Version), "", () =>
        {
            OpenSettings();
            InstallUpdate();
        }, visible: () => _updater!.Available != null && !_updater.IsBusy);
        menu.AddSeparator();
        menu.Add(() => L.MenuExit, "", ExitThread);

        _tray = new NotifyIcon
        {
            Icon = _icon,
            Text = "BatteryBar",
            Visible = !_settings.HideAppIcon,
        };
        _deviceTray = new DeviceTrayIcons(menu, TrayClick);
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) TrayClick();
            else if (e.Button == MouseButtons.Right) menu.Show();
        };

        _monitor = new BatteryMonitor(new IBatteryProvider[]
        {
            new LogitechProvider(),
            new RazerProvider(),
            new HyperXProvider(),
            new HyperXCloudIIISProvider(),
            new HeadsetsProvider(),
            new ZornherProvider(),
            new AulaProvider(),
            new ReceiverProvider(),
            new G75Provider(_deviceTray.Activity.Watch, _deviceTray.Activity.LastInput),
            new TelinkProvider(() => _settings.TelinkEnabled),
            new G435Provider(),
            _legacyHeadset,
            new MacronixProvider(),
            new FamilyProvider(() => _settings.PmoEnabled),
            new MouseTelemetry(),
            new AudioTelemetry(),
            new GraphiteProvider(),
            new AttackSharkProvider(),
            new AkkoProvider(),
            new CompxMouseProvider(),
            new LamzuProvider(),
            new DualSenseProvider(),
            new DualShock4Provider(),
            new XboxProvider(),
            new AirPodsProvider(),
            new BluetoothProvider(),
        });
        _history.Enabled = _settings.HistoryEnabled;
        _monitor.Updated += _history.Observe;
        _monitor.Updated += devices => _ui.Post(_ =>
        {
            if (_stopped) return;
            var current = new List<DeviceBattery>();
            foreach (var d in devices)
            {
                if (!_estimates.TryGetValue(d.Id, out var estimate)) _estimates[d.Id] = estimate = new();
                var remaining = estimate.Observe(d, _history);
                current.Add(d with { Remaining = remaining, Confidence = estimate.Confidence });
            }
            foreach (var old in _polled.Where(o => !devices.Any(d => d.Id == o.Id)))
            {
                _estimates.Remove(old.Id);
                if (!_settings.For(old.Id).KeepOffline || devices.Any(d =>
                    (ConnectionPairs.CanHaveWirelessCopy(old.Id) || ConnectionPairs.CanHaveWirelessCopy(d.Id))
                    && ConnectionPairs.SameDevice(old, d))) continue;
                current.Add(old with { Offline = true, Sleeping = true, State = ChargeState.Unknown, Remaining = null });
            }
            _polled = current;
            _devices = Ordered(current);
            NotifyChanges();
            UpdateTooltip();
            Redraw();
            DevicesChanged?.Invoke();
        }, null);

        _topmostTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _topmostTimer.Tick += (_, _) =>
        {
            if (_overlays.Values.Any(o => o.IsDetached))
            {
                Log.Write("overlay detached from taskbar — recreating");
                Redraw();
            }
            foreach (var overlay in _overlays.Values) overlay.KeepOnTop();
        };
        _topmostTimer.Start();

        // Обновления: первая проверка через 30 секунд после запуска, дальше раз в 12 часов (если не отключено).
        _updateTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = (int)TimeSpan.FromHours(12).TotalMilliseconds;
            if (_settings.AutoCheckUpdates && _updater.State != UpdateState.Available)
                await _updater.CheckAsync();
        };
        _updateTimer.Start();

        // UI Automation к explorer.exe может подтормаживать — держим его вне UI-потока.
        _layoutThread = new Thread(LayoutLoop) { IsBackground = true, Name = "TaskbarLayout" };
        _layoutThread.SetApartmentState(ApartmentState.MTA);
        _layoutThread.Start();

        // Повторный запуск BatteryBar открывает настройки этой копии (см. Program.SignalRunningInstance).
        var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowSettingsEvent);
        new Thread(() =>
        {
            while (showSettings.WaitOne() && !_stopped)
                _ui.Post(_ => { if (!_stopped) OpenSettings(); }, null);
        }) { IsBackground = true, Name = "ShowSettings" }.Start();

        _monitor.Start();
        Log.Write("started");
    }

    private void TrayClick()
    {
        if (_settings.QuickClick) ShowOverview();
        else OpenSettings();
    }

    private void ShowOverview()
    {
        if (_overview != null) { _overview.Activate(); return; }
        _notice?.Close();
        var panel = _overview = new BatteryPanel(OpenSettings, _monitor.RefreshNow);
        panel.Closed += (_, _) => _overview = null;
        panel.UpdateRows(VisibleDevices());
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(panel);
        panel.Show();
        panel.Activate();
    }

    private void NotifyChanges()
    {
        if (!_settings.AlertsEnabled) return;
        bool allowed = _overview == null && BatteryPanel.CanNotify();
        var messages = new List<DeviceBattery>();
        foreach (var d in VisibleDevices())
        {
            var options = _settings.For(d.Id);
            if (options.Muted) continue;
            if (!_alerts.TryGetValue(d.Id, out var alerts)) _alerts[d.Id] = alerts = new();
            var kind = alerts.Observe(d, allowed);
            if (kind == AlertKind.Full && options.NotifyFull) messages.Add(d with { State = ChargeState.Full });
            if (kind is AlertKind.Low or AlertKind.Critical) messages.Add(d);
        }
        if (messages.Count == 0) return;
        _notice?.Close();
        var panel = _notice = new BatteryPanel();
        panel.Closed += (_, _) => _notice = null;
        panel.UpdateRows(messages);
        panel.Show();
        if (_settings.AlertSound) System.Media.SystemSounds.Asterisk.Play();
    }

    private void LayoutLoop()
    {
        while (!_stopped)
        {
            IReadOnlyList<TaskbarLayout> layouts = Array.Empty<TaskbarLayout>();
            try
            {
                layouts = TaskbarLocator.LocateAll();
            }
            catch (Exception ex)
            {
                Log.Error("layout", ex);
            }

            if (!layouts.SequenceEqual(_layouts))
            {
                foreach (var l in layouts.Except(_layouts))
                    Log.Write($"layout: {l}");
                _layouts = layouts;
                _ui.Post(_ => Redraw(), null);
            }
            Thread.Sleep(1000);
        }
    }

    private static OverlayWindow CreateOverlay()
    {
        var overlay = new OverlayWindow();
        overlay.CreateControl();
        _ = overlay.Handle;
        return overlay;
    }

    /// <summary>
    /// Устройства в порядке пользователя (не упорядоченные им — следом, как пришли от опроса)
    /// и с его названиями, если он их задал.
    /// </summary>
    private List<DeviceBattery> Ordered(IReadOnlyList<DeviceBattery> devices)
    {
        var order = _settings.DeviceOrder;
        return devices.Select((d, i) => (d: _settings.For(d.Id).Apply(d), i))
            .OrderBy(x => order.IndexOf(x.d.Id) is var k && k >= 0 ? k : order.Count + x.i)
            .Select(x => _settings.CustomNames.TryGetValue(x.d.Id, out var name) ? x.d with { Name = name, OriginalName = x.d.Name } : x.d)
            .Select(d => _settings.CustomIcons.TryGetValue(d.Id, out var icon) ? d with { Icon = icon } : d)
            .ToList();
    }

    /// <summary>Своё название устройства; пустое — вернуть то, что сообщает само устройство.</summary>
    private void RenameDevice(string id, string? name)
    {
        name = name?.Trim();
        string original = _polled.FirstOrDefault(d => d.Id == id)?.Name ?? "";
        if (string.IsNullOrEmpty(name) || name == original)
            _settings.CustomNames.Remove(id);
        else
            _settings.CustomNames[id] = name;
        _settings.Save();
        Log.Write($"device renamed: {original} -> {(_settings.CustomNames.TryGetValue(id, out var n) ? n : "(original)")}");
        _devices = Ordered(_polled);
        UpdateTooltip();
        Redraw();
        DevicesChanged?.Invoke();
    }

    /// <summary>
    /// Новый порядок после перетаскивания (на панели задач или в настройках). Видимые устройства — как перетащили,
    /// остальные подключённые — следом, а сейчас отключённые остаются в списке, чтобы вернуться на своё место.
    /// </summary>
    private void SetDeviceOrder(IReadOnlyList<string> ids)
    {
        var shown = ids.ToList();
        var rest = _devices.Select(d => d.Id).Where(id => !shown.Contains(id)).ToList();
        var absent = _settings.DeviceOrder.Where(id => !shown.Contains(id) && !rest.Contains(id));
        _settings.DeviceOrder = shown.Concat(rest).Concat(absent).ToList();
        _settings.Save();
        Log.Write($"device order: {string.Join(", ", _devices.Where(d => shown.Contains(d.Id)).OrderBy(d => shown.IndexOf(d.Id)).Select(d => d.Name))}");
        _devices = Ordered(_polled);
        UpdateTooltip();
        Redraw();
        DevicesChanged?.Invoke();
    }

    private void Redraw()
    {
        var visible = VisibleDevices();
        _overview?.UpdateRows(visible);
        var rendered = new HashSet<string>();
        var layouts = _layouts;
        var defaults = _settings.Filter(layouts);
        var taskbar = visible.Where(d => d.Options.OnTaskbar(_settings.ShowOnTaskbar)).ToList();
        var groups = layouts.ToDictionary(l => l.Handle, l =>
            taskbar.Where(d => d.Options.OnMonitor(l.Monitor, defaults.Contains(l))).ToList());
        var shown = layouts.Where(l => groups[l.Handle].Count > 0).ToList();
        var wanted = shown.Select(l => l.Handle).ToHashSet();

        foreach (var handle in _overlays.Keys.Where(h => !wanted.Contains(h)).ToList())
        {
            _overlays[handle].Dispose();
            _overlays.Remove(handle);
        }

        foreach (var layout in shown)
        {
            try
            {
                if (!_overlays.TryGetValue(layout.Handle, out var overlay) || overlay.IsOrphaned || overlay.IsDetached || overlay.IsDisposed)
                {
                    // Новая панель задач, или Проводник перезапустился и унёс окно вместе со старой.
                    if (overlay is { IsDisposed: false }) overlay.Dispose();
                    overlay = CreateOverlay();
                    overlay.Reordered += SetDeviceOrder;
                    overlay.OverviewRequested += ShowOverview;
                    _overlays[layout.Handle] = overlay;
                }
                overlay.Render(groups[layout.Handle], layout.Place(_settings.Position, _settings.EdgeOffset),
                    _settings.Appearance());
                if (overlay.IsPresented) rendered.UnionWith(groups[layout.Handle].Select(d => d.Id));
            }
            catch (Exception ex)
            {
                Log.Error("render", ex);
            }
        }
        try
        {
            _deviceTray.Update(visible.Where(d => TaskbarCompatibility.NeedsTray(
                d.Options.InTray(_settings.ShowInTray), d.Options.OnTaskbar(_settings.ShowOnTaskbar),
                rendered.Contains(d.Id))).ToList(), _settings.LevelColors);
        }
        catch (Exception ex) { Log.Error("tray icons", ex); }
    }

    /// <summary>Открыть окно настроек, как только запустится цикл сообщений.</summary>
    public void ShowSettingsOnStart() => _ui.Post(_ => OpenSettings(), null);

    /// <summary>Открыть окно «Устройство не определилось?» сразу после запуска (для проверки).</summary>
    public void ShowReportOnStart() => _ui.Post(_ =>
    {
        var window = new ReportWindow(() => _polled);
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
        window.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen;
        window.Show();
    }, null);

    /// <summary>Открыть меню трея у курсора сразу после запуска (для проверки внешнего вида).</summary>
    public void ShowMenuOnStart() => _ui.Post(_ => _menu.Show(), null);

    private void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            if (_settingsWindow.WindowState == System.Windows.WindowState.Minimized)
                _settingsWindow.WindowState = System.Windows.WindowState.Normal;
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(this);
        // Клавиатура в WPF-окне внутри цикла сообщений WinForms.
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(_settingsWindow);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    // ISettingsHost

    public event Action? DevicesChanged;

    Settings ISettingsHost.Settings => _settings;

    IReadOnlyList<DeviceBattery> ISettingsHost.Devices => _devices;

    void ISettingsHost.SetDeviceOrder(IReadOnlyList<string> ids) => SetDeviceOrder(ids);

    void ISettingsHost.RenameDevice(string id, string? name) => RenameDevice(id, name);

    /// <summary>Свой значок устройства; null — снова подбирать автоматически.</summary>
    void ISettingsHost.SetDeviceIcon(string id, DeviceIcon? icon)
    {
        if (icon is { } chosen) _settings.CustomIcons[id] = chosen;
        else _settings.CustomIcons.Remove(id);
        _settings.Save();
        Log.Write($"device icon: {_polled.FirstOrDefault(d => d.Id == id)?.Name} -> {(icon?.ToString() ?? "auto")}");
        _devices = Ordered(_polled);
        Redraw();
        DevicesChanged?.Invoke();
    }

    IReadOnlyList<TaskbarLayout> ISettingsHost.Layouts => _layouts;

    bool ISettingsHost.Autostart
    {
        get => IsAutostart();
        set => SetAutostart(value);
    }

    bool ISettingsHost.IsDebugBuild =>
        Environment.ProcessPath?.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) == true;

    void ISettingsHost.ApplySettings()
    {
        _history.Enabled = _settings.HistoryEnabled;
        _settings.Save();
        Log.Write($"settings: display={_settings.Display} monitors={_settings.Monitors} {string.Join(",", _settings.SelectedMonitors)} hideIcon={_settings.HideAppIcon} separator={_settings.Separator} position={_settings.Position} offset={_settings.EdgeOffset} charge={_settings.Charge} scale={_settings.IconScale}");
        _tray.Visible = !_settings.HideAppIcon;
        _devices = Ordered(_polled);
        UpdateTooltip();
        if (!_settings.AlertsEnabled) { _notice?.Close(); _alerts.Clear(); }
        Redraw();
    }

    void ISettingsHost.RefreshNow() => _monitor.RefreshNow();

    void ISettingsHost.Preview() => Redraw();

    Updater ISettingsHost.Updater => _updater;

    void ISettingsHost.InstallUpdate() => InstallUpdate();

    private void InstallUpdate() => _ = _updater.InstallAsync(ExitThread);

    void ISettingsHost.LanguageChanged()
    {
        _settings.Save();
        L.Apply(_settings.Language);
        Log.Write($"language: {_settings.Language} ({L.Current})");
        UpdateTooltip();
        Redraw();

        // Тексты окна читаются при его создании — переоткрываем на том же месте, уже после текущего события.
        if (_settingsWindow is not { } old) return;
        double left = old.Left, top = old.Top;
        _ui.Post(_ =>
        {
            old.Close();
            OpenSettings();
            if (_settingsWindow is { } fresh)
            {
                fresh.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
                fresh.Left = left;
                fresh.Top = top;
            }
        }, null);
    }


    private void UpdateTooltip()
    {
        var visible = VisibleDevices();
        string text = visible.Count == 0
            ? L.NoDevicesTooltip
            : string.Join("\n", visible.Select(d => visible.Count == 1 ? DeviceTrayIcons.Tooltip(d)
                : $"{d.Name}: {d.Percent?.ToString() ?? "?"}%" + (d.Remaining is TimeSpan t ? $"  {L.Estimate(t)}" : $"  {L.Status(d)}")));
        // NotifyIcon.Text ограничен 127 символами.
        _tray.Text = text.Length > 127 ? text[..127] : text;
    }

    /// <summary>Иконка приложения из ресурсов, в размере маленьких иконок трея для текущего масштаба.</summary>
    /// <param name="withDot">Добавить красную точку в правый верхний угол — вышла новая версия.</param>
    private static Icon CreateTrayIcon(bool withDot)
    {
        var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/assets/BatteryBar.ico"));
        using var stream = info.Stream;
        var icon = new Icon(stream, SystemInformation.SmallIconSize);
        if (!withDot) return icon;

        int size = icon.Width;
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawIcon(icon, new Rectangle(0, 0, size, size));
            float d = size * 0.5f;
            var dot = new RectangleF(size - d, 0, d, d);
            using var outline = new SolidBrush(Color.FromArgb(255, 32, 32, 32));
            using var red = new SolidBrush(Color.FromArgb(255, 232, 64, 72));
            g.FillEllipse(outline, dot);
            dot.Inflate(-Math.Max(1f, size / 16f), -Math.Max(1f, size / 16f));
            g.FillEllipse(red, dot);
        }
        icon.Dispose();
        return Icon.FromHandle(bmp.GetHicon());
    }

    private static bool IsAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) != null;
    }

    private static void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
        else
            key.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    protected override void ExitThreadCore()
    {
        _stopped = true;
        _overview?.Close();
        _notice?.Close();
        _monitor.Dispose();
        _topmostTimer.Dispose();
        _updateTimer.Dispose();
        _settingsWindow?.Close();
        _tray.Visible = false;
        _tray.Dispose();
        _deviceTray.Dispose();
        foreach (var overlay in _overlays.Values) overlay.Close();
        base.ExitThreadCore();
    }
}
