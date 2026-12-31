using System.Collections.ObjectModel;
using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

/// <summary>Ações das configurações sobre tamanho e separadores.</summary>
public static class DockSizing
{
    public static void Reset(LayoutSettings l)
    {
        var d = new LayoutSettings();
        l.IconSize = d.IconSize; l.Padding = d.Padding; l.Spacing = d.Spacing; l.MinLength = d.MinLength;
    }

    /// <summary>Separador automático entre dois itens fixados vizinhos. Não duplica um manual nem divide a área de widgets (bandeja, volume, relógio).</summary>
    public static bool NeedsSeparator(DockItem a, DockItem b) =>
        a.Kind != DockItemKind.Separator && b.Kind != DockItemKind.Separator && !(a.Kind == DockItemKind.Widget && b.Kind == DockItemKind.Widget);

    public static void AddSeparator(ObservableCollection<DockItem> items, DockItem near, bool after)
    {
        int i = items.IndexOf(near);
        if (i >= 0) items.Insert(after ? i + 1 : i, new() { Kind = DockItemKind.Separator });
    }

    public static void RemoveSeparators(ObservableCollection<DockItem> items)
    {
        for (int i = items.Count - 1; i >= 0; i--) if (items[i].Kind == DockItemKind.Separator) items.RemoveAt(i);
    }
}
