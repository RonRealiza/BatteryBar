using System;
using System.Drawing;
using System.Linq;
using BatteryBar;
using BatteryBar.Providers;
using static BatteryBar.Providers.ReceiverProvider;
using static BatteryBar.Providers.BatteryReports;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    count++;
}

var aula = new AulaProvider();
Check(aula.Parse([0x13, 0x4A, 1, 0, 2, 100, 0x11, 0]) is { Percent: 100, State: ChargeState.Unknown }, "#33");
Check(aula.Parse([0x13, 0x4A, 1, 0, 2, 0, 0x11]) == null, "AULA invalid level");
Check(aula.Parse([0x13, 0x4A, 1, 0, 2, 50, 0xFF]) == null, "AULA invalid state");
Check(aula.Parse([0x13, 0x4A, 1, 0, 2, 70, 1]) is { Percent: 70, State: ChargeState.Discharging }, "#32");
Check(aula.Parse([0x13, 0x4A, 1, 0, 2, 0, 16]) is { Percent: 70, State: ChargeState.Charging }, "AULA cable fallback");
Check(ParseV9([0x55, 0x65, 50, 2]) is { Percent: 50, Kind: DeviceKind.Headset }, "#36");
Check(ParseV9([0x55, 0x65, 52, 3])?.State == ChargeState.Charging, "V9 charging");
Check(ParseV9([0x55, 0x65, 100, 4])?.State == ChargeState.Full, "V9 full");
Check(ParseV9([0x55, 0x65, 90, 26]) == null, "V9 asleep");
Check(ParseV9([0x55, 0x65, 101, 2]) == null, "V9 invalid");
Check(ParseV9([0x55, 0x65, 1, 0]) == null, "V9 echo");
Check(ParseAjazz([5, 0, 0, 89]) is { Percent: 89, State: ChargeState.Unknown }, "AJAZZ");
Check(ParseAjazz([5, 0, 0, 0]) == null, "AJAZZ cold");
Check(ParseAjazz([5, 0xAD, 4, 33]) == null, "AJAZZ reconnect");
Check(NanoRequest(7) is [8, 0x7D, 0x72, 2, 0, 1, 7, 1, ..] && NanoRequest(15)[1] == 0x85, "NK checksums");
byte[] nk = [8, 0x72, 0, 5, 0, 7, 1, 45];
Check(ParseNano(nk, 7) == 45 && ParseNano(nk, 15) == null, "#35");
nk[2] = 255;
Check(ParseNano(nk, 7) == null, "NK error");
Check(ParseNano([8, 0x72, 0, 5, 0, 15, 1, 1], 15) == 1, "NK charging");
var shark = new AttackSharkProvider.Confirmation();
byte[] frame = [3, 0x24, 0x40, 1, 61];
Check(shark.Accept([3, 0x24, 0x40, 1, 100]) == null, "V6 initial 100");
Check(shark.Accept(frame) == null && shark.Accept(frame)?.Percent == 61, "#31");
Check(shark.Accept([3, 0x55, 0x40, 1, 61]) == null && shark.Accept(frame) == null, "other Xenta");
Check(shark.Accept([]) == null && shark.Accept(frame) == null, "V6 reset");
Check(ParseNano([], 7) == null && ParseAjazz([]) == null && ParseV9([]) == null, "short reports");
var bar = new Rectangle(0, 1040, 1920, 40);
var list = new Rectangle(250, 1040, 1400, 40);
Check(TaskbarCompatibility.FreeSpace(bar, list, [new(400, 1040, 50, 40), new(250, 1040, 50, 40)], 96)
    == (458, 1642), "horizontal, unordered buttons");
Check(TaskbarCompatibility.FreeSpace(bar, list, [], 96) == null, "Explorer starting");
Check(TaskbarCompatibility.FreeSpace(bar, list, [new(1600, 1040, 48, 40)], 96) == null, "full taskbar");
Check(TaskbarCompatibility.FreeSpace(new(-1920, 0, 60, 1080), new(-1920, 100, 60, 850),
    [new(-1920, 180, 60, 60)], 144) == (252, 938), "vertical secondary, 150%");
Check(TaskbarCompatibility.FreeSpace(new(-1600, 0, 1600, 60), new(-1400, 0, 1100, 60),
    [new(-1400, 0, 100, 60), new(0, 0, 40, 60)], 192) == (-1284, -316), "left monitor, 200%");
