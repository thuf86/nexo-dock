using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using NexoDock.App.Dock;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Raiz de composição: cria os serviços na ordem certa e propaga mudanças de configuração em tempo real.</summary>
public static class Nx
{
    public static AppSettings Settings { get; private set; } = null!;
    public static SettingsStore Store { get; private set; } = null!;
    public static WindowTracker Tracker { get; private set; } = null!;
    public static UsageStore Usage { get; private set; } = null!;
    public static ThemeService Theme { get; private set; } = null!;
    public static IconService Icons { get; private set; } = null!;
    public static AppIndex Apps { get; private set; } = null!;
    public static DockManager Docks { get; private set; } = null!;
    public static Integration Integration { get; private set; } = null!;
    public static MessageHost Messages { get; private set; } = null!;
    public static bool SafeMode { get; private set; }
    public static bool ShuttingDown { get; private set; }
    public static LoadOutcome Outcome { get; private set; }
    public static Version Version { get; } = typeof(Nx).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new(1, 0, 0);
    public static string ExePath => Environment.ProcessPath!;
    public static string RecoveryPath => System.IO.Path.Combine(AppContext.BaseDirectory, "NexoDock.Recovery.exe");

    private static GraphObserver? _observer;
    private static DispatcherTimer _save = null!;
    private static bool _applyQueued;
    public static event Action? SettingsApplied;
    public static event Action? SettingsReplaced;

    public static AnimationLevel Motion => Settings.Animation.RespectWindows && !SystemAnimations ? AnimationLevel.Off : Settings.Animation.Level;
    public static bool SystemAnimations { get; set; } = true;
    public static double Speed => Settings.Animation.Speed * Motion switch { AnimationLevel.Soft => 0.8, AnimationLevel.Dynamic => 1.15, _ => 1 };

    public static void LoadSettings()
    {
        Store = new(AppPaths.SettingsFile, AppPaths.BackupDir);
        (Settings, Outcome) = Store.Load();
        Log.Info($"Configurações: {Outcome}");
    }

    public static void Start(bool safeMode)
    {
        SafeMode = safeMode;
        SystemAnimations = SystemTheme.AnimationsEnabled();
        _save = new(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, (_, _) => SaveNow(), Dispatcher.CurrentDispatcher);
        _save.Stop();
        Usage = new(AppPaths.UsageFile);
        Icons = new();
        Theme = new();
        Theme.Apply(ThemeCatalog.Resolve(Settings, SystemTheme.IsLight()), animate: false);
        Tracker = new(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher, DispatcherPriority.Normal));
        Apps = new();
        Messages = new();
        Integration = new();
        Docks = new();
        Observe();
        Docks.Rebuild();
        ApplySettings();
        Apps.RefreshAsync();
        Icons.TrimLater();
    }

    private static void Observe()
    {
        _observer?.Dispose();
        _observer = new(Settings);
        _observer.Changed += (_, _) => QueueApply();
    }

    private static void QueueApply()
    {
        _save.Stop(); _save.Start();
        if (_applyQueued) return;
        _applyQueued = true;
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { _applyQueued = false; ApplySettings(); });
    }

    /// <summary>Idempotente: cada serviço compara com o próprio estado e só altera o necessário.</summary>
    public static void ApplySettings()
    {
        if (ShuttingDown) return;
        Theme.Apply(ThemeCatalog.Resolve(Settings, SystemTheme.IsLight()), animate: true);
        Integration.Apply();
        Messages.ApplyHotkeys(Settings.Hotkeys);
        Docks.Sync();
        SettingsApplied?.Invoke();
    }

    public static void SaveNow()
    {
        _save?.Stop();
        try { Store.Save(Settings); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Log.Error("Falha ao salvar configurações", e); }
    }

    public static void Replace(AppSettings s)
    {
        s.FirstRunDone = true;
        Settings = SettingsNormalizer.Normalize(s);
        Observe();
        SaveNow();
        Docks.Rebuild();
        ApplySettings();
        SettingsReplaced?.Invoke();
    }

    public static void SwitchProfile(string id)
    {
        if (Settings.Profiles.All(p => p.Id != id) || Settings.ActiveProfileId == id) return;
        Settings.ActiveProfileId = id;
        Toast.Show($"Perfil: {Settings.ActiveProfile.Name}", Settings.ActiveProfile.Glyph);
        SettingsReplaced?.Invoke(); // a janela de configurações passa a editar o novo perfil
    }

    public static void NextProfile()
    {
        var i = Settings.Profiles.IndexOf(Settings.ActiveProfile);
        SwitchProfile(Settings.Profiles[(i + 1) % Settings.Profiles.Count].Id);
    }

    public static void Shutdown()
    {
        if (ShuttingDown) return;
        ShuttingDown = true;
        Cleanup();
        SignalCleanExit();
        Application.Current.Shutdown(0);
    }

    /// <summary>
    /// Diz ao guardião que a saída é intencional. O código de saída não basta: um processo encerrado à força pode terminar com zero.
    /// </summary>
    public static void SignalCleanExit()
    {
        ShuttingDown = true;
        if (EventWaitHandle.TryOpenExisting(CleanExit.EventName(Environment.ProcessId), out var h)) { h.Set(); h.Dispose(); }
    }

    /// <summary>Devolve o Windows ao estado original. Pode ser chamado também durante uma falha.</summary>
    public static void Cleanup()
    {
        try { Integration?.Restore(); } catch (Exception e) { Log.Error("Falha ao restaurar a integração", e); }
        try { Docks?.Dispose(); Tracker?.Dispose(); Messages?.Dispose(); } catch (Exception e) { Log.Error("Falha ao encerrar serviços", e); }
        if (Settings is not null && Store is not null && _save is { IsEnabled: true }) SaveNow();
    }

    public static bool TryStart(string file, string args = "")
    {
        try { Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true })?.Dispose(); return true; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.FileNotFoundException)
        { Log.Warn($"Não abriu {file}: {e.Message}"); Toast.Show("Não foi possível abrir este recurso.", "warning"); return false; }
    }
}
