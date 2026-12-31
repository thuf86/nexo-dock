using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using NexoDock.App.Controls;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Criação e execução de itens. Toda execução passa pela validação.</summary>
public static class ItemActions
{
    public static DockItem FromPath(string path, string? name = null)
    {
        path = path.Trim().Trim('"');
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && ShellLink.Read(path) is { } l && l.Target.Length > 0)
        {
            var k = TargetValidator.Guess(l.Target, Directory.Exists);
            return new() { Kind = k, Name = name ?? Path.GetFileNameWithoutExtension(path), Target = l.Target, Arguments = l.Arguments, WorkingDirectory = l.WorkingDirectory, IconPath = l.Icon.Length > 0 && IconFileExists(l.Icon) ? l.Icon : "" };
        }
        if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            foreach (var line in File.ReadLines(path)) if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) return new() { Kind = DockItemKind.Url, Name = name ?? Path.GetFileNameWithoutExtension(path), Target = line[4..].Trim() };
        var kind = TargetValidator.Guess(path, Directory.Exists);
        return new() { Kind = kind, Name = name ?? DefaultName(kind, path), Target = path };
    }

    private static bool IconFileExists(string s) => File.Exists(s) || (s.LastIndexOf(',') is > 0 and var c && File.Exists(s[..c]));

    private static string DefaultName(DockItemKind k, string p)
    {
        if (k == DockItemKind.Url && Uri.TryCreate(p, UriKind.Absolute, out var u)) return u.Host.Length > 0 ? u.Host.Replace("www.", "") : u.Scheme;
        if (k == DockItemKind.App && File.Exists(p))
            try { if (FileVersionInfo.GetVersionInfo(p).FileDescription is { Length: > 1 and < 60 } d) return d.Trim(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var n = k == DockItemKind.App ? Path.GetFileNameWithoutExtension(p) : Path.GetFileName(p.TrimEnd('\\'));
        return n.Length > 0 ? n : p;
    }

    public static bool Matches(DockItem i, AppWindow w)
    {
        if (i.AppUserModelId.Length > 0 && string.Equals(i.AppUserModelId, w.AppUserModelId, StringComparison.OrdinalIgnoreCase)) return true;
        if (i.Kind is not (DockItemKind.App or DockItemKind.StoreApp) || i.Target.Length == 0 || w.ProcessPath.Length == 0) return false;
        if (w.AppUserModelId.Contains("_crx_", StringComparison.OrdinalIgnoreCase)) return false; // aplicativo web instalado: item próprio
        return string.Equals(Path.GetFullPath(Environment.ExpandEnvironmentVariables(i.Target)), w.ProcessPath, StringComparison.OrdinalIgnoreCase);
    }

    public static List<AppWindow> WindowsOf(DockItem i) => i.Kind is DockItemKind.App or DockItemKind.StoreApp ? Nx.Tracker.Windows.Where(w => Matches(i, w)).ToList() : [];

    public static bool CanElevate(DockItem i) => (i.Kind is DockItemKind.App or DockItemKind.Command || (i.Kind == DockItemKind.StoreApp && i.Target.Length > 0));
    public static string? LocationOf(DockItem i)
    {
        var t = Environment.ExpandEnvironmentVariables(i.Kind == DockItemKind.Command ? IconService.FirstToken(i.Target) : i.Target);
        return i.Kind is DockItemKind.App or DockItemKind.File or DockItemKind.Folder or DockItemKind.StoreApp or DockItemKind.Command && (File.Exists(t) || Directory.Exists(t)) ? t : null;
    }
    public static void OpenLocation(string path) => Nx.TryStart("explorer.exe", $"/select,\"{path}\"");

    /// <returns>Falso se a execução foi recusada ou cancelada antes de começar.</returns>
    public static bool Launch(DockItem i, bool admin = false, string? openFile = null)
    {
        var v = TargetValidator.Validate(i);
        if (!v.Ok) { Toast.Show($"{i.Name}: {v.Problem}", "warning"); return false; }
        admin |= i.RunAsAdmin;
        if (admin && Nx.Settings.General.ConfirmAdmin && !Dialogs.Confirm("Executar como administrador?", $"\"{i.Name}\" será iniciado com privilégios elevados.\n\n{i.Target} {i.Arguments}", "Executar")) return false;

        string file = Environment.ExpandEnvironmentVariables(i.Target).Trim(), args = Environment.ExpandEnvironmentVariables(i.Arguments);
        if (i.Kind == DockItemKind.StoreApp && !(admin && file.Length > 0) && openFile is null) { file = @"shell:AppsFolder\" + (i.AppUserModelId.Length > 0 ? i.AppUserModelId : i.Target); args = ""; }
        else if (i.Kind == DockItemKind.Command && args.Length == 0 && !File.Exists(file))
        {
            var exe = IconService.FirstToken(file);
            args = file.StartsWith('"') ? file[(exe.Length + 2)..].Trim() : file[exe.Length..].Trim(); file = exe;
        }
        if (openFile is not null) args = (args + $" \"{openFile}\"").Trim();
        var psi = new ProcessStartInfo(file, args) { UseShellExecute = true };
        var wd = Environment.ExpandEnvironmentVariables(i.WorkingDirectory);
        if (wd.Length > 0 && Directory.Exists(wd)) psi.WorkingDirectory = wd;
        else if (i.Kind == DockItemKind.App && !TargetValidator.IsNetwork(file)) psi.WorkingDirectory = Path.GetDirectoryName(file) ?? "";
        if (admin) psi.Verb = "runas";
        var name = i.Name;
        // O ShellExecute pode demorar (rede, UAC): nunca na thread de interface.
        _ = AppIndex.RunSta(() =>
        {
            try { Process.Start(psi)?.Dispose(); }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223) { }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
            { Log.Error($"Falha ao iniciar {name}", e); App.Current?.Dispatcher.BeginInvoke(() => Toast.Show($"Não foi possível abrir \"{name}\". {Explain(e)}", "warning")); }
            return 0;
        });
        if (Nx.Settings.General.TrackRecents) Nx.Usage.Record(i.Kind == DockItemKind.StoreApp ? i.AppUserModelId : i.Target, i.Name);
        return true;
    }

    /// <summary>Reconstrói um item a partir do histórico.</summary>
    public static DockItem? FromUsage(UsageRecord r)
    {
        if (Nx.Apps.Find(r.Id) is { } a) return AppIndex.ToItem(a);
        foreach (var d in Nx.Settings.ActiveProfile.Docks)
            foreach (var i in d.Items.Concat(d.Items.SelectMany(g => g.Children)))
                if (i.IsLaunchable && string.Equals(i.Target, r.Id, StringComparison.OrdinalIgnoreCase)) return i;
        if (TargetValidator.IsRooted(r.Id) ? !File.Exists(r.Id) && !Directory.Exists(r.Id) : !r.Id.Contains(':') && !r.Id.StartsWith('\\')) return null;
        return FromPath(r.Id, r.Name);
    }

    public static void CloseAll(DockItem i) { foreach (var w in WindowsOf(i)) WindowTracker.Close(w.Handle); }

    /// <summary>Mensagem em português: a do .NET vem em inglês e inclui detalhes internos, que ficam só no registro.</summary>
    private static string Explain(Exception e) => (e as System.ComponentModel.Win32Exception)?.NativeErrorCode switch
    {
        2 or 3 => "O arquivo ou recurso não foi encontrado.", 5 => "O Windows negou o acesso.", 53 or 67 => "O local de rede não está acessível.",
        193 => "O arquivo não é um programa válido.", 740 => "Este programa exige execução como administrador.", 1155 => "Nenhum programa está associado a este tipo de arquivo.",
        1260 => "Bloqueado por uma política do Windows.", 225 => "Bloqueado pelo antivírus.", { } n => $"Erro {n} do Windows.", null => "Veja os detalhes no registro."
    };
}