Check(TaskbarCompatibility.NeedsTray(false, true, false), "fallback");
Check(!TaskbarCompatibility.NeedsTray(false, true, true), "taskbar recovered");
Check(TaskbarCompatibility.NeedsTray(true, true, true), "both");
Check(TaskbarCompatibility.NeedsTray(true, false, false), "tray only");
var k7 = new byte[21];
Array.Fill(k7, (byte)255);
k7[0] = 0x11;
k7[1] = 0xF9;
Check(ReceiverLink.ParseK7(k7) == null, "K7 echo");
k7[2] = 0xC8;
k7[3] = 0xC7;
k7[4] = 0xAF;
k7[5] = 0xBE;
k7[10] = 246;
k7[11] = 185;
k7[12] = 254;
Check(ReceiverLink.ParseK7(k7) is { Kind: DeviceKind.Mouse, Percent: 70, State: ChargeState.Charging }, "K7 mouse #40");
Check(ReceiverLink.ParseK7(k7[..12]) == null, "K7 truncated");
k7[10] = 254;
Check(ReceiverLink.ParseK7(k7) == null, "K7 offline");
k7[10] = 246;
k7[11] = 154;
Check(ReceiverLink.ParseK7(k7) == null, "K7 invalid level");
var start = ReceiverLink.Packet(14, 1, [2, 0xE1, 1]);
Check(start.Length == 64 && start[3] == 0x33 && start[4] == 0x3E, "Barracuda CRC");
System.Collections.Generic.List<byte> parts = [0, 0x50];
Check(ReceiverLink.NextFrame(parts) == null, "split magic");
parts.AddRange(new byte[] { 0x49, 8, 0, 0, 0, 0, 0, 4, 0, 0x21, 1 });
Check(ReceiverLink.NextFrame(parts) == null, "split payload");
parts.AddRange(new byte[] { 1, 92, 0x50 });
var replyX = ReceiverLink.NextFrame(parts)!;
Check(ReceiverLink.Value(replyX, 0x21) == 92 && parts.Count == 1, "Barracuda level");
Check(ReceiverLink.Value(replyX, 0x2A) == null, "Barracuda unrelated reply");
replyX[13] = 101;
Check(ReceiverLink.Value(replyX, 0x21) == null, "Barracuda invalid level");
Check(Profile.Catalog.Count == 295, "distinct USB IDs");
Check(!Profile.Catalog.ContainsKey(0x046D0ACB) && !Profile.Catalog.ContainsKey(0x31514011)
    && !Profile.Catalog.ContainsKey(0x38EE0002), "no G435 bridge or Akko overlap");
Check(FamilyProvider.InterfaceOf("HID#Vid_0c45&Pid_fdfd&MI_03#") == 3 &&
    FamilyProvider.InterfaceOf("mi_0A") == 10 && FamilyProvider.InterfaceOf("mi_") == -1, "interface parsing");
var sonix = Profile.Catalog[0x0C45FDFD];
Check(sonix.Accepts(3, 0xFF600061, 33, 33, 0) && !sonix.Accepts(4, 0xFF600061, 65, 65, 0)
    && !sonix.Accepts(4, 0xFF600061, 33, 33, 0), "AJAZZ #31 #42");
Check(!Profile.Catalog[0x05AC024F].Accepts(2, 0xFF130001, 65, 65, 65), "TH99 #27 shared VID/PID");
Check(Profile.Catalog[0x093A522C].Accepts(3, 0xFF050001, 33, 33, 9), "Lunacy #34");
Check(Profile.Catalog[0x25A7FA7C].Accepts(1, 0xFF020002, 0, 0, 17) &&
    !Profile.Catalog[0x25A7FA7C].Accepts(1, 0xFF010000, 17, 0, 0), "CompX #38 feature only");
Check(Profile.Catalog[0x0B051A72] with { Cable = true } == Profile.Catalog[0x0B051A70], "ASUS shared identity");
Check(Profile.Catalog[0x31515031].Accepts(2, 0xFFFF0002, 0, 0, 65)
    && !Profile.Catalog[0x31515031].Accepts(2, 0xFFFF0001, 0, 0, 65), "Rongyuan collection");
