using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

public sealed record ValidationResult(bool Ok, string? Problem = null, string? Warning = null)
{
    public static readonly ValidationResult Valid = new(true);
    public static ValidationResult Fail(string m) => new(false, m);
}

/// <summary>Valida caminhos, endereços e comandos antes de cadastrar e novamente antes de executar.</summary>
public static class TargetValidator
{
    private static readonly HashSet<string> UrlSchemes = new(StringComparer.OrdinalIgnoreCase)
    { "http", "https", "mailto", "ftp", "sftp", "ssh", "rdp", "ms-settings", "ms-actioncenter", "ms-windows-store", "tel", "steam", "vscode", "onenote", "msteams", "zoommtg", "anydesk", "rustdesk", "calculator", "ms-screenclip" };
    private static readonly string[] Executable = [".exe", ".com", ".bat", ".cmd", ".lnk", ".msc", ".cpl", ".appref-ms", ".ps1", ".vbs"];
    private static readonly string[] Scripts = [".bat", ".cmd", ".ps1", ".vbs"];

    public static ValidationResult Validate(DockItem i, Func<string, bool>? fileExists = null, Func<string, bool>? dirExists = null)
    {
        fileExists ??= File.Exists; dirExists ??= Directory.Exists;
        if (!i.IsLaunchable) return ValidationResult.Valid;
        var t = Environment.ExpandEnvironmentVariables(i.Target ?? "").Trim();
        if (t.Length == 0 && i.AppUserModelId.Length == 0) return ValidationResult.Fail("Informe o destino do atalho.");
        if (HasControl(t) || HasControl(i.Arguments) || HasControl(i.WorkingDirectory)) return ValidationResult.Fail("O destino contém caracteres de controle inválidos.");
        if (t.Length > 32000 || i.Arguments.Length > 32000) return ValidationResult.Fail("O comando é longo demais.");

        switch (i.Kind)
        {
            case DockItemKind.Url:
                if (!Uri.TryCreate(t, UriKind.Absolute, out var u)) return ValidationResult.Fail("Endereço inválido. Use, por exemplo, https://exemplo.com.br");
                if (u.IsFile || u.Scheme is "javascript" or "data" or "vbscript" or "file")
                    return ValidationResult.Fail($"O esquema \"{u.Scheme}\" não é permitido em um atalho de endereço.");
                return UrlSchemes.Contains(u.Scheme) ? ValidationResult.Valid
                    : new(true, Warning: $"O esquema \"{u.Scheme}\" abrirá o programa associado a ele no Windows.");
            case DockItemKind.StoreApp:
                var id = i.AppUserModelId.Length > 0 ? i.AppUserModelId : t;
                return id.IndexOfAny(['"', '/', '<', '>', '|']) >= 0 ? ValidationResult.Fail("Identificador de aplicativo inválido.") : ValidationResult.Valid;
            case DockItemKind.Network:
                return IsNetwork(t) ? ValidationResult.Valid : ValidationResult.Fail(@"Use um caminho de rede no formato \\servidor\pasta");
            case DockItemKind.Folder:
                if (t.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || t.StartsWith("::{", StringComparison.Ordinal)) return ValidationResult.Valid;
                if (IsNetwork(t)) return ValidationResult.Valid; // verificar a rede aqui bloquearia a interface
                return dirExists(t) ? ValidationResult.Valid : ValidationResult.Fail("A pasta não existe.");
            case DockItemKind.Command:
                return ValidationResult.Valid with { Warning = "Comandos personalizados são executados com as permissões do seu usuário." };
            default:
                if (IsNetwork(t)) return ValidationResult.Valid;
                if (!IsRooted(t)) return ValidationResult.Fail("Use o caminho completo do arquivo.");
                if (!fileExists(t)) return ValidationResult.Fail("O arquivo não existe mais nesse local.");
                var ext = Path.GetExtension(t);
                return Scripts.Contains(ext, StringComparer.OrdinalIgnoreCase)
                    ? new(true, Warning: "Este atalho executa um script. Confirme que você confia na origem dele.") : ValidationResult.Valid;
        }
    }

    public static bool IsNetwork(string t) => t.StartsWith(@"\\", StringComparison.Ordinal) && !t.StartsWith(@"\\?\", StringComparison.Ordinal) && !t.StartsWith(@"\\.\", StringComparison.Ordinal) && t.Length > 3;
    public static bool IsRooted(string t) => t.Length > 2 && char.IsAsciiLetter(t[0]) && t[1] == ':' && (t[2] is '\\' or '/');
    public static bool IsExecutable(string t) => Executable.Contains(Path.GetExtension(t), StringComparer.OrdinalIgnoreCase);
    private static bool HasControl(string s) => s.Any(char.IsControl);

    /// <summary>Descobre o tipo de item a partir de texto solto ou digitado.</summary>
    public static DockItemKind Guess(string t, Func<string, bool> dirExists)
    {
        t = t.Trim();
        if (IsNetwork(t)) return DockItemKind.Network;
        if (!IsRooted(t) && Uri.TryCreate(t, UriKind.Absolute, out var u) && !u.IsFile) return DockItemKind.Url;
        if (dirExists(t)) return DockItemKind.Folder;
        return IsExecutable(t) ? DockItemKind.App : DockItemKind.File;
    }
}
