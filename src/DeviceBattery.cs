using System;
using System.Collections.Generic;

namespace BatteryBar;

internal enum DeviceKind { Mouse, Keyboard, Gamepad, Headset, Other }

internal enum ChargeState { Unknown, Discharging, Charging, Full }

/// <summary>Значок устройства. Порядок — как в меню выбора значка в настройках.</summary>
internal enum DeviceIcon { Keyboard, Mouse, Headset, Earbuds, Speaker, Gamepad, PlayStation, Xbox, Phone, Watch, Other }

/// <summary>
/// Снимок заряда одного устройства. Badge — короткая подпись у значка (PS, XB2), чтобы различать однотипные устройства.
/// Icon — значок, если он точнее типа (вкладыши, колонка) или его выбрал пользователь; иначе — по типу.
/// </summary>
internal sealed record DeviceBattery(string Id, string Name, DeviceKind Kind, int? Percent, ChargeState State, string? Badge = null,
    DeviceIcon? Icon = null)
{
    [System.Text.Json.Serialization.JsonIgnore] public DateTime UpdatedUtc { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public bool Offline { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public bool Stale { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public DeviceOptions Options { get; init; } = DeviceOptions.Default;
    [System.Text.Json.Serialization.JsonIgnore] public ForecastConfidence Confidence { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public TimeSpan? Remaining { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public string? OriginalName { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public bool VerifiedX6Receiver { get; init; }
    public string? Transport { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public bool Sleeping { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public int LowLevel { get; init; } = 20;
    [System.Text.Json.Serialization.JsonIgnore] public int CriticalLevel { get; init; } = 10;
    [System.Text.Json.Serialization.JsonIgnore] public bool IsLow =>
        Percent <= LowLevel && State is not (ChargeState.Charging or ChargeState.Full);
}

internal interface IBatteryProvider
{
    string Name { get; }

    /// <summary>Как часто опрашивать. Чем чаще, тем быстрее иконка реагирует на подключение и отключение.</summary>
    TimeSpan PollInterval => TimeSpan.FromSeconds(5);

    bool Enabled => true;
    // The device is still connected, but the latest scan has no battery value.
    bool MissingReading(string id) => false;
    TimeSpan SleepAfter => TimeSpan.FromMinutes(2);

    // A user-requested refresh bypasses normal discovery and battery caches.
    void RefreshNow() { }

    /// <summary>Опрашивает устройства. Вызывается из фонового потока.</summary>
    IEnumerable<DeviceBattery> Poll();

    /// <summary>Id устройств, про которые последний Poll точно знает, что они выключены, — их иконку убираем сразу.</summary>
    IReadOnlyCollection<string> Offline => Array.Empty<string>();

    /// <summary>
    /// Общий модуль «на всякий случай» (например, Bluetooth через Windows): его устройство не показываем,
    /// если специализированный модуль уже нашёл устройство с таким же названием.
    /// </summary>
    bool IsFallback => false;
}