Check(Slot([0, 1, 74, 25, 0, 0, 1], true)?.Percent == 25 &&
    Slot([0, 1, 74, 25, 0, 0, 1], false)?.Percent == 74, "Rongyuan two slots");
Check(Slot([0, 1, 74, 25, 0, 1, 1], true) == null && Slot([0, 0, 0, 0, 0, 0, 0], false) == null, "offline slots");
Check(Request(Family.Sonix, 33) is [0, 0x20, 1, .., 0x21], "SONiX checksum");
Check(Parse(Family.Sonix, [0, 0x20, 1, 0, 73])?.Percent == 73 &&
    Parse(Family.Sonix, [0, 0x20, 1, 0, 0]) == null, "SONiX sleeping");
var info = new byte[33];
info[1] = 0x55; info[2] = 16; info[3] = 24; info[26] = 66; info[27] = 2;
Check(Parse(Family.SonixInfo, info) == new Reading(66, ChargeState.Charging), "SONiX device info");
info[4] = 24;
Check(Parse(Family.SonixInfo, info) == null, "SONiX continuation");
Check(Parse(Family.AsusKeyboard, [0, 18, 1, 0, 0, 0, 71, 4, 1, 0, 10])?.Percent == 71, "ROG Scope");
byte[] asus = [0, 18, 7, 0, 0, 3, 0, 0, 0, 0, 1];
Check(Parse(Family.AsusSteps, asus) == new Reading(75, ChargeState.Charging)
    && Parse(Family.Asus, asus)?.Percent == 3, "ROG scale");
asus[5] = 5;
Check(Parse(Family.AsusSteps, asus) == null, "ROG steps overflow");
Check(Parse(Family.Incott, [9, 0xE1, 0]) == new Reading(97, ChargeState.Charging)
    && Parse(Family.Incott, [9, 0x5F, 0])?.Percent == 95 && Parse(Family.Incott, [9, 127, 0]) == null, "Incott");
var split = Request(Family.Split, 17);
Check(split[16] == 0x49 && Parse(Family.Split, split) == null, "CompX checksum, echo");
split[0] = 9; split[6] = 83; split[7] = 1;
Check(Parse(Family.Split, split, 0x25A7FA7C) == new Reading(83, ChargeState.Charging), "CompX level");
Check(Parse(Family.Glorious, [0, 0xA1, 0, 0, 0, 0, 0x83, 0, 0])?.Percent == 0
    && Parse(Family.Glorious, [0, 0xA4, 0, 0, 0, 0, 0x83, 0, 50]) == null, "Glorious awake zero");
var kc = Request(Family.Keychron, 64);
kc[0] = 0xB4; kc[20] = 188;
Check(Parse(Family.Keychron, kc) == new Reading(60, ChargeState.Charging)
    && Parse(Family.Vgn, kc) == new Reading(60), "KC2 charge bit");
Check(Parse(Family.Link, [81, 6, 1, 0, 52, 52, 63, 208, 0, 0, 0, 99, 0])?.Percent == 99, "Keychron Link");
byte[] mc = Request(Family.Mchose, 65);
mc[2] = 0xAC; mc[3] = 0xAD; mc[10] = 246; mc[11] = 173;
Check(Parse(Family.Mchose, mc, 0x52531020)?.Percent == 82 &&
    Parse(Family.Mchose, mc, 0x38371001) == null, "MCHOSE vendor validation");
byte[] jabra = [5, 0, 4, 33, 0xC8, 18, 2, 1, 80];
Check(Parse(Family.Jabra, jabra, sequence: 33) == new Reading(80, ChargeState.Charging)
    && Parse(Family.Jabra, jabra, sequence: 32) == null, "Jabra sequence");
Check(Parse(Family.Jbl, [0x49, 88])?.Percent == 88 && Parse(Family.Jbl, [0x68, 1]) == null, "JBL stale report");
Check(Parse(Family.Bragi, [1, 1, 2, 0, 0x23, 3, 0, 0])?.Percent == 80 &&
    Parse(Family.Bragi, [1, 1, 2, 1, 0x23, 3, 0, 0]) == null, "Bragi status and rounding");
Check(!Profile.Catalog.ContainsKey(0x37B0000C) && !Profile.Catalog.ContainsKey(0x36A7A887),
    "exclude Tachi and Beast X Gen 1");
