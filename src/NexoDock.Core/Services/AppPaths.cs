namespace NexoDock.Core.Services;

/// <summary>Pastas de dados. Modo portátil: existe o arquivo "portatil.txt" ao lado do executável.</summary>
public static class AppPaths
{
    public static string InstallDir { get; } = AppContext.BaseDirectory;
    public static bool IsPortable { get; } = File.Exists(Path.Combine(InstallDir, "portatil.txt"));
    public static string DataDir { get; } = Resolve();
    public static string SettingsFile => Path.Combine(DataDir, "configuracoes.json");
    public static string BackupDir => Path.Combine(DataDir, "backups");
    public static string IconCacheDir => Path.Combine(DataDir, "cache", "icones");
    public static string CustomIconDir => Path.Combine(DataDir, "icones");
    public static string LogDir => Path.Combine(DataDir, "logs");
    public static string UsageFile => Path.Combine(DataDir, "uso.json");
    public static string IntegrationState => Path.Combine(DataDir, "integracao-windows.json");
    public static string CrashState => Path.Combine(DataDir, "falhas.json");

    private static string Resolve()
    {
        var env = Environment.GetEnvironmentVariable("NEXODOCK_DADOS");
        var dir = !string.IsNullOrWhiteSpace(env) ? env
            : IsPortable ? Path.Combine(InstallDir, "Dados")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexoDock");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
