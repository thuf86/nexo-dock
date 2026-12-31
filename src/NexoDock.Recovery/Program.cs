using System.Diagnostics;
using System.Runtime.InteropServices;
using NexoDock.Core.Services;
using NexoDock.Platform;

// Processo independente da interface: não carrega WPF e continua vivo se o Nexo Dock falhar.
//   --vigiar <pid>        aguarda o fim do Nexo Dock, restaura o Windows e o reinicia após falhas
//   --restaurar           atalho de emergência: encerra a substituição e devolve a barra de tarefas
//   --desinstalar         usado pelo desinstalador (sem mensagens)
Log.Directory = AppPaths.LogDir; Log.FileName = "recuperacao.log";
[DllImport("user32", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint h, string t, string c, uint f);

try
{
    switch (args.FirstOrDefault())
    {
        case "--vigiar" when args.Length > 1 && int.TryParse(args[1], out var pid): return Watch(pid);
        case "--desinstalar": StopDock(); RestoreAll(); Autostart.Set(false, ""); return 0;
        default:
            StopDock();
            RestoreAll();
            DisableReplacement();
            if (!args.Contains("--silencioso"))
                MessageBoxW(0, "A barra de tarefas e o menu Iniciar originais foram restaurados.\n\nO modo de substituição foi desligado. Você pode abrir o Nexo Dock novamente quando quiser.", "Nexo Dock — Recuperação", 0x40);
            return 0;
    }
}
catch (Exception e) { Log.Error("Falha na recuperação", e); TaskbarController.Restore(null, force: true); return 1; }

static void RestoreAll()
{
    TaskbarController.Restore(AppPaths.IntegrationState, force: true);
    Log.Info("Interface original do Windows restaurada.");
}

static void StopDock()
{
    // Saída normal primeiro: a própria dock restaura tudo e grava as configurações.
    if (EventWaitHandle.TryOpenExisting(@"Local\NexoDock.Sair", out var ev)) { ev.Set(); ev.Dispose(); }
    Each("NexoDock", p => p.WaitForExit(4000));
    // Os vigias saem antes da dock travada; do contrário tratariam o encerramento como falha e a reabririam.
    for (int i = 0; i < 2; i++)
    {
        Each("NexoDock.Recovery", p => p.Kill());
        Each("NexoDock", p => { Log.Warn("Encerramento forçado do Nexo Dock."); p.Kill(); p.WaitForExit(2000); });
    }
}

static void Each(string name, Action<Process> f)
{
    int session = Process.GetCurrentProcess().SessionId;
    foreach (var p in Process.GetProcessesByName(name))
        using (p)
            try { if (p.Id != Environment.ProcessId && p.SessionId == session) f(p); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { Log.Warn($"Processo {name} inacessível: {e.Message}"); }
}

static void DisableReplacement()
{
    var store = new SettingsStore(AppPaths.SettingsFile, AppPaths.BackupDir);
    if (!File.Exists(AppPaths.SettingsFile)) return;
    var (s, o) = store.Load();
    if (o != LoadOutcome.Loaded) return;
    s.General.ReplaceTaskbar = false; s.General.ReplaceStartKey = false;
    store.Save(s);
}

static bool IsHung(int pid)
{
    nint h = 0;
    while ((h = Native.FindWindowEx(0, h, null, "Nexo Dock")) != 0)
        if (Native.GetWindowThreadProcessId(h, out var owner) != 0 && owner == pid && Native.IsHungAppWindow(h)) return true;
    return false;
}

static int Watch(int pid)
{
    using var once = new Mutex(true, $@"Local\NexoDock.Guardiao.{pid}", out var mine);
    if (!mine) return 0;
    bool observed = false;
    using var clean = new EventWaitHandle(false, EventResetMode.ManualReset, CleanExit.EventName(pid));
    try
    {
        using var p = Process.GetProcessById(pid);
        observed = !p.HasExited;
        // Libera memória: este processo passa a vida inteira apenas esperando.
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        EmptyWorkingSet(Process.GetCurrentProcess().Handle);
        // Uma dock congelada deixaria o usuário sem barra e sem o atalho de emergência: após cerca de 20 s ela é encerrada.
        int hung = 0;
        while (!p.WaitForExit(5000))
        {
            hung = IsHung(pid) ? hung + 1 : 0;
            if (hung < 3) continue;
            Log.Warn("O Nexo Dock parou de responder; encerrando."); p.Kill(); p.WaitForExit(3000); break;
        }
    }
    catch (Exception e) when (e is ArgumentException or InvalidOperationException) { } // já terminou

    bool restored = TaskbarController.Restore(AppPaths.IntegrationState);
    if (clean.WaitOne(0) || !observed) return 0; // terminou antes de ser observado: restaura, mas não insiste em reabrir
    Log.Warn($"O Nexo Dock terminou de forma inesperada. Barra restaurada: {restored}.");

    var (s, _) = new SettingsStore(AppPaths.SettingsFile, AppPaths.BackupDir).Load();
    if (!s.General.AutoRestart) return 0;
    var d = new CrashLoopGuard(AppPaths.CrashState).Register(DateTime.Now);
    Log.Info("Decisão após a falha: " + d);
    if (d == CrashDecision.StayDown) return 0;
    Thread.Sleep(1000);
    var psi = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "NexoDock.exe")) { UseShellExecute = false };
    psi.ArgumentList.Add(d == CrashDecision.RestartInSafeMode ? "--modo-seguro" : "--recuperado");
    Process.Start(psi);
    return 0;

    [DllImport("psapi")] static extern bool EmptyWorkingSet(nint h);
}
