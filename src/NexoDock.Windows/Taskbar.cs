using System.Runtime.InteropServices;
using NexoDock.Core.Services;

namespace NexoDock.Platform;

/// <summary>
/// Oculta e restaura a barra de tarefas original. Só usa ShowWindow e SHAppBarMessage: o Explorer continua
/// em execução e nenhum arquivo ou componente do Windows é modificado. Reiniciar o Explorer também desfaz tudo.
/// </summary>
public static class TaskbarController
{
    private const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
    private const int ABS_AUTOHIDE = 1;

    public static List<nint> FindTaskbars()
    {
        var l = new List<nint>();
        var main = Native.FindWindow("Shell_TrayWnd", null);
        if (main != 0) l.Add(main);
        nint h = 0;
        while ((h = Native.FindWindowEx(0, h, "Shell_SecondaryTrayWnd", null)) != 0) l.Add(h);
        return l;
    }

    public static bool AnyVisible() => FindTaskbars().Any(Native.IsWindowVisible);

    private static Native.APPBARDATA Data() => new() { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = Native.FindWindow("Shell_TrayWnd", null) };
    public static int GetState() { var d = Data(); return (int)Native.SHAppBarMessage(ABM_GETSTATE, ref d); }
    private static void SetState(int s) { var d = Data(); d.lParam = s; Native.SHAppBarMessage(ABM_SETSTATE, ref d); }

    /// <summary>Grava o estado original em disco ANTES de alterar, para que o guardião consiga desfazer após uma falha.</summary>
    public static void Hide(string stateFile)
    {
        var prev = IntegrationState.Read(stateFile);
        // Se já estava oculta por nós, o estado atual não é o original: preserva o valor salvo.
        int original = prev is { TaskbarHidden: true } ? prev.OriginalTaskbarState : GetState();
        new IntegrationState { TaskbarHidden = true, OriginalTaskbarState = original, OwnerProcessId = Environment.ProcessId, ChangedAt = DateTime.Now }.Write(stateFile);
        SetState(original | ABS_AUTOHIDE); // libera a área de trabalho reservada
        ReHide();
    }

    public static void ReHide()
    {
        foreach (var h in FindTaskbars()) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
    }

    /// <summary>Mostra a barra por alguns instantes sem encerrar o modo de substituição.</summary>
    public static void ShowTemporarily()
    {
        foreach (var h in FindTaskbars()) Native.ShowWindow(h, Native.SW_SHOWNA);
    }

    /// <summary>Desfaz tudo. Idempotente e seguro mesmo sem arquivo de estado.</summary>
    public static bool Restore(string? stateFile, bool force = false)
    {
        var st = stateFile is null ? null : IntegrationState.Read(stateFile);
        bool ours = st is { TaskbarHidden: true };
        if (!ours && !force) return false;
        foreach (var h in FindTaskbars()) Native.ShowWindow(h, Native.SW_SHOWNA);
        if (ours) SetState(st!.OriginalTaskbarState);
        if (stateFile is not null) try { File.Delete(stateFile); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return true;
    }
}

/// <summary>Reserva espaço na área de trabalho com a API oficial de AppBar.</summary>
public sealed class AppBar(nint hwnd, uint callback) : IDisposable
{
    private bool _registered;
    private Native.APPBARDATA New() => new() { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = hwnd, uCallbackMessage = callback };

    public void Reserve(uint edge, RECT rc)
    {
        var d = New();
        if (!_registered) { if (Native.SHAppBarMessage(0, ref d) == 0) return; _registered = true; }
        d.uEdge = edge; d.rc = rc;
        int thickness = edge is 0 or 2 ? rc.Width : rc.Height;
        Native.SHAppBarMessage(2, ref d);
        switch (edge)
        {
            case 0: d.rc.Right = d.rc.Left + thickness; break;
            case 1: d.rc.Bottom = d.rc.Top + thickness; break;
            case 2: d.rc.Left = d.rc.Right - thickness; break;
            default: d.rc.Top = d.rc.Bottom - thickness; break;
        }
        Native.SHAppBarMessage(3, ref d);
    }

    public void Release() { if (!_registered) return; var d = New(); Native.SHAppBarMessage(1, ref d); _registered = false; }
    public void Dispose() => Release();
}

/// <summary>
/// Intercepta a tecla Windows sozinha e abre o Nexo Launcher. Combinações como Win+E continuam funcionando.
/// O gancho vive apenas dentro deste processo: ao encerrá-lo, o Windows volta ao comportamento original.
/// </summary>
public sealed class StartKeyHook : IDisposable
{
    private readonly Action _onStart;
    private readonly Native.HookProc _proc;
    private readonly Thread _thread;
    private uint _tid;
    private nint _hook;
    private bool _down, _other;

    public StartKeyHook(Action onStart)
    {
        _onStart = onStart; _proc = Proc;
        // Thread própria: uma interface ocupada nunca atrasa o teclado do sistema.
        _thread = new Thread(() =>
        {
            _tid = Native.GetCurrentThreadId();
            _hook = Native.SetWindowsHookEx(13, _proc, Native.GetModuleHandle(null), 0);
            if (_hook == 0) Log.Warn("Não foi possível interceptar a tecla Windows.");
            while (Native.GetMessage(out _, 0, 0, 0) > 0) { }
            if (_hook != 0) Native.UnhookWindowsHookEx(_hook);
        }) { IsBackground = true, Name = "TeclaWindows", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    private nint Proc(int code, nint w, nint l)
    {
        if (code == 0)
        {
            var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(l);
            bool injected = (k.flags & 0x10) != 0, down = w is 0x100 or 0x104;
            if (!injected)
            {
                if (k.vkCode is 0x5B or 0x5C)
                {
                    if (down) { if (!_down) { _down = true; _other = false; } }
                    else
                    {
                        bool alone = _down && !_other;
                        _down = false;
                        if (alone)
                        {
                            // Uma tecla sem função entre o pressionar e o soltar impede o menu Iniciar de abrir.
                            Native.SendKeys((0xE8, false), (0xE8, true));
                            ThreadPool.QueueUserWorkItem(_ => _onStart());
                        }
                    }
                }
                else if (down && _down) _other = true;
            }
        }
        return Native.CallNextHookEx(_hook, code, w, l);
    }

    public void Dispose() { if (_tid != 0) Native.PostThreadMessage(_tid, 0x12, 0, 0); }
}
