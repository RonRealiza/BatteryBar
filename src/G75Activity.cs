using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace BatteryBar;

// Only registered while the G75 is attached. RID_HEADER exposes the originating
// device handle; never request RID_INPUT, key codes or text.
internal sealed class G75Activity(IntPtr window)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Registration { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public uint Type, Size; public IntPtr Device, Param; }

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(ref Registration registration, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr raw, uint command, out Header header, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfoW(IntPtr device, uint command, [Out] char[] path, ref uint size);

    private volatile bool _active;
    private long _last;
    internal long LastInput() => Interlocked.Read(ref _last);

    internal void Watch(bool enable)
    {
        if (_active == enable) return;
        var registration = new Registration { Page = 1, Usage = 6, Flags = enable ? 0x100u : 1u,
            Target = enable ? window : IntPtr.Zero };
        if (RegisterRawInputDevices(ref registration, 1, (uint)Marshal.SizeOf<Registration>()))
        {
            _active = enable;
            if (!enable) Interlocked.Exchange(ref _last, 0);
        }
    }

    internal void OnInput(IntPtr raw)
    {
        if (!_active || Environment.TickCount64 - LastInput() < 1000) return;
        uint size = (uint)Marshal.SizeOf<Header>();
        if (GetRawInputData(raw, 0x10000005, out var h, ref size, size) != (uint)Marshal.SizeOf<Header>() ||
            h.Type != 1 || h.Device == IntPtr.Zero) return;
        var path = new char[512];
        size = (uint)path.Length;
        uint length = GetRawInputDeviceInfoW(h.Device, 0x20000007, path, ref size);
        if (length <= path.Length && path.AsSpan(0, (int)length).Contains("VID_3837&PID_3033", StringComparison.OrdinalIgnoreCase))
            Interlocked.Exchange(ref _last, Environment.TickCount64);
    }
}
