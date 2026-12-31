using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using NexoDock.Core.Services;

namespace NexoDock.Platform;

public sealed record AppWindow(nint Handle, string Title, string ProcessPath, string AppUserModelId, uint ProcessId)
{
    /// <summary>Chave que agrupa janelas do mesmo aplicativo.</summary>
    public string AppKey => AppUserModelId.Length > 0 ? AppUserModelId : ProcessPath;
}

/// <summary>Acompanha janelas por eventos do sistema (sem varredura periódica) e agrupa rajadas de eventos.</summary>
public sealed class WindowTracker : IDisposable
{
    private readonly Native.WinEventProc _proc;
    private readonly List<nint> _hooks = [];
    private nint _locationHook;
    private uint _locationPid;
    private readonly SynchronizationContext _ctx;
    private readonly uint _ownPid = (uint)Environment.ProcessId;
    private readonly ConcurrentDictionary<uint, (string path, string aumid)> _procs = new();
    private bool _queued, _moveQueued;

    public IReadOnlyList<AppWindow> Windows { get; private set; } = [];
    public nint Foreground { get; private set; }
    /// <summary>Última janela de aplicativo ativa (ignora o próprio Nexo Dock).</summary>
    public nint ActiveApp { get; private set; }
    public bool TrackMoves { get; set { field = value; HookLocation(); } }

    public event Action? Changed;
    public event Action? ForegroundChanged;
    public event Action? Moved;
    public event Action? TaskbarShown;

    public WindowTracker(SynchronizationContext ctx)
    {
        _ctx = ctx; _proc = OnEvent;
        void H(uint a, uint b) { var h = Native.SetWinEventHook(a, b, 0, _proc, 0, 0, 0); if (h != 0) _hooks.Add(h); }
        H(0x0003, 0x0003);  // primeiro plano
        H(0x000A, 0x000B);  // mover/redimensionar
        H(0x0016, 0x0017);  // minimizar/restaurar
        H(0x8001, 0x8003);  // destruir, mostrar, ocultar
        H(0x800C, 0x800C);  // título
        H(0x8017, 0x8018);  // cloak (UWP e áreas de trabalho virtuais)
        if (_hooks.Count == 0) Log.Warn("Eventos de janela indisponíveis.");
        Refresh();
    }

    private void HookLocation()
    {
        uint pid = 0;
        if (TrackMoves && Foreground != 0) Native.GetWindowThreadProcessId(Foreground, out pid);
        if (pid == _locationPid) return;
        if (_locationHook != 0) { Native.UnhookWinEvent(_locationHook); _locationHook = 0; }
        _locationPid = pid;
        if (pid != 0 && pid != _ownPid) _locationHook = Native.SetWinEventHook(0x800B, 0x800B, 0, _proc, pid, 0, 0);
    }

