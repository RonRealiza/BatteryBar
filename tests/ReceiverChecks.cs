using System;
using System.Drawing;
using System.Threading.Tasks;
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
byte[] frame113 = new byte[20];
frame113[0] = 0x13;
frame113[1] = 0x4A;
frame113[^1] = 0x5D;
Check(AulaProvider.Reject(frame113, 0) == "empty reply or echo", "#113 skip echo");
frame113[4] = 2;
frame113[5] = 47;
frame113[6] = 1;
frame113[^1] = 0x8F;
Check(AulaProvider.Reject(frame113, 1) == null && aula.Parse(frame113)?.Percent == 47, "#113 late battery reply");
frame113[^1] = 0;
Check(AulaProvider.Reject(frame113, 1) == "bad checksum", "#113 bad late checksum");
frame113[2] = 1;
Check(AulaProvider.Reject(frame113, 1) == null && AulaProvider.Reject(frame113, 0) != null, "#81 alternate only");
Check(AulaProvider.Reject(frame113.AsSpan(0, 7), 1) != null, "#113 truncated");
const string razer107 = "Razer Barracuda X 2.4";
Check(!BarracudaInterface(0x0550, razer107, 3, 0, () => throw new Exception()), "#107 consumer only");
Check(!BarracudaInterface(0x0550, razer107, 64, 64, () => false) &&
      !BarracudaInterface(0x0552, razer107, 64, 64, () => true) &&
      BarracudaInterface(0x0550, razer107, 64, 64, () => true), "#107 vendor interface");
var gate107 = new BarracudaGate();
var sample107 = gate107.Read(0, () => new("test", razer107, DeviceKind.Headset, 50, ChargeState.Unknown));
Check(sample107?.UpdatedUtc > DateTime.MinValue && gate107.Read(59999, () => throw new Exception()) == sample107, "#107 refresh cache");
Check(gate107.Read(60000, () => null) == null && gate107.Read(179999, () => throw new Exception()) == null &&
      gate107.Read(180000, () => sample107)?.Percent == 50, "#107 backoff and recovery");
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
Check(Profile.Catalog.Count == 298, "distinct USB IDs");
var r5 = Profile.Catalog[0x373E0047];
Check(r5.Accepts(2, 0xFFFF0000, 0, 0, 65) && !r5.Accepts(1, 0xFFFF0001, 9, 0, 0) &&
      !r5.Accepts(2, 0xFFFF0001, 0, 0, 65), "#55 R5 battery collection only");
Check(Profile.Catalog[0x373E0046] == (r5 with { Cable = true }), "R5 wired identity");
Check(Request(r5.Protocol, 65) is [0,0,0,2,2,0,131,..], "R5 request");
byte[] r5Reply = new byte[65];
new byte[] {0,161,0,2,2,0,131,0,75}.CopyTo(r5Reply, 0);
Check(Parse(r5.Protocol, r5Reply, 0x373E0047) == new Reading(75, ChargeState.Discharging), "R5 radio");
int gets = 0;
byte[] busyR5 = [0,0xA3,2,2,0,0x83,0];
Check(FamilyProvider.ReadR5(() => ++gets < 3 ? busyR5 : r5Reply, 0x373E0047)?.Percent == 75, "R5 busy");
gets = 0;
Check(FamilyProvider.ReadR5(() => { gets++; return busyR5; }, 0x373E0047) == null && gets == 3, "R5 retry bound");
r5Reply[3] = 4;
Check(Parse(r5.Protocol, r5Reply, 0x373E0047) == null, "R5 wrong header");
r5Reply[3] = 2;
r5Reply[7] = 1;
Check(Parse(r5.Protocol, r5Reply, 0x373E0046)?.State == ChargeState.Charging, "R5 cable");
r5Reply[8] = 101;
Check(Parse(r5.Protocol, r5Reply, 0x373E0046) == null, "R5 invalid charge");
var via = Profile.Catalog[0x36B03002];
Check(via.Accepts(1, 0xFF600061, 33, 33, 0) && !via.Accepts(2, 0xFF000001, 64, 64, 0)
    && !via.Accepts(1, 0xFF600061, 65, 65, 0), "#56 VIA collection");
