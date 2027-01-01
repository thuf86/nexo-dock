using System.Collections.ObjectModel;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true,
    PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(ThemeDefinition))]
[JsonSerializable(typeof(DockProfile))]
[JsonSerializable(typeof(UsageData))]
[JsonSerializable(typeof(IntegrationState))]
[JsonSerializable(typeof(CrashState))]
[JsonSerializable(typeof(UpdateManifest))]
public partial class NexoJson : JsonSerializerContext;

public enum LoadOutcome { Loaded, Created, RecoveredFromBackup, ResetAfterCorruption }

/// <summary>Leitura e gravação das configurações, com escrita atômica, cópia anterior e backups diários.</summary>
public sealed class SettingsStore(string file, string backupDir)
{
    private readonly Lock _gate = new();
    private string Previous => file + ".anterior";

    public (AppSettings Settings, LoadOutcome Outcome) Load()
    {
        if (!File.Exists(file) && !File.Exists(Previous)) return (DefaultSettings.Create(), LoadOutcome.Created);
        if (TryRead(file, out var s)) return (s!, LoadOutcome.Loaded);
        if (File.Exists(file))
        {
            // Preserva o arquivo ilegível para diagnóstico em vez de sobrescrevê-lo.
            try { File.Copy(file, file + ".corrompido", true); } catch (IOException) { }
        }
        if (TryRead(Previous, out s)) return (s!, LoadOutcome.RecoveredFromBackup);
        foreach (var b in ListBackups())
            try { return (ReadBackup(b), LoadOutcome.RecoveredFromBackup); }
            catch (Exception e) when (e is InvalidDataException or JsonException or IOException) { }
        return (DefaultSettings.Create(), LoadOutcome.ResetAfterCorruption);
    }

    private static bool TryRead(string f, out AppSettings? s)
    {
        s = null;
        try
        {
            if (!File.Exists(f)) return false;
            s = Deserialize(File.ReadAllText(f));
            return true;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Error($"Configuração ilegível em {f}", e);
            return false;
        }
    }

    public static AppSettings Deserialize(string json)
    {
        var s = JsonSerializer.Deserialize(json, NexoJson.Default.AppSettings) ?? throw new InvalidDataException("Arquivo vazio.");
        if (s.Schema > AppSettings.CurrentSchema)
            throw new InvalidDataException("A configuração foi criada por uma versão mais nova do Nexo Dock.");
        return SettingsNormalizer.Normalize(s);
    }

    public static string Serialize(AppSettings s) => JsonSerializer.Serialize(s, NexoJson.Default.AppSettings);

    public void Save(AppSettings s) => SaveText(Serialize(s));

    public void SaveText(string json)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var tmp = file + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            using (var w = new StreamWriter(fs)) { w.Write(json); w.Flush(); fs.Flush(true); }
            if (File.Exists(file)) File.Move(file, Previous, true);
            File.Move(tmp, file, true);
        }
    }

    // ---- Backups ----
    public IReadOnlyList<string> ListBackups() => !Directory.Exists(backupDir) ? []
        : Directory.GetFiles(backupDir, "*.nexobackup").OrderByDescending(File.GetLastWriteTimeUtc).ToList();

    public string CreateBackup(AppSettings s, string? customIconDir = null, string? destination = null, string prefix = "manual")
    {
        Directory.CreateDirectory(backupDir);
        var path = destination ?? Path.Combine(backupDir, $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}.nexobackup");
        var tmp = path + ".tmp";
        using (var zip = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(zip.CreateEntry("configuracoes.json").Open())) w.Write(Serialize(s));
            if (customIconDir is not null && Directory.Exists(customIconDir))
                foreach (var f in Directory.GetFiles(customIconDir)) zip.CreateEntryFromFile(f, "icones/" + Path.GetFileName(f));
        }
        File.Move(tmp, path, true);
        return path;
    }

    public static AppSettings ReadBackup(string path, string? customIconDir = null)
    {
        using var zip = ZipFile.OpenRead(path);
        var e = zip.GetEntry("configuracoes.json") ?? throw new InvalidDataException("O arquivo não é um backup do Nexo Dock.");
        if (e.Length > 20_000_000) throw new InvalidDataException("Backup inválido.");
        using var r = new StreamReader(e.Open());
        var s = Deserialize(r.ReadToEnd());
        if (customIconDir is not null)
        {
            Directory.CreateDirectory(customIconDir);
            foreach (var i in zip.Entries.Where(x => x.FullName.StartsWith("icones/", StringComparison.Ordinal) && x.Name.Length > 0 && x.Length < 10_000_000))
                // Apenas o nome do arquivo é usado: impede que um backup adulterado grave fora da pasta.
                if (i.FullName == "icones/" + i.Name && Path.GetFileName(i.Name) == i.Name && i.Name.IndexOfAny(['\\', ':']) < 0)
                    i.ExtractToFile(Path.Combine(customIconDir, i.Name), true);
        }
        return s;
    }

    public void DailyBackup(AppSettings s, string? customIconDir)
    {
        var autos = ListBackups().Where(b => Path.GetFileName(b).StartsWith("auto-", StringComparison.Ordinal)).ToList();
        if (autos.Count > 0 && File.GetLastWriteTime(autos[0]).Date == DateTime.Today) return;
        CreateBackup(s, customIconDir, prefix: "auto");
        foreach (var old in autos.Skip(6)) File.Delete(old);
    }
}

