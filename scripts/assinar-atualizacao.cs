#:project ../src/NexoDock.Core/NexoDock.Core.csproj
#:property PublishAot=false
// Cria o manifesto assinado de uma atualização.
// Uso: dotnet run scripts/assinar-atualizacao.cs -- <instalador.exe> <versão> <chave> <url-https> [arquivo-com-as-notas]
//      dotnet run scripts/assinar-atualizacao.cs -- --conferir <atualizacao.json> <instalador.exe> <versão>
// <chave> é um arquivo .pem ou env:NOME, para ler de uma variável de ambiente. Ela nunca deve entrar no repositório.
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using NexoDock.Core.Services;

var publica = File.ReadAllText(Path.Combine("assets", "chave-publica-atualizacao.pem"));
if (args.Length == 4 && args[0] == "--conferir")
{
    var c = UpdateVerifier.Parse(File.ReadAllText(args[1])); using var i = File.OpenRead(args[2]);
    bool ok = UpdateVerifier.VerifyAll(c, publica) && UpdateVerifier.HashMatches(c.Sha256, await UpdateVerifier.HashAsync(i)) && UpdateVerifier.IsAllowedUrl(c.Url) && c.Version == args[3];
    Console.WriteLine(ok ? $"Manifesto {c.Version}: assinatura, versão e SHA-256 conferem." : "Manifesto recusado."); return ok ? 0 : 4;
}
if (args.Length < 4) { Console.Error.WriteLine("Uso: <instalador.exe> <versão> <chave.pem|env:NOME> <url-https> [arquivo-com-as-notas]"); return 1; }
using var fs = File.OpenRead(args[0]);
var m = new UpdateManifest { Version = args[1], Sha256 = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant(), Url = args[3], Notes = args.Length > 4 ? File.ReadAllText(args[4]).ReplaceLineEndings("\n").Trim() : "" };
var chave = args[2].StartsWith("env:") ? Environment.GetEnvironmentVariable(args[2][4..]) ?? "" : File.ReadAllText(args[2]);
if (!chave.Contains("PRIVATE KEY")) { Console.Error.WriteLine("Chave privada ausente ou em formato inválido."); return 1; }
m.Signature = UpdateVerifier.Sign(m, chave); m.NotesSignature = UpdateVerifier.SignNotes(m, chave);
if (!UpdateVerifier.VerifyAll(m, publica)) { Console.Error.WriteLine("Esta chave não corresponde à chave pública embutida no aplicativo."); return 3; }
var saida = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "atualizacao.json");
using (var s = File.Create(saida)) using (var w = new Utf8JsonWriter(s, new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
{
    w.WriteStartObject();
    foreach (var (n, v) in new[] { ("Version", m.Version), ("Url", m.Url), ("Sha256", m.Sha256), ("Notes", m.Notes), ("Signature", m.Signature), ("NotesSignature", m.NotesSignature) }) w.WriteString(n, v);
    w.WriteEndObject();
}
Console.WriteLine($"Manifesto gravado em {saida}"); return 0;