Check(Parse(Family.DriverCore, [0, 161, 0, 2, 2, 0, 131, 0, 89])?.Percent == 89 &&
    Parse(Family.DriverCore, [0, 161, 0, 2, 2, 0, 131, 0, 0]) == null, "DriverCore offline");
byte[] quantum = [134, 0, 221, 1, 0, 1, 0, 0, 0, 0, 0, 13, 0, 1, 0, 208];
Check(Parse(Family.Quantum, quantum) == new Reading(80, ChargeState.Charging), "Quantum HIDV3");
quantum[10] = 128;
Check(Parse(Family.Quantum, quantum) == null, "Quantum error");
byte[] nari = [255, 15, 5, 254, 18, 4, 31, 8, 5, 3, 5, 2, 13, 224, 30];
Check(Parse(Family.Nari, nari)?.Percent == 30, "Nari on battery");
nari[11] = 9;
Check(Parse(Family.Nari, nari) == new Reading(null, ChargeState.Charging), "Nari ignore stale charge");
nari[12] = nari[13] = 0;
Check(Parse(Family.Nari, nari) == null, "Nari off");
foreach (var family in Enum.GetValues<Family>())
{
    Check(Parse(family, []) == null && Parse(family, [0]) == null, family + " truncated");
    if (family is Family.Incott or Family.Jbl) continue;
    var echo = Request(family, 65);
    Check(Parse(family, echo) == null, family + " echo");
}
var scan = new LogitechProvider.SlotScan();
for (int tick = 0; tick < 2; tick++)
{
    var slots = scan.Next().ToArray();
    Check(slots.Length == 6, "initial scan and second chance");
    foreach (var slot in slots) scan.Record(slot, slot == 5);
}
var round = Enumerable.Range(0, 3).Select(_ => scan.Next().ToArray()).ToArray();
Check(round.All(s => s.Contains((byte)5) && s.Length <= 3), "live Logitech slots every poll");
Check(round.SelectMany(s => s).Distinct().Count() == 6, "recheck all empty slots");
scan.Record(2, true);
Check(scan.Next().Contains((byte)2), "reconnected slot");
scan.Record(2, false);
Check(scan.Next().Contains((byte)2), "single missed reply still active");
for (int tick = 0; tick < 9; tick++)
{
    scan.Record(2, false);
    Check(scan.Next().Contains((byte)2), "previously occupied slot checked during sleep");
}
scan.Rescan();
Check(scan.Next().Count() == 6, "manual refresh checks every slot");
for (int tick = 0; tick < 3; tick++)
{
    foreach (byte slot in scan.Next()) scan.Record(slot, false);
}
Check(Enumerable.Range(0, 3).All(_ => scan.Next().Contains((byte)2)), "refresh preserves previously occupied slots");
Check(ConnectionPairs.Covered(0x3554, 0xF58A, [(0x3554, 0xF58C)]), "matching CompX cable");
Check(!ConnectionPairs.Covered(0x3554, 0xF53C, [(0x3554, 0xF58C)]), "unrelated mouse #44");
Check(!ConnectionPairs.Covered(0x373B, 0xF58A, [(0x3554, 0xF58C)]), "different vendor");
Check(ConnectionPairs.CompxId(0x3554, 0xF50F) == "compx-usb:lamzu", "legacy ID");
DeviceBattery Mouse(string id) => new(id, "Mouse", DeviceKind.Mouse, 65, ChargeState.Discharging);
Check(!ConnectionPairs.SameDevice(Mouse("compx:3554:F53C"), Mouse("compx:3554:F53D")), "generic name collision");
Check(ConnectionPairs.SameDevice(Mouse("compx:3554:F58A"), Mouse("compx-usb:3554:F58C")), "CompX handoff");
Check(ConnectionPairs.SameDevice(Mouse("lamzu-usb:373E:001C"), Mouse("lamzu:373E:001E")), "Maya X handoff");
Check(!ConnectionPairs.SameDevice(Mouse("logi:adaptor|1"), Mouse("logi:adaptor|2")), "two wireless slots");
Check(ConnectionPairs.SameDevice(Mouse("logi:adaptor|1"), Mouse("logi:cable|255")), "Logitech cable handoff");
var checkpoint = new StateCheckpoint();
var seen = DateTime.UtcNow;
var mouse = Mouse("compx:3554:F53C");
Check(checkpoint.ShouldSave([(mouse, seen)], 0, false), "first save");
checkpoint.Saved([(mouse, seen)], 0);
Check(!checkpoint.ShouldSave([(mouse, seen)], 61000, true), "unchanged snapshot");
Check(!checkpoint.ShouldSave([(mouse, seen.AddSeconds(5))], 5000, false), "timestamp throttled");
Check(checkpoint.ShouldSave([(mouse, seen.AddSeconds(5))], 5000, true), "flush on exit");
Check(checkpoint.ShouldSave([(mouse, seen.AddMinutes(1))], 60000, false), "checkpoint heartbeat");
Check(checkpoint.ShouldSave([(mouse with { Percent = 64 }, seen)], 5000, false), "level change");
Check(checkpoint.ShouldSave([], 5000, false), "device removed");
var snapshot = new ReportSnapshot("Header\n", "Log");
Check(snapshot.WithComment("   ") == "Header\nLog", "blank comment");
Check(snapshot.WithComment("  new  ") == "Header\nComment: new" + Environment.NewLine + Environment.NewLine + "Log", "trim comment");
Check(snapshot.WithComment("changed").EndsWith("Log") && snapshot.WithComment("") == "Header\nLog", "reusable snapshot");
Check(ConnectionPairs.CanHaveWirelessCopy("logi:direct|255") &&
    !ConnectionPairs.CanHaveWirelessCopy("logi:receiver|1"), "stale USB on disconnect");
