using System;
using System.Buffers.Binary;

namespace BatteryBar.Providers;

internal readonly record struct Reading(int? Percent, ChargeState State = ChargeState.Unknown);

internal static class BatteryReports
{
    private static Reading Power(int level, bool charging) => new(level,
        !charging ? ChargeState.Discharging : level == 100 ? ChargeState.Full : ChargeState.Charging);

    // Keep the HID report ID, including zero, in every transport and parser.
    internal static Reading? Slot(ReadOnlySpan<byte> r, bool mouse)
    {
        if (r.Length < 7 || r[0] != 0 || r[1] == 0xF7) return null;
        int i = mouse ? 3 : 2;
        return r[i + 2] == 0 && r[i] is >= 1 and <= 100 ? new(r[i]) : null;
    }

    internal static Reading? Parse(Family protocol, ReadOnlySpan<byte> r, uint id = 0, byte sequence = 0)
    {
        switch (protocol)
        {
            case Family.ViaDongle:
                // VIA custom-get, channel 0, value 7. A request echo has a zero payload.
                return r.Length == 33 && r is [0, 8, 0, 7, >= 1 and <= 100, ..] ? new(r[4]) : null;
            case Family.R5Ultra:
                if (r.Length != 65 || r is not [0, 0xA1, 0, 2, 2, 0, 0x83, 0 or 1, <= 100, ..])
                    return null;
                if (id == 0x373E0047)
                    return r[8] == 0 ? null : new(r[8], ChargeState.Discharging);
                return r[7] == 1 ? new(r[8], ChargeState.Charging)
                    : new(r[8], r[8] == 100 ? ChargeState.Full : ChargeState.Discharging);
            case Family.Sonix:
                return r is [0, 0x20, 1, 0, >= 1 and <= 100, ..] ? new(r[4]) : null;
            case Family.SonixInfo:
                if (r.Length < 28 || r is not [0, 0x55, 0x10, 24 or 56, 0, 0, ..] ||
                    r[26] is 0 or > 100 || r[27] > 2) return null;
                return new(r[26], r[27] switch
                {
                    2 => ChargeState.Charging,
                    1 when r[26] == 100 => ChargeState.Full,
                    0 => ChargeState.Discharging,
                    _ => ChargeState.Unknown
                });
            case Family.Asus:
            case Family.AsusSteps:
            case Family.AsusKeyboard:
                bool keyboard = protocol == Family.AsusKeyboard;
                if (r.Length < 11 || r[0] != 0 || r[1] != 0x12 || r[2] != (keyboard ? 1 : 7)) return null;
                int level = keyboard ? r[6] : r[5] * (protocol == Family.AsusSteps ? 25 : 1);
                int charge = keyboard ? r[9] : r[10];
                if (level > 100 || charge == 255 || (level == 0 && charge == 0)) return null;
                return Power(level, charge != 0);
            case Family.Incott:
                if (r is not [9, _, _, ..]) return null;
                int pct = r[1] & 127;
                return pct is >= 1 and <= 100 ? Power(pct, r[1] >= 128) : null;
            case Family.Split:
                if (r.Length != 17 || r[1] != 4 || r[6] is 0 or > 100) return null;
                if (id >> 16 == 0x260D ? r[0] != 9 || r[2] != 0 : r[0] is not (8 or 9) || r[7] > 1)
                    return null;
                return Power(r[6], r[7] != 0);
            case Family.Glorious:
                return r is [0, 0xA1, _, _, _, _, 0x83, _, <= 100, ..] ? Power(r[8], r[7] != 0) : null;
            case Family.DriverCore:
                if (r is not [0, 0xA1 or 0xA2, _, _, 2, _, 0x83, _, <= 100, ..] ||
                    (r[7] == 0 && r[8] == 0)) return null;
                return Power(r[8], r[7] != 0);
            case Family.Quantum:
                if (r is not [0x86, 0, 0xDD, 1, 0, 1, _, _, _, _, < 128, 13, 0, _, _, _, ..] ||
                    (r[13] | r[14]) == 0 || (r[15] & 127) > 100) return null;
                return Power(r[15] & 127, r[15] >= 128);
            case Family.Nari:
                if (r is not [255, 15, 5, 254, 18, 4, 31, 8, 5, _, _, _, _, _, _, ..] ||
                    (r[12] | r[13]) == 0) return null;
                // On external power the level byte no longer represents battery capacity.
                return r[11] switch
                {
                    9 => new(null, ChargeState.Charging),
                    6 => new(100, ChargeState.Full),
                    1 or 2 or 3 when r[14] <= 100 => Power(r[14], false),
                    _ => null
                };
            case Family.Vgn:
            case Family.Keychron:
                if (r.Length < 21 || r[0] != 0xB4 || r[1] != 6) return null;
                int value = r[20] & 127;
                if (value is 0 or > 100) return null;
                return protocol == Family.Vgn ? new(value) : Power(value, r[20] >= 128);
            case Family.Link:
                return r is [0x51, 6, 1, _, 0x34, 0x34, _, 0xD0, _, _, _, <= 100, <= 2, ..]
                    ? Power(r[11], r[12] == 1) : null;
            case Family.Mchose:
                if (r.Length < 13 || r[0] is not (0x11 or 0x12) || r[1] != 0xF9) return null;
                int vendor = BinaryPrimitives.ReadUInt16LittleEndian(r[2..]) ^ 65535;
                if (vendor != 0x3837 && vendor != (id >> 16 == 0x5253 ? 0x5253 : 0x41E4)) return null;
                int flags = r[10] ^ 255;
                if ((flags & 15) == 1 || r[11] < 155) return null;
                return Power(r[11] ^ 255, r[12] != 255);
            case Family.Jabra:
                if (r is not [5, 0, 4, _, >= 0xC8, 0x12, 2, _, <= 100, ..] ||
                    r[3] != sequence || (r[4] & 63) >= r.Length) return null;
                return Power(r[8], (r[7] & 1) != 0);
            case Family.Jbl:
                return r is [0x49, <= 100, ..] ? new(r[1]) : null;
            case Family.Bragi:
                if (r.Length < 8 || r is not [1 or 2, 1, 2, 0, ..]) return null;
                uint tenths = BinaryPrimitives.ReadUInt32LittleEndian(r[4..]);
                return tenths <= 1000 ? new((int)(tenths + 5) / 10) : null;
            default:
                return null;
        }
    }

