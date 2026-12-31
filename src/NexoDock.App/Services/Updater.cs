using System.Diagnostics;
using System.IO;
using System.Net.Http;
using NexoDock.Core.Services;

namespace NexoDock.App.Services;

/// <summary>
/// Atualizações sob demanda pelo GitHub Releases. Só há conexão quando o usuário pede. O instalador só é executado
/// depois de conferidas a assinatura do manifesto e o SHA-256 do arquivo.
/// </summary>
public static class Updater
{
    private const string TempPrefix = "NexoDockAtualizacao"; // também reconhecido pelo instalador
    private const long InstallRoom = 600L << 20; // programa novo e cópia da versão anterior
    private static readonly TimeSpan Stall = TimeSpan.FromSeconds(45);

    private static string PublicKey() { using var r = new StreamReader(typeof(Updater).Assembly.GetManifestResourceStream("chave-publica.pem")!); return r.ReadToEnd(); }
    public static bool HasPublicKey() => PublicKey().Contains("PUBLIC KEY");

    private static HttpClient Client(TimeSpan timeout) { var h = new HttpClient { Timeout = timeout }; h.DefaultRequestHeaders.UserAgent.ParseAdd("NexoDock"); return h; }

    /// <summary>Devolve o manifesto autêntico de uma versão mais nova, ou nulo se a instalada é a mais recente.</summary>
    public static async Task<UpdateManifest?> CheckAsync()
    {
        using var h = Client(TimeSpan.FromSeconds(20)); h.MaxResponseContentBufferSize = 256 * 1024;
        var m = UpdateVerifier.Parse(await h.GetStringAsync(UpdateVerifier.OfficialManifest));
        if (!UpdateVerifier.VerifyAll(m, PublicKey())) throw new InvalidDataException("A atualização foi recusada: a assinatura não é válida.");
        if (!UpdateVerifier.IsAllowedUrl(m.Url)) throw new InvalidDataException("A atualização foi recusada: o endereço não é seguro.");
        Log.Info($"Atualizações: instalada {Nx.Version}, publicada {m.Version}.");
        return UpdateVerifier.IsNewer(m.Version, Nx.Version) ? m : null;
    }

    public static async Task<string> DownloadAsync(UpdateManifest m, IProgress<double> progress, CancellationToken ct)
    {
        RequireSpace(AppPaths.DataDir, InstallRoom);
        var dir = Directory.CreateTempSubdirectory(TempPrefix).FullName;
        try
        {
            var file = Path.Combine(dir, "Nexo-Dock-Setup.exe");
            using var h = Client(TimeSpan.FromSeconds(60));
            using var r = await h.GetAsync(m.Url, HttpCompletionOption.ResponseHeadersRead, ct);
            r.EnsureSuccessStatusCode();
            long total = r.Content.Headers.ContentLength ?? 0, done = 0;
            RequireSpace(dir, total);
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await using (var s = await r.Content.ReadAsStreamAsync(ct))
            await using (var o = File.Create(file))
            {
                var b = new byte[81920]; int n;
                while (true)
                {
                    idle.CancelAfter(Stall); // conexão parada não prende a janela
                    if ((n = await s.ReadAsync(b, idle.Token)) == 0) break;
                    await o.WriteAsync(b.AsMemory(0, n), ct);
                    if ((done += n) > 1_000_000_000) throw new InvalidDataException("A atualização foi recusada: arquivo grande demais.");
                    if (total > 0) progress.Report((double)done / total);
                }
            }
            await using (var s = File.OpenRead(file))
                if (!UpdateVerifier.HashMatches(m.Sha256, await UpdateVerifier.HashAsync(s, ct))) throw new InvalidDataException("O arquivo baixado está corrompido e foi descartado. Tente novamente.");
            Log.Info($"Atualização {m.Version} baixada: assinatura e SHA-256 conferem.");
            return file;
        }
        catch { TryDelete(dir); throw; }
    }

    /// <summary>
    /// Salva e copia as configurações e abre o instalador, que encerra a dock, troca os arquivos e a reabre.
    /// A dock não se fecha sozinha: se o instalador não chegar a começar, ela continua em uso.
    /// </summary>
    public static Process Install(string setup)
    {
        Nx.SaveNow();
        Nx.Store.CreateBackup(Nx.Settings, AppPaths.CustomIconDir, prefix: "antes-da-atualizacao");
        Directory.CreateDirectory(AppPaths.LogDir);
        var i = new ProcessStartInfo(setup) { UseShellExecute = false };
        foreach (var a in new[] { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ATUALIZAR=1", "/LOG=" + Path.Combine(AppPaths.LogDir, "atualizacao.log") }) i.ArgumentList.Add(a);
        if (AppPaths.IsPortable) { i.ArgumentList.Add("/PORTATIL=1"); i.ArgumentList.Add("/DIR=" + AppPaths.InstallDir.TrimEnd('\\')); }
        Log.Info("Instalador da atualização iniciado.");
        return Process.Start(i) ?? throw new IOException("O instalador não iniciou.");
    }

    /// <summary>Apaga downloads de atualizações anteriores, depois que o instalador teve tempo de terminar.</summary>
    public static void CleanTemp() => Task.Run(async () =>
    {
        await Task.Delay(TimeSpan.FromSeconds(30));
        try { foreach (var d in Directory.GetDirectories(Path.GetTempPath(), TempPrefix + "*")) if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddSeconds(-25) && !_active) TryDelete(d); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Warn("Limpeza de atualizações: " + e.Message); }
    });
    private static volatile bool _active;
    public static bool Active { set => _active = value; }

    private static void TryDelete(string dir) { try { Directory.Delete(dir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Warn("Não foi possível apagar " + dir + ": " + e.Message); } }

    private static void RequireSpace(string path, long bytes)
    {
        long free; try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return; } // pasta de rede: sem como medir
        if (free < bytes) throw new InvalidDataException(UpdateErrors.NoSpace);
    }
}
