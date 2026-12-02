using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HidSharp;

namespace BatteryBar.Providers;

/// <summary>
/// Мыши LAMZU на чипе CompX (TORN и семейство Atlantis): ресивер 1K и кабель. Протокол — по ampere, lamzu-ctl и mouse_tray:
/// коллекция FF02:0002, отчёты по 17 байт с номером 0x08. Команда 0x04 (только чтение) возвращает заряд в байте 6
/// и состояние в байте 7; сумма всех 17 байт в запросе и ответе равна 0x55.
/// </summary>
/// <remarks>
/// Код производителя 3554 общий для многих устройств CompX с другими протоколами (например, ресивер AULA 3554:FA09),
/// поэтому опрашиваем только перечисленные ресивер и кабель.
/// </remarks>
internal sealed class CompxMouseProvider : IBatteryProvider
{
    private const int VendorId = 0x3554;
    private const int ReceiverId = 0xF50D;
    private const int CableId = 0xF50F;
    private const int PacketLength = 17;
    private const byte ReportId = 0x08;
    private const byte CmdBattery = 0x04;
    private const byte ChecksumTotal = 0x55;

    private readonly Dictionary<int, string> _lastRaw = new();

    public string Name => "compx";

    // Спящая мышь не отвечает, и опрос ждёт впустую — чаще не нужно.
    public TimeSpan PollInterval => TimeSpan.FromSeconds(10);

    public IEnumerable<DeviceBattery> Poll()
    {
        var result = new List<DeviceBattery>();
        // Кабель первым: на нём мышь по ресиверу не показываем, чтобы не было двух значков.
        foreach (int pid in new[] { CableId, ReceiverId })
        {
            foreach (var dev in DeviceList.Local.GetHidDevices(VendorId, pid).Where(IsControlInterface))
            {
                try
                {
                    if (!dev.TryOpen(out var stream)) continue;
                    using (stream)
                    {
                        var r = Request(stream);
                        string raw = r == null ? "no reply" : string.Join(" ", r.Take(10).Select(b => b.ToString("X2")));
                        if (!_lastRaw.TryGetValue(pid, out var last) || last != raw)
                        {
                            _lastRaw[pid] = raw;
                            Log.Write($"compx {VendorId:X4}:{pid:X4} raw: {raw}");
                        }
                        if (r == null || Parse(r) is not { } battery) continue;

                        // Запись кабеля («compx-usb:») BatteryMonitor не удерживает: кабель вынули — она сразу пропадает.
                        string id = pid == CableId ? "compx-usb:lamzu" : "compx:lamzu";
                        result.Add(new DeviceBattery(id, "LAMZU", DeviceKind.Mouse, battery.Percent, battery.State));
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("compx", ex);
                }
            }
        }
        return result;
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
