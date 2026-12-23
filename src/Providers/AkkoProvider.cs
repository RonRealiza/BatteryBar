using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

namespace BatteryBar.Providers;

/// <summary>
/// Клавиатуры Akko и MonsGeek на чипах RongYuan (в том числе магнитные, например Akko 5075 V5 TMR) и мыши на тех же
/// ресиверах (например, AJAZZ AJ179 APEX) через 2.4 ГГц ресивер.
/// Протокол — по monsgeek-akko-linux и Open-Akko: служебная коллекция 0xFFFF:0x0002, feature-отчёты по 64 байта
/// (номер отчёта 0). Команда ресиверу 0xF7 — его состояние: [0] есть ответ, [1] заряд клавиатуры 0–100, [3] клавиатура
/// заряжается, [6] кто на связи (1 — клавиатура, 2 — мышь, 3 — обе). Заряд мыши — в [2]: так ответил ресивер AJAZZ
/// с мышью (02 в [6], 99% и затем 98% в [2]); признака зарядки мыши в ответе не нашлось.
/// Ресивер отвечает сам, по последнему пакету от клавиатуры, — клавиатуре ничего не отправляется.
/// </summary>
/// <remarks>
/// Код ресивера 38EE (как у Akko 5075 V5 TMR) в этих проектах не описан — устройство канала совпадает,
/// поэтому пробуем тот же запрос, а сырые ответы пишем в журнал.
/// </remarks>
internal sealed class AkkoProvider : IBatteryProvider
{
    private const int AkkoVendorId = 0x38EE;
    private const int RongYuanVendorId = 0x3151;
    // Ресиверы MonsGeek/Akko с кодом 3151, для которых запрос описан (у самих клавиатур на проводе он означает другое).
    private static readonly int[] RongYuanDongles = { 0x4011, 0x5007, 0x5020, 0x5037, 0x5038, 0x503A, 0x503F, 0x5040, 0x504B };
    private const int FeatureLength = 65; // номер отчёта + 64 байта
    private const byte CmdDongleStatus = 0xF7;

    private string? _lastRaw;

    public string Name => "akko";

    public TimeSpan PollInterval => TimeSpan.FromSeconds(15);

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        var candidates = DeviceList.Local.GetHidDevices()
            .Where(d => d.VendorID == AkkoVendorId || (d.VendorID == RongYuanVendorId && RongYuanDongles.Contains(d.ProductID)))
            .Where(IsConfigInterface);
        foreach (var dev in candidates)
        {
            try
            {
                if (!dev.TryOpen(out var stream)) continue;
                using (stream)
                {
                    var r = DongleStatus(stream);
                    string raw = r == null ? "no reply" : string.Join(" ", r.Skip(1).Take(10).Select(b => b.ToString("X2")));
                    if (raw != _lastRaw)
                    {
                        Log.Write($"akko {dev.VendorID:X4}:{dev.ProductID:X4} raw: {raw}");
                        _lastRaw = raw;
                    }

                    // Со смещением на номер отчёта: [2] — заряд клавиатуры, [3] — заряд мыши, [7] — кто на связи
                    // (бит 1 — клавиатура, бит 2 — мышь). Признак «есть ответ» в [1] ресивер 38EE не выставляет
                    // (у Akko 5075 V5 TMR там 0), поэтому не смотрим на него. Сразу после включения ресивер отвечает
                    // нулевым зарядом, пока устройство его не прислало, — такой не показываем.
                    if (r == null) continue;
                    string id = $"akko:{dev.VendorID:X4}:{dev.ProductID:X4}";
                    if (dev.VendorID == RongYuanVendorId && dev.ProductID == 0x4011 &&
                        string.Equals(dev.GetProductName()?.Trim(), "2.4G Wireless Keyboard", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(dev.GetManufacturer()?.Trim(), "ROYUAN", StringComparison.OrdinalIgnoreCase) &&
                        ReceiverProvider.HasUsage(dev, 0xFFFF0002))
                    {
                        // #78. Some 4011 receivers don't set bit 0 of byte 7.
                        // Both the ID and product string are shared across keyboards.
                        if (RoyuanLevel(r) is int p)
                            result.Add(new(id, "ROYUAN 2.4G", DeviceKind.Keyboard, p, ChargeState.Unknown)
                                { Transport = "2.4" });
                        continue;
                    }
                    var (keyboard, keyboardCharging, mouse) = Read(r);
                    if (keyboard is { } k)
                        result.Add(new DeviceBattery(id, NameOf(dev), DeviceKind.Keyboard,
                            k, keyboardCharging ? ChargeState.Charging : ChargeState.Discharging));
                    if (mouse is { } m)
                        result.Add(new DeviceBattery(id + ":mouse", NameOf(dev), DeviceKind.Mouse, m, ChargeState.Discharging));
                }
            }
            catch (Exception ex)
            {
                Log.Error("akko", ex);
            }
        }
        return result.DistinctBy(d => d.Id).ToArray();
    }

