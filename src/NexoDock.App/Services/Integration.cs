using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Modo de substituição: barra de tarefas, tecla Windows, inicialização automática e guardião.</summary>
public sealed class Integration
{
    private StartKeyHook? _hook;
    private Process? _guardian;
    private int _guardianRestarts;
    private bool? _autostart;
    private DispatcherTimer? _peek;
    private bool _peeking; // ligado antes de mostrar a barra: o aviso de que ela apareceu chega durante a própria chamada
    public bool TaskbarReplaced { get; private set; }

    public Integration()
    {
        Nx.Tracker.TaskbarShown += () => { if (TaskbarReplaced && !_peeking) TaskbarController.ReHide(); };
        // Resíduo de uma sessão interrompida (queda de energia): desfaz se o modo não estiver mais ativo.
        if (!Nx.Settings.General.ReplaceTaskbar || Nx.SafeMode) TaskbarController.Restore(AppPaths.IntegrationState);
    }

    public void Apply()
    {
        var g = Nx.Settings.General;
        bool replace = g.ReplaceTaskbar && !Nx.SafeMode && Nx.Settings.FirstRunDone;
        // O guardião observa o processo mesmo sem substituição, para reiniciá-lo após uma falha.
        if (_guardian is null && (replace || g.AutoRestart)) StartGuardian();
        if (replace && !TaskbarReplaced)
        {
            if (_guardian is null) { Log.Error("Substituição recusada: o guardião não iniciou."); g.ReplaceTaskbar = false; Toast.Show("Modo de substituição indisponível: o processo de recuperação não iniciou.", "warning"); }
            else { TaskbarController.Hide(AppPaths.IntegrationState); TaskbarReplaced = true; Log.Info("Barra de tarefas substituída."); }
        }
        else if (!replace && TaskbarReplaced) { TaskbarReplaced = false; TaskbarController.Restore(AppPaths.IntegrationState); Log.Info("Barra de tarefas restaurada."); }

        bool key = g.ReplaceStartKey && !Nx.SafeMode && Nx.Settings.FirstRunDone;
        if (key && _hook is null) _hook = new(() => App.Current.Dispatcher.BeginInvoke(() => Launcher.LauncherWindow.Toggle()));
        else if (!key && _hook is not null) { _hook.Dispose(); _hook = null; }

        if (_autostart != g.StartWithWindows && Nx.Settings.FirstRunDone)
        {
            _autostart = g.StartWithWindows;
            try { if (Autostart.IsEnabled() != g.StartWithWindows) Autostart.Set(g.StartWithWindows, Nx.ExePath); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException) { Log.Error("Inicialização automática bloqueada por política", e); Toast.Show("A política deste computador impede a inicialização automática.", "warning"); }
        }
    }

    private void StartGuardian()
    {
        if (!File.Exists(Nx.RecoveryPath)) { Log.Error("NexoDock.Recovery.exe não encontrado."); return; }
        try
        {
            _guardian = Process.Start(new ProcessStartInfo(Nx.RecoveryPath, $"--vigiar {Environment.ProcessId}") { UseShellExecute = false });
            if (_guardian is null) return;
            _guardian.EnableRaisingEvents = true;
            _guardian.Exited += (_, _) => App.Current?.Dispatcher.BeginInvoke(() =>
            {
                _guardian = null;
                if (Nx.ShuttingDown || ++_guardianRestarts > 5) return;
                Log.Warn("Guardião encerrado; iniciando outro."); StartGuardian();
            });
        }
        catch (System.ComponentModel.Win32Exception e) { Log.Error("Guardião não iniciou", e); _guardian = null; }
    }

    /// <summary>O Explorer foi reiniciado e criou uma barra nova.</summary>
    public void OnExplorerRestarted()
    {
        if (TaskbarReplaced) TaskbarController.Hide(AppPaths.IntegrationState);
        Nx.Docks.Sync();
    }

    /// <summary>
    /// Mostra a barra original para acessar a bandeja. O Windows não oferece API pública para hospedar
    /// ícones de notificação de terceiros em outro processo, então a barra real aparece sob demanda.
    /// </summary>
    public void Peek()
    {
        if (!TaskbarReplaced) { Native.SetForegroundWindow(Native.FindWindow("Shell_TrayWnd", null)); return; }
        if (_peek is not null) { EndPeek(); return; }
        _peeking = true; TaskbarController.ShowTemporarily();
        Nx.Docks.SetSuspended(true);
        Native.SetForegroundWindow(Native.FindWindow("Shell_TrayWnd", null));
        long start = Environment.TickCount64, last = start;
        _peek = new(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
        {
            Native.GetCursorPos(out var p);
            var under = Native.Class(Native.GetAncestor(Native.WindowFromPoint(p), 2)); var fg = Native.Class(Native.GetForegroundWindow());
            bool tray = fg is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
            // A barra em foco, sozinha, só segura por alguns segundos; painéis abertos por ela seguram enquanto estiverem em uso.
            if (IsShell(under) || (IsShell(fg) && (!tray || Environment.TickCount64 - start < 5000))) last = Environment.TickCount64;
            if (Environment.TickCount64 - last > 1500) EndPeek();
        }, Dispatcher.CurrentDispatcher);
        static bool IsShell(string c) => c is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow" or "ControlCenterWindow" or "#32768";
    }

    private void EndPeek()
    {
        _peek?.Stop(); _peek = null; _peeking = false;
        if (TaskbarReplaced) TaskbarController.ReHide();
        Nx.Docks.SetSuspended(false);
    }

    public void Restore()
    {
        _peek?.Stop(); _peek = null; _peeking = false; _hook?.Dispose(); _hook = null;
        TaskbarReplaced = false; // antes de mostrar a barra: senão o aviso de que ela apareceu a ocultaria de novo
        TaskbarController.Restore(AppPaths.IntegrationState);
    }

    public void Emergency()
    {
        Nx.Settings.General.ReplaceTaskbar = false; Nx.Settings.General.ReplaceStartKey = false;
        Restore(); TaskbarController.Restore(null, force: true);
        Nx.SaveNow();
        Toast.Show("Interface original do Windows restaurada.", "check");
    }

    /// <summary>Confirmação obrigatória antes de ativar a substituição.</summary>
    public static bool ConfirmReplace() => Dialogs.Confirm("Substituir a barra de tarefas?",
        "A barra de tarefas do Windows ficará oculta enquanto o Nexo Dock estiver aberto, e a tecla Windows abrirá o Nexo Launcher.\n\n" +
        "• Nada é removido do sistema: ao fechar o Nexo Dock, tudo volta ao normal.\n• Se ele falhar, um processo separado restaura a barra.\n" +
        $"• Emergência: {Nx.Settings.Hotkeys.EmergencyRestore} ou o atalho \"Restaurar interface do Windows\".\n• Os ícones da bandeja ficam no item \"Bandeja do sistema\" da dock.", "Substituir", "Agora não");
}