    private void OnEvent(nint hook, uint ev, nint h, int obj, int child, uint thread, uint time)
    {
        if (obj != 0 || child != 0 || h == 0) return;
        switch (ev)
        {
            case 0x0003: UpdateForeground(); Queue(); break;
            case 0x800B: if (h == Foreground) QueueMove(); break;
            case 0x000B: QueueMove(); break;
            case 0x800C: if (Windows.Any(w => w.Handle == h)) Queue(); break;
            case 0x8001: if (Windows.Any(w => w.Handle == h)) Queue(); break;
            default:
                if (ev == 0x8002 && Native.Class(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") { if (ev == 0x8002) TaskbarShown?.Invoke(); return; }
                if (Native.GetAncestor(h, 2) == h) Queue();
                break;
        }
    }

    private void UpdateForeground()
    {
        Foreground = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(Foreground, out var pid);
        if (pid != _ownPid && Foreground != 0) ActiveApp = Foreground;
        HookLocation();
        ForegroundChanged?.Invoke();
    }

    private void Queue()
    {
        if (_queued) return;
        _queued = true;
        Task.Delay(60).ContinueWith(_ => _ctx.Post(_ => { _queued = false; Refresh(); }, null), TaskScheduler.Default);
    }

    private void QueueMove()
    {
        if (_moveQueued) return;
        _moveQueued = true;
        Task.Delay(100).ContinueWith(_ => _ctx.Post(_ => { _moveQueued = false; Moved?.Invoke(); }, null), TaskScheduler.Default);
    }

    public void Refresh()
    {
        var found = new List<AppWindow>();
        Native.EnumWindows((h, _) => { if (IsAppWindow(h)) found.Add(Describe(h)); return true; }, 0);
        foreach (var dead in _procs.Keys.Except(found.Select(f => f.ProcessId)).ToList()) _procs.TryRemove(dead, out _);
        // Ordem estável por identificador: a ordem Z mudaria os ícones de lugar a cada foco.
        var order = Windows.Select((w, i) => (w.Handle, i)).ToDictionary(x => x.Handle, x => x.i);
        var next = found.OrderBy(f => order.GetValueOrDefault(f.Handle, int.MaxValue)).ToList();
        if (Foreground == 0) UpdateForeground();
        Windows = next;
        Changed?.Invoke();
        QueueMove();
    }

    private bool IsAppWindow(nint h)
    {
        if (!Native.IsWindowVisible(h)) return false;
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE);
        if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return false;
        bool app = (ex & Native.WS_EX_APPWINDOW) != 0;
        if (!app && (Native.GetWindow(h, 4) != 0 || (ex & Native.WS_EX_NOACTIVATE) != 0)) return false;
        try { if (Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return false; } catch (DllNotFoundException) { }
        if (Native.Text(h).Length == 0) return false;
        return Native.Class(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or "ExplorerDesktop");
    }

    private AppWindow Describe(nint h)
    {
        Native.GetWindowThreadProcessId(h, out var pid);
        var (path, aumid) = _procs.GetOrAdd(pid, ReadProcess);
        var own = ShellProps.WindowAumid(h);
        if (own.Length > 0) aumid = own;
        return new(h, Native.Text(h), path, aumid, pid);
    }

    private static (string, string) ReadProcess(uint pid)
    {
        var p = Native.OpenProcess(0x1000, false, pid);
        if (p == 0) return ("", "");
        try
        {
            var s = new StringBuilder(1024); uint n = 1024;
            var path = Native.QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : "";
            uint m = 256; var a = new StringBuilder(256);
            string aumid = "";
            try { if (Native.GetApplicationUserModelId(p, ref m, a) == 0) aumid = a.ToString(); } catch (EntryPointNotFoundException) { }
            return (path, aumid);
        }
        finally { Native.CloseHandle(p); }
    }

    // ---- Ações ----
    public static void Activate(nint h)
    {
        if (Native.IsIconic(h)) Native.ShowWindowAsync(h, Native.SW_RESTORE);
        if (Native.SetForegroundWindow(h) && Native.GetForegroundWindow() == h) return;
        // O Windows restringe a troca de foco: anexar temporariamente à fila de entrada é o contorno documentado pela comunidade.
        uint me = Native.GetCurrentThreadId(), other = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out _);
        bool att = other != 0 && other != me && Native.AttachThreadInput(me, other, true);
        Native.BringWindowToTop(h); Native.SetForegroundWindow(h);
        if (att) Native.AttachThreadInput(me, other, false);
    }
    public static void Minimize(nint h) => Native.ShowWindowAsync(h, Native.SW_MINIMIZE);
    public static void Close(nint h) => Native.PostMessage(h, Native.WM_SYSCOMMAND, (nint)Native.SC_CLOSE, 0);

    /// <summary>Limites visíveis, sem a sombra invisível que o Windows 10/11 inclui em GetWindowRect.</summary>
    public static RECT VisibleBounds(nint h)
    {
        try { if (Native.DwmGetWindowAttribute(h, 9, out RECT r, 16) == 0 && r.Width > 0) return r; } catch (DllNotFoundException) { }
        Native.GetWindowRect(h, out var w);
        return w;
    }

    /// <summary>Janela em primeiro plano cobrindo o monitor inteiro (jogo, vídeo, apresentação).</summary>
    public static bool IsFullscreen(nint h, RECT monitor)
    {
        if (h == 0 || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
        if (Native.Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "ExplorerDesktop" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow" or "MultitaskingViewFrame" or "ForegroundStaging" or "#32769") return false;
        Native.GetWindowThreadProcessId(h, out var pid);
        if (pid == Environment.ProcessId) return false;
        Native.GetWindowRect(h, out var r);
        bool covers = r.Left <= monitor.Left && r.Top <= monitor.Top && r.Right >= monitor.Right && r.Bottom >= monitor.Bottom;
        // Uma janela maximizada comum tem barra de título e não conta como tela cheia.
        long style = Native.GetWindowLongPtr(h, Native.GWL_STYLE);
        return covers && !(Native.IsZoomed(h) && (style & 0xC00000) == 0xC00000);
    }

    /// <summary>Há um programa maximizado ou em tela cheia neste monitor. Com a área de trabalho em primeiro plano (Win+D), não conta.</summary>
    public bool CoversMonitor(RECT m)
    {
        if (Native.Class(Foreground) is "Progman" or "WorkerW") return false;
        return IsFullscreen(Foreground, m) || Windows.Any(w => !Native.IsIconic(w.Handle) && (IsFullscreen(w.Handle, m) || (Native.IsZoomed(w.Handle) && CenterIn(VisibleBounds(w.Handle), m))));
        static bool CenterIn(RECT r, RECT m) { int x = r.Left + r.Width / 2, y = r.Top + r.Height / 2; return x >= m.Left && x < m.Right && y >= m.Top && y < m.Bottom; }
    }

    public bool OverlapsAny(RECT dock) => Windows.Any(w => !Native.IsIconic(w.Handle) && w.ProcessId != _ownPid && VisibleBounds(w.Handle).Intersects(dock));

    public void Dispose()
    {
        foreach (var h in _hooks) Native.UnhookWinEvent(h);
        if (_locationHook != 0) Native.UnhookWinEvent(_locationHook);
    }
}