Check(!ConnectionPairs.SameDevice(Mouse("logi:direct|255") with { Name = "Logitech" },
    Mouse("logi:receiver|1") with { Name = "Logitech" }), "brand alone is ambiguous");
var hour = new StateCheckpoint();
int writes = 0;
for (int tick = 0; tick < 720; tick++)
{
    var sameLevel = new[] { (mouse, seen.AddSeconds(5 * tick)) };
    if (!hour.ShouldSave(sameLevel, 5000L * tick, false)) continue;
    writes++;
    hour.Saved(sameLevel, 5000L * tick);
}
Check(writes == 60, "stable charge, one checkpoint per minute");
foreach (string product in new[] { "X11PRO V2", "G11 2.4G" })
{
    var rx = new AttackSharkProvider.Confirmation(product, product == "X11PRO V2" ? "ATTACK SHARK" : "FURYCUBE");
    Check(rx.Accept([3, 0x55, 0x40, 1, 100]) == null, "ignore first battery");
    Check(rx.Accept([3, 0x55, 0x40, 1, 67]) == null, "changed level");
    Check(rx.Accept([3, 0x55, 0x40, 1, 67])?.Percent == 67, product);
    Check(rx.Accept([3, 0x55, 0x40, 3, 67]) == null, "changed state");
    Check(rx.Accept([3, 0x55, 0x40, 3, 67])?.State == ChargeState.Charging, "confirmed charging");
    Check(rx.Accept([3, 0x24, 0x40, 3, 67]) == null, "different marker");
    Check(rx.Accept([3, 0x55, 0x40, 1, 101]) == null, "invalid level");
}
var unknownMouse = new AttackSharkProvider.Confirmation("G11 2.4G", "Other");
Check(unknownMouse.Accept([3, 0x55, 0x40, 1, 67]) == null &&
      unknownMouse.Accept([3, 0x55, 0x40, 1, 67]) == null, "wrong manufacturer");
