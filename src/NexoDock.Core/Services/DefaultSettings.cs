using System.Collections.ObjectModel;
using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

public static class DefaultSettings
{
    public static AppSettings Create()
    {
        var s = new AppSettings();
        var p = CreateProfile("Trabalho", "briefcase");
        s.Profiles.Add(p);
        s.ActiveProfileId = p.Id;
        return s;
    }

    public static DockProfile CreateProfile(string name, string glyph) =>
        new() { Name = name, Glyph = glyph, Docks = [new DockDefinition { Items = StandardItems() }] };

    public static ObservableCollection<DockItem> EssentialItems() => [new() { Kind = DockItemKind.Search, Name = "Pesquisar programas" }];

    public static ObservableCollection<DockItem> StandardItems()
    {
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
        ObservableCollection<DockItem> items =
        [
            new() { Kind = DockItemKind.Search, Name = "Pesquisar programas" },
            new() { Kind = DockItemKind.App, Name = "Explorador de Arquivos", Target = Path.Combine(win, "explorer.exe") }
        ];
        // Só adiciona o que existe de fato neste computador.
        foreach (var (name, path) in new[]
        {
            ("Microsoft Edge", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe")),
            ("Google Chrome", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe")),
            ("Mozilla Firefox", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Mozilla Firefox\firefox.exe")),
            ("Windows PowerShell", Path.Combine(sys, @"WindowsPowerShell\v1.0\powershell.exe")),
        })
            if (File.Exists(path)) items.Add(new() { Kind = DockItemKind.App, Name = name, Target = path });

        items.Add(new() { Kind = DockItemKind.Url, Name = "Configurações do Windows", Target = "ms-settings:", Glyph = "settings" });
        items.Add(new() { Kind = DockItemKind.Separator });
        items.Add(new() { Kind = DockItemKind.Recents, Name = "Recentes" });
        items.Add(new() { Kind = DockItemKind.RecycleBin, Name = "Lixeira" });
        items.Add(new() { Kind = DockItemKind.Widget, Widget = WidgetKind.SystemTray, Name = "Bandeja do sistema", Options = new() });
        items.Add(new() { Kind = DockItemKind.Widget, Widget = WidgetKind.Volume, Name = "Volume", Options = new() });
        items.Add(new() { Kind = DockItemKind.Widget, Widget = WidgetKind.Clock, Name = "Relógio", Options = new() });
        return items;
    }

    /// <summary>
    /// Volta aparência, tamanhos, efeitos, comportamento e atalhos ao padrão, sem apagar o que a pessoa montou:
    /// perfis, aplicativos fixados, grupos, widgets, temas criados e favoritos. Também mantém a integração com o
    /// Windows e a escolha de privacidade. Devolve uma cópia; o original não muda.
    /// </summary>
    public static AppSettings RestorePreferences(AppSettings current)
    {
        var s = SettingsStore.Deserialize(SettingsStore.Serialize(current)); var g = s.General;
        s.General = new() { ReplaceTaskbar = g.ReplaceTaskbar, ReplaceStartKey = g.ReplaceStartKey, StartWithWindows = g.StartWithWindows, AutoRestart = g.AutoRestart, TrackRecents = g.TrackRecents };
        s.Animation = new(); s.Hotkeys = new();
        s.Launcher = new() { Favorites = s.Launcher.Favorites, Categories = s.Launcher.Categories };
        var d = new DockProfile();
        foreach (var p in s.Profiles)
        {
            p.ThemeId = d.ThemeId; p.Frame = d.Frame; p.ShowRunningApps = d.ShowRunningApps; p.SeparateRunningApps = d.SeparateRunningApps; p.SeparatePinned = d.SeparatePinned;
            p.Behavior = new(); foreach (var k in p.Docks) k.Layout = new();
        }
        return s;
    }

    /// <summary>Modelos de grupo oferecidos na criação: nome, ícone e cor.</summary>
    public static readonly (string Name, string Glyph, string Color)[] GroupTemplates =
    [
        ("Redes", "network", "#38BDF8"), ("Servidores", "server", "#F59E0B"), ("Acessos remotos", "monitor", "#A78BFA"),
        ("Desenvolvimento", "code", "#34D399"), ("Segurança", "shield", "#F87171"), ("Inteligência artificial", "sparkles", "#E879F9"),
        ("Ferramentas administrativas", "wrench", "#94A3B8"), ("Produtividade", "briefcase", "#FBBF24")
    ];

    public static readonly (string Name, string Glyph)[] ProfileTemplates =
        [("Trabalho", "briefcase"), ("Desenvolvimento", "code"), ("Segurança", "shield"), ("Uso pessoal", "user"), ("Jogos", "gamepad")];
}