var getLevel = Request(via.Protocol, 33);
Check(getLevel is [0,8,0,7,..] && Parse(via.Protocol, getLevel) == null, "ignore echo");
getLevel[4] = 72;
Check(Parse(via.Protocol, getLevel) == new Reading(72) && Parse(via.Protocol, getLevel[..5]) == null, "VIA level");
getLevel[1] = 255;
Check(Parse(via.Protocol, getLevel) == null, "VIA unsupported");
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
    Check(rx.Accept([3, 0x55, 1, 0, 0]) == null, "ignore unrelated FA60 event between samples");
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
Check(ZornherProvider.SupportsProduct(0x05AC024F, "ZH870 2.4G Wireless Keyboard"), "ZH870 handled by dedicated provider");
Check(ZornherProvider.SupportsProduct(0x05AC024F, "zh870"), "ZH870 case insensitive");
Check(!ZornherProvider.SupportsProduct(0x05AC024F, "TH99"), "shared ID remains available to SONiX");
Check(!ZornherProvider.SupportsProduct(0x0C45FEFE, "ZH870"), "other receiver remains available to SONiX");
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
var warnings = new BatteryAlerts();
DeviceBattery Sample(int level, ChargeState state = ChargeState.Discharging) =>
    Mouse("test") with { Percent = level, State = state };
Check(warnings.Observe(Sample(20) with { Sleeping = true }, true) == null, "cached value is silent");
Check(warnings.Observe(Sample(20), false) == null, "fullscreen pause");
Check(warnings.Observe(Sample(20), true) == AlertKind.Low, "resume low alert");
Check(warnings.Observe(Sample(21), true) == null && warnings.Observe(Sample(19), true) == null, "threshold jitter");
Check(warnings.Observe(Sample(10), true) == AlertKind.Critical && warnings.Observe(Sample(9), true) == null, "critical once");
Check(warnings.Observe(Sample(5, ChargeState.Charging), true) == null, "quiet charging");
Check(warnings.Observe(Sample(100, ChargeState.Full), true) == AlertKind.Full &&
      warnings.Observe(Sample(100, ChargeState.Full), true) == null, "full once after charging");
Check(warnings.Observe(Sample(8), true) == AlertKind.Critical && warnings.Observe(Sample(8), true) == null, "skip low");
var prefs = new DeviceOptions(HideSleeping: true, Low: 35, Critical: 15);
Check(prefs.Visible(Sample(10)) && !prefs.Visible(Sample(10) with { Sleeping = true }), "hide while asleep");
Check(!(prefs with { Hidden = true }).Visible(Sample(40)), "always hidden");
Check(new BatteryAlerts().Observe(prefs.Apply(Sample(33)), true) == AlertKind.Low, "custom threshold");
Check(new BatteryAlerts().Observe(prefs.Apply(Sample(15)), true) == AlertKind.Critical, "custom critical");
Check(new DeviceOptions(Low: 0, Critical: 98).Apply(Sample(30)) is { LowLevel: 2, CriticalLevel: 1 }, "invalid levels");
Check(System.Text.Json.JsonSerializer.Deserialize<DeviceOptions>(System.Text.Json.JsonSerializer.Serialize(prefs)) == prefs, "options round trip");
var routed = new DeviceOptions(Placement: Placement.Taskbar, Format: DeviceFormat.Icon,
    Monitor: "B", ColorRgb: 0x123456, KeepOffline: true, HideSleeping: true);
Check(routed.OnTaskbar(false) && !routed.InTray(true), "taskbar override");
Check(!routed.OnMonitor("A", true) && routed.OnMonitor("B", false), "monitor override");
Check(routed.Visible(Sample(50) with { Offline = true, Sleeping = true }), "keep offline separately");
Check(!DeviceOptions.Default.Visible(Sample(50) with { Offline = true }), "offline hidden by default");
Check(routed.Apply(Sample(50)).Options == routed, "apply appearance");
Check(System.Text.Json.JsonSerializer.Deserialize<DeviceOptions>(System.Text.Json.JsonSerializer.Serialize(routed)) == routed, "appearance round trip");
var legacyOptions = System.Text.Json.JsonSerializer.Deserialize<DeviceOptions>("{}")!;
Check(legacyOptions == DeviceOptions.Default && legacyOptions.InTray(true) && !legacyOptions.OnTaskbar(false), "legacy options");
var estimate = new DischargeEstimate();
var epoch = DateTime.UtcNow;
DeviceBattery PointAt(int min, int percent) => Sample(percent, ChargeState.Discharging) with { UpdatedUtc = epoch.AddMinutes(min) };
for (int min = 0; min < 20; min++) Check(estimate.Observe(PointAt(min, 60 - min / 5)) == null, "wait for samples");
Check(estimate.Observe(PointAt(20, 56)) == TimeSpan.FromMinutes(280), "session estimate");
Check(estimate.Observe(PointAt(25, 55)) == null, "ignore polling gap");
Check(estimate.Observe(PointAt(26, 55) with { Sleeping = true }) == null, "ignore sleep");
Check(ConnectionPairs.IsCable(0x3554, 0xF52E) && !ConnectionPairs.IsCable(0x373B, 0xF52E), "Phantom cable VID");
Check(ConnectionPairs.Covered(0x3554, 0xF52D, [(0x3554, 0xF52E)]), "Phantom receiver covered");
Check(ConnectionPairs.CompxId(0x3554, 0xF52E) == "compx:3554:F52E" &&
      ConnectionPairs.SameDevice(Mouse("compx:3554:F52D"), Mouse("compx:3554:F52E")), "Phantom handoff and settings");
