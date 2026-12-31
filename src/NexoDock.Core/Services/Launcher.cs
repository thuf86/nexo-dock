using System.Globalization;
using System.Text;
using System.Text.Json;

namespace NexoDock.Core.Services;

public sealed record AppEntry(string Id, string Name, string Target, string AppUserModelId = "", string Folder = "")
{
    public string Category { get; init; } = "Outros";
    public string Key { get; } = TextSearch.Fold(Name);
}

public static class TextSearch
{
    /// <summary>Minúsculas e sem acentos: "Edicao" encontra "Edição".</summary>
    public static string Fold(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    /// <summary>0 = sem correspondência. Quanto maior, melhor.</summary>
    public static int Score(string foldedName, string foldedQuery)
    {
        if (foldedQuery.Length == 0) return 1;
        if (foldedName == foldedQuery) return 1000;
        if (foldedName.StartsWith(foldedQuery, StringComparison.Ordinal)) return 900 - Math.Min(100, foldedName.Length);
        int at = foldedName.IndexOf(foldedQuery, StringComparison.Ordinal);
        if (at > 0) return (IsBoundary(foldedName, at) ? 750 : 500) - Math.Min(100, at);
        var words = foldedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 1 && words.All(w => foldedName.Contains(w, StringComparison.Ordinal))) return 450;
        // Iniciais: "vsc" encontra "visual studio code".
        int q = 0;
        for (int i = 0; i < foldedName.Length && q < foldedQuery.Length; i++)
            if ((i == 0 || IsBoundary(foldedName, i)) && foldedName[i] == foldedQuery[q]) q++;
        if (q == foldedQuery.Length && q > 1) return 400;
        if (foldedQuery.Length < 3) return 0;
        int run = 0, gaps = 0, last = -1;
        for (int i = 0; i < foldedName.Length && run < foldedQuery.Length; i++)
            if (foldedName[i] == foldedQuery[run]) { if (last >= 0) gaps += i - last - 1; last = i; run++; }
        return run == foldedQuery.Length && gaps <= foldedQuery.Length ? 200 - gaps * 5 : 0;
    }

    private static bool IsBoundary(string s, int i) => i == 0 || !char.IsLetterOrDigit(s[i - 1]);

    public static List<T> Rank<T>(IEnumerable<T> src, string query, Func<T, string> foldedKey, Func<T, double> boost, int max)
    {
        var q = Fold(query.Trim());
        return src.Select(x => (x, s: Score(foldedKey(x), q))).Where(t => t.s > 0)
            .OrderByDescending(t => t.s + Math.Min(80, boost(t.x))).ThenBy(t => foldedKey(t.x), StringComparer.Ordinal)
            .Take(max).Select(t => t.x).ToList();
    }
}

/// <summary>Classificação automática por palavras inteiras presentes no nome, na pasta do menu e no caminho.</summary>
public static class AppCategorizer
{
    public static readonly string[] All = ["Desenvolvimento", "Escritório", "Internet", "Comunicação", "Mídia", "Gráficos", "Jogos", "Segurança", "Redes e acesso remoto", "Sistema", "Outros"];

