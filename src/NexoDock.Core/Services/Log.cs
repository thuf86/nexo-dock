using System.Collections.Concurrent;

namespace NexoDock.Core.Services;

/// <summary>Log local rotativo (5 arquivos de 512 KB). Nada é enviado para fora do computador.</summary>
public static class Log
{
    private static readonly Lock Gate = new();
    public static string? Directory { get; set; }
    public static string FileName { get; set; } = "nexodock.log";
    private const long MaxBytes = 512 * 1024;

    public static void Info(string m) => Write("INFO ", m);
    public static void Warn(string m) => Write("AVISO", m);
    public static void Error(string m, Exception? e = null) => Write("ERRO ", e is null ? m : $"{m}: {e}");

    private static readonly ConcurrentDictionary<string, byte> Seen = new();
    /// <summary>Registra uma única vez por sessão, para falhas que se repetiriam a cada quadro.</summary>
    public static void Once(string key, string m, Exception? e = null) { if (Seen.TryAdd(key, 0)) Error(m, e); }

    private static void Write(string level, string m)
    {
        if (Directory is null) return;
        lock (Gate)
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                var f = Path.Combine(Directory, FileName);
                if (File.Exists(f) && new FileInfo(f).Length > MaxBytes)
                {
                    for (int i = 4; i >= 1; i--) if (File.Exists($"{f}.{i}")) File.Move($"{f}.{i}", $"{f}.{i + 1}", true);
                    File.Move(f, f + ".1", true);
                }
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {m}{Environment.NewLine}");
            }
            catch { /* log nunca pode derrubar o aplicativo */ }
        }
    }
}
