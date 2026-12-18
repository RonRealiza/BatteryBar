using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace BatteryBar;

/// <summary>Периодически опрашивает все провайдеры в фоновом потоке.</summary>
internal sealed class BatteryMonitor : IDisposable
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);

    // Обычное устройство убираем после стольких пропущенных опросов подряд (один пропуск — случайный сбой).
    private const int MissesToHide = 2;

    // Выключенную мышь Logitech ресивер опознаёт явно (провайдер сообщает Offline), а если ответа нет вовсе —
    // держим последнее значение долго и сохраняем его на диск.
    private static readonly TimeSpan StickyStaleAfter = TimeSpan.FromHours(12);
    private static readonly string StatePath = Path.Combine(Log.Directory, "last-seen.json");

    private readonly IReadOnlyList<IBatteryProvider> _providers;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private readonly Dictionary<string, (DeviceBattery Device, DateTime Seen)> _lastSeen = new();
    private readonly Dictionary<string, IBatteryProvider> _owner = new();
    private readonly Dictionary<string, int> _misses = new();
    private readonly Dictionary<IBatteryProvider, DateTime> _lastPoll = new();
    private readonly HashSet<IBatteryProvider> _failed = new();
    private volatile bool _forceAll;
    private volatile bool _stopped;
    private string? _lastSummary;
    private readonly StateCheckpoint _checkpoint = new();

    public event Action<IReadOnlyList<DeviceBattery>>? Updated;

    public BatteryMonitor(IReadOnlyList<IBatteryProvider> providers)
    {
        _providers = providers;
        _thread = new Thread(Run) { IsBackground = true, Name = "BatteryMonitor" };
    }

    public void Start() => _thread.Start();

    public void RefreshNow()
    {
        _forceAll = true;
        _wake.Set();
    }

    // Мыши Logitech, Razer и LAMZU и клавиатуры AULA засыпают, и ресивер их не видит — держим последнее значение, пока не ответят.
    // Logitech по проводу (слот 0xFF), LAMZU и мыши CompX по кабелю (lamzu-usb:, compx-usb:) не засыпают:
    // пропали — значит, кабель вынули.
    private static bool IsSticky(string id) =>
        (id.StartsWith("logi:", StringComparison.Ordinal) && !id.EndsWith("|255", StringComparison.Ordinal))
        || id.StartsWith("razer:", StringComparison.Ordinal)
        || id.StartsWith("lamzu:", StringComparison.Ordinal) // не lamzu-usb:
        || id.StartsWith("aula:", StringComparison.Ordinal)
        || id.StartsWith("nk:", StringComparison.Ordinal)
        || id.StartsWith("ajazz:", StringComparison.Ordinal)
        || id.StartsWith("akko:", StringComparison.Ordinal)
        || (id != ConnectionPairs.PhantomCable && id.StartsWith("compx:", StringComparison.Ordinal));

    private void Run()
    {
        LoadState();
        if (_lastSeen.Count > 0)
            Updated?.Invoke(InDisplayOrder(WithoutStaleCopies(new HashSet<string>())));

        while (!_stopped)
        {
            bool force = _forceAll;
            _forceAll = false;
            var polled = new HashSet<IBatteryProvider>();
            var fresh = new HashSet<string>();

            foreach (var provider in _providers)
            {
                var now = DateTime.UtcNow;
                if (!force && _lastPoll.TryGetValue(provider, out var last) && now - last < provider.PollInterval - TimeSpan.FromMilliseconds(500))
                    continue;
                _lastPoll[provider] = now;
                polled.Add(provider);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    if (force) provider.RefreshNow();
                    foreach (var d in provider.Poll())
                    {
                        // Одно и то же устройство может прийти дважды (по проводу и через ресивер) — оставляем первое.
                        if (!fresh.Add(d.Id)) continue;
                        _lastSeen[d.Id] = (d, d.UpdatedUtc == default ? DateTime.UtcNow : d.UpdatedUtc);
                        _owner[d.Id] = provider;
                        _misses[d.Id] = 0;
                    }
                    // Одиночный ответ «недоступно» бывает и от помех в эфире — убираем после двух подряд.
                    foreach (var id in provider.Offline)
                    {
                        if (fresh.Contains(id) || !_lastSeen.ContainsKey(id)) continue;
                        fresh.Add(id); // чтобы ниже не посчитать пропуск второй раз
                        if ((_misses[id] = _misses.GetValueOrDefault(id) + 1) < MissesToHide) continue;
                        Log.Write($"{_lastSeen[id].Device.Name}: switched off");
                        Forget(id);
                    }
                }
                catch (Exception ex)
                {
                    _failed.Add(provider);
                    polled.Remove(provider);
                    if (ex is TimeoutException or OperationCanceledException)
                        Log.Write($"{provider.Name}: poll timed out");
                    else Log.Error(provider.Name, ex);
                }
                if (polled.Contains(provider)) _failed.Remove(provider);
                if (timer.ElapsedMilliseconds > 2000)
                    Log.Write($"{provider.Name}: slow poll {timer.ElapsedMilliseconds} ms");
            }

            var nowUtc = DateTime.UtcNow;
            foreach (var id in _lastSeen.Keys.ToList())
            {
                if (fresh.Contains(id)) continue;
                if (_owner.TryGetValue(id, out var source) && !source.Enabled) Forget(id);
                else if (IsSticky(id))
                {
                    // Спящая мышь не отвечает ресиверу — показываем последнее значение, пока она не молчит слишком долго.
                    if (nowUtc - _lastSeen[id].Seen > StickyStaleAfter) Forget(id);
                }
                else if (source != null && (_failed.Contains(source) || source.MissingReading(id)))
                {
                    if (nowUtc - _lastSeen[id].Seen >= TimeSpan.FromMinutes(5)) Forget(id);
                }
                else if (source != null && polled.Contains(source)
                         && (_misses[id] = _misses.GetValueOrDefault(id) + 1) >= MissesToHide)
                {
                    Forget(id);
                }
            }
            var shown = InDisplayOrder(Deduplicate(WithoutStaleCopies(fresh)));

            string summary = string.Join(", ", shown.Select(d => $"{d.Name}={d.Percent?.ToString() ?? "?"}%/{d.State}"));
            if (summary != _lastSummary)
            {
                Log.Write($"shown: {(summary.Length > 0 ? summary : "none")}");
                _lastSummary = summary;
            }
            SaveState();
            Updated?.Invoke(shown);

            _wake.WaitOne(Tick);
        }
        SaveState(force: true);
        foreach (var provider in _providers.OfType<IDisposable>())
        {
            try { provider.Dispose(); }
            catch (Exception ex) { Log.Error("provider shutdown", ex); }
        }
    }

    /// <summary>
    /// Мышь подключили кабелем — ресивер её больше не слышит, но запомненное значение осталось.
    /// Из запомненных записей того же устройства показываем одну: ту, что отвечает сейчас, а если не отвечает
    /// ни одна (сразу после запуска) — последнюю по времени.
    /// </summary>
    private List<DeviceBattery> WithoutStaleCopies(HashSet<string> fresh) =>
        _lastSeen.Values
            .Where(v => fresh.Contains(v.Device.Id)
                || !(IsSticky(v.Device.Id) || ConnectionPairs.CanHaveWirelessCopy(v.Device.Id))
                || !_lastSeen.Values.Any(o => ConnectionPairs.SameDevice(v.Device, o.Device)
                && (fresh.Contains(o.Device.Id) || o.Seen > v.Seen)))
            .Select(v =>
            {
                bool stale = !_owner.TryGetValue(v.Device.Id, out var origin) || _failed.Contains(origin) || origin.MissingReading(v.Device.Id) ||
                    (v.Device.Id == "g435:0acb" && DateTime.UtcNow - v.Seen >= TimeSpan.FromMinutes(2));
                bool sleeping = stale || (origin != null && DateTime.UtcNow - v.Seen >= origin.SleepAfter);
                return v.Device with { UpdatedUtc = v.Seen, Stale = stale, Sleeping = sleeping,
                    State = sleeping ? ChargeState.Unknown : v.Device.State };
            })
            .ToList();

    /// <summary>
    /// Устройство из общего модуля (Bluetooth через Windows) прячем, если его уже показывает специализированный:
    /// «DualSense» и «DualSense Wireless Controller» — один и тот же геймпад.
    /// </summary>
    private List<DeviceBattery> Deduplicate(List<DeviceBattery> devices)
    {
        bool IsFallback(DeviceBattery d) => _owner.TryGetValue(d.Id, out var p) && p.IsFallback;
        // Номер у однотипных устройств («DualSense 2») при сравнении не учитываем.
        static string BaseName(string name) => System.Text.RegularExpressions.Regex.Replace(name, @"\s+\d+$", "");
        static bool Same(string a, string b) =>
            a.Contains(b, StringComparison.OrdinalIgnoreCase) || b.Contains(a, StringComparison.OrdinalIgnoreCase);

        var fallbacks = devices.Where(IsFallback).ToList();
        var result = new List<DeviceBattery>();
        foreach (var d in devices.Where(d => !IsFallback(d)))
        {
            // Геймпад Xbox по Bluetooth: Windows.Gaming.Input отдаёт неверную ёмкость («100 из 1000» при полном
            // заряде), а Bluetooth-свойство Windows — верный процент, как в «Параметрах». Берём процент оттуда,
            // а статус зарядки оставляем от модуля Xbox (Bluetooth его не знает).
            if (d.Id.StartsWith("xbox:", StringComparison.Ordinal)
                && fallbacks.FirstOrDefault(f => !f.Stale && Same(f.Name, BaseName(d.Name))) is { Percent: { } btPercent })
                result.Add(d with { Percent = btPercent, Transport = "Bluetooth" });
            else
                result.Add(d);
        }
        var specific = result.Select(d => BaseName(d.Name)).ToList();
        result.AddRange(fallbacks.Where(f => !specific.Any(name => Same(f.Name, name))));
        return result;
    }

    /// <summary>Порядок показа: клавиатуры, мыши, гарнитуры, затем геймпады и остальное; внутри типа — как раньше.</summary>
    private static List<DeviceBattery> InDisplayOrder(IEnumerable<DeviceBattery> devices) =>
        devices.OrderBy(d => d.Kind switch
        {
            DeviceKind.Keyboard => 0,
            DeviceKind.Mouse => 1,
            DeviceKind.Headset => 2,
            DeviceKind.Gamepad => 3,
            _ => 4,
        }).ToList();

    private void Forget(string id)
    {
        _lastSeen.Remove(id);
        _owner.Remove(id);
        _misses.Remove(id);
    }

    private sealed record SavedEntry(DeviceBattery Device, DateTime Seen);

    private void LoadState()
    {
        try
        {
            if (!File.Exists(StatePath)) return;
            var entries = JsonSerializer.Deserialize<List<SavedEntry>>(File.ReadAllText(StatePath));
            var now = DateTime.UtcNow;
            foreach (var e in entries ?? new List<SavedEntry>())
            {
                // Discard legacy secondary ATK entries so a stale cable icon cannot survive an upgrade.
                if (ConnectionPairs.LegacyAtkCopy(e.Device)) continue;
                // Старые записи Logitech без «|» в Id — от прежней версии, где Id строился по имени.
                bool legacy = e.Device.Id.StartsWith("logi:", StringComparison.Ordinal) && !e.Device.Id.Contains('|');
                // Первая версия модуля запоминала кабель LAMZU как lamzu:…:001C. Кабель не засыпает.
                bool legacyLamzuCable = e.Device.Id.StartsWith("lamzu:", StringComparison.Ordinal)
                    && e.Device.Id.EndsWith(":001C", StringComparison.OrdinalIgnoreCase);
                // Аксессуары Razer без батареи (подсветка) прошлые версии ошибочно запоминали.
                if (IsSticky(e.Device.Id) && !legacy && !legacyLamzuCable && !Providers.RazerProvider.IsAccessoryId(e.Device.Id)
                    && now - e.Seen <= StickyStaleAfter)
                    _lastSeen[e.Device.Id] = (e.Device, e.Seen);
            }
            Log.Write($"restored {_lastSeen.Count} device(s) from last run");
        }
        catch (Exception ex)
        {
            Log.Error("load state", ex);
        }
    }

    private void SaveState(bool force = false)
    {
        try
        {
            var devices = _lastSeen.Values.Where(v => IsSticky(v.Device.Id)).ToArray();
            var now = Environment.TickCount64;
            if (!_checkpoint.ShouldSave(devices, now, force)) return;
            var entries = devices.Select(v => new SavedEntry(v.Device, v.Seen)).ToList();
            string json = JsonSerializer.Serialize(entries);
            Directory.CreateDirectory(Log.Directory);
            File.WriteAllText(StatePath, json);
            _checkpoint.Saved(devices, now);
        }
        catch (Exception ex)
        {
            Log.Error("save state", ex);
        }
    }

    public void Dispose()
    {
        _stopped = true;
        _wake.Set();
    }
}
