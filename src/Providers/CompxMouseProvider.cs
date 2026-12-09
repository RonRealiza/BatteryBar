using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using HidSharp;

namespace BatteryBar.Providers;

/// <summary>
/// Мыши на чипе CompX: LAMZU TORN и Atlantis, VXE R1, VGN, io Ergo, Lunacy и другие — через ресивер и по кабелю.
/// Протокол — по ampere, lamzu-ctl и mouse_tray: коллекция FF02:0002, отчёты по 17 байт с номером 0x08.
/// Команда 0x04 (только чтение) возвращает заряд в байте 6 и состояние в байте 7; сумма всех 17 байт в запросе
/// и ответе равна 0x55.
/// </summary>
/// <remarks>
/// Мышь узнаём по самому служебному каналу, а не по коду модели: у ресиверов CompX коды разные, канал один.
/// У других устройств CompX (например, ресивера клавиатур AULA 3554:FA09) канал другого размера — их не трогаем.
/// </remarks>
internal sealed class CompxMouseProvider : IBatteryProvider
{
    private static readonly int[] VendorIds = { 0x3554, 0x373B };
    private const int PacketLength = 17;
    private const byte ReportId = 0x08;
    private const byte CmdBattery = 0x04;
    private const byte ChecksumTotal = 0x55;

    // Коды мыши, подключённой кабелем: такая запись не удерживается, когда кабель вынут.
    private static readonly HashSet<int> CableIds = new() { 0xF50F, 0xF58C, 0xF58F, 0xF502, 0xFB3D, 0xF526, 0xF5F6 };

    // Ресиверы и кабели известных моделей (по mouse_tray и lamzu-ctl); у остальных название — из названия ресивера.
    private static readonly Dictionary<int, string> Models = new()
    {
        [0xF50D] = "LAMZU", [0xF50F] = "LAMZU",
        [0xF58A] = "VXE R1 Pro Max", [0xF58C] = "VXE R1 Pro Max",
        [0xF58E] = "VXE R1 SE+", [0xF58F] = "VXE R1 SE+",
        [0xF503] = "VGN F1 Pro", [0xF502] = "VGN F1 Pro",
        [0xFB3E] = "VGN F2 Pro Max", [0xFB3D] = "VGN F2 Pro Max",
        [0xF524] = "Zaopin Z2 Mini", [0xF526] = "Zaopin Z2 Mini",
        [0xF5F7] = "Scyrox V8", [0xF5F6] = "Scyrox V8",
        [0x1085] = "VXE", // ресивер 1K у 373B: с ним работают и VXE R1, и R1 SE+
    };

    private readonly Dictionary<string, string> _lastRaw = new();

    public string Name => "compx";