var big = new ReportSnapshot("BatteryBar 0.4.5\r\nDevice: Mouse\r\n  mi_01  usage=FF02:0002  in=17 out=17 feature=0  '" +
    new string('x', 500) + "' / 'Vendor'\r\nDevice: Keyboard\r\n", "BatteryBar shows: nothing\r\nOther HID devices:\r\n" + new string('y', 800));
string? Limited(int cap) => big.Fit("проверка & #", body => Uri.EscapeDataString(body).Length <= cap);
Check(Limited(1000) is string basic && !basic.Contains("Other HID") && basic.Contains("Vendor"), "omit unrelated hardware first");
Check(Limited(300) is string packed && packed.Contains("FF02:0002") && packed.Contains("проверка & #") && !packed.Contains("Vendor"), "compact HID");
var many = big with { Header = big.Header + string.Concat(Enumerable.Repeat("  mi_03  usage=FFFF:0001\n", 50)) };
var summary = many.Fit("note", body => body.Length <= 180);
Check(summary != null && summary.Contains("Mouse") && summary.Contains("Keyboard") && summary.Contains("note"), "large selection retains real report");
Check(many.Fit(new string('x', 500), body => body.Length <= 180) == null, "never truncate the user's comment");
Check(G435Legacy.Matches("G435 Wireless Gaming Headset", 8, 515, 64, true) &&
    !G435Legacy.Matches("G435 Wireless Gaming Headset", 8, 64, 64, true) &&
    !G435Legacy.Matches("G435 Wireless Gaming Headset", 8, 515, 64, false), "0ACB endpoint");
Check(!new G435Legacy().Poll().Any(), "no automatic 0ACB query");
byte[] Feature6(params byte[] data)
{
    var reply = new byte[64];
    reply[0] = 6;
    data.CopyTo(reply, 1);
    reply[63] = (byte)data.Length;
    return reply;
}
var sent6 = new System.Collections.Generic.List<byte[]>();
byte Ack6(byte[] packet) { sent6.Add(packet); return 0x5A; }
int? Simulate6(params byte[][] data)
{
    sent6.Clear();
    int step = 0;
    return G435Legacy.Session(Ack6, () => step < data.Length ? data[step++] : Feature6(255), _ => {});
}
var empty6 = Feature6(255);
var link6 = Feature6(2, 0, 0xE3, 1);
Check(Simulate6(empty6, link6, Feature6(0x50,0x49,7,0,6,0x82,0,0x68,15)) == 3944, "0ACB voltage");
Check(sent6.All(x => x.Length == 515 && x[0] == 6) && sent6.Count == 4 &&
    sent6[0][1] == 1 && sent6[1][10] == 0xE3 && sent6[2][11] == 0x31 && sent6[3][1] == 8, "0ACB sequence");
Check(Simulate6(empty6, Feature6(2,0,0xE3,0)) == null && sent6.Count == 3 && sent6[^1][1] == 8, "headset off");
Check(Simulate6(empty6, link6, Feature6(7,0,6,0x82,0,210,0), Feature6(3,0,14,0x83,0),
    Feature6(7,0,6,0x84,0,0x68,15)) == 3944 && sent6.Count == 6, "0ACB mode retry");
