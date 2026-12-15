using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using HidSharp;
using Microsoft.Win32.SafeHandles;

namespace BatteryBar.Providers;

// Protocol references: duyban23/mchose-battery and
// maoleng/Wireless-Device-Battery-Monitor (YS-Tech bridge).
internal static class ReceiverLink
{
    [DllImport("hid.dll")]
    private static extern bool HidD_GetInputReport(SafeFileHandle h, [In, Out] byte[] data, int length);
    [DllImport("hid.dll")]
    private static extern bool HidD_SetFeature(SafeFileHandle h, byte[] data, int length);
    [DllImport("hid.dll")]
    private static extern bool HidD_GetFeature(SafeFileHandle h, [In, Out] byte[] data, int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        IntPtr security, FileMode mode, uint flags, IntPtr template);

    private static SafeFileHandle Open(HidDevice d) =>
        CreateFileW(d.DevicePath, 0xC0000000, FileShare.ReadWrite, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);

    internal static DeviceBattery? K7(HidDevice d)
    {
        // Report 11 uses 21 bytes even though the longest feature is 65.
        using var h = Open(d);
        if (h.IsInvalid) return null;
        var request = new byte[21];
        Array.Fill(request, (byte)0xFF);
        request[0] = 0x11;
        request[1] = 0xF9;
        if (!HidD_SetFeature(h, request, request.Length)) return null;
        for (int i = 0; i < 4; i++)
        {
            Thread.Sleep(25);
            var reply = new byte[21];
            reply[0] = 0x11;
            if (HidD_GetFeature(h, reply, reply.Length) && ParseK7(reply) is { } battery) return battery;
        }
        return null;
    }

    internal static DeviceBattery? ParseK7(ReadOnlySpan<byte> r)
    {
        if (r.Length != 21 || r[0] != 0x11 || r[1] != 0xF9) return null;
        int vid = (r[2] | r[3] << 8) ^ 0xFFFF;
        int pid = (r[4] | r[5] << 8) ^ 0xFFFF;
        if ((vid, pid) is not ((0x3837, 0x4150) or (0x5253, 0x1020))) return null;
        int flags = r[10] ^ 255, level = r[11] ^ 255;
        if ((flags & 15) == 1 || level > 100) return null;
        return new("mchose:k7ultra", "MCHOSE K7 Ultra", DeviceKind.Mouse, level,
            r[12] == 255 ? ChargeState.Discharging : ChargeState.Charging);
    }

    internal static byte[] Packet(byte group, byte sequence, ReadOnlySpan<byte> body)
    {
        var report = new byte[64];
        byte[] header = [2, 0x80, (byte)(4 + body.Length), 0, 0, 0x50, 0x41, group, sequence];
        header.CopyTo(report, 0);
        body.CopyTo(report.AsSpan(9));
        SetChecksum(report);
        return report;
    }

    // CRC-16/XMODEM includes zero padding and the empty checksum field.
    internal static void SetChecksum(Span<byte> report)
    {
        ushort crc = 0;
        foreach (byte value in report)
        {
            crc ^= (ushort)(value << 8);
            for (int i = 0; i < 8; i++)
                crc = (ushort)((crc << 1) ^ ((crc & 0x8000) == 0 ? 0 : 0x1021));
        }
        report[3] = (byte)crc;
        report[4] = (byte)(crc >> 8);
    }

    internal static byte[]? NextFrame(List<byte> pending)
    {
        while (pending.Count >= 2)
        {
            if (pending[0] == 0x50 && pending[1] == 0x49)
            {
                if (pending.Count < 10) return null;
                int size = 10 + pending[8] + (pending[9] << 8);
                if (size <= 1024)
                {
                    if (pending.Count < size) return null;
                    var frame = pending.GetRange(0, size).ToArray();
                    pending.RemoveRange(0, size);
                    return frame;
                }
            }
            pending.RemoveAt(0);
        }
        return null;
    }

    internal static int? Value(ReadOnlySpan<byte> frame, byte command) =>
        frame.Length >= 14 && frame[2] == 8 && frame[10] == command && frame[11] == 1 &&
        frame[12] >= 1 && frame[13] <= (command == 0x21 ? 100 : 1) ? frame[13] : null;

    internal static DeviceBattery? Barracuda(HidDevice d, HidStream stream)
    {
        using var h = Open(d);
        if (h.IsInvalid) return null;
        stream.WriteTimeout = 300;
        byte sequence = 0;
        var pending = new List<byte>();
        bool Send(byte group, byte[] body)
        {
            var packet = Packet(group, ++sequence, body);
            for (int i = 0; i < 5; i++)
            {
                if (i > 0) Thread.Sleep(50);
                stream.Write(packet);
                var ack = new byte[64];
                ack[0] = 2;
                if (!HidD_GetInputReport(h, ack, ack.Length)) return false;
                if (ack[1] == 'O') return true;
                if (ack[1] != 'F') return false;
            }
            return false;
        }

        int? Receive(int timeout, Func<byte[], int?> match)
        {
            var timer = Stopwatch.StartNew();
            var report = new byte[64];
            while (true)
            {
                while (NextFrame(pending) is { } frame)
                    if (match(frame) is int value) return value;
                int left = timeout - (int)timer.ElapsedMilliseconds;
                if (left <= 0) return null;
                stream.ReadTimeout = left;
                int n;
                try { n = stream.Read(report, 0, report.Length); }
                catch (TimeoutException) { return null; }
                if (n == 0) return null;
                if (n >= 2 && report[0] == 2 && report[1] <= n - 2)
                    pending.AddRange(report.AsSpan(2, report[1]).ToArray());
            }
        }

        int? Query(byte cmd) => Send(8, [3, cmd, 0, 0]) ? Receive(1000, f => Value(f, cmd)) : null;
        try
        {
            if (!Send(14, [2, 0xE1, 1]) || Receive(800, f =>
                f.Length >= 13 && f[10] == 14 && f[11] == (sequence | 128) ? f[12] : null) != 0)
                return null;
            if (Query(0x21) is not int level) return null;
            var state = Query(0x2A) switch
            {
                1 when level == 100 => ChargeState.Full,
                1 => ChargeState.Charging,
                0 => ChargeState.Discharging,
                _ => ChargeState.Unknown
            };
            return new($"razer:barracuda:{d.ProductID:X4}", "Razer Barracuda X", DeviceKind.Headset, level, state);
        }
        finally
        {
            // End remote mode even when the headset went out of range.
            Send(14, [2, 0xE1, 0]);
        }
    }
}