    // Спящая мышь не отвечает, и опрос ждёт впустую — чаще не нужно.
    public TimeSpan PollInterval => TimeSpan.FromSeconds(10);

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        // Кабели первыми: если мышь ответила по кабелю, ту же мышь по ресиверу не показываем, чтобы не было двух значков.
        var devices = DeviceList.Local.GetHidDevices()
            .Where(d => VendorIds.Contains(d.VendorID) && IsControlInterface(d))
            .OrderBy(d => CableIds.Contains(d.ProductID) ? 0 : 1)
            .ToList();
        bool cableAnswered = false;
        foreach (var dev in devices)
        {
            bool cable = CableIds.Contains(dev.ProductID);
            if (!cable && cableAnswered) continue;
            string key = $"{dev.VendorID:X4}:{dev.ProductID:X4}";
            try
            {
                if (!dev.TryOpen(out var stream)) continue;
                using (stream)
                {
                    var r = Request(stream);
                    string raw = r == null ? "no reply" : string.Join(" ", r.Take(10).Select(b => b.ToString("X2")));
                    if (!_lastRaw.TryGetValue(key, out var last) || last != raw)
                    {
                        _lastRaw[key] = raw;
                        Log.Write($"compx {key} raw: {raw}");
                    }
                    if (r == null || Parse(r) is not { } battery) continue;

                    result.Add(new DeviceBattery(IdOf(dev.VendorID, dev.ProductID, cable), NameOf(dev), DeviceKind.Mouse,
                        battery.Percent, battery.State));
                    cableAnswered |= cable;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"compx {key}", ex);
            }
        }
        return result;
    }

    /// <summary>
    /// «compx:…» BatteryMonitor удерживает (мышь засыпает), «compx-usb:…» — нет (кабель вынули).
    /// У LAMZU — прежние Id первой версии модуля, чтобы не сбросились порядок и своё название.
    /// </summary>
    private static string IdOf(int vid, int pid, bool cable)
    {
        if (vid == 0x3554 && pid is 0xF50D or 0xF50F) return cable ? "compx-usb:lamzu" : "compx:lamzu";
        return $"{(cable ? "compx-usb" : "compx")}:{vid:X4}:{pid:X4}";
    }

    /// <summary>Модель из таблицы, иначе название ресивера без «Receiver», «1k dongle» и т. п.; пустое — «Мышь».</summary>
    private static string NameOf(HidDevice d)
    {
        if (Models.TryGetValue(d.ProductID, out var model)) return model;
        string product;
        try { product = d.GetProductName() ?? ""; }
        catch { product = ""; }
        return CleanName(product);
    }

    private static string CleanName(string product)
    {
        string name = Regex.Replace(product, @"\b(2\.4G|wireless|receiver|dongle|mouse|[148]k)\b|-", " ", RegexOptions.IgnoreCase);
        name = Regex.Replace(name, @"\s+", " ").Trim();
        return name.Length > 0 ? name : L.GenericMouse;
    }

    private static bool IsControlInterface(HidDevice d)
    {
        try
        {
            return d.GetMaxOutputReportLength() == PacketLength && d.GetMaxInputReportLength() == PacketLength
                   && d.GetReportDescriptor().DeviceItems.Any(i => i.Usages.GetAllValues().Any(u => u == 0xFF020002));
        }
        catch
        {
            return false;
        }
    }

    private static byte[] BuildRequest()
    {
        var tx = new byte[PacketLength];
        tx[0] = ReportId;
        tx[1] = CmdBattery;
        tx[PacketLength - 1] = (byte)(ChecksumTotal - Sum(tx));
        return tx;
    }

    /// <summary>Это ответ на запрос заряда с верной суммой (в потоке бывают и события самой мыши).</summary>
    private static bool IsReply(byte[] r) =>
        r.Length == PacketLength && r[0] == ReportId && r[1] == CmdBattery && Sum(r) == ChecksumTotal;

    /// <summary>Заряд и состояние. Ноль и больше 100 — не заряд. Состояние: 0 — от батареи, 1 — заряжается, 2 — заряжена.</summary>
    private static (int Percent, ChargeState State)? Parse(byte[] r)
    {
        int percent = r[6];
        if (percent is < 1 or > 100) return null;
        var state = r[7] switch
        {
            1 => percent >= 100 ? ChargeState.Full : ChargeState.Charging,
            2 => ChargeState.Full,
            _ => ChargeState.Discharging,
        };
        return (percent, state);
    }

    private static byte[]? Request(HidStream stream)
    {
        stream.WriteTimeout = 300;
        stream.Write(BuildRequest());

        stream.ReadTimeout = 100;
        var sw = Stopwatch.StartNew();
        var rx = new byte[PacketLength];
        while (sw.ElapsedMilliseconds < 500)
        {
            int n;
            try { n = stream.Read(rx, 0, rx.Length); }
            catch (TimeoutException) { continue; }
            if (n == PacketLength && IsReply(rx)) return rx;
        }
        return null;
    }

    private static byte Sum(byte[] packet)
    {
        int sum = 0;
        foreach (byte b in packet) sum += b;
        return (byte)sum;
    }
}
