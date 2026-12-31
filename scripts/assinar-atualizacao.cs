#:project ../src/NexoDock.Core/NexoDock.Core.csproj
#:property PublishAot=false
// Cria o manifesto assinado de uma atualização.
// Uso: dotnet run scripts/assinar-atualizacao.cs -- <instalador.exe> <versão> <chave-privada.pem> [url-https] [notas]
// Sem a URL, o manifesto serve para "Instalar de uma pasta". A chave privada nunca deve entrar no repositório.
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using NexoDock.Core.Services;

if (args.Length < 3) { Console.Error.WriteLine("Uso: <instalador.exe> <versão> <chave-privada.pem> [url-https] [notas]"); return 1; }
using var fs = File.OpenRead(args[0]);
var m = new UpdateManifest { Version = args[1], Sha256 = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant(), Url = args.Length > 3 ? args[3] : Path.GetFileName(args[0]), Notes = args.Length > 4 ? args[4] : "" };
var chave = File.ReadAllText(args[2]);
m.Signature = UpdateVerifier.Sign(m, chave);
using var k = ECDsa.Create(); k.ImportFromPem(chave);
if (!UpdateVerifier.VerifySignature(m, k.ExportSubjectPublicKeyInfoPem())) { Console.Error.WriteLine("A assinatura gerada não confere."); return 2; }
var publica = Path.Combine("assets", "chave-publica-atualizacao.pem");
if (File.Exists(publica) && !UpdateVerifier.VerifySignature(m, File.ReadAllText(publica))) { Console.Error.WriteLine("Esta chave não corresponde à chave pública embutida no aplicativo."); return 3; }
var saida = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "atualizacao.json");
using (var s = File.Create(saida)) using (var w = new Utf8JsonWriter(s, new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
{
    w.WriteStartObject();
    foreach (var (n, v) in new[] { ("Version", m.Version), ("Url", m.Url), ("Sha256", m.Sha256), ("Notes", m.Notes), ("Signature", m.Signature) }) w.WriteString(n, v);
    w.WriteEndObject();
}
Console.WriteLine($"Manifesto gravado em {saida}"); return 0;