Check(Simulate6(empty6, link6, Feature6(7,0,6,0x84,0,0x68,15)) == null, "reject stale voltage");
Check(Simulate6(empty6) == null && sent6.Count == 3, "no battery command without link");
sent6.Clear();
try { G435Legacy.Session(Ack6, () => throw new TimeoutException(), _ => {}); }
catch (TimeoutException) { }
Check(sent6.Count == 2 && sent6[^1][1] == 8, "0ACB exit on failure");
sent6.Clear();
Check(G435Legacy.Session(p => {sent6.Add(p); return 0xFE;}, () => empty6, _ => {}) == null &&
    sent6.Count == 1, "leave other session alone");
var phantomData = new byte[17];
phantomData[7] = 1;
phantomData[8] = 0x0F;
phantomData[9] = 0x29;
foreach (byte level in new byte[] { 40, 45, 50, 55 })
{
    phantomData[6] = level;
    ReceiverReadings.Record(0x3554, 0xF52E, phantomData, DateTime.UtcNow);
}
var phantomSamples = ReceiverReadings.For(0x3554, 0xF52E);
Check(phantomSamples.Length == 3 && phantomSamples[^1].Contains("55% state=1 extra=0F29"), "Phantom raw diagnostic");
Check(!ReceiverReadings.For(0x3554, 0xF52D).Any() && !ReceiverReadings.For(0x373B, 0xF52E).Any(), "diagnostics scoped by device");
byte[] turbo60 = new byte[64];
new byte[] { 0x55, 0x65, 0x50, 2 }.CopyTo(turbo60, 0);
Check(ParseV9(turbo60, true) is { Name: "MCHOSE V9 Turbo+", Percent: 80, State: ChargeState.Discharging }, "Turbo+ capture");
Check(ParseV9(turbo60, true)?.Id != ParseV9(turbo60)?.Id, "V9 receiver identities");
Check(ParseV9([0x55, 0x65, 1, 0], true) == null, "Turbo+ echo");
var keyboard60 = new byte[64];
new byte[] { 4, 0, 0, 0x1A, 6 }.CopyTo(keyboard60, 0);
Check(TelinkProvider.Parse(keyboard60) == null, "Telink echo");
keyboard60[8] = 0x56;
Check(TelinkProvider.Parse(keyboard60) is { Kind: DeviceKind.Keyboard, Percent: 86, State: ChargeState.Unknown }, "Telink capture");
Check(TelinkProvider.Parse(keyboard60[..10]) == null, "Telink truncated");
keyboard60[8] = 255;
Check(TelinkProvider.Parse(keyboard60) == null, "Telink invalid");
keyboard60[8] = 86;
keyboard60[3]++;
Check(TelinkProvider.Parse(keyboard60) == null, "Telink other command");
Check(!new TelinkProvider(() => false).Poll().Any(), "Telink opt in");
Check(ReportPrivacy.Product("Телефон пользователя Иван Иванов") == "Телефон", "owner RU");
Check(ReportPrivacy.Product("Test Owner’s AirPods") == "AirPods", "owner EN");
const string stamp60 = "2026-12-17 01:02:03.456 ";
Check(ReportPrivacy.Technical(stamp60 + "bluetooth: slow poll 38598 ms"), "slow poll retained");
foreach (string entry in new[] { "shown: Private", "device renamed: Private", "bluetooth: 1 paired, connected: Private", "bluetooth: slow poll 10 ms Private" })
    Check(!ReportPrivacy.Technical(stamp60 + entry), "private log excluded");
var bounded60 = new BoundedPoll<int>(TimeSpan.FromMilliseconds(150));
Check(bounded60.Run(_ => Task.FromResult(42)) == 42, "bounded success");
var stuck60 = new TaskCompletionSource<int>();
int starts60 = 0;
for (int i = 0; i < 2; i++)
{
    try { bounded60.Run(_ => { starts60++; return stuck60.Task; }); Check(false, "timeout expected"); }
    catch (TimeoutException) { Check(true, "timeout"); }
}
Check(starts60 == 1, "no overlapping reads");
stuck60.SetResult(1);
Check(TelinkProvider.Model("VGN VXE75 2.4G Dongle") == "VGN VXE75", "#64 product");
Check(TelinkProvider.Model("Wireless Gaming Keyboard") == "Wireless Gaming Keyboard", "#60 legacy product");
Check(TelinkProvider.Model("VGN VXE75 Pro") == null && TelinkProvider.Model(null) == null, "other Telink devices");
var x11 = new AttackSharkProvider.Confirmation("2.4G Wireless Device", "");
byte[] x11frame = [3,0x55,0x40,1,71];
Check(x11.Accept(x11frame) == null && x11.Accept(x11frame) is
    { Name: "Attack Shark X11", Percent: 71, State: ChargeState.Discharging }, "#63 repeated X11");
