using System;
using System.Collections.Generic;
using System.Linq;
using BatteryBar;
using BatteryBar.Providers;

internal static class CompatibilityChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var catalog = CompatibilityCatalog.Entries;
        check(catalog.Count > 50 && catalog.Distinct().Count() == catalog.Count, "catalog has unique profiles");
        check(catalog.All(row => row.UsbId == "" || System.Text.RegularExpressions.Regex.IsMatch(row.UsbId, "^[0-9A-F]{4}:[0-9A-F]{4}$")), "catalog VID:PID");
        check(CompatibilityCatalog.Search("  maya-X ", DeviceKind.Mouse, CatalogLink.Cable).Single().Verified, "Maya cable");
        var receivers = CompatibilityCatalog.Search("Maya X", link: CatalogLink.Receiver).ToArray();
        check(receivers.Length == 2 && receivers.Single(x => x.Note == "8K").Verified &&
              !receivers.Single(x => x.Note == "1K").Verified, "Maya receiver revisions");
        check(CompatibilityCatalog.Search("VID_1D57&PID_FA60").SequenceEqual(CompatibilityCatalog.Search("1d57:fa60")) &&
              CompatibilityCatalog.Search("1d57:fa60").Any(x => x.Issue == 104 && x.Verified), "shared HID identifier");
        check(CompatibilityCatalog.Search("291D:385D", DeviceKind.Headset).Count() == 2 &&
              CompatibilityCatalog.Search("291D:385D").Single(x => x.Issue == 68).Model.Contains("S9"), "shared receiver filters");
        check(!CompatibilityCatalog.Search("Maya X", DeviceKind.Keyboard).Any() &&
              !CompatibilityCatalog.Search("Maya X", link: CatalogLink.Bluetooth).Any(), "empty catalog intersections");
        check(CompatibilityCatalog.Search("Attack Shark R5 Ultra").Count() == 2 &&
              CompatibilityCatalog.Search("  ").Count() == catalog.Count, "use provider profile table");
        check(CompatibilityCatalog.Search("373E:0047").Single() is { Verified: true, Issue: 110 } &&
              !CompatibilityCatalog.Search("373E:0046").Single().Verified, "#110 radio only");
        var x11Profiles = CompatibilityCatalog.Search("Attack Shark X11").Where(x => x.Model == "Attack Shark X11").ToArray();
        check(x11Profiles.Single(x => x.Issue == 63).Verified && !x11Profiles.Single(x => x.Issue == 102).Verified,
              "separate experimental X11 revision");
        check(catalog.All(row => row.Issue is null or > 0) &&
              catalog.All(row => row.Issue == null || row.ReportTitle == "#" + row.Issue), "catalog issue numbers");
        check(CompatibilityCatalog.Search("PID_385d").Select(x => x.Kind).Distinct().Single() == DeviceKind.Headset,
              "PID-only catalog search");
        var mouse = new DeviceBattery("xenta:fa60:0e", "Mouse", DeviceKind.Mouse, 48, ChargeState.Discharging);
        check(DeviceSupport.CanConfirm(mouse) && DeviceSupport.Status(mouse) == L.VerifiedSupport, "verified G3 Pro");
        check(DeviceSupport.Status(mouse with { Id = "xenta:fa60:10" }) == L.TrialSupport, "shared receiver X6");
        check(!DeviceSupport.CanConfirm(mouse with { Offline = true }) &&
              !DeviceSupport.CanConfirm(mouse with { Sleeping = true }) &&
              !DeviceSupport.CanConfirm(mouse with { Stale = true }) &&
              !DeviceSupport.CanConfirm(mouse with { Percent = null }), "only confirm current readings");
        var r5 = mouse with { Id = "family:R5Ultra:Attack Shark R5 Ultra", Transport = "2.4" };
        check(DeviceSupport.Status(r5) == L.VerifiedSupport &&
              DeviceSupport.Status(r5 with { Transport = "USB" }) != L.VerifiedSupport, "#110 active transport");
        var compx = new ReportCandidate("2.4G Wireless Receiver", 0x25A7, 0xFA7C, null, true);
        var keyboard = compx with { VendorId = 0x3554, ProductId = 0xFA09 };
        var activeMouse = mouse with { Id = "family:Split:CompX" };
        check(DeviceSupport.CandidateStatus(compx, [activeMouse]) == L.BatteryRead &&
              DeviceSupport.CandidateStatus(keyboard, [activeMouse]) == L.TrialSupport, "#113 separate receivers");
        var receiver = new ReportCandidate("Hide Wireless  (291D:385D)", 0x291D, 0x385D, null, true);
        check(CompatibilityCatalog.LookupId(receiver) == "291D:385D" &&
              CompatibilityCatalog.LookupId(receiver with { VendorId = null, ProductId = null }) == null &&
              CompatibilityCatalog.LookupId(receiver with { ProductId = 0xFFFF }) == null, "Windows catalog shortcut");
        check(DeviceSupport.CandidateStatus(receiver, []) == L.UnsupportedProfile &&
              DeviceSupport.CandidateStatus(receiver with { Title = "MCHOSE S9 PRO  (291D:385D)" }, []) == L.TrialSupport &&
              DeviceSupport.CandidateStatus(receiver with { Title = "Other" }, []) == L.UnknownSupport, "shared headset IDs");
        check(!DeviceSupport.HasModel("2.4G wirelessReceiver") && !DeviceSupport.HasModel(" USB Receiver ") &&
              DeviceSupport.HasModel("Attack Shark X6") && DeviceSupport.HasModel("W601"), "#105 require model");
        byte[] echo = new byte[64];
        echo[0] = 0x55; echo[1] = 0x65; echo[2] = 1;
        check(ReceiverProvider.DescribeS9(echo, echo) == "request echoed", "#68 echo");
        check(ReceiverProvider.DescribeS9([0x55], echo).Contains("length") &&
              ReceiverProvider.DescribeS9(new byte[64], echo).Contains("unrelated"), "#68 unrelated input");
        var badLevel = echo.ToArray();
        badLevel[2] = 255;
        check(ReceiverProvider.DescribeS9(badLevel, echo).Contains("out of range") &&
              ReceiverProvider.ParseS9(badLevel) == null, "#68 invalid level");
        var lx = new AttackSharkProvider.Confirmation("2.4G Wireless Device", "LXDDZ");
        byte[] sample102 = [3,0x55,0x40,1,71];
        check(lx.Accept(sample102) == null && lx.Pending && lx.Accept(sample102) is { Percent: 71, Name: "Attack Shark X11" }, "#102 repeat");
        byte[] unrelated102 = [3,0x0E,0x40,1,48];
        check(lx.Accept(unrelated102) == null && !lx.Pending && lx.Accept(unrelated102) == null, "#102 unrelated marker");
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        ChargePoint Point(int minute, int percent, ChargeState state = ChargeState.Discharging) =>
            new(day.AddMinutes(minute), percent, state);
        ChargePoint[] history =
        [
            Point(0, 90, ChargeState.Charging), Point(10, 90), Point(20, 89), Point(30, 88),
            Point(80, 84), Point(90, 83), Point(100, 82, ChargeState.Charging),
            Point(110, 100, ChargeState.Full), Point(120, 99), Point(130, 97), Point(140, 96), Point(150, 94),
            Point(160, 94, ChargeState.Charging)
        ];
        var periods = ChargeHistory.RecentCycles(history);
        check(periods.Length == 2 && periods[0].Drop == 5 && periods[1].Drop == 3 &&
            periods.All(p => p.Active == TimeSpan.FromMinutes(30)), "cycles newest first, gap excluded");
        check(ChargeHistory.RecentCycles(history[1..^1]).Length == 0, "partial periods");
        check(ChargeHistory.RecentCycles(history[..4].Append(history[6]).ToArray()).Length == 0, "short discharge");
        var interrupted = history.ToArray();
        interrupted[4] = Point(80, 96);
        check(ChargeHistory.RecentCycles(interrupted).Length == 1, "missed recharge");
        check(ChargeHistory.RecentCycles(history[..6].Concat(history).ToArray()).Length <= 2, "limited history");
        check(ReceiverProvider.BlkIds([0x55], []) && ReceiverProvider.BlkIds([0x55], [0x55]) &&
            !ReceiverProvider.BlkIds([0x55], [0x41]) && !ReceiverProvider.BlkIds([], []), "BLK report IDs");
        var hs = new byte[64];
        hs[0] = 0x55; hs[1] = 0x65; hs[2] = 1;
        check(ReceiverProvider.ParseHs5(hs) == null, "HS5 echo");
        hs[3] = 28;
        check(ReceiverProvider.ParseHs5(hs) is { Percent: 28, State: ChargeState.Unknown } &&
            ReceiverProvider.ParseHs5(hs[..4]) == null, "#75 HS5 level");
        hs[3] = 255;
        check(ReceiverProvider.ParseHs5(hs) == null, "HS5 invalid");
        check(ReceiverProvider.ParseB5([181,5,148,4,53,9,64,56])?.Percent == 64 &&
            ReceiverProvider.ParseB5([181,103,0,0,0,0,0,47])?.Percent == 47, "#83 B5");
        check(ReceiverProvider.ParseB5([181,5,144,4,53,9,64,56]) == null &&
            ReceiverProvider.ParseB5([181,5,148,4,53,9,255,56]) == null, "wrong B5 page or level");
        byte[] full = [19,74,1,0,2,100,1];
        byte[] valid = [19,74,1,0,2,62,1];
        check(AulaProvider.Choose(full, valid) == valid && AulaProvider.Choose(valid, full) == valid &&
            AulaProvider.Choose(full, null) == full, "#81 alternate request");
        check(new AulaProvider().Parse([19,74,1,0,2,100,16]) is { Percent: null, State: ChargeState.Charging }, "AULA placeholder");
        var rk = new byte[65];
        rk[1] = rk[2] = 52; rk[4] = rk[5] = rk[6] = 1;
        check(AkkoProvider.RoyuanLevel(rk) == 52, "#78 ROYUAN without bit 0");
        rk[1] = 247;
        check(AkkoProvider.RoyuanLevel(rk) == null, "ROYUAN echo");
        var novaV2 = new AttackSharkProvider.Confirmation("IO Nova SE V2", "IO Nova");
        byte[] alt = [3,0x47,0x41,1,54];
        check(novaV2.Accept([3,0x47,0x40,1,54]) == null && novaV2.Accept(alt) == null &&
            novaV2.Accept(alt)?.Percent == 54, "#65 separate Xenta events");
        var cable = new DeviceBattery("compx:373B:12A7", "ATK F1 V3 ULTIMATE+", DeviceKind.Mouse, 95, ChargeState.Charging);
        var radio = cable with { Id = "compx:373B:1278", Name = "Wireless mouse 8k dongle-L", Percent = 75, State = ChargeState.Discharging };
        foreach (var pair in new[] { new List<DeviceBattery> { cable, radio }, new List<DeviceBattery> { radio, cable } })
        {
            ConnectionPairs.MergeAtkF1(pair);
            check(pair.Single() is { Percent: 75, Transport: "USB", State: ChargeState.Charging }, "#27 cable spike");
        }
        check(ConnectionPairs.SameDevice(radio, cable) && ConnectionPairs.SameDevice(cable, radio), "#27 stale copy");
        var stalePair = new List<DeviceBattery> { radio with { Stale = true }, cable };
        ConnectionPairs.MergeAtkF1(stalePair);
        check(stalePair.Single().Percent == 95, "ATK ignore stale receiver");
        check(!ConnectionPairs.SameDevice(radio with { Name = "Other" }, cable), "1278 product required");
        check(ConnectionPairs.LegacyAtkCopy(radio with { Name = "L" }) &&
            !ConnectionPairs.LegacyAtkCopy(radio with { Name = "Other" }), "old 1278 cache");
        var transition = new ConnectionPairs.AtkTransition();
        transition.Merge([radio with { Percent = 65 }], 0);
        var plugged = new List<DeviceBattery> { cable with { Percent = 90 } };
        transition.Merge(plugged, 71000);
        check(plugged.Single() is { Percent: 65, Stale: true, State: ChargeState.Charging }, "#27 recent receiver");
        plugged = [cable];
        transition.Merge(plugged, 121000);
        check(plugged.Single() == cable, "#27 expire old receiver");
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
        var x6 = new AttackSharkProvider.Confirmation("2.4G Wireless Device", "Beken");
        byte[] frame98 = [3,0x10,0x40,1,10];
        check(x6.Accept(frame98) == null && x6.Accept(frame98) is { Percent: 100, VerifiedX6Receiver: true } verified98 &&
              DeviceSupport.Status(verified98) == L.VerifiedSupport, "#98 Beken");
        check(Confirm("R1", 0x10, 7) is { VerifiedX6Receiver: false } r1 &&
              DeviceSupport.Status(r1) == L.TrialSupport, "#104 shared marker alone cannot verify R1");
        var otherMaker = new AttackSharkProvider.Confirmation("2.4G Wireless Device", "Other");
        check(otherMaker.Accept(sample102) == null && otherMaker.Accept(sample102) == null, "#102 unknown manufacturer");
        var idle = echo.ToArray();
        idle[2] = 45; idle[3] = 4;
        check(ReceiverProvider.DescribeS9(idle, echo).Contains("state") &&
              ReceiverProvider.ParseS9(idle) == null, "#68 full flag without full charge");
        check(x6.Accept([3,0x55,0x40,1,50]) == null && x6.Accept([3,0x55,0x40,1,50]) == null, "#98 other markers");
        var nova = Confirm("IO Nova SE V2", 0x47, 86);
        check(Confirm("2.4G Wireless Device", 14, 56) is { Percent: 56, Id: "xenta:fa60:0e", Name: "Attack Shark G3 Pro" } &&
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