    internal static byte[] Request(Family protocol, int size, byte sequence = 0)
    {
        byte[] prefix = protocol switch
        {
            Family.Rongyuan => [0, 0xF7],
            Family.Sonix => [0, 0x20, 1],
            Family.SonixInfo when size == 65 => [0, 0xAA, 0x10, 56, 0, 0, 0, 1],
            Family.SonixInfo => [0, 0xAA, 0x10, 24],
            Family.Asus or Family.AsusSteps => [0, 0x12, 7],
            Family.AsusKeyboard => [0, 0x12, 1],
            Family.Split => [8, 4],
            Family.Glorious or Family.DriverCore or Family.R5Ultra => [0, 0, 0, 2, 2, 0, 0x83],
            Family.ViaDongle => [0, 8, 0, 7],
            Family.Quantum => [0x88, 0, 0xDD, 1, 0, 1, 0, 2, 0, 13, 0],
            Family.Nari => [255, 10, 0, 253, 4, 18, 241, 2, 5],
            Family.Vgn or Family.Keychron => [0xB3, 6],
            Family.Link => [0x51, 6],
            Family.Mchose => [0x12, 0xF9],
            Family.Jabra => [5, 4, 0, sequence, 0x46, 0x12, 2],
            Family.Bragi => [2, 9, 2, 0x0F],
            _ => throw new ArgumentOutOfRangeException(nameof(protocol))
        };
        var packet = new byte[size];
        prefix.CopyTo(packet, 0);
        if (protocol == Family.Sonix) packet[32] = 0x21;
        if (protocol == Family.Split) packet[16] = 0x49;
        if (protocol == Family.Mchose) Array.Fill(packet, (byte)255, 2, size - 2);
        return packet;
    }
}
