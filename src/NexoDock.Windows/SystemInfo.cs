using System.Runtime.InteropServices;
using NexoDock.Core.Services;

namespace NexoDock.Platform;

public sealed class CpuMeter
{
    private long _i, _t;
    public CpuMeter() => Read();
    /// <summary>Uso de CPU (0 a 100) desde a leitura anterior.</summary>
    public double Read()
    {
        if (!Native.GetSystemTimes(out var idle, out var k, out var u)) return 0;
        long total = k + u, dt = total - _t, di = idle - _i;
        _t = total; _i = idle;
        return dt <= 0 ? 0 : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }
}

public static class SystemStats
{
    public static (double Percent, double UsedGb, double TotalGb) Memory()
    {
        var m = new Native.MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        if (!Native.GlobalMemoryStatusEx(ref m) || m.TotalPhys == 0) return default;
        const double G = 1024.0 * 1024 * 1024;
        return (100.0 * (m.TotalPhys - m.AvailPhys) / m.TotalPhys, (m.TotalPhys - m.AvailPhys) / G, m.TotalPhys / G);
    }

    public static (bool Present, int Percent, bool Charging, int MinutesLeft) Battery()
    {
        if (!Native.GetSystemPowerStatus(out var s) || (s.Flag & 128) != 0 || s.Percent > 100) return default;
        return (true, s.Percent, s.Ac == 1, s.Life > 0 ? s.Life / 60 : -1);
    }
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int f, int s, out nint d); [PreserveSig] int GetDefaultAudioEndpoint(int f, int r, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.Interface)] out object o); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(nint n); [PreserveSig] int UnregisterControlChangeNotify(nint n); [PreserveSig] int GetChannelCount(out uint c);
    [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid c); [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid c);
    [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
    [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid g); [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, ref Guid g);
    [PreserveSig] int GetChannelVolumeLevel(uint c, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorObject;

/// <summary>Volume do dispositivo de saída padrão. Reconsulta o dispositivo, pois fones podem ser conectados a qualquer momento.</summary>
public static class AudioVolume
{
    private static T? Use<T>(Func<IAudioEndpointVolume, T> f) where T : struct
    {
        object? en = null, vol = null; IMMDevice? dev = null;
        try
        {
            en = new MMDeviceEnumeratorObject();
            if (((IMMDeviceEnumerator)en).GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev is null) return null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (dev.Activate(ref iid, 23, 0, out vol) != 0) return null;
            return f((IAudioEndpointVolume)vol);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return null; }
        finally { foreach (var o in new[] { vol, dev, en }) if (o is not null) Marshal.ReleaseComObject(o); }
    }

    /// <summary>Nulo quando não há dispositivo de áudio.</summary>
    public static (double Level, bool Muted)? Get() => Use(v => { v.GetMasterVolumeLevelScalar(out var l); v.GetMute(out var m); return ((double)l, m); });
    public static void Set(double level) => Use(v => { var g = Guid.Empty; v.SetMasterVolumeLevelScalar((float)Math.Clamp(level, 0, 1), ref g); if (level > 0) v.SetMute(false, ref g); return true; });
    public static void SetMuted(bool m) => Use(v => { var g = Guid.Empty; v.SetMute(m, ref g); return true; });
}

/// <summary>Desfoque atrás de uma janela sem camadas. A função não é documentada pela Microsoft: qualquer falha apenas desliga o efeito.</summary>
public static class BlurBehind
{
    /// <param name="mode">0 desligado, 3 desfoque clássico, 4 acrílico.</param>
    public static unsafe bool Apply(nint hwnd, int mode, uint abgr)
    {
        try
        {
            var p = new Native.ACCENTPOLICY { State = mode, Flags = 2, Color = mode == 4 && (abgr >> 24) == 0 ? abgr | 0x01000000 : abgr };
            var d = new Native.WINCOMPATTRDATA { Attribute = 19, Data = (nint)(&p), Size = sizeof(Native.ACCENTPOLICY) };
            return Native.SetWindowCompositionAttribute(hwnd, ref d);
        }
        catch (EntryPointNotFoundException) { Log.Once("blur", "Desfoque indisponível nesta versão do Windows."); return false; }
    }
}

/// <summary>
/// Janela Win32 comum posicionada atrás da dock só para o DWM aplicar o desfoque. Fica separada porque o efeito
/// vale para o retângulo inteiro da janela, e a janela da dock tem áreas transparentes para a ampliação dos ícones.
/// </summary>
public sealed class Backdrop : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASS { public uint style; public nint proc; public int a, b; public nint inst, icon, cur, brush; public string? menu; public string name; }
    private delegate nint WndProc(nint h, uint m, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WNDCLASS c);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint ex, string c, string t, uint s, int x, int y, int cx, int cy, nint p, nint m, nint i, nint z);
    [DllImport("user32")] private static extern bool DestroyWindow(nint h);
    [DllImport("gdi32")] private static extern nint GetStockObject(int i);
    private static readonly WndProc Proc = DefWindowProc; private static bool _registered;
    private readonly nint _h; private int _mode = -1, _x, _y, _cx, _cy, _r; private bool _shown; private readonly bool _ok;

    public Backdrop()
    {
        if (!_registered) { var c = new WNDCLASS { proc = Marshal.GetFunctionPointerForDelegate(Proc), inst = Native.GetModuleHandle(null), brush = GetStockObject(4), name = "NexoDockFundo" }; _registered = RegisterClass(ref c) != 0; }
        _h = CreateWindowEx(0x080000A0, "NexoDockFundo", "", 0x80000000, 0, 0, 1, 1, 0, 0, Native.GetModuleHandle(null), 0); // NOACTIVATE | TOOLWINDOW | TRANSPARENT
        _ok = _h != 0 && BlurBehind.Apply(_h, 3, 0);
        if (_ok) Native.SetWindowLongPtr(_h, Native.GWL_EXSTYLE, Native.GetWindowLongPtr(_h, Native.GWL_EXSTYLE) | (nint)Native.WS_EX_TRANSPARENT);
    }

    /// <param name="blur">1 a 49 usa o desfoque leve; 50 a 100 usa o acrílico, com difusão mais forte.</param>
    public void Show(nint dock, int x, int y, int cx, int cy, int radius, double blur)
    {
        if (!_ok || cx <= 0 || cy <= 0) return;
        int mode = blur < 50 ? 3 : 4;
        if (mode != _mode) { _mode = mode; BlurBehind.Apply(_h, mode, mode == 4 ? 0x18202020u : 0u); }
        if (_shown && (x, y, cx, cy, radius) == (_x, _y, _cx, _cy, _r)) return;
        if ((cx, cy, radius) != (_cx, _cy, _r)) Native.SetWindowRgn(_h, Native.CreateRoundRectRgn(0, 0, cx + 1, cy + 1, radius * 2, radius * 2), true);
        (_x, _y, _cx, _cy, _r) = (x, y, cx, cy, radius); _shown = true;
        Native.SetWindowPos(_h, dock, x, y, cx, cy, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    }
    public void Hide() { if (!_shown) return; _shown = false; Native.ShowWindow(_h, 0); }
    public void Dispose() { if (_h != 0) DestroyWindow(_h); }
}