x11frame[3] = 3;
Check(x11.Accept(x11frame) == null && x11.Accept(x11frame)?.State == ChargeState.Charging, "X11 charging");
x11frame[1] = 0x4E;
Check(x11.Accept(x11frame) == null && x11.Accept(x11frame)?.Name == "Attack Shark X3 Max", "FA60 X3 Max");
x11frame[1] = 0xFE;
Check(x11.Accept(x11frame) == null && x11.Accept(x11frame) == null, "unknown FA60 model");
Check(x11.Accept(frame) == null && x11.Accept(frame)?.Name == "Attack Shark V6", "generic V6 still detected");
Check(ReceiverReadings.JieliG435(0x4C4A,0x4155,"G435 Wireless Gaming Headset  (4C4A:4155)"), "#62 Jieli");
Check(!ReceiverReadings.JieliG435(0x4C4A,0x4155,"USB Audio") &&
      !ReceiverReadings.JieliG435(0x046D,0x0ACB,"G435 Wireless Gaming Headset"), "shared Jieli ID and original G435");
var atkRadio = Mouse("compx:373B:12A7") with { Name = "ATK F1 V3 ULTIMATE+", Percent = 95, State = ChargeState.Discharging };
var atkCharging = atkRadio with { Id = "compx:373B:12A8", Name = "ATK F1 V3 ULTIMATE +", Percent = 83, State = ChargeState.Charging };
var unrelated = atkRadio with { Id = "compx:373B:12AB" };
var otherName = atkRadio with { Id = "compx:373B:12A9", Name = "Other" };
foreach (var list27 in new[] { new System.Collections.Generic.List<DeviceBattery> { atkRadio, atkCharging },
                               new System.Collections.Generic.List<DeviceBattery> { atkCharging, atkRadio } })
{
    list27.Add(unrelated);
    list27.Add(otherName);
    ConnectionPairs.MergeAtkF1(list27);
    Check(list27.Count == 3 && list27.Contains(unrelated) && list27.Contains(otherName) &&
        list27.Single(ConnectionPairs.IsAtkF1) is { Percent: 83, Id: "compx:373B:12A7" }, "#27 prefer charging");
}
Check(ConnectionPairs.LegacyAtkCopy(atkCharging) && !ConnectionPairs.LegacyAtkCopy(atkRadio) &&
    !ConnectionPairs.LegacyAtkCopy(otherName), "discard old secondary ATK cache only");
var wireless27 = new System.Collections.Generic.List<DeviceBattery> { atkRadio };
ConnectionPairs.MergeAtkF1(wireless27);
Check(wireless27.Single().Percent == 95 && !ConnectionPairs.IsAtkF1(otherName), "#27 unplugged");
ReceiverReadings.Record(0x373B,0x12A7,phantomData,DateTime.UtcNow);
Check(ReceiverReadings.For(0x373B,0x12A7).Length == 1 && !ReceiverReadings.For(0x3554,0x12A7).Any(), "ATK diagnostics scoped");
var historyFile = System.IO.Path.Combine(AppContext.BaseDirectory, $"history-{Guid.NewGuid():N}.json");
var history = new ChargeHistory(historyFile);
var beginHistory = new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
var historyDevice = atkRadio with { Id = "private-device-id", Name = "Private title", UpdatedUtc = beginHistory };
history.Record([historyDevice], beginHistory);
Check(!System.IO.File.Exists(historyFile), "history opt-in only");
history.Enabled = true;
history.Record([historyDevice, historyDevice with { Id="stale", Stale=true },
    historyDevice with { Id="sleep", Sleeping=true }, historyDevice with { Id="off", Offline=true }], beginHistory);
Check(history.Read("stale", beginHistory).Length + history.Read("sleep", beginHistory).Length +
    history.Read("off", beginHistory).Length == 0, "inactive readings excluded");
