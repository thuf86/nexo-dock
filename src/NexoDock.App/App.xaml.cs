using System.IO;
using System.Windows;
using System.Windows.Threading;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App;

public partial class App : Application
{
    private Mutex? _single;
    private readonly List<EventWaitHandle> _signals = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log.Directory = AppPaths.LogDir;
        var a = e.Args;
        if (a.Contains("--configurar")) { Configure(a); Environment.Exit(0); }

        // Chamado pelo instalador depois de copiar os arquivos: chegar aqui prova que o programa e seus recursos carregam.
        if (a.FirstOrDefault(x => x.StartsWith("--verificar-instalacao=", StringComparison.Ordinal)) is { } check)
        {
            bool ok = File.Exists(Nx.RecoveryPath) && Updater.HasPublicKey();
            if (ok) File.WriteAllText(check[(check.IndexOf('=') + 1)..], Nx.Version.ToString());
            Environment.Exit(ok ? 0 : 4);
        }

        _single = new Mutex(true, @"Local\NexoDock.Instancia", out bool first);
        if (!first)
        {
            Signal(a.Contains("--sair") ? "Sair" : a.Contains("--configuracoes") ? "Configuracoes" : "Launcher");
            Environment.Exit(0);
        }
        if (a.Contains("--sair")) Environment.Exit(0);

        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, x) => { Log.Error("Falha fatal", x.ExceptionObject as Exception); try { Nx.Integration?.Restore(); } catch { } };
        TaskScheduler.UnobservedTaskException += (_, x) => { Log.Error("Falha em tarefa", x.Exception); x.SetObserved(); };

        Log.Info($"Nexo Dock {Nx.Version} iniciando ({Environment.OSVersion.VersionString}, portátil={AppPaths.IsPortable}) {string.Join(' ', a)}");
        Nx.LoadSettings();
        if (a.Contains("--diagnostico")) { Diagnostics.Run(a); return; }
        Nx.Start(a.Contains("--modo-seguro"));
        Listen("Sair", Nx.Shutdown); Listen("Configuracoes", () => Settings.SettingsWindow.Open()); Listen("Launcher", () => { if (Nx.Settings.FirstRunDone) Launcher.LauncherWindow.Toggle(); });

        if (!Nx.Settings.FirstRunDone) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => Settings.Wizard.Run());
        else
        {
            if (Nx.SafeMode) Controls.Toast.Show("Modo seguro: integrações com o Windows desativadas após falhas repetidas.", "warning");
            else if (a.Contains("--recuperado")) Controls.Toast.Show("O Nexo Dock se recuperou de uma falha.", "info");
            else if (Nx.Outcome == LoadOutcome.RecoveredFromBackup) Controls.Toast.Show("As configurações foram recuperadas de uma cópia de segurança.", "backup");
            else if (Nx.Outcome == LoadOutcome.ResetAfterCorruption) Controls.Toast.Show("As configurações estavam ilegíveis e foram redefinidas. O arquivo original foi preservado.", "warning");
            else if (a.Contains("--atualizado")) Controls.Toast.Show($"Atualização concluída. Você está na versão {Nx.Version}.", "check");
            else if (a.Contains("--atualizacao-falhou")) Controls.Toast.Show("A atualização não foi concluída. A versão anterior foi mantida.", "warning");
            Updater.CleanTemp();
            if (a.Contains("--configuracoes")) Settings.SettingsWindow.Open();
        }
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            Log.Info($"Pronto em {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms.");
            try { Nx.Store.DailyBackup(Nx.Settings, AppPaths.CustomIconDir); } catch (IOException x) { Log.Error("Backup automático falhou", x); }
        });
        // Uma sessão estável zera a contagem de falhas.
        new DispatcherTimer(TimeSpan.FromMinutes(5), DispatcherPriority.Background, (s, _) => { ((DispatcherTimer)s!).Stop(); new CrashLoopGuard(AppPaths.CrashState).Reset(); }, Dispatcher);
#if DEBUG
        if (a.Contains("--testar-falha")) new DispatcherTimer(TimeSpan.FromSeconds(3), DispatcherPriority.Normal, (_, _) => Environment.FailFast("Falha simulada"), Dispatcher);
#endif
    }

    protected override void OnExit(ExitEventArgs e) { if (!Nx.ShuttingDown && Nx.Settings is not null) Nx.Cleanup(); base.OnExit(e); }

    private int _uiErrors; private long _uiWindow;
    private void OnUiException(object s, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Erro na interface", e.Exception);
        // Erros isolados não derrubam a dock; muitos em sequência indicam estado inválido: melhor reiniciar pelo guardião.
        if (Environment.TickCount64 - _uiWindow > 10_000) { _uiWindow = Environment.TickCount64; _uiErrors = 0; }
        if (++_uiErrors <= 8) { e.Handled = true; return; }
        Nx.Cleanup(); Environment.Exit(3);
    }

    /// <summary>Aplica as escolhas feitas no instalador, sem abrir janelas.</summary>
    private static void Configure(string[] a)
    {
        string? V(string k) => a.FirstOrDefault(x => x.StartsWith(k + "=", StringComparison.Ordinal))?[(k.Length + 1)..];
        Nx.LoadSettings(); var s = Nx.Settings;
        if (V("--tema") is { } t)
        {
            s.General.FollowWindowsTheme = t == "auto";
            if (ThemeCatalog.Find(t, s.CustomThemes) is not null) s.ActiveProfile.ThemeId = t;
        }
        if (Enum.TryParse<DockSide>(V("--posicao"), out var side)) s.ActiveProfile.Main.Layout.Side = side;
        if (V("--iniciar") is { } i) { s.General.StartWithWindows = i == "1"; Autostart.Set(i == "1", Nx.ExePath); }
        if (V("--substituir") is { } r) s.General.ReplaceTaskbar = s.General.ReplaceStartKey = r == "1";
        if (V("--assistente") == "0") s.FirstRunDone = true;
        Nx.Store.Save(s);
    }

    private static void Signal(string n) { if (EventWaitHandle.TryOpenExisting(@"Local\NexoDock." + n, out var h)) { h.Set(); h.Dispose(); } }

    private void Listen(string n, Action run)
    {
        var h = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NexoDock." + n);
        _signals.Add(h);
        ThreadPool.RegisterWaitForSingleObject(h, (_, _) => Dispatcher.BeginInvoke(run), null, -1, false);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { Nx.SignalCleanExit(); Nx.SaveNow(); Nx.Integration?.Restore(); base.OnSessionEnding(e); }
}