    private static readonly (string Category, string[] Words)[] Rules =
    [
        ("Redes e acesso remoto", ["putty", "winscp", "filezilla", "anydesk", "teamviewer", "rustdesk", "mremoteng", "remote desktop", "conexao de area de trabalho remota", "area de trabalho remota", "wireshark", "winbox", "openvpn", "forticlient", "wireguard", "vnc", "mobaxterm", "nmap", "zenmap", "tailscale"]),
        ("Segurança", ["defender", "seguranca do windows", "windows security", "antivirus", "kaspersky", "avast", "malwarebytes", "bitwarden", "keepass", "keepassxc", "1password", "bitdefender", "eset", "veracrypt"]),
        ("Desenvolvimento", ["visual studio", "vs code", "code", "git", "github", "gitlab", "docker", "python", "node", "node.js", "intellij", "pycharm", "rider", "webstorm", "android studio", "postman", "insomnia", "dbeaver", "pgadmin", "sql", "ssms", "mysql", "mongodb", "notepad++", "sublime", "powershell", "wsl", "ubuntu", "debian", "terminal", "arduino", "eclipse", "netbeans", "unity", "cmake", "java", "jdk", "claude", "cursor"]),
        ("Escritório", ["word", "excel", "powerpoint", "onenote", "access", "publisher", "libreoffice", "writer", "calc", "impress", "acrobat", "pdf", "office", "notion", "obsidian", "project", "visio", "calendario", "calendar", "calculadora", "calculator", "bloco de notas", "notepad", "sticky notes", "notas autoadesivas", "wordpad", "todo", "to do", "trello"]),
        ("Comunicação", ["teams", "outlook", "whatsapp", "telegram", "slack", "discord", "zoom", "skype", "thunderbird", "mail", "email", "signal", "webex"]),
        ("Internet", ["edge", "chrome", "firefox", "opera", "brave", "vivaldi", "internet explorer", "browser", "navegador", "qbittorrent", "onedrive", "dropbox", "google drive"]),
        ("Mídia", ["vlc", "spotify", "media player", "groove", "filmes", "itunes", "audacity", "obs", "obs studio", "music", "musica", "player", "netflix", "prime video", "youtube", "handbrake", "gravador de voz", "davinci", "premiere", "sound recorder", "clipchamp"]),
        ("Gráficos", ["photoshop", "illustrator", "gimp", "inkscape", "blender", "figma", "canva", "paint", "corel", "coreldraw", "fotos", "photos", "autocad", "sketchup", "lightroom", "krita", "paint 3d", "snip", "captura"]),
        ("Jogos", ["steam", "epic games", "xbox", "game", "games", "jogo", "jogos", "minecraft", "battle.net", "gog", "origin", "ubisoft", "roblox", "solitaire", "riot", "valorant", "league of legends", "ea app"]),
        ("Sistema", ["configuracoes", "settings", "painel de controle", "control panel", "gerenciador", "task manager", "explorador", "explorer", "regedit", "registro", "servicos", "services", "administrative tools", "ferramentas administrativas", "accessories", "windows tools", "ferramentas do windows", "prompt", "cmd", "disk", "disco", "system", "sistema", "event viewer", "monitor de recursos", "desinstalar", "uninstall", "wine", "winecfg"]),
    ];

    public static string Categorize(string name, string folder = "", string target = "")
    {
        // O nome tem precedência sobre a pasta, e a pasta sobre o executável.
        foreach (var text in new[] { name, folder, FileStem(target) })
        {
            var f = " " + Clean(TextSearch.Fold(text)) + " ";
            if (f.Length <= 2) continue;
            foreach (var (cat, words) in Rules)
                foreach (var w in words)
                    if (f.Contains(" " + w + " ", StringComparison.Ordinal)) return cat;
        }
        return target.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase) ? "Jogos" : "Outros";
    }

    private static string FileStem(string t) => Path.GetFileNameWithoutExtension(t.Replace('\\', '/'));
    private static string Clean(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) || c is '+' or '.' ? c : ' ');
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

public sealed class UsageRecord { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public int Count { get; set; } public DateTime Last { get; set; } }
public sealed class UsageData { public List<UsageRecord> Items { get; set; } = []; }

/// <summary>Contagem de uso local, para "Recentes" e ordenação da pesquisa. Pode ser desligada e apagada.</summary>
public sealed class UsageStore(string file)
{
    private readonly UsageData _d = Read(file);
    public event Action? Changed;

    private static UsageData Read(string f)
    {
        try { if (File.Exists(f)) return JsonSerializer.Deserialize(File.ReadAllText(f), NexoJson.Default.UsageData) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { Log.Warn("Histórico de uso ilegível, recomeçando."); }
        return new();
    }

    public void Record(string id, string name)
    {
        if (id.Length == 0) return;
        var r = _d.Items.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        if (r is null) _d.Items.Add(r = new() { Id = id });
        r.Name = name; r.Count++; r.Last = DateTime.Now;
        if (_d.Items.Count > 200) _d.Items.Remove(_d.Items.MinBy(x => x.Last)!);
        Save();
    }

    public IReadOnlyList<UsageRecord> Recent(int n) => _d.Items.OrderByDescending(x => x.Last).Take(n).ToList();
    public double Boost(string id) => _d.Items.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)) is { } r ? Math.Log2(1 + r.Count) * 12 : 0;
    public void Clear() { _d.Items.Clear(); Save(); }

    private void Save()
    {
        try { File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(_d, NexoJson.Default.UsageData)); File.Move(file + ".tmp", file, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error("Não foi possível salvar o histórico de uso", e); }
        Changed?.Invoke();
    }
}
