using System;
using System.Threading;
using HidSharp;

namespace BatteryBar.Providers;

// Protocol references: HeyOkay/HaloBattery #403 (K7 V2) and docs/protocols.md (HT6),
// krisgfx9/Wireless-Device-Battery-Monitor #1957 (GLW), openrazer/openrazer #2899 (V3 X).
internal static class ReceiverProfiles
{
    internal static DeviceBattery? Ht6(ReadOnlySpan<byte> data) =>
        data.Length == 64 && ReceiverProvider.ParseV9(data) is { State: not ChargeState.Unknown } reading
            ? reading with { Id = "fifine:ht6", Name = "FIFINE HT6", Transport = "2.4" } : null;

    internal static byte[] K7Request()
    {
        var request = new byte[64];
        request[0] = 0x4D;
        request[1] = request[2] = 1;
        request[5] = 9;
        request[8] = Xor(request.AsSpan(2, 6));
        return request;
    }

    private static byte Xor(ReadOnlySpan<byte> bytes)
    {
        byte result = 0;
        foreach (var b in bytes) result ^= b;
        return result;
    }

    internal static DeviceBattery? K7(ReadOnlySpan<byte> data)
    {
        if (data.Length != 64 || data is not [0x4D, 1, 1, 16, 0, 9, 0, 0, 0x37, 0x38, ..] ||
            data[19] > 1 || data[20] is 0 or > 100 || Xor(data[2..25]) != 0 ||
            data[25..].IndexOfAnyExcept((byte)0) >= 0) return null;
        return new("mchose:k7v2", "MCHOSE K7 V2 Ultra+", DeviceKind.Mouse, data[20],
            State(data[20], data[19])) { Transport = "2.4" };
    }

    internal static byte[] G75Request()
    {
        var packet = new byte[65]; // Windows includes the zero report ID.
        packet[1] = 0x55;
        packet[2] = 5;
        packet[4] = packet[5] = 56;
        return packet;
    }

    internal static DeviceBattery? G75(ReadOnlySpan<byte> data)
    {
        if (data.Length == 65 && data[0] == 0) data = data[1..];
        if (data.Length != 64 || data is not [0xAA, 5, 0, _, 56, 0, 0, 0, ..]) return null;
        int sum = 0;
        foreach (var b in data[4..]) sum += b;
        int level = data[40] & 127;
        if ((byte)sum != data[3] || level > 100) return null;
        return new("mchose:g75v2", "MCHOSE G75 V2", DeviceKind.Keyboard, level,
            State(level, data[40] >> 7)) { Transport = "2.4" };
    }

    private static ChargeState State(int level, int? flag) => flag switch
    {
        0 => ChargeState.Discharging,
        1 when level == 100 => ChargeState.Full,
        1 => ChargeState.Charging,
        _ => ChargeState.Unknown
    };

    internal static byte[] PowerRequest(byte command, byte sequence)
    {
        if (command is not (0x80 or 0x84)) throw new ArgumentOutOfRangeException(nameof(command));
        var packet = new byte[64];
        packet[0] = 7;
        packet[2] = sequence;
        packet[6] = 2;
        packet[7] = 7;
        packet[8] = command;
        packet[62] = Xor(packet.AsSpan(3, 58));
        return packet;
    }

    internal static int? PowerValue(ReadOnlySpan<byte> reply, byte command, byte sequence) =>
        reply.Length == 64 && reply[0] == 7 && reply[1] == 2 && reply[2] == sequence &&
        reply[6] is >= 2 and <= 52 && reply[7] == 7 && reply[8] == command &&
        reply[62] == Xor(reply[3..61]) && reply[10] <= (command == 0x80 ? 100 : 1)
            ? reply[10] : null;

    private static int _transaction;
    internal static DeviceBattery? BlackShark(HidStream stream, bool cable)
    {
        int? Read(byte command)
        {
            byte seq = unchecked((byte)Interlocked.Increment(ref _transaction));
            stream.SetFeature(PowerRequest(command, seq));
            for (int i = 0; i < 3; i++)
            {
                Thread.Sleep(50);
                var response = new byte[64];
                response[0] = 7;
                stream.GetFeature(response);
                if (PowerValue(response, command, seq) is int value) return value;
            }
            return null;
        }

        if (Read(0x80) is not int level) return null;
        int? charge = null;
        try { charge = Read(0x84); }
        catch (Exception ex) when (ex is System.IO.IOException or TimeoutException) { }
        return new("razer:blackshark:v3x", "Razer BlackShark V3 X", DeviceKind.Headset,
            level, State(level, charge)) { Transport = cable ? "USB" : "2.4" };
    }

    // #100: the same ID occurs on unrelated mice. Only inspect the descriptor.
    internal static string AiroxDiagnostic(bool compatible) => compatible
        ? "XCTECH: shared 33-byte channel present; battery command unverified, query skipped"
        : "XCTECH: expected interface 02 (33 in/out) not found; query skipped";
}
