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
    public string Payload => $"{Version}\n{Url}\n{Sha256.ToLowerInvariant()}";
}

/// <summary>Uma atualização só é aceita com assinatura válida, versão superior e SHA-256 correspondente.</summary>
public static class UpdateVerifier
{
    public static UpdateManifest Parse(string json)
    {
        try { return JsonSerializer.Deserialize(json, NexoJson.Default.UpdateManifest) ?? throw new InvalidDataException("Manifesto vazio."); }
        catch (JsonException e) { throw new InvalidDataException("O manifesto de atualização não é válido.", e); }
    }

    public static bool VerifySignature(UpdateManifest m, string publicKeyPem)
    {
        try
        {
            using var k = ECDsa.Create();
            k.ImportFromPem(publicKeyPem);
            return k.VerifyData(Encoding.UTF8.GetBytes(m.Payload), Convert.FromBase64String(m.Signature), HashAlgorithmName.SHA256);
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException) { return false; }
    }

    public static string Sign(UpdateManifest m, string privateKeyPem)
    {
        using var k = ECDsa.Create();
        k.ImportFromPem(privateKeyPem);
        return Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(m.Payload), HashAlgorithmName.SHA256));
    }

    public static bool IsNewer(string candidate, Version current) => Version.TryParse(candidate, out var v) && v > current;

    public static bool IsAllowedUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;

    public static async Task<string> HashAsync(Stream s, CancellationToken ct = default) =>
        Convert.ToHexString(await SHA256.HashDataAsync(s, ct)).ToLowerInvariant();

    public static bool HashMatches(string expected, string actual) =>
        expected.Length == 64 && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected.ToLowerInvariant()), Encoding.ASCII.GetBytes(actual.ToLowerInvariant()));
}