    internal static int? RoyuanLevel(ReadOnlySpan<byte> r) =>
        r.Length == 65 && r is [0, not 0xF7, >= 1 and <= 100, ..] &&
        ((r[7] & 1) != 0 || r[6] == 1 || r[1] == r[2]) ? r[2] : null;

    /// <summary>Заряд клавиатуры (и идёт ли зарядка) и мыши из ответа ресивера (с номером отчёта в [0]); null — нет на связи.</summary>
    private static (int? Keyboard, bool KeyboardCharging, int? Mouse) Read(byte[] r)
    {
        int? keyboard = (r[7] & 1) != 0 && r[2] is >= 1 and <= 100 ? r[2] : null;
        int? mouse = (r[7] & 2) != 0 && r[3] is >= 1 and <= 100 ? r[3] : null;
        return (keyboard, keyboard != null && r[4] == 1, mouse);
    }

    /// <summary>Служебная коллекция: страница 0xFFFF, feature-отчёт на 64 байта.</summary>
    private static bool IsConfigInterface(HidDevice d)
    {
        try
        {
            return d.GetMaxFeatureReportLength() == FeatureLength
                   && d.GetReportDescriptor().DeviceItems.Any(i => i.Usages.GetAllValues().Any(u => u >> 16 == 0xFFFF));
        }
        catch
        {
            return false;
        }
    }

    private static byte[]? DongleStatus(HidStream stream)
    {
        var tx = new byte[FeatureLength];
        tx[1] = CmdDongleStatus;
        // Контрольный байт команды: 255 − (сумма байтов 0..6 команды) — для F7 это 0x08.
        tx[8] = (byte)(255 - (CmdDongleStatus & 0xFF));
        stream.SetFeature(tx);

        // Ресивер отвечает из своей памяти почти сразу; на всякий случай — несколько попыток.
        // Последний ответ возвращаем, даже если он без признака «есть ответ», — он нужен журналу.
        var rx = new byte[FeatureLength];
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Thread.Sleep(20);
            stream.GetFeature(rx);
            if (rx[7] is >= 1 and <= 3) break;
        }
        return rx;
    }

    /// <summary>«Akko 2.4G Wireless Keyboard» → «Akko»: название модели ресивер не сообщает.</summary>
    private static string NameOf(HidDevice d)
    {
        string name;
        try { name = d.GetProductName() ?? ""; }
        catch { name = ""; }
        name = name.Replace("2.4G", "", StringComparison.OrdinalIgnoreCase)
                   .Replace("Wireless", "", StringComparison.OrdinalIgnoreCase)
                   .Replace("Keyboard", "", StringComparison.OrdinalIgnoreCase)
                   .Replace("Receiver", "", StringComparison.OrdinalIgnoreCase);
        name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", " ").Trim();
        return name.Length > 0 ? name : d.VendorID == AkkoVendorId ? "Akko" : "MonsGeek";
    }
}
