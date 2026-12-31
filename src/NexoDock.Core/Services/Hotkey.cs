namespace NexoDock.Core.Services;

/// <summary>Combinação de teclas em texto ("Ctrl+Alt+Space") convertida para os códigos do Win32.</summary>
public readonly record struct Hotkey(uint Modifiers, uint Key)
{
    public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;

    private static readonly Dictionary<string, uint> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Space"] = 0x20, ["Espaço"] = 0x20, ["Tab"] = 9, ["Enter"] = 13, ["Home"] = 0x24, ["End"] = 0x23, ["PageUp"] = 0x21, ["PageDown"] = 0x22,
        ["Insert"] = 0x2D, ["Delete"] = 0x2E, ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28, ["Pause"] = 0x13
    };

    public static bool TryParse(string? text, out Hotkey h)
    {
        h = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        uint mod = 0, key = 0;
        foreach (var p in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            uint m = p.ToLowerInvariant() switch { "ctrl" => Ctrl, "alt" => Alt, "shift" => Shift, "win" => Win, _ => 0 };
            if (m != 0) { mod |= m; continue; }
            if (key != 0) return false;
            if (p.Length == 1 && char.IsAsciiLetterOrDigit(p[0])) key = char.ToUpperInvariant(p[0]);
            else if (Named.TryGetValue(p, out var n)) key = n;
            else if ((p[0] is 'F' or 'f') && int.TryParse(p.AsSpan(1), out var f) && f is >= 1 and <= 24) key = (uint)(0x70 + f - 1);
            else return false;
        }
        // Shift sozinho roubaria a digitação normal; exige-se Ctrl, Alt ou Win (ou uma tecla F).
        if (key == 0 || ((mod & (Ctrl | Alt | Win)) == 0 && key is < 0x70 or > 0x87)) return false;
        h = new(mod, key);
        return true;
    }
}
