namespace NexoDock.Platform;

public sealed record MonitorInfo(string Device, string Name, RECT Bounds, RECT Work, bool Primary, double Scale, nint Handle)
{
    public string Display => $"{Name}{(Primary ? " (principal)" : "")} — {Bounds.Width}×{Bounds.Height}, {Scale:P0}";
}

public static class Monitors
{
    public static List<MonitorInfo> All()
    {
        var l = new List<MonitorInfo>();
        Native.EnumDisplayMonitors(0, 0, (nint m, nint _, ref RECT _, nint _) =>
        {
            var i = new Native.MONITORINFOEX { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFOEX>() };
            if (Native.GetMonitorInfo(m, ref i))
            {
                double scale = 1;
                try { if (Native.GetDpiForMonitor(m, 0, out var x, out _) == 0 && x > 0) scale = x / 96.0; } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
                l.Add(new(i.szDevice, $"Monitor {l.Count + 1}", i.rcMonitor, i.rcWork, (i.dwFlags & 1) != 0, scale, m));
            }
            return true;
        }, 0);
        return l;
    }
}
