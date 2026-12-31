using System.Data.OleDb;
using System.IO;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Índice de aplicativos instalados e pesquisa de arquivos e configurações.</summary>
public sealed class AppIndex
{
    public IReadOnlyList<AppEntry> All { get; private set; } = [];
    public bool Ready { get; private set; }
    public event Action? Changed;
    private readonly List<FileSystemWatcher> _watch = [];
    private bool _busy, _again;

    public AppIndex()
    {
        // Instalações e remoções alteram o menu Iniciar: o índice se atualiza sozinho, sem varredura periódica.
        foreach (var d in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }.Select(Environment.GetFolderPath).Where(Directory.Exists))
            try
            {
                var w = new FileSystemWatcher(d) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName };
                void Go(object s, FileSystemEventArgs e) => App.Current?.Dispatcher.BeginInvoke(RefreshAsync);
                w.Created += Go; w.Deleted += Go; w.Renamed += (s, e) => Go(s, e); w.EnableRaisingEvents = true; _watch.Add(w);
            }
            catch (Exception e) when (e is IOException or ArgumentException) { Log.Warn("Sem monitoramento do menu Iniciar: " + e.Message); }
    }

    public async void RefreshAsync()
    {
        if (_busy) { _again = true; return; }
        _busy = true;
        do
        {
            _again = false;
            if (Ready) await Task.Delay(1500);
            try { All = await RunSta(AppCatalog.Load); Ready = true; Log.Info($"{All.Count} aplicativos indexados."); Changed?.Invoke(); }
            catch (Exception e) { Log.Error("Falha ao indexar aplicativos", e); }
        } while (_again);
        _busy = false;
    }

    public static Task<T> RunSta<T>(Func<T> f)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t = new Thread(() => { try { tcs.SetResult(f()); } catch (Exception e) { tcs.SetException(e); } }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
        return tcs.Task;
    }

    public AppEntry? Find(string id) => All.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));

    public static DockItem ToItem(AppEntry a) => a.AppUserModelId.Length > 0
        ? new() { Kind = DockItemKind.StoreApp, Name = a.Name, AppUserModelId = a.AppUserModelId, Target = a.Target }
        : ItemActions.FromPath(a.Target, a.Name);

    // ---- Configurações do Windows ----
    public static readonly (string Name, string Uri, string Words)[] SystemSettings =
    [
        ("Sistema e tela", "ms-settings:display", "resolucao monitor brilho escala dpi"), ("Som", "ms-settings:sound", "audio volume microfone"), ("Notificações", "ms-settings:notifications", "avisos"),
        ("Energia e bateria", "ms-settings:powersleep", "suspensao"), ("Armazenamento", "ms-settings:storagesense", "disco espaco"), ("Bluetooth e dispositivos", "ms-settings:bluetooth", "mouse teclado"),
        ("Impressoras e scanners", "ms-settings:printers", "imprimir"), ("Rede e Internet", "ms-settings:network-status", "ip conexao"), ("Wi-Fi", "ms-settings:network-wifi", "rede sem fio"), ("VPN", "ms-settings:network-vpn", "rede"), ("Proxy", "ms-settings:network-proxy", "rede"),
        ("Personalização", "ms-settings:personalization", "papel de parede tema"), ("Cores", "ms-settings:colors", "modo escuro claro"), ("Aplicativos instalados", "ms-settings:appsfeatures", "desinstalar programas"), ("Aplicativos padrão", "ms-settings:defaultapps", "navegador"),
        ("Aplicativos de inicialização", "ms-settings:startupapps", "iniciar"), ("Contas", "ms-settings:yourinfo", "usuario"), ("Opções de entrada", "ms-settings:signinoptions", "senha pin"), ("Data e hora", "ms-settings:dateandtime", "relogio fuso"), ("Idioma e região", "ms-settings:regionlanguage", "teclado portugues"),
        ("Acessibilidade", "ms-settings:easeofaccess", "lupa contraste animacoes"), ("Privacidade e segurança", "ms-settings:privacy", "permissoes"), ("Windows Update", "ms-settings:windowsupdate", "atualizacao"), ("Segurança do Windows", "ms-settings:windowsdefender", "antivirus defender firewall"),
        ("Recuperação", "ms-settings:recovery", "restaurar redefinir"), ("Sobre este computador", "ms-settings:about", "nome versao processador memoria"), ("Painel de Controle", "control.exe", "classico"), ("Gerenciador de Dispositivos", "devmgmt.msc", "driver hardware"),
        ("Gerenciador de Tarefas", "taskmgr.exe", "processos desempenho"), ("Serviços", "services.msc", "servico"), ("Gerenciamento de Disco", "diskmgmt.msc", "particao"), ("Visualizador de Eventos", "eventvwr.msc", "log erros"), ("Conexões de Rede", "ncpa.cpl", "adaptador placa"),
    ];

    // ---- Arquivos ----
    public static async Task<List<string>> SearchFilesAsync(string q, CancellationToken ct)
    {
        try { return await Task.Run(() => FromIndex(q), ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) { Log.Once("wsearch", "Índice do Windows Search indisponível; usando pesquisa direta nas pastas do usuário. " + e.Message); }
        return await Task.Run(() => FromFolders(q, ct), ct);
    }

    private static List<string> FromIndex(string q)
    {
        // A sintaxe do Windows Search não aceita parâmetros: remove curingas e duplica aspas.
        var safe = new string(q.Where(c => !char.IsControl(c) && c is not ('%' or '_' or '[' or ']' or '"')).ToArray()).Replace("'", "''").Trim();
        if (safe.Length < 2) return [];
        using var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"); c.Open();
        using var cmd = new OleDbCommand($"SELECT TOP 24 System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:' AND System.FileName LIKE '%{safe}%' ORDER BY System.DateModified DESC", c) { CommandTimeout = 3 };
        using var r = cmd.ExecuteReader(); var l = new List<string>();
        while (r.Read()) if (!r.IsDBNull(0)) l.Add(r.GetString(0));
        return l;
    }

    private static List<string> FromFolders(string q, CancellationToken ct)
    {
        var key = TextSearch.Fold(q.Trim()); var l = new List<string>(); int seen = 0; var end = Environment.TickCount64 + 2500;
        var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6 };
        foreach (var root in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos }
            .Select(Environment.GetFolderPath).Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")).Distinct().Where(Directory.Exists))
            foreach (var f in Directory.EnumerateFileSystemEntries(root, "*", opt))
            {
                if ((++seen & 63) == 0) { ct.ThrowIfCancellationRequested(); if (Environment.TickCount64 > end) return l; }
                if (TextSearch.Fold(Path.GetFileName(f)).Contains(key, StringComparison.Ordinal)) { l.Add(f); if (l.Count >= 24) return l; }
            }
        return l;
    }
}
