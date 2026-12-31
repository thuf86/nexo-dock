using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using NexoDock.App.Dock;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>
/// Autoteste no computador real: exercita as APIs, mede desempenho e grava um relatório em Markdown.
/// "--diagnostico" não altera o Windows; "--diagnostico --testar-barra" oculta e restaura a barra de verdade.
/// </summary>
public static class Diagnostics
{
    public static async void Run(string[] a)
    {
        int code = 0; try { Nx.Settings.General.ReplaceTaskbar = false; Nx.Settings.General.ReplaceStartKey = false; Nx.Settings.FirstRunDone = true; Nx.Settings.General.AutoRestart = false; Nx.Start(false); await Task.Delay(1500); var f = await RunInAppAsync(a.Contains("--testar-barra")); Log.Info("Diagnóstico: " + f); if (File.ReadAllText(f).Contains("| FALHA |")) code = 2; } catch (Exception e) { Log.Error("Diagnóstico falhou", e); code = 1; }
        Nx.Integration?.Restore(); Environment.Exit(code);
    }

    public static async Task<string> RunInAppAsync(bool taskbar = false)
    {
        var r = new List<(string, bool?, string)>(); void Ok(string n, bool? ok, string d) => r.Add((n, ok, d)); async Task Try(string n, Func<Task<(bool?, string)>> f) { try { var (ok, d) = await f(); Ok(n, ok, d); } catch (Exception e) { Ok(n, false, $"{e.GetType().Name}: {e.Message}"); } } Task<(bool?, string)> R(bool? ok, string d) => Task.FromResult((ok, d)); var p = Process.GetCurrentProcess();
        double start = (DateTime.Now - p.StartTime).TotalMilliseconds;
        await Try("Monitores e DPI", () => { var m = Monitors.All(); return R(m.Count > 0, string.Join("; ", m.Select(x => x.Display))); }); await Try("Barra de tarefas localizada", () => { var t = TaskbarController.FindTaskbars(); return R(t.Count > 0, $"{t.Count} barra(s), estado {TaskbarController.GetState()}"); }); await Try("Enumeração de janelas", () => { Nx.Tracker.Refresh(); return R(true, $"{Nx.Tracker.Windows.Count} janela(s) de aplicativo"); });
        await Try("Aplicativos instalados", async () => { var s = Stopwatch.StartNew(); var l = await AppIndex.RunSta(AppCatalog.Load); return (l.Count > 0, $"{l.Count} encontrados em {s.ElapsedMilliseconds} ms"); }); await Try("Extração de ícone", async () => { var s = Stopwatch.StartNew(); var i = await AppIndex.RunSta(() => IconExtractor.FromPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), 128)); return (i is not null, i is null ? "sem imagem" : $"{i.Width}×{i.Height} em {s.ElapsedMilliseconds} ms"); }); await Try("Lixeira", () => { var (n, b) = RecycleBin.Query(); return R(true, $"{n} itens, {b / 1048576.0:0.0} MB"); }); await Try("Áudio", () => { var v = AudioVolume.Get(); return R(v is null ? null : true, v is null ? "sem dispositivo" : $"volume {v.Value.Level:P0}"); }); await Try("Memória do sistema", () => { var m = SystemStats.Memory(); return R(m.TotalGb > 0, $"{m.UsedGb:0.0}/{m.TotalGb:0.0} GB"); });
        await Try("Desfoque (DWM)", () => { using var b = new Backdrop(); return R(BlurBehind.Apply(Nx.Messages.Handle, 0, 0) ? true : null, "função SetWindowCompositionAttribute"); }); await Try("Mídia do Windows (SMTC)", async () => { try { await global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); return (true, "disponível"); } catch (Exception e) { return (null, "indisponível, usa teclas multimídia (" + e.GetType().Name + ")"); } }); await Try("Windows Search", async () => { var s = Stopwatch.StartNew(); var l = await AppIndex.SearchFilesAsync("nexo", default); return (true, $"{l.Count} resultados em {s.ElapsedMilliseconds} ms"); }); await Try("Atalhos globais", () => R(Nx.Messages.Conflicts.Count == 0 ? true : null, Nx.Messages.Conflicts.Count == 0 ? "todos registrados" : "em uso: " + string.Join("; ", Nx.Messages.Conflicts))); await Try("Animações do sistema", () => R(true, Nx.SystemAnimations ? "ligadas" : "desligadas (movimento reduzido)")); await Try("Processo de recuperação", () => R(File.Exists(Nx.RecoveryPath), Nx.RecoveryPath));
        if (taskbar) await Try("Ocultar e restaurar a barra", async () => { int before = TaskbarController.GetState(); bool vis = TaskbarController.AnyVisible(); TaskbarController.Hide(AppPaths.IntegrationState); await Task.Delay(700); bool hid = !TaskbarController.AnyVisible(); TaskbarController.Restore(AppPaths.IntegrationState); await Task.Delay(700); bool back = TaskbarController.AnyVisible() == vis && TaskbarController.GetState() == before; return (hid && back, $"ocultou: {hid}; restaurou: {back}; estado {before}→{TaskbarController.GetState()}"); });

        // Desempenho: fluidez com o ponteiro simulado e consumo em repouso.
        var perf = new List<(string, string)> { ("Tempo até o diagnóstico (ms)", $"{start:0}") }; if (Nx.Docks.Docks.FirstOrDefault() is { } d && d.IsDockVisible)
        {
            DockSurface.Stats.Enabled = true; DockSurface.Stats.Take(); await d.Surface.SimulateSweepAsync(4000); DockSurface.Stats.Enabled = false; var (n, fps, p95, wa, wp) = DockSurface.Stats.Take(); perf.Add(("Animação: quadros medidos", n.ToString())); perf.Add(("Animação: média (FPS)", $"{fps:0.0}")); perf.Add(("Animação: intervalo no percentil 95 (ms)", $"{p95:0.0}")); perf.Add(("Animação: trabalho por quadro, média / p95 (ms)", $"{wa:0.00} / {wp:0.00}"));
        }
        await Task.Delay(1500); GC.Collect(); p.Refresh(); var c0 = p.TotalProcessorTime; var sw = Stopwatch.StartNew(); await Task.Delay(8000); p.Refresh(); double cpu = (p.TotalProcessorTime - c0).TotalMilliseconds / sw.ElapsedMilliseconds * 100; perf.Add(("CPU em repouso (% de um núcleo)", $"{cpu:0.00}")); perf.Add(("Memória privada (MB)", $"{p.PrivateMemorySize64 / 1048576.0:0}")); perf.Add(("Conjunto de trabalho (MB)", $"{p.WorkingSet64 / 1048576.0:0}")); perf.Add(("Nível de renderização WPF", $"{System.Windows.Media.RenderCapability.Tier >> 16} (2 = GPU completa)"));
        var o = new StringBuilder($"# Diagnóstico do Nexo Dock {Nx.Version}\n\n{DateTime.Now:dd/MM/yyyy HH:mm} | {Environment.OSVersion.VersionString} | {Environment.ProcessorCount} processadores\n\n| Verificação | Resultado | Detalhe |\n|---|---|---|\n"); foreach (var (n, ok, dd) in r) o.AppendLine($"| {n} | {(ok is null ? "LIMITADO" : ok.Value ? "OK" : "FALHA")} | {dd.Replace('|', '/')} |"); o.AppendLine("\n| Desempenho | Valor |\n|---|---|"); foreach (var (n, v) in perf) o.AppendLine($"| {n} | {v} |"); Directory.CreateDirectory(AppPaths.LogDir); var f = Path.Combine(AppPaths.LogDir, "diagnostico.md"); await File.WriteAllTextAsync(f, o.ToString()); return f;
    }
}
