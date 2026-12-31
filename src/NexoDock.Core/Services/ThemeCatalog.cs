using System.Text.Json;
using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

public static class ThemeCatalog
{
    public const string CustomId = "personalizado";

    public static IReadOnlyList<ThemeDefinition> BuiltIn { get; } =
    [
        new() { Id = "nexo-dark", BuiltIn = true, Name = "Nexo Dark", Description = "Grafite elegante, o tema principal", Background = "#1A1D23", BackgroundOpacity = .94,
            Surface = "#14161A", Card = "#1D2026", Accent = "#4FD1C5", AccentSecondary = "#7C8CFF", BorderOpacity = .10, ShadowOpacity = .42 },
        new() { Id = "nexo-light", BuiltIn = true, Name = "Nexo Light", Description = "Claro e minimalista", IsDark = false, Background = "#FBFCFD", BackgroundOpacity = .95,
            Text = "#1A1D23", Surface = "#F3F5F8", Card = "#FFFFFF", Accent = "#0F766E", AccentSecondary = "#4F5FE0", BorderColor = "#10151F", BorderOpacity = .10, ShadowOpacity = .20 },
        new() { Id = "nexo-glass", BuiltIn = true, Name = "Nexo Glass", Description = "Vidro translúcido com desfoque", Background = "#28303C", BackgroundOpacity = .42, Blur = 80,
            Surface = "#181C23", Card = "#222831", Accent = "#8BE0F5", AccentSecondary = "#B9A5FF", BorderOpacity = .26, CornerRadius = 22, ShadowOpacity = .28, Indicator = IndicatorStyle.Dots },
        new() { Id = "nexo-minimal", BuiltIn = true, Name = "Nexo Minimal", Description = "Interface discreta, sem moldura", Background = "#101114", BackgroundOpacity = .55,
            Surface = "#121316", Card = "#1B1C20", Accent = "#E6E8EC", AccentSecondary = "#9BA3B0", BorderThickness = 0, CornerRadius = 12, ShadowOpacity = 0, Indicator = IndicatorStyle.Dots },
        new() { Id = "nexo-neon", BuiltIn = true, Name = "Nexo Neon", Description = "Iluminação e destaques coloridos", Background = "#0D0B1A", BackgroundOpacity = .92,
            Surface = "#0E0C1B", Card = "#17142A", Accent = "#FF4FD8", AccentSecondary = "#28E0FF", BorderColor = "#FF4FD8", BorderOpacity = .75, BorderThickness = 1.5, CornerRadius = 20, ShadowOpacity = .3, Glow = .8, Indicator = IndicatorStyle.Glow },
        new() { Id = "nexo-classic", BuiltIn = true, Name = "Nexo Classic", Description = "Sólido e convencional", Background = "#2B3440", BackgroundOpacity = 1,
            Surface = "#222932", Card = "#2C3540", Accent = "#6CB2FF", AccentSecondary = "#6CB2FF", BorderOpacity = .14, CornerRadius = 6, ShadowOpacity = .3, ShadowSize = 8, Indicator = IndicatorStyle.Line },
    ];

    public static ThemeDefinition? Find(string? id, IEnumerable<ThemeDefinition> custom) =>
        BuiltIn.FirstOrDefault(t => t.Id == id) ?? custom.FirstOrDefault(t => t.Id == id);

    public static ThemeDefinition Resolve(AppSettings s, bool windowsIsLight)
    {
        var id = s.General.FollowWindowsTheme ? (windowsIsLight ? s.General.LightThemeId : s.General.DarkThemeId) : s.ActiveProfile.ThemeId;
        return Find(id, s.CustomThemes) ?? BuiltIn[0];
    }

    public static ThemeDefinition Clone(ThemeDefinition t, string id, string name)
    {
        var c = JsonSerializer.Deserialize(JsonSerializer.Serialize(t, NexoJson.Default.ThemeDefinition), NexoJson.Default.ThemeDefinition)!;
        c.Id = id; c.Name = name; c.Description = "";
        return c;
    }

    /// <summary>
    /// Devolve um tema editável: temas de fábrica nunca são alterados; a primeira edição cria (ou reaproveita) o "Personalizado".
    /// </summary>
    public static ThemeDefinition EnsureEditable(AppSettings s, ThemeDefinition current)
    {
        if (!current.BuiltIn) return current;
        var copy = Clone(current, CustomId, "Personalizado");
        copy.Description = $"Baseado em {current.Name}";
        var i = s.CustomThemes.ToList().FindIndex(t => t.Id == CustomId);
        if (i >= 0) s.CustomThemes[i] = copy; else s.CustomThemes.Add(copy);
        return copy;
    }

    public static string Export(ThemeDefinition t) => JsonSerializer.Serialize(t, NexoJson.Default.ThemeDefinition);

    public static ThemeDefinition Import(string json, IEnumerable<ThemeDefinition> existing)
    {
        ThemeDefinition t;
        try { t = JsonSerializer.Deserialize(json, NexoJson.Default.ThemeDefinition) ?? throw new InvalidDataException("Tema vazio."); }
        catch (JsonException e) { throw new InvalidDataException("O arquivo não é um tema válido do Nexo Dock.", e); }
        if (string.IsNullOrWhiteSpace(t.Name)) throw new InvalidDataException("O tema não tem nome.");
        foreach (var (label, color) in new[] { ("Background", t.Background), ("Accent", t.Accent), ("AccentSecondary", t.AccentSecondary),
            ("Text", t.Text), ("Surface", t.Surface), ("Card", t.Card), ("BorderColor", t.BorderColor) })
            if (!Rgba.TryParse(color, out _)) throw new InvalidDataException($"Cor inválida em {label}: {color}");
        t.Id = "tema-" + Guid.NewGuid().ToString("N")[..10];
        t.Name = UniqueName(t.Name.Trim()[..Math.Min(40, t.Name.Trim().Length)], existing.Concat(BuiltIn).Select(x => x.Name));
        return t;
    }

    public static string UniqueName(string name, IEnumerable<string> used)
    {
        var set = used.ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        if (!set.Contains(name)) return name;
        for (int i = 2; ; i++) if (!set.Contains($"{name} ({i})")) return $"{name} ({i})";
    }
}