var longReport = new ReportSnapshot("Device: G11\n", "BatteryBar shows: nothing\n\nLog (recent):\n  old\n  new\n");
string? Fit(int n) => longReport.Fit("note", s => s.Length <= n);
Check(Fit(1000) == longReport.WithComment("note"), "preserve full report");
Check(Fit(1) == null, "require manual paste");
var shortReport = Fit(longReport.WithComment("note").Length - 1);
Check(shortReport != null && shortReport.Contains("note") && shortReport.Contains("new") && !shortReport.Contains("old"), "trim oldest log only");
Check(G435Provider.Parse([0,7,0,6,9,0,0x68,0x0F]) == 74, "G435 voltage");
Check(G435Provider.Parse([0,7,0,6,9,0,0,0]) == null && G435Provider.Parse([0,7,0,6]) == null, "G435 invalid");
Check(G435Provider.Parse([0,7,0,6,9,0,0x68,0x10]) == 100, "G435 full");
Check(G435Provider.Parse([0,7,0,6,9,0,0x48,0x0D]) == 0, "G435 empty");
var packets = new System.Collections.Generic.List<byte[]>();
int? voltageResult = G435Provider.Session((packet, wait, battery) =>
{
    packets.Add(packet);
    return battery ? 74 : null;
});
Check(voltageResult == 74 && packets.Count == 8 && packets.All(p => p.Length == 65), "G435 session");
Check(packets[0] is [0, 0x84, 1, 0xD1, 0x55, 1, ..], "G435 CRC");
Check(packets[1] is [0, 0x85, 1, _, _, 1, ..] && packets[^1] is [0, 0x85, 1, _, _, 2, ..], "G435 open/close");
Check(packets[6] is [0, 0x80, 7, _, _, 0x50, 0x41, 6, 5, 1, 0, 0x31, ..], "G435 battery query");
packets.Clear();
try
{
    G435Provider.Session((packet, wait, battery) =>
    {
        packets.Add(packet);
        if (packet[1] == 0x80) throw new TimeoutException();
        return null;
    });
}
catch (TimeoutException) { }
Check(packets.Count == 4 && packets[^1] is [0, 0x85, 1, _, _, 2, ..], "G435 cleanup on timeout");
Check(G435Provider.NeedsRetry(false, null), "G435 reconnect");
Check(!G435Provider.NeedsRetry(false, 0), "G435 success without retry");
Check(!G435Provider.NeedsRetry(true, null), "G435 bounded");
int descriptors = 0;
var dongle53 = Profile.Catalog[0x05AC024F];
Check(!FamilyProvider.Compatible(dongle53, 2, 8, 8, 0, () => { descriptors++; return [0xFFB50001]; }) && descriptors == 0, "skip unrelated dongle #53");
Check(!FamilyProvider.Compatible(dongle53, 3, 33, 33, 0, () => throw new NotSupportedException()), "unsupported descriptor");
Check(FamilyProvider.Compatible(dongle53, 3, 33, 33, 0, () => [0xFF600061]), "supported Sonix");
Check(AttackSharkProvider.Diagnostic([3,0x55,0x40,1,77])?.Contains("55") == true, "FA60 marker");
Check(AttackSharkProvider.Diagnostic([3,0x55,1,0,0]) == null, "ignore unrelated events");
byte[] MacReply(byte group, byte seq, byte status, int mv = 3822) =>
    [1,0x80,15,0x50,0x49,0,0,0,0,0,0,5,0,group,(byte)(seq|128),status,(byte)mv,(byte)(mv>>8)];
Check(MacronixProvider.Payload(MacReply(6,2,0),6,1) == null, "wrong sequence");
Check(MacronixProvider.Payload(MacReply(6,2,0)[..16],6,2) == null, "short frame");
Check(MacronixProvider.Percent([6,130,0,0xEE,14]) == 38, "Barracuda 3822 mV");
Check(MacronixProvider.Percent([6,130,1,0xEE,14]) == null && MacronixProvider.Percent([6,130,0,0,0]) == null, "failed voltage");
var bridge = new MacronixProvider();
packets.Clear();
Check(bridge.Session(p => {
    packets.Add(p);
    if (p[1] == 0x40) return [1,0x40,1,1];
    return MacReply(p[5], p[6], 0);
}) == 38 && packets.Count == 4 && packets[^1][9] == 0, "0552 session returns to local");
packets.Clear();
Check(bridge.Session(p => { packets.Add(p); return [1,0x40,0,0]; }) == null && packets.Count == 1, "0552 handshake refused");
packets.Clear();
Check(bridge.Session(p => {
    packets.Add(p);
    return p[1] == 0x40 ? [1,0x40,1,1] : MacReply(p[5], p[6], p[9]);
}) == null && packets.Count == 3 && packets[^1][9] == 0, "0552 remote refused");
packets.Clear();
try
{
    bridge.Session(p => {
        packets.Add(p);
        if (p[5] == 6) throw new TimeoutException();
        return p[1] == 0x40 ? [1,0x40,1,1] : MacReply(p[5], p[6], 0);
    });
}
catch (TimeoutException) { }
Check(packets.Count == 4 && packets[^1] is [1,128,7,80,65,14,_,2,225,0,..], "0552 cleanup after timeout");
Console.WriteLine($"{count} checks passed");
