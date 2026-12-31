using System.IO;
using System.Net.Http;
using NexoDock.Core.Services;

namespace NexoDock.App.Services;

/// <summary>
/// Atualizações sob demanda. Sem endereço configurado, nenhuma conexão é feita. O instalador só executa
/// depois de conferidas a assinatura do manifesto e o SHA-256 do arquivo.
/// </summary>
public static class Updater
{
    private static string PublicKey() { using var r = new StreamReader(typeof(Updater).Assembly.GetManifestResourceStream("chave-publica.pem")!); return r.ReadToEnd(); }

    private static UpdateManifest Check(string json)
    {
        var m = UpdateVerifier.Parse(json);
        if (!UpdateVerifier.VerifySignature(m, PublicKey())) throw new InvalidDataException("A assinatura do manifesto não é válida. A atualização foi recusada.");
        return m;
    }

    public static async Task<UpdateManifest?> CheckOnlineAsync(string url)
    {
        if (!UpdateVerifier.IsAllowedUrl(url)) throw new InvalidDataException("Use um endereço HTTPS.");
        using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 256 * 1024 }; h.DefaultRequestHeaders.UserAgent.ParseAdd("NexoDock");
        var m = Check(await h.GetStringAsync(url)); return UpdateVerifier.IsNewer(m.Version, Nx.Version) ? m : null;
    }

    public static async Task<string> DownloadAsync(UpdateManifest m, IProgress<double> p)
    {
        if (!UpdateVerifier.IsAllowedUrl(m.Url)) throw new InvalidDataException("O endereço do instalador não usa HTTPS.");
        var dir = Directory.CreateTempSubdirectory("NexoDockAtualizacao").FullName; var f = Path.Combine(dir, "Nexo-Dock-Setup.exe"); using var h = new HttpClient { Timeout = TimeSpan.FromMinutes(20) }; using var r = await h.GetAsync(m.Url, HttpCompletionOption.ResponseHeadersRead); r.EnsureSuccessStatusCode(); long total = r.Content.Headers.ContentLength ?? 0, done = 0;
        await using (var s = await r.Content.ReadAsStreamAsync()) await using (var o = File.Create(f)) { var b = new byte[81920]; int n; while ((n = await s.ReadAsync(b)) > 0) { await o.WriteAsync(b.AsMemory(0, n)); done += n; if (total > 0) p.Report((double)done / total); if (done > 1_000_000_000) throw new InvalidDataException("Arquivo grande demais."); } }
        await VerifyFile(m, f); return f;
    }

    private static async Task VerifyFile(UpdateManifest m, string f) { await using var s = File.OpenRead(f); if (!UpdateVerifier.HashMatches(m.Sha256, await UpdateVerifier.HashAsync(s))) { s.Close(); throw new InvalidDataException("O instalador não corresponde ao SHA-256 assinado. A atualização foi recusada."); } }

    /// <summary>Atualização sem internet: um manifesto assinado ao lado do instalador.</summary>
    public static async Task<(UpdateManifest, string)> FromFileAsync(string manifest)
    {
        var m = Check(await File.ReadAllTextAsync(manifest)); if (!UpdateVerifier.IsNewer(m.Version, Nx.Version)) throw new InvalidDataException($"A versão {m.Version} não é mais nova que a instalada ({Nx.Version}).");
        var f = Path.Combine(Path.GetDirectoryName(manifest)!, Path.GetFileName(Uri.TryCreate(m.Url, UriKind.Absolute, out var u) ? u.LocalPath : m.Url)); if (!File.Exists(f)) throw new FileNotFoundException($"Coloque {Path.GetFileName(f)} na mesma pasta do manifesto."); await VerifyFile(m, f); return (m, f);
    }
    public static void Install(string setup) { Nx.Store.CreateBackup(Nx.Settings, AppPaths.CustomIconDir, prefix: "antes-da-atualizacao"); if (Nx.TryStart(setup, "/SILENT")) Nx.Shutdown(); }
}