var stored = System.IO.File.ReadAllText(historyFile);
Check(!stored.Contains(historyDevice.Name) && !stored.Contains(historyDevice.Id), "no raw names or ids");
for (int minute=1; minute<=30; minute++)
{
    var t = beginHistory.AddMinutes(minute);
    history.Record([historyDevice with { UpdatedUtc = t, Percent = 95-minute/10 }], t);
}
var samplesHistory = history.Read(historyDevice.Id, beginHistory);
Check(samplesHistory.Length == 4 && ChargeHistory.Rate(samplesHistory) == 6, "10 minute sampling and weighted rate");
Check(history.Read(historyDevice.Id, beginHistory.AddMinutes(20)).Length == 2, "range filter");
var chargingTime = beginHistory.AddMinutes(32);
history.Record([historyDevice with { UpdatedUtc = chargingTime, State = ChargeState.Charging }], chargingTime);
var reopenedHistory = new ChargeHistory(historyFile) { Enabled = true };
reopenedHistory.Record([], chargingTime);
var reopened = reopenedHistory.Read(historyDevice.Id, beginHistory);
Check(reopened.Length == 5 && reopened[^1].Charging && ChargeHistory.Rate(reopened) == 6, "restart and charge");
Check(ChargeHistory.Rate([samplesHistory[0],samplesHistory[^1]]) == null, "skip long gaps");
reopenedHistory.Enabled = false;
reopenedHistory.Record([historyDevice with { UpdatedUtc = beginHistory.AddDays(31) }], beginHistory.AddDays(31));
Check(reopenedHistory.Read(historyDevice.Id, beginHistory).Length == 0, "expire after 30 days");
history.Clear();
Check(!System.IO.File.Exists(historyFile) && history.Read(historyDevice.Id,beginHistory).Length == 0, "clear all");
var appearance = new OverlayStyle(SeparatorStyle.Gap, ChargeDisplay.Percent, 1, 1, null, 1, null, "Segoe UI", 1, false, false);
Check(appearance.Spacing(false, 1) == 20 && appearance.Spacing(true,1) == 14, "classic spacing");
Check((appearance with { Gap = 4, Separator = SeparatorStyle.Line, LineWidth = 4 }).Spacing(false, 2) == 16, "divider clearance");
Check(appearance.Label(85) == "85%" && appearance.Label(null) == "—" &&
    (appearance with { HidePercent = true }).Label(100) == "100", "charge label");
var colored = new DeviceOptions(Low: 40, Critical: 15).Apply(atkRadio);
foreach (bool light in new[] { false, true })
{
    var low18 = DeviceOptions.Default.Apply(atkRadio with { Percent = 18, State = ChargeState.Discharging });
    var amber18 = OverlayStyle.WarningInk(low18, light);
    Check(amber18 == OverlayStyle.LevelInk(low18, light) && amber18.G > amber18.B, "low 18% amber");
    var critical10 = low18 with { Percent = 10 };
    Check(OverlayStyle.WarningInk(critical10, light) != amber18 &&
        OverlayStyle.WarningInk(low18 with { CriticalLevel = 18 }, light) == OverlayStyle.WarningInk(critical10, light), "critical threshold inclusive");
    var red = OverlayStyle.LevelInk(colored with { Percent = 15 }, light);
    var amber = OverlayStyle.LevelInk(colored with { Percent = 40 }, light);
    var green = OverlayStyle.LevelInk(colored with { Percent = 41 }, light);
    Check(red?.R > red?.G && green?.G > green?.R && amber != red && amber != green, "device thresholds");
    Check(OverlayStyle.LevelInk(colored with { Percent = 4, State = ChargeState.Charging }, light) == green, "charging color");
    Check(OverlayStyle.LevelInk(colored with { Percent = null },light) == null, "unknown charge");
}
Check((int)Language.Russian == 1 && (int)Language.English == 2 && (int)ChargeDisplay.Both == 2, "legacy settings");
Check((int)Language.Spanish == 4 && !Enum.IsDefined((Language)3) && Enum.GetValues<Language>()[3] == Language.Spanish, "saved language IDs and picker order");
foreach (var (language, title) in new[] { (Language.Russian,"Оформление"), (Language.English,"Appearance"),
    (Language.Spanish,"Apariencia") })
{
    L.Apply(language);
    Check(L.AppearanceHeader == title && L.UpdateDownloading(73).Contains("73%"), "localized appearance and progress");
}
CompatibilityChecks.Run(Check);
Release052Checks.Run(Check);
Console.WriteLine($"{count} checks passed");
