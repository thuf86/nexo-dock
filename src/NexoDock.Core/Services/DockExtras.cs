using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

/// <summary>Itens da própria dock (pesquisa, lixeira, relógio, volume…) que o usuário liga e desliga.</summary>
public static class DockExtras
{
    /// <summary>Ordem padrão da área de utilitários, usada para escolher onde um item religado aparece.</summary>
    private static readonly WidgetKind[] WidgetOrder =
    [
        WidgetKind.Cpu, WidgetKind.Memory, WidgetKind.Disk, WidgetKind.Media, WidgetKind.Clipboard, WidgetKind.Notifications,
        WidgetKind.SystemTray, WidgetKind.Network, WidgetKind.Volume, WidgetKind.Battery, WidgetKind.Calendar, WidgetKind.Clock
    ];

    // Lembra o que foi desligado para devolver com as mesmas opções enquanto o programa estiver aberto.
    private static readonly ConditionalWeakTable<ObservableCollection<DockItem>, List<DockItem>> Removed = [];

    private static bool Match(DockItem i, DockItemKind k, WidgetKind w) => i.Kind == k && (k != DockItemKind.Widget || i.Widget == w);

    public static bool Has(ObservableCollection<DockItem> items, DockItemKind kind, WidgetKind widget = default) => items.Any(i => Match(i, kind, widget));

    public static void Set(ObservableCollection<DockItem> items, bool on, string name, DockItemKind kind, WidgetKind widget = default)
    {
        if (Has(items, kind, widget) == on) return;
        var bag = Removed.GetOrCreateValue(items);
        if (!on)
        {
            bag.RemoveAll(i => Match(i, kind, widget));
            foreach (var i in items.Where(i => Match(i, kind, widget)).ToList()) { bag.Add(i); items.Remove(i); }
            // Um separador sem nada de um dos lados ficaria solto na ponta da dock.
            while (items.Count > 0 && items[^1].Kind == DockItemKind.Separator) items.RemoveAt(items.Count - 1);
            while (items.Count > 0 && items[0].Kind == DockItemKind.Separator) items.RemoveAt(0);
            return;
        }
        var back = bag.Where(i => Match(i, kind, widget)).ToList();
        bag.RemoveAll(back.Contains);
        if (back.Count == 0) back.Add(new() { Kind = kind, Widget = widget, Name = name, Options = kind == DockItemKind.Widget ? new() : null });
        int at = IndexFor(items, back[0]);
        if (at == items.Count && at > 0 && Rank(back[0]) >= 0 && Rank(items[^1]) < 0 && items[^1].Kind != DockItemKind.Separator)
            items.Insert(at++, new() { Kind = DockItemKind.Separator });
        foreach (var i in back) items.Insert(at++, i);
    }

    private static int IndexFor(ObservableCollection<DockItem> items, DockItem n)
    {
        if (n.Kind == DockItemKind.Launcher) return 0;
        if (n.Kind == DockItemKind.Search) return items.Count > 0 && items[0].Kind == DockItemKind.Launcher ? 1 : 0;
        for (int i = 0; i < items.Count; i++) if (Rank(items[i]) > Rank(n)) return i;
        return items.Count;
    }

    /// <summary>Negativo: não pertence à área de utilitários.</summary>
    private static int Rank(DockItem i) => i.Kind switch
    {
        DockItemKind.Recents => 0,
        DockItemKind.RecycleBin => 1,
        DockItemKind.Widget => 2 + Array.IndexOf(WidgetOrder, i.Widget),
        _ => -1
    };
}
