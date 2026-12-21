using System;
using System.Collections.Generic;
using System.Linq;
using BatteryBar;
using BatteryBar.Providers;

internal static class CompatibilityChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var cable = new DeviceBattery("compx:373B:12A7", "ATK F1 V3 ULTIMATE+", DeviceKind.Mouse, 95, ChargeState.Charging);
        var radio = cable with { Id = "compx:373B:1278", Name = "Wireless mouse 8k dongle-L", Percent = 75, State = ChargeState.Discharging };
        foreach (var pair in new[] { new List<DeviceBattery> { cable, radio }, new List<DeviceBattery> { radio, cable } })
        {
            ConnectionPairs.MergeAtkF1(pair);
            check(pair.Single() is { Percent: 95, Transport: "USB" }, "#27 prefer 12A7 over 1278");
        }
        check(ConnectionPairs.SameDevice(radio, cable) && ConnectionPairs.SameDevice(cable, radio), "#27 stale copy");
        check(!ConnectionPairs.SameDevice(radio with { Name = "Other" }, cable), "1278 product required");
        check(ConnectionPairs.LegacyAtkCopy(radio with { Name = "L" }) &&
            !ConnectionPairs.LegacyAtkCopy(radio with { Name = "Other" }), "old 1278 cache");
        var standalone = new List<DeviceBattery> { radio };
        ConnectionPairs.MergeAtkF1(standalone);
        check(standalone.Single() == radio, "1278 alone");
        check(CompxMouseProvider.Hecate("HECATE Wireless Receiver", "HECATE") &&
            !CompxMouseProvider.Hecate("USB Receiver", "HECATE"), "#74 HECATE");
        var f0 = MouseTelemetry.S9Request();
        check(f0 is [0xF0, 0x30, 0xA5, 11, 46, 1, 1, 1, ..] && MouseTelemetry.S9Se(f0) == null, "#69 reject echo");
        f0[8] = 77; f0[9] = 1;
        check(MouseTelemetry.S9Se(f0) is { Percent: 77, State: ChargeState.Charging }, "S9SE charging");
        f0[9] = 255;
        check(MouseTelemetry.S9Se(f0)?.State == ChargeState.Unknown, "S9SE unknown power flag");
        check(MouseTelemetry.Aj139(f0, false, 0x2255, "") == null && MouseTelemetry.S9Se(f0[..10]) == null, "YJX formats");
        f0[8] = 255;
        check(MouseTelemetry.S9Se(f0) == null, "S9SE invalid");
        var blk = new byte[64];
        blk[0] = 0x55; blk[1] = 0x65; blk[2] = 41; blk[3] = 2;
        check(ReceiverProvider.ParseS9(blk) is { Percent: 41, Name: "MCHOSE S9 PRO" }, "#68 S9");
        var passive = new GraphiteProvider.Confirmation();
        check(passive.Accept(blk, 0) == null && passive.Accept(blk, 120001) == null, "#71 expired");
        check(passive.Accept(blk, 125000) is { Percent: 41, Name: "Graphite 2 Wireless" }, "Graphite repeated");
        blk[3] = 26;
        check(ReceiverProvider.ParseS9(blk) == null && passive.Accept(blk, 126000) == null, "BLK asleep");
        blk[3] = 2;
        check(passive.Accept(blk, 128000) == null, "Graphite reset");
        check(LogitechProvider.Estimate(0x0ABA, 3698) == 28 && LogitechProvider.Estimate(0xC539, 3698) == 15, "#64 PRO X only");
        check(LogitechProvider.Estimate(0x0ABA, 0) == null && LogitechProvider.Estimate(0x0ABA, 65535) == null, "bad ADC");
        check(LogitechProvider.Estimate(0x0ABA, 3200) == 0 && LogitechProvider.Estimate(0x0ABA, 4150) == 100, "PRO X limits");
        check(Enumerable.Range(3200, 1000).All(mv => LogitechProvider.Estimate(0x0ABA, mv) <=
            LogitechProvider.Estimate(0x0ABA, mv + 1)), "PRO X monotonic");
        DeviceBattery? Confirm(string product, byte code, byte level, int pid = 0xFA60)
        {
            var receiver = new AttackSharkProvider.Confirmation(product, "", pid);
            byte[] data = [3, code, 0x40, 1, level];
            check(receiver.Accept(data) == null, "wait for repeated Xenta frame");
            return receiver.Accept(data);
        }
        var nova = Confirm("IO Nova SE V2", 0x47, 86);
        check(Confirm("2.4G Wireless Device", 14, 56) is { Percent: 56, Id: "xenta:fa60:0e" } &&
            Confirm("Other", 14, 56) == null, "#68 0E");
        check(nova is { Name: "IO Nova SE V2", Percent: 86 }, "#65 Nova SE V2");
        check(Confirm("IO Nova SE", 0x47, 86, 0x2015)?.Id == nova?.Id, "Nova USB/radio");
        check(Confirm("Other", 0x47, 86) == null && Confirm("X11", 0x55, 86, 0x2015) == null, "Nova shared IDs");
        check(Confirm("IO Nova SE V2", 0x24, 86) == null, "Nova cannot silently become V6");
        check(Confirm("X6", 0x10, 7, 0xFA61)?.Percent == 70 && Confirm("R1", 0x10, 11) == null, "X6 scale");
        foreach (byte code in new byte[] { 0x4E, 0xE5, 7, 0xBE, 8 })
            check(Confirm("2.4G Wireless Device", code, 52)?.Percent == 52, "additional Attack Shark");

        var query = TelinkProvider.Request("Wireless Gaming Keyboard", 0x1234, false);
        check(query is [4, 0x34, 0x12, 0x1A, 0, ..], "#66 Telink command");
        var reply = query.ToArray();
        check(TelinkProvider.ParseReply(reply, query) == null, "Telink echo");
        reply[8] = 62;
        reply[9] = 2;
        check(TelinkProvider.ParseReply(reply, query) is { Percent: 62, State: ChargeState.Charging }, "Telink status");
        reply[1]++;
        check(TelinkProvider.ParseReply(reply, query) == null, "stale sequence");
        check(TelinkProvider.Request("Wireless Gaming Keyboard", 23, true) is [4,0,0,0x1A,6,..], "#60 fallback");
        foreach (string model in new[] { "VGN S99", "VGN V98 PRO", "VGN V98pro V2", "VGN N75 PRO", "VGN VXE75 V2", "VXE V87", "ATK V75X" })
            check(TelinkProvider.Model(model + " 2.4G Dongle") is string m &&
                TelinkProvider.Request(m, 1, false)[4] == (m.StartsWith("ATK") ? 0 : 6), model);
        check(TelinkProvider.Model("Rainy 75") != null, "Rainy 75 cable");

        var aj = new byte[65];
        aj[1] = 0xAA;
        aj[2] = 0x30;
        check(MouseTelemetry.Aj139(aj, false, 0x2255, "") == null, "AJ139 asleep");
        aj[9] = 78;
        aj[10] = 1;
        var usb = MouseTelemetry.Aj139(aj, true, 0x2255, "AJ139 V2 MC");
        check(usb is { Percent: 78, State: ChargeState.Charging } &&
            usb.Id == MouseTelemetry.Aj139(aj, false, 0x2255, "USB Receiver")?.Id, "#47 AJ139");
        aj[2] = 0xED;
        check(MouseTelemetry.Aj139(aj, true, 0x2255, "") == null, "AJ139 unrelated event");
        check(MouseTelemetry.BloodyModel([0,128,1,1,0,1,1]) == "R72" &&
            MouseTelemetry.BloodyModel([0,128,1,1,0,1,0]) == null, "#59 firmware link");
        var burst = new MouseTelemetry.Burst();
        burst.Accept([6,0x58,1]);
        burst.Accept([6,0x56,80,0]);
        check(burst.Accept([6,0x55,0xBB]) && burst.Result("R72") is { Percent: 80, State: ChargeState.Charging }, "Bloody dock");
        burst.Accept([6,0x56,255,1]);
        check(burst.Result("R72") == null, "Bloody asleep");

        var commands = new List<byte>();
        var via = FamilyProvider.Pmo(cmd => {
            commands.Add(cmd);
            var p = new byte[33];
            p[1] = 0xAA; p[2] = cmd; p[8] = 0x55; p[9] = 81;
            return p;
        });
        check(via?.Percent == 81 && commands.SequenceEqual(new byte[] { 16,48,17 }), "PMO session");
        commands.Clear();
        check(FamilyProvider.Pmo(cmd => { commands.Add(cmd); return null; }) == null &&
            commands.SequenceEqual(new byte[] { 16,17 }), "PMO closes on timeout");

        var status = new byte[64];
        status[0] = 0xB0; status[55] = 0xAE;
        byte[] name = [0xA0, .. "PULSE Explore\0"u8];
        check(AudioTelemetry.Explore([0x82,1], name, status) is { Percent: 67, Name: "PULSE Explore (L 93%, R 67%)" }, "Sony channels");
        check(AudioTelemetry.Explore([0x82,0], name, status) == null &&
            AudioTelemetry.Explore([0x82,1], [0xA0, .. "PULSE Elite\0"u8], status) == null, "Sony model and link");
        var g735 = new byte[271];
        g735[0] = 0xF2; g735[16] = 2; g735[17] = 11; g735[18] = 42; g735[20] = 2;
        check(AudioTelemetry.Soc(AudioTelemetry.Payload735(g735, 2), "G735") is { Percent: 42, State: ChargeState.Charging }
            && AudioTelemetry.Payload735(g735, 4) == null, "G735 index");
        var g325 = new byte[64];
        new byte[] { 0x50,0x23,6,0,0,1,3,0,1 }.CopyTo(g325, 0);
        check(AudioTelemetry.Payload325(g325, 0, 0) is [3,0,1], "G325 bridge discovery");
        new byte[] { 0x50,0x23,11,0,3,16,0,6,0,2,1,60,0,0 }.CopyTo(g325, 0);
        check(AudioTelemetry.Soc(AudioTelemetry.Payload325(g325, 3, 2), "G325")?.Percent == 60, "G325 SOC");
        g325[5] = 0x11;
        check(AudioTelemetry.Payload325(g325, 3, 2) == null, "G325 ignore acknowledgement");
        check(AudioTelemetry.Soc([255], "G325") == null, "invalid battery");
    }
}
