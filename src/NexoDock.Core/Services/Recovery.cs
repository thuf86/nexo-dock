using System.Text.Json;

namespace NexoDock.Core.Services;

/// <summary>Registro em disco do que foi alterado no Windows. É gravado ANTES da alteração.</summary>
public sealed class IntegrationState
{
    public bool TaskbarHidden { get; set; }
    /// <summary>Valor original de ABM_GETSTATE (bit 1 = ocultação automática).</summary>
    public int OriginalTaskbarState { get; set; }
    public int OwnerProcessId { get; set; }
    public DateTime ChangedAt { get; set; }

    public static IntegrationState? Read(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize(File.ReadAllText(file), NexoJson.Default.IntegrationState) : null; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public void Write(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, NexoJson.Default.IntegrationState));
        File.Move(file + ".tmp", file, true);
    }
}

public sealed class CrashState { public List<DateTime> Crashes { get; set; } = []; }

public enum CrashDecision { Restart, RestartInSafeMode, StayDown }

/// <summary>Evita laço infinito de reinícios: 1 a 2 falhas reiniciam; a 3ª em 5 minutos abre em modo seguro; a 5ª para.</summary>
public sealed class CrashLoopGuard(string file)
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    public CrashDecision Register(DateTime now)
    {
        CrashState s = new();
        try { if (File.Exists(file)) s = JsonSerializer.Deserialize(File.ReadAllText(file), NexoJson.Default.CrashState) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { }
        s.Crashes.RemoveAll(c => now - c > Window || c > now);
        s.Crashes.Add(now);
        try { File.WriteAllText(file, JsonSerializer.Serialize(s, NexoJson.Default.CrashState)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return s.Crashes.Count switch { < 3 => CrashDecision.Restart, < 5 => CrashDecision.RestartInSafeMode, _ => CrashDecision.StayDown };
    }

    public void Reset() { try { File.Delete(file); } catch (IOException) { } }
}

/// <summary>Combinação entre a dock e o guardião sobre saídas intencionais.</summary>
public static class CleanExit
{
    public static string EventName(int processId) => $@"Local\NexoDock.SaidaLimpa.{processId}";
}
