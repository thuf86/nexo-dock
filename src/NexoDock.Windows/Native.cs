using System.Runtime.InteropServices;
using System.Text;

namespace NexoDock.Platform;

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
    public readonly bool Intersects(RECT o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;
}
[StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

public static unsafe partial class Native
{
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 8, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_HIDEWINDOW = 0x80, SWP_NOOWNERZORDER = 0x200, SWP_NOSENDCHANGING = 0x400;
    public static readonly nint HWND_TOPMOST = -1;
    public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_SHOWNOACTIVATE = 4, SW_MINIMIZE = 6, SW_SHOWNA = 8, SW_RESTORE = 9;
    public const uint WM_CLOSE = 0x10, WM_SYSCOMMAND = 0x112, SC_CLOSE = 0xF060;

    public delegate bool EnumProc(nint hwnd, nint l);
    public delegate void WinEventProc(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time);
    public delegate nint HookProc(int code, nint w, nint l);

    [DllImport("user32")] public static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32")] public static extern bool IsWindow(nint h);
    [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] public static extern bool IsIconic(nint h);
    [DllImport("user32")] public static extern bool IsZoomed(nint h);
    [DllImport("user32")] public static extern bool IsHungAppWindow(nint h);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32")] public static extern nint GetWindow(nint h, uint cmd);
    [DllImport("user32")] public static extern nint GetAncestor(nint h, uint f);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] public static extern bool BringWindowToTop(nint h);
    [DllImport("user32")] public static extern bool ShowWindow(nint h, int c);
    [DllImport("user32")] public static extern bool ShowWindowAsync(nint h, int c);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
    [DllImport("kernel32")] public static extern uint GetCurrentThreadId();
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string? c, string? t);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint FindWindowEx(nint p, nint after, string? c, string? t);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint SendMessageTimeout(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint r);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32", EntryPoint = "GetClassLongPtrW")] public static extern nint GetClassLongPtr(nint h, int i);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] public static extern nint WindowFromPoint(POINT p);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32")] public static extern bool RegisterHotKey(nint h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32")] public static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEventProc p, uint pid, uint tid, uint flags);
    [DllImport("user32")] public static extern bool UnhookWinEvent(nint h);
    [DllImport("user32")] public static extern nint SetWindowsHookEx(int id, HookProc p, nint mod, uint tid);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(nint h);
    [DllImport("user32")] public static extern nint CallNextHookEx(nint h, int c, nint w, nint l);
    [DllImport("user32")] public static extern int GetMessage(out MSG m, nint h, uint a, uint b);
    [DllImport("user32")] public static extern bool PostThreadMessage(uint tid, uint m, nint w, nint l);
    [DllImport("user32")] public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32")] public static extern bool LockWorkStation();
    [DllImport("user32")] public static extern bool DestroyIcon(nint h);
    [DllImport("user32")] public static extern int SetWindowRgn(nint h, nint rgn, bool redraw);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint PrivateExtractIcons(string f, int idx, int cx, int cy, nint[] icons, uint[]? ids, uint n, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, ref int v, uint f);
    [DllImport("user32")] public static extern bool AddClipboardFormatListener(nint h);
    [DllImport("user32")] public static extern bool RemoveClipboardFormatListener(nint h);
    [DllImport("user32")] public static extern bool SetWindowCompositionAttribute(nint h, ref WINCOMPATTRDATA d);
    [DllImport("gdi32")] public static extern nint CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("gdi32")] public static extern bool DeleteObject(nint h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandle(string? n);
    [DllImport("kernel32")] public static extern nint OpenProcess(uint a, bool i, uint pid);
    [DllImport("kernel32")] public static extern bool CloseHandle(nint h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(nint p, uint f, StringBuilder s, ref uint n);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern int GetApplicationUserModelId(nint p, ref uint n, StringBuilder? s);
    [DllImport("kernel32")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32")] public static extern bool GetSystemPowerStatus(out POWERSTATUS s);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h, int a, out int v, int n);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h, int a, out RECT v, int n);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(nint h, int a, ref int v, int n);
    [DllImport("dwmapi")] public static extern int DwmRegisterThumbnail(nint dest, nint src, out nint id);
    [DllImport("dwmapi")] public static extern int DwmUnregisterThumbnail(nint id);
    [DllImport("dwmapi")] public static extern int DwmQueryThumbnailSourceSize(nint id, out POINT s);
    [DllImport("dwmapi")] public static extern int DwmUpdateThumbnailProperties(nint id, ref THUMBPROPS p);
    [DllImport("shell32")] public static extern nint SHAppBarMessage(uint m, ref APPBARDATA d);
    [DllImport("shell32")] public static extern int SHQueryUserNotificationState(out int s);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string? root, ref RECYCLEINFO i);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(nint h, string? root, uint f);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    [DllImport("powrprof")] public static extern bool SetSuspendState(bool hib, bool force, bool wake);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint m, int t, out uint x, out uint y);
    public delegate bool MonitorProc(nint m, nint dc, ref RECT r, nint l);
    [DllImport("user32")] public static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc p, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(nint m, ref MONITORINFOEX i);
    [DllImport("user32")] public static extern nint MonitorFromWindow(nint h, uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string? d, uint i, ref DISPLAY_DEVICE dd, uint f);

    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint hwnd; public uint message; public nint w, l; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)] public struct WINCOMPATTRDATA { public int Attribute; public nint Data; public int Size; }
    [StructLayout(LayoutKind.Sequential)] public struct ACCENTPOLICY { public int State, Flags; public uint Color; public int Animation; }
    [StructLayout(LayoutKind.Sequential)] public struct MEMORYSTATUSEX { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExt; }
    [StructLayout(LayoutKind.Sequential)] public struct POWERSTATUS { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
    [StructLayout(LayoutKind.Sequential)] public struct THUMBPROPS { public uint Flags; public RECT Dest, Source; public byte Opacity; public int Visible, ClientOnly; }
    [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public nint hWnd; public uint uCallbackMessage, uEdge; public RECT rc; public nint lParam; }
    [StructLayout(LayoutKind.Sequential)] public struct RECYCLEINFO { public int cbSize; public long Size, Items; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEOPSTRUCT { public nint hwnd; public uint wFunc; public string pFrom; public string? pTo; public ushort fFlags; public int fAnyOperationsAborted; public nint hNameMappings; public string? lpszProgressTitle; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString; public uint StateFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey; }
    [StructLayout(LayoutKind.Sequential)] public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public nint extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] public struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public ushort vk; [FieldOffset(10)] public ushort scan; [FieldOffset(12)] public uint flags; [FieldOffset(16)] public uint time; [FieldOffset(24)] public nint extra; }

    public static string Text(nint h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Class(nint h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }

    public static void SendKeys(params (ushort vk, bool up)[] keys)
    {
        var a = keys.Select(k => new INPUT { type = 1, vk = k.vk, flags = k.up ? 2u : 0u }).ToArray();
        SendInput((uint)a.Length, a, sizeof(INPUT));
    }
}
