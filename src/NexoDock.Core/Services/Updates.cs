using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NexoDock.Core.Services;

public sealed class UpdateManifest
{
    public string Version { get; set; } = "";
    public string Url { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>ECDSA P-256 (SHA-256) sobre "versão\nurl\nsha256", em Base64.</summary>
    public string Signature { get; set; } = "";
    /// <summary>Mesma assinatura, incluindo as notas exibidas ao usuário. Separada para que versões até a 1.4.0 continuem aceitando o manifesto.</summary>
    public string NotesSignature { get; set; } = "";
    public string NotesPayload => $"{Payload}\n{Notes}";
    public string Payload => $"{Version}\n{Url}\n{Sha256.ToLowerInvariant()}";
}

/// <summary>Uma atualização só é aceita com assinatura válida, versão superior e SHA-256 correspondente.</summary>
public static class UpdateVerifier
{
    public const string Repository = "https://github.com/thuf86/nexo-dock";
    public const string OfficialManifest = Repository + "/releases/latest/download/atualizacao.json";

    public static UpdateManifest Parse(string json)
    {
        try { return JsonSerializer.Deserialize(json, NexoJson.Default.UpdateManifest) ?? throw new InvalidDataException("Manifesto vazio."); }
        catch (JsonException e) { throw new InvalidDataException("O manifesto de atualização não é válido.", e); }
    }

    /// <summary>Confere a assinatura do pacote e a das notas.</summary>
    public static bool VerifyAll(UpdateManifest m, string publicKeyPem) =>
        VerifySignature(m, publicKeyPem) && Verify(m.NotesPayload, m.NotesSignature, publicKeyPem);

    public static bool VerifySignature(UpdateManifest m, string publicKeyPem) => Verify(m.Payload, m.Signature, publicKeyPem);

    private static bool Verify(string payload, string signature, string publicKeyPem)
    {
        try
        {
            using var k = ECDsa.Create();
            k.ImportFromPem(publicKeyPem);
            return k.VerifyData(Encoding.UTF8.GetBytes(payload), Convert.FromBase64String(signature), HashAlgorithmName.SHA256);
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException) { return false; }
    }

    public static string Sign(UpdateManifest m, string privateKeyPem) => Sign(m.Payload, privateKeyPem);
    public static string SignNotes(UpdateManifest m, string privateKeyPem) => Sign(m.NotesPayload, privateKeyPem);

    private static string Sign(string payload, string privateKeyPem)
    {
        using var k = ECDsa.Create();
        k.ImportFromPem(privateKeyPem);
        return Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256));
    }

    public static bool IsNewer(string candidate, Version current) => Version.TryParse(candidate, out var v) && v > current;

    public static bool IsAllowedUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;

    public static async Task<string> HashAsync(Stream s, CancellationToken ct = default) =>
        Convert.ToHexString(await SHA256.HashDataAsync(s, ct)).ToLowerInvariant();

    public static bool HashMatches(string expected, string actual) =>
        expected.Length == 64 && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected.ToLowerInvariant()), Encoding.ASCII.GetBytes(actual.ToLowerInvariant()));
}

/// <summary>Traduz falhas técnicas em mensagens curtas. O detalhe completo vai para o registro.</summary>
public static class UpdateErrors
{
    private const int DiskFull = unchecked((int)0x80070070), HandleDiskFull = unchecked((int)0x80070027);
    public const string NoSpace = "Espaço em disco insuficiente para atualizar.";

    public static string Message(Exception e, bool downloading) => e switch
    {
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => "Sem conexão com a internet. Verifique a rede e tente novamente.",
        HttpRequestException { StatusCode: { } c } when (int)c is >= 500 or 429 => "O GitHub está indisponível no momento. Tente novamente mais tarde.",
        HttpRequestException { StatusCode: null } or TimeoutException or OperationCanceledException when !downloading => "Não foi possível acessar o GitHub. Verifique a conexão e tente novamente.",
        InvalidDataException => e.Message,
        IOException { HResult: DiskFull or HandleDiskFull } => NoSpace,
        _ => downloading ? "O download não foi concluído. Tente novamente." : "Não foi possível consultar as atualizações. Tente novamente mais tarde."
    };
}
