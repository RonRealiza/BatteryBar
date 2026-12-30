using System;
using System.IO;
using System.Linq;
using BatteryBar;
using BatteryBar.Providers;
using static BatteryBar.Providers.ReceiverProfiles;

internal static class Release052Checks
{
    internal static void Run(Action<bool,string> check)
    {
        byte[] ht = new byte[64];
        ht[0] = 0x55; ht[1] = 0x65; ht[2] = 1;
        check(Ht6(ht) == null, "#109 echo");
        ht[2] = 54; ht[3] = 2;
        check(Ht6(ht) is { Percent:54, State:ChargeState.Discharging, Id:"fifine:ht6" }, "#109 battery");
        ht[3] = 3;
        check(Ht6(ht)?.State == ChargeState.Charging, "#109 charging");
        ht[2] = 100; ht[3] = 4;
        check(Ht6(ht)?.State == ChargeState.Full, "#109 full");
        ht[3] = 0x1A;
        check(Ht6(ht) == null, "#109 disconnected");
        // MagDock capture from HeyOkay/HaloBattery #403.
        var k = Convert.FromHexString("4D01011000090000373826400400000000100200550008E4DE");
        Array.Resize(ref k,64);
        check(K7Request().Take(9).SequenceEqual(Convert.FromHexString("4D0101000009000008")), "#94 request");
        check(K7(k) is { Percent:85, State:ChargeState.Discharging }, "#94 MagDock sample");
        k[19] = 1;
        check(K7(k) == null, "#94 corrupt checksum");
        k[24] ^= 1;
        check(K7(k)?.State == ChargeState.Charging, "#94 docked");
        k[24] ^= k[20]; k[20] = 0;
        check(K7(k) == null, "#94 no link");
        check(G75Provider.Due(20000,10000,0) && !G75Provider.Due(20000,0,0) &&
            !G75Provider.Due(20000,15000,30000) && !G75Provider.Due(30000,10000,0), "#89 activity and cooldown");
        var g = G75Request();
        check(G75(g) == null && g.Length == 65 && g[2] == 5, "#89 never accept echo");
        g[1] = 0xAA; g[41] = 90; g[4] += 90;
        check(G75(g) is { Percent:90, State:ChargeState.Discharging }, "#89 GLW");
        g[41] |= 128;
        check(G75(g) == null, "#89 checksum");
        g[4] ^= 128;
        check(G75(g.AsSpan(1))?.State == ChargeState.Charging, "#89 plugged in");
        g[2] = 3;
        check(G75(g) == null, "#89 reject info frame");
        var power = PowerRequest(0x80,42);
        check(power[62] == 0x85 && PowerValue(power,0x80,42) == null, "#106 request and echo");
        power[1] = 2; power[10] = 49; power[62] ^= 49;
        check(PowerValue(power,0x80,42) == 49 && PowerValue(power,0x80,41) == null &&
            PowerValue(power,0x84,42) == null, "#106 transaction and command");
        power[10] = 255;
        check(PowerValue(power,0x80,42) == null, "#106 disconnected");
        var state = PowerRequest(0x84,43);
        state[1] = 2; state[10] = 1; state[62] ^= 1;
        check(PowerValue(state,0x84,43) == 1, "#106 charge flag");
        check(AiroxDiagnostic(true) != AiroxDiagnostic(false) && AiroxDiagnostic(true).Contains("query skipped"), "#100 descriptor only");
        check(CompatibilityCatalog.Entries.Count(x => x.Issue is 94 or 89 or 109 or 106 && !x.Verified) == 5, "new catalog transports");
        check(CompatibilityCatalog.Search("BlackShark V3 X").Select(x => x.Link).Distinct().Count() == 2, "cable and radio");
        var start = DateTime.UtcNow.AddDays(-1);
        var path = Path.Combine(AppContext.BaseDirectory, $"forecast-{Guid.NewGuid():N}.json");
        var history = new ChargeHistory(path) { Enabled = true };
        DeviceBattery At(int minute, int percent) => new("demo","demo",DeviceKind.Mouse,percent,ChargeState.Discharging)
            { UpdatedUtc = start.AddMinutes(minute) };
        try
        {
            for (int minute=0; minute<=150; minute++)
            {
                var point = At(minute, 100 - minute%50/10);
                if (minute%50 < 10) point = point with { State=ChargeState.Charging };
                history.Record([point], point.UpdatedUtc);
            }
            var restored = new ChargeHistory(path) { Enabled = true };
            restored.Record([], start.AddMinutes(151));
            var forecast = new DischargeEstimate();
            check(forecast.Observe(At(152,60),restored) == TimeSpan.FromHours(10) &&
                forecast.Confidence == ForecastConfidence.High, "forecast after restart");
            check(forecast.Observe(At(153,60) with { Sleeping=true },restored) == null &&
                forecast.Observe(At(170,54),restored) == TimeSpan.FromHours(9), "forecast after sleep");
            check(forecast.Observe(At(171,54) with { State=ChargeState.Charging },restored) == null, "charging stops forecast");
            restored.Enabled = false;
            check(forecast.Observe(At(172,54),restored) == null, "opt out");
            restored.Enabled = true;
            restored.Record([At(172,54)],start.AddMinutes(172));
            restored.Record([At(173,54) with { Sleeping=true }], start.AddMinutes(173));
            restored.Record([At(174,50)],start.AddMinutes(174));
            var points = restored.Read("demo",start);
            check(!points[^1].Follows(points[^2]), "exclude short sleep");
            restored.Clear();
            check(forecast.Observe(At(175,50),restored) == null, "cleared history");
        }
        finally { history.Clear(); }
    }
}