public static class SettingsNormalizer
{
    /// <summary>Garante invariantes que a interface pressupõe, mesmo com arquivo editado à mão.</summary>
    public static AppSettings Normalize(AppSettings s)
    {
        s.General ??= new(); s.Animation ??= new(); s.Launcher ??= new(); s.Hotkeys ??= new();
        s.Profiles ??= []; s.CustomThemes ??= [];
        s.Launcher.Favorites ??= []; s.Launcher.Categories ??= [];
        Remove(s.Profiles, p => p is null);
        if (s.Profiles.Count == 0) s.Profiles.Add(DefaultSettings.CreateProfile("Trabalho", "briefcase"));
        var ids = new HashSet<string>();
        foreach (var p in s.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Id) || !ids.Add(p.Id)) { p.Id = Guid.NewGuid().ToString("N"); ids.Add(p.Id); }
            p.Behavior ??= new(); p.Docks ??= [];
            Remove(p.Docks, d => d is null);
            if (p.Docks.Count == 0) p.Docks.Add(new DockDefinition { Items = DefaultSettings.EssentialItems() });
            p.Main.Enabled = true;
            foreach (var d in p.Docks) { d.Layout ??= new(); d.Items ??= []; NormalizeItems(d.Items, ids, 0); if (s.Schema < 2) LogoToSearch(d.Items); }
            if (s.Schema < 3) { p.Behavior.Mode = VisibilityMode.FullscreenHide; p.Behavior.RevealOnEdge = true; }
            if (ThemeCatalog.Find(p.ThemeId, s.CustomThemes) is null) p.ThemeId = "nexo-dark";
        }
        if (s.Profiles.All(p => p.Id != s.ActiveProfileId)) s.ActiveProfileId = s.Profiles[0].Id;
        Remove(s.CustomThemes, t => t is null || string.IsNullOrWhiteSpace(t.Id));
        // Formato 4: o aplicativo aberto é destacado no próprio ícone, em vez de por um ponto embaixo dele.
        if (s.Schema < 4) foreach (var t in s.CustomThemes.Where(t => t.Indicator is IndicatorStyle.Dots or IndicatorStyle.Pill)) t.Indicator = IndicatorStyle.Highlight;
        s.Schema = AppSettings.CurrentSchema;
        return s;
    }

    /// <summary>Formato 2: a lupa de pesquisa ocupa o lugar do logotipo, que passou a ser opcional.</summary>
    private static void LogoToSearch(ObservableCollection<DockItem> items)
    {
        bool has = items.Any(i => i.Kind == DockItemKind.Search);
        foreach (var i in items.Where(i => i.Kind == DockItemKind.Launcher).ToList())
        {
            if (has) items.Remove(i); else items[items.IndexOf(i)] = new() { Kind = DockItemKind.Search, Name = "Pesquisar programas" };
            has = true;
        }
    }

    private static void NormalizeItems(ObservableCollection<DockItem> items, HashSet<string> ids, int depth)
    {
        // Grupos têm um único nível: grupos dentro de grupos seriam inacessíveis pela interface.
        Remove(items, i => i is null || (depth > 0 && i.Kind is DockItemKind.Group or DockItemKind.Launcher or DockItemKind.Search));
        foreach (var i in items)
        {
            if (string.IsNullOrWhiteSpace(i.Id) || !ids.Add(i.Id)) { i.Id = Guid.NewGuid().ToString("N"); ids.Add(i.Id); }
            i.Children ??= [];
            if (i.Kind == DockItemKind.Widget) i.Options ??= new();
            NormalizeItems(i.Children, ids, depth + 1);
        }
    }

    private static void Remove<T>(ObservableCollection<T> c, Func<T, bool> f)
    {
        for (int i = c.Count - 1; i >= 0; i--) if (f(c[i])) c.RemoveAt(i);
    }

    /// <summary>Cópia profunda com novos identificadores.</summary>
    public static DockProfile Clone(DockProfile p, string name)
    {
        var json = JsonSerializer.Serialize(p, NexoJson.Default.DockProfile);
        var c = JsonSerializer.Deserialize(json, NexoJson.Default.DockProfile)!;
        c.Id = Guid.NewGuid().ToString("N"); c.Name = name;
        foreach (var d in c.Docks) { d.Id = Guid.NewGuid().ToString("N"); Renew(d.Items); }
        return c;
        static void Renew(IEnumerable<DockItem> items) { foreach (var i in items) { i.Id = Guid.NewGuid().ToString("N"); Renew(i.Children); } }
    }
}
