using System.Runtime.InteropServices;
using System.Windows.Interop;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Janela oculta que recebe atalhos globais e avisos do sistema.</summary>
public sealed class MessageHost : IDisposable
{
    private readonly HwndSource _src;
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private readonly Dictionary<int, Action> _actions = [];
    private string _applied = "";
    private bool _clipboard;
    public List<string> Conflicts { get; } = [];
    public event Action? ClipboardChanged;
    public nint Handle => _src.Handle;

    public MessageHost()
    {
        _src = new(new HwndSourceParameters("NexoDockMensagens") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = (int)Native.WS_EX_TOOLWINDOW, Width = 1, Height = 1, PositionX = -32000, PositionY = -32000 });
        _src.AddHook(Hook);
    }

    public void ApplyHotkeys(HotkeySettings h)
    {
        var all = new (string text, string name, Action run)[]
        {
            (h.OpenLauncher, "Abrir o Nexo Launcher", () => Launcher.LauncherWindow.Toggle()), (h.ToggleDock, "Mostrar ou ocultar a dock", () => Nx.Docks.ToggleUserHidden()),
            (h.FocusDock, "Focar a dock pelo teclado", () => Nx.Docks.FocusMain()), (h.NextProfile, "Próximo perfil", Nx.NextProfile), (h.OpenSettings, "Abrir configurações", () => Settings.SettingsWindow.Open()),
            (h.PeekTaskbar, "Mostrar a bandeja do Windows", () => Nx.Integration.Peek()), (h.EmergencyRestore, "Restauração de emergência", () => Nx.Integration.Emergency())
        };
        var sig = string.Join('|', all.Select(a => a.text));
        if (sig == _applied) return;
        _applied = sig;
        foreach (var id in _actions.Keys) Native.UnregisterHotKey(_src.Handle, id);
        _actions.Clear(); Conflicts.Clear();
        int n = 1;
        foreach (var (text, name, run) in all)
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            if (Hotkey.TryParse(text, out var k) && Native.RegisterHotKey(_src.Handle, n, k.Modifiers | 0x4000, k.Key)) _actions[n] = run;
            else { Conflicts.Add($"{name} ({text})"); Log.Warn($"Atalho não registrado: {name} = {text} (erro {Marshal.GetLastWin32Error()})"); }
            n++;
        }
    }

    public void WatchClipboard(bool on)
    {
        if (on == _clipboard) return;
        _clipboard = on;
        if (on) Native.AddClipboardFormatListener(_src.Handle); else Native.RemoveClipboardFormatListener(_src.Handle);
    }

    private nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        switch (msg)
        {
            case 0x0312: if (_actions.TryGetValue((int)w, out var a)) { a(); handled = true; } break;
            case 0x031D: ClipboardChanged?.Invoke(); break;
            case 0x007E: Nx.Docks?.OnDisplayChanged(); break;                                        // WM_DISPLAYCHANGE
            case 0x001A:                                                                              // WM_SETTINGCHANGE
                Nx.SystemAnimations = SystemTheme.AnimationsEnabled();
                if (Nx.Settings.General.FollowWindowsTheme) Nx.Theme.Apply(ThemeCatalog.Resolve(Nx.Settings, SystemTheme.IsLight()), true);
                if ((int)w == 0x2F) Nx.Docks?.OnDisplayChanged();                                     // área de trabalho mudou
                break;
            case 0x0016: if (w != 0) { Log.Info("Sessão do Windows encerrando."); Nx.SaveNow(); Nx.Integration?.Restore(); } break; // WM_ENDSESSION
            default: if ((uint)msg == _taskbarCreated) { Log.Info("Explorer reiniciado."); Nx.Integration?.OnExplorerRestarted(); } break;
        }
        return 0;
    }

    public void Dispose()
    {
        foreach (var id in _actions.Keys) Native.UnregisterHotKey(_src.Handle, id);
        WatchClipboard(false); _src.Dispose();
    }
}
