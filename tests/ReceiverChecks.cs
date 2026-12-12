using System;
using System.Drawing;
using BatteryBar;
using BatteryBar.Providers;
using static BatteryBar.Providers.ReceiverProvider;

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
Console.WriteLine($"{count} checks passed");
